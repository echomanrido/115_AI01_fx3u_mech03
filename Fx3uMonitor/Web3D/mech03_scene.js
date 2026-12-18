/**
 * 機電整合丙級第三題（方形料件方向判別與排列機構）3D 場景模組
 * 使用 Three.js (ES Module) 建構真實感工業風 3D 數位孿生機台。
 */
import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { STLLoader } from 'three/addons/loaders/STLLoader.js';

// 關鍵物理座標常數（單位：1 ≈ 10cm）
// 真實工件比例：寬(Z) : 長(X) = 0.60 : 1.05 (1 : 1.75)，扁平厚度 0.30
const RAIL_FLOOR_Y = 0.08;
const WP_LENGTH = 1.05; // 長邊（入倉時沿 X 軸，旋轉 ±90° 後沿 Z 軸排料）
const WP_WIDTH = 0.60;  // 短邊（入倉時沿 Z 軸，旋轉 ±90° 後沿 X 軸排料）
const WP_HEIGHT = 0.30; // 扁平厚度
const WP_CENTER_Y = RAIL_FLOOR_Y + WP_HEIGHT * 0.5; // 0.23
const MAG_Z = -1.75;
const FIXTURE_Z = 0.0;
const LIFT_TOP_Y = 2.18;
const LIFT_BOTTOM_Y = 1.08; // 吸盤底面 local y = -0.70 -> 1.08 - 0.70 = 0.38（精準接觸料件頂面 0.08+0.30）
const CHUTE_START_Z = 0.44;
const CHUTE_END_Z = 4.65;
const CHUTE_START_Y = 0.06;
const CHUTE_END_Y = -0.58;
const CHUTE_SLOPE_ANGLE = Math.atan2(CHUTE_START_Y - CHUTE_END_Y, CHUTE_END_Z - CHUTE_START_Z);

const CAMERA_PRESETS = {
  main: { pos: new THREE.Vector3(3.4, 3.8, 6.3), target: new THREE.Vector3(0.3, 0.75, 0.35) },
  top: { pos: new THREE.Vector3(0.4, 9.8, 0.8), target: new THREE.Vector3(0.4, 0.3, 0.3) },
  sensor: { pos: new THREE.Vector3(-2.9, 2.2, 1.5), target: new THREE.Vector3(-0.2, 0.45, -0.7) },
  chute: { pos: new THREE.Vector3(2.2, 2.4, 5.5), target: new THREE.Vector3(0.0, 0.25, 1.35) },
  reset: { pos: new THREE.Vector3(3.4, 3.8, 6.3), target: new THREE.Vector3(0.3, 0.75, 0.35) },
};

export class Mech03Scene {
  constructor(container) {
    this.container = container;
    this.clock = new THREE.Clock();

    // 攝影機平滑過渡目標
    this.camLerp = null;

    // 料件管理
    this.magazineItems = [];      // 堆疊在倉匣內的料件 [{ mesh, notchSide, material, targetY }]
    this.activeWorkpiece = null;  // 正在被推料 / 定位 / 吸取移動中的料件
    this.slidingWorkpieces = [];  // 正在沿出料斜坡滑落的料件
    this.dischargedItems = [];    // 已到達排料區靜止排列的料件
    this.onDischargeCountChange = null;

    // 內部致動器平滑數值
    this.pusherExt = 0;
    this.liftPos = 0;
    this.rotaryAngleDeg = 0;
    this.camSpinAngle = 0;

    this._initRendererAndScene();
    this._initLighting();
    this._buildMaterials();
    this._buildWorkbenchAndFrame();
    this._buildMagazineAndPusher();
    this._buildSensorS1();
    this._buildFixtureAndChute();
    this._buildLiftAndRotaryModule();
    this._buildSignalTower();

    // FreeCAD CAD 3D 實體層狀態
    this.cadMode = false;
    this.cadLoaded = false;
    this._cadMeshes = [];
    this._proceduralActuatorMeshes = [];

    this._handleResize = this._onResize.bind(this);
    window.addEventListener('resize', this._handleResize);
  }

  _initRendererAndScene() {
    this.scene = new THREE.Scene();
    this.scene.background = new THREE.Color(0x0b1220);
    this.scene.fog = new THREE.FogExp2(0x0b1220, 0.022);

    const w = this.container.clientWidth || window.innerWidth;
    const h = this.container.clientHeight || window.innerHeight;

    this.camera = new THREE.PerspectiveCamera(42, w / h, 0.1, 100);
    this.camera.position.copy(CAMERA_PRESETS.main.pos);

    this.renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' });
    this.renderer.setSize(w, h);
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.12;
    this.container.appendChild(this.renderer.domElement);

    this.controls = new OrbitControls(this.camera, this.renderer.domElement);
    this.controls.target.copy(CAMERA_PRESETS.main.target);
    this.controls.enableDamping = true;
    this.controls.dampingFactor = 0.07;
    this.controls.maxPolarAngle = Math.PI * 0.49;
    this.controls.minDistance = 2.2;
    this.controls.maxDistance = 18;
    this.controls.update();

    // 使用者拖曳時停止自動視角補間
    this.controls.addEventListener('start', () => {
      this.camLerp = null;
    });
  }

  _initLighting() {
    const hemiLight = new THREE.HemisphereLight(0xdbeafe, 0x1e293b, 0.9);
    hemiLight.position.set(0, 14, 0);
    this.scene.add(hemiLight);

    // 主棚燈（帶柔和陰影）
    const keyLight = new THREE.DirectionalLight(0xffffff, 1.55);
    keyLight.position.set(7.5, 11.5, 6.5);
    keyLight.castShadow = true;
    keyLight.shadow.mapSize.width = 2048;
    keyLight.shadow.mapSize.height = 2048;
    keyLight.shadow.camera.near = 1;
    keyLight.shadow.camera.far = 28;
    const d = 7.5;
    keyLight.shadow.camera.left = -d;
    keyLight.shadow.camera.right = d;
    keyLight.shadow.camera.top = d;
    keyLight.shadow.camera.bottom = -d;
    keyLight.shadow.bias = -0.0005;
    this.scene.add(keyLight);

    // 補光燈（冷色工業背光）
    const rimLight = new THREE.DirectionalLight(0x7dd3fc, 0.65);
    rimLight.position.set(-7, 6, -6);
    this.scene.add(rimLight);
  }

  _buildMaterials() {
    this.mat = {
      aluminum: new THREE.MeshStandardMaterial({ color: 0xcbd5e1, metalness: 0.72, roughness: 0.30 }),
      aluminumDark: new THREE.MeshStandardMaterial({ color: 0x475569, metalness: 0.65, roughness: 0.42 }),
      steelChrome: new THREE.MeshStandardMaterial({ color: 0xe2e8f0, metalness: 0.90, roughness: 0.14 }),
      baseplate: new THREE.MeshStandardMaterial({ color: 0x1e293b, metalness: 0.35, roughness: 0.62 }),
      darkMetal: new THREE.MeshStandardMaterial({ color: 0x1f2937, metalness: 0.55, roughness: 0.48 }),
      motorBlue: new THREE.MeshStandardMaterial({ color: 0x1d4ed8, metalness: 0.45, roughness: 0.45 }),
      acrylic: new THREE.MeshPhysicalMaterial({
        color: 0xbae6fd,
        transparent: true,
        opacity: 0.24,
        roughness: 0.1,
        metalness: 0.05,
        side: THREE.DoubleSide,
      }),
      rubber: new THREE.MeshStandardMaterial({ color: 0x111827, metalness: 0.05, roughness: 0.85 }),
      pneumaticBlue: new THREE.MeshStandardMaterial({ color: 0x0284c7, metalness: 0.2, roughness: 0.38 }),
      redAnodized: new THREE.MeshStandardMaterial({ color: 0xd92626, metalness: 0.62, roughness: 0.28 }),
      stainlessChute: new THREE.MeshStandardMaterial({ color: 0xe2e8f0, metalness: 0.86, roughness: 0.22 }),
      blackBoard: new THREE.MeshStandardMaterial({ color: 0x111827, metalness: 0.18, roughness: 0.72 }),
      brass: new THREE.MeshStandardMaterial({ color: 0xd97706, metalness: 0.8, roughness: 0.28 }),
      wpMetal: new THREE.MeshStandardMaterial({ color: 0xcfd6de, metalness: 0.78, roughness: 0.28 }),
      wpPlastic: new THREE.MeshStandardMaterial({ color: 0xf5c419, metalness: 0.05, roughness: 0.36 }),
      wpPlasticGroove: new THREE.MeshStandardMaterial({ color: 0xc99a0b, metalness: 0.05, roughness: 0.55 }),
      wpCavityFloor: new THREE.MeshStandardMaterial({ color: 0x181a1f, metalness: 0.04, roughness: 0.92 }),
      wpBlindHoleMetal: new THREE.MeshStandardMaterial({ color: 0x64748b, metalness: 0.65, roughness: 0.55 }),
      wpBlindHolePlastic: new THREE.MeshStandardMaterial({ color: 0x9a7508, metalness: 0.05, roughness: 0.68 }),
    };

    // 感測器與燈塔發光材質工廠
    this.sensorMats = {};
    this._createSensorMat = (key, offColor = 0x1e293b, onColor = 0x22c55e) => {
      const m = new THREE.MeshStandardMaterial({
        color: offColor,
        emissive: onColor,
        emissiveIntensity: 0.0,
        roughness: 0.25,
      });
      this.sensorMats[key] = { mat: m, onColor, offColor };
      return m;
    };
  }

  _buildWorkbenchAndFrame() {
    // 工業棚燈地板與細格線
    const floor = new THREE.Mesh(
      new THREE.PlaneGeometry(46, 46),
      new THREE.MeshStandardMaterial({ color: 0x0f172a, roughness: 0.9, metalness: 0.1 })
    );
    floor.rotation.x = -Math.PI / 2;
    floor.position.y = -2.2;
    floor.receiveShadow = true;
    this.scene.add(floor);

    const grid = new THREE.GridHelper(36, 36, 0x1e3a5f, 0x17253d);
    grid.position.y = -2.19;
    this.scene.add(grid);

    // 工作台基板
    const baseW = 9.0;
    const baseD = 9.4;
    const baseH = 0.30;
    const baseCenter = new THREE.Vector3(0.9, -baseH * 0.5, 0.45);

    const basePlate = new THREE.Mesh(new THREE.BoxGeometry(baseW, baseH, baseD), this.mat.baseplate);
    basePlate.position.copy(baseCenter);
    basePlate.receiveShadow = true;
    basePlate.castShadow = true;
    this.scene.add(basePlate);

    // 鋁擠型外框條 (4040 鋁擠型視覺)
    const frameGroup = new THREE.Group();
    const beamT = 0.24;
    const legH = 1.9;
    const xMin = baseCenter.x - baseW * 0.5 + beamT * 0.5;
    const xMax = baseCenter.x + baseW * 0.5 - beamT * 0.5;
    const zMin = baseCenter.z - baseD * 0.5 + beamT * 0.5;
    const zMax = baseCenter.z + baseD * 0.5 - beamT * 0.5;

    // 4 支桌腳
    for (const lx of [xMin, xMax]) {
      for (const lz of [zMin, zMax]) {
        const leg = new THREE.Mesh(new THREE.BoxGeometry(beamT, legH, beamT), this.mat.aluminum);
        leg.position.set(lx, -baseH - legH * 0.5, lz);
        leg.castShadow = true;
        leg.receiveShadow = true;
        frameGroup.add(leg);

        const foot = new THREE.Mesh(new THREE.CylinderGeometry(0.18, 0.20, 0.08, 16), this.mat.rubber);
        foot.position.set(lx, -2.16, lz);
        frameGroup.add(foot);
      }
    }

    // 橫向補強鋁擠型
    const railXGeo = new THREE.BoxGeometry(baseW - beamT * 2, beamT * 0.85, beamT * 0.85);
    for (const rz of [zMin, zMax]) {
      for (const ry of [-0.42, -1.75]) {
        const rail = new THREE.Mesh(railXGeo, this.mat.aluminum);
        rail.position.set(baseCenter.x, ry, rz);
        rail.castShadow = true;
        frameGroup.add(rail);
      }
    }

    const railZGeo = new THREE.BoxGeometry(beamT * 0.85, beamT * 0.85, baseD - beamT * 2);
    for (const rx of [xMin, xMax]) {
      for (const ry of [-0.42, -1.75]) {
        const rail = new THREE.Mesh(railZGeo, this.mat.aluminum);
        rail.position.set(rx, ry, baseCenter.z);
        rail.castShadow = true;
        frameGroup.add(rail);
      }
    }

    // 基板四周鋁擠型飾條
    const trimTopX = new THREE.BoxGeometry(baseW + 0.08, 0.08, 0.10);
    for (const rz of [zMin - 0.1, zMax + 0.1]) {
      const t = new THREE.Mesh(trimTopX, this.mat.aluminum);
      t.position.set(baseCenter.x, -0.04, rz);
      frameGroup.add(t);
    }

    this.scene.add(frameGroup);
  }

  _buildMagazineAndPusher() {
    // 1. 推料缸 A (Y0)
    const cylGroup = new THREE.Group();
    const cylLen = 1.55;
    const cylZ = -3.35;

    // 氣壓缸本體
    const barrel = new THREE.Mesh(new THREE.BoxGeometry(0.46, 0.46, cylLen), this.mat.aluminum);
    barrel.position.set(0, WP_CENTER_Y, cylZ);
    barrel.castShadow = true;
    barrel.receiveShadow = true;
    cylGroup.add(barrel);

    // 前後端蓋
    for (const dz of [-cylLen * 0.5, cylLen * 0.5]) {
      const cap = new THREE.Mesh(new THREE.BoxGeometry(0.52, 0.52, 0.14), this.mat.aluminumDark);
      cap.position.set(0, WP_CENTER_Y, cylZ + dz);
      cap.castShadow = true;
      cylGroup.add(cap);
    }

    // 固定腳座
    const mount = new THREE.Mesh(new THREE.BoxGeometry(0.75, 0.12, 1.75), this.mat.darkMetal);
    mount.position.set(0, 0.06, cylZ);
    cylGroup.add(mount);

    // 氣壓接頭（藍色）
    for (const dz of [-0.55, 0.55]) {
      const fitting = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 0.16, 12), this.mat.pneumaticBlue);
      fitting.position.set(0.18, WP_CENTER_Y + 0.30, cylZ + dz);
      cylGroup.add(fitting);
    }

    // 推料活塞桿與推塊（可沿 +Z 移動）
    this.pusherRodGroup = new THREE.Group();
    const rod = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.08, 1.95, 16), this.mat.steelChrome);
    rod.rotation.x = Math.PI / 2;
    rod.position.set(0, WP_CENTER_Y, -3.05);
    rod.castShadow = true;
    this.pusherRodGroup.add(rod);

    const pusherBlock = new THREE.Mesh(new THREE.BoxGeometry(0.92, 0.24, 0.14), this.mat.aluminumDark);
    pusherBlock.position.set(0, WP_CENTER_Y, MAG_Z - WP_WIDTH * 0.5 - 0.09); // 前緣緊貼倉匣料件後方
    pusherBlock.castShadow = true;
    this.pusherRodGroup.add(pusherBlock);

    cylGroup.add(this.pusherRodGroup);

    // 磁性開關 a0 (X1 後端點) & a1 (X0 前端點)
    const a0Led = this._createLimitLed('a0', 0x22c55e);
    a0Led.position.set(-0.30, WP_CENTER_Y + 0.12, cylZ - 0.52);
    cylGroup.add(a0Led);

    const a1Led = this._createLimitLed('a1', 0x38bdf8);
    a1Led.position.set(-0.30, WP_CENTER_Y + 0.12, cylZ + 0.52);
    cylGroup.add(a1Led);

    this.scene.add(cylGroup);

    // 2. 倉匣模組（垂直長方形料槽，可容納 4 顆長方形料件）
    const magGroup = new THREE.Group();
    const magH = 1.75;
    const postOffX = WP_LENGTH * 0.5 + 0.06;
    const postOffZ = WP_WIDTH * 0.5 + 0.06;

    // 4 根倉匣角柱（底部前側留出推料出口高度 0.36）
    const cornerPositions = [
      [-postOffX, MAG_Z - postOffZ],
      [postOffX, MAG_Z - postOffZ],
      [-postOffX, MAG_Z + postOffZ],
      [postOffX, MAG_Z + postOffZ],
    ];
    for (const [cx, cz] of cornerPositions) {
      const isFront = cz > MAG_Z;
      const startY = isFront ? RAIL_FLOOR_Y + WP_HEIGHT + 0.06 : RAIL_FLOOR_Y;
      const h = magH - startY;
      const post = new THREE.Mesh(new THREE.BoxGeometry(0.10, h, 0.10), this.mat.aluminum);
      post.position.set(cx, startY + h * 0.5, cz);
      post.castShadow = true;
      magGroup.add(post);
    }

    // 透明壓克力側板，方便觀察堆疊料件與黑底凹槽方向
    const sideWallGeo = new THREE.BoxGeometry(0.04, magH - 0.45, WP_WIDTH + 0.06);
    for (const sx of [-postOffX, postOffX]) {
      const wall = new THREE.Mesh(sideWallGeo, this.mat.acrylic);
      wall.position.set(sx, 0.42 + (magH - 0.45) * 0.5, MAG_Z);
      magGroup.add(wall);
    }
    const backWall = new THREE.Mesh(new THREE.BoxGeometry(WP_LENGTH + 0.06, magH - 0.45, 0.04), this.mat.acrylic);
    backWall.position.set(0, 0.42 + (magH - 0.45) * 0.5, MAG_Z - postOffZ);
    magGroup.add(backWall);

    // 倉匣頂框（四邊細框）
    for (const oz of [-postOffZ, postOffZ]) {
      const bar = new THREE.Mesh(new THREE.BoxGeometry(WP_LENGTH + 0.22, 0.08, 0.08), this.mat.aluminumDark);
      bar.position.set(0, magH + 0.04, MAG_Z + oz);
      magGroup.add(bar);
    }
    for (const ox of [-postOffX, postOffX]) {
      const bar = new THREE.Mesh(new THREE.BoxGeometry(0.08, 0.08, WP_WIDTH + 0.22), this.mat.aluminumDark);
      bar.position.set(ox, magH + 0.04, MAG_Z);
      magGroup.add(bar);
    }

    this.scene.add(magGroup);

    // 3. 導引軌道（從倉匣底延伸到定位治具，寬度配合長方形料件 1.05）
    const railLen = 2.65;
    const railBase = new THREE.Mesh(new THREE.BoxGeometry(WP_LENGTH + 0.28, RAIL_FLOOR_Y, railLen), this.mat.aluminumDark);
    railBase.position.set(0, RAIL_FLOOR_Y * 0.5, -0.88);
    railBase.receiveShadow = true;
    this.scene.add(railBase);

    // 右側導引護欄
    const rightGuide = new THREE.Mesh(new THREE.BoxGeometry(0.10, 0.22, railLen), this.mat.aluminum);
    rightGuide.position.set(WP_LENGTH * 0.5 + 0.07, RAIL_FLOOR_Y + 0.11, -0.88);
    rightGuide.castShadow = true;
    this.scene.add(rightGuide);

    // 左側導引護欄（在 z = -0.85 處開窗給感測器 s1 照射）
    const leftGuideRear = new THREE.Mesh(new THREE.BoxGeometry(0.10, 0.22, 1.05), this.mat.aluminum);
    leftGuideRear.position.set(-(WP_LENGTH * 0.5 + 0.07), RAIL_FLOOR_Y + 0.11, -1.68);
    leftGuideRear.castShadow = true;
    this.scene.add(leftGuideRear);

    const leftGuideFront = new THREE.Mesh(new THREE.BoxGeometry(0.10, 0.22, 1.05), this.mat.aluminum);
    leftGuideFront.position.set(-(WP_LENGTH * 0.5 + 0.07), RAIL_FLOOR_Y + 0.11, -0.08);
    leftGuideFront.castShadow = true;
    this.scene.add(leftGuideFront);
  }

  _buildSensorS1() {
    // 姿勢感測器 s1 (X10)：位於推料路徑左側 z = -0.85
    const s1Group = new THREE.Group();
    const sz = -0.85;

    // L 型支架
    const post = new THREE.Mesh(new THREE.BoxGeometry(0.12, 0.55, 0.16), this.mat.darkMetal);
    post.position.set(-1.12, 0.275, sz);
    post.castShadow = true;
    s1Group.add(post);

    const arm = new THREE.Mesh(new THREE.BoxGeometry(0.45, 0.10, 0.16), this.mat.darkMetal);
    arm.position.set(-0.92, 0.48, sz);
    s1Group.add(arm);

    // 圓柱形近接/光電感測器本體
    const body = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.08, 0.42, 16), this.mat.brass);
    body.rotation.z = Math.PI / 2;
    body.position.set(-0.84, 0.30, sz);
    body.castShadow = true;
    s1Group.add(body);

    // 感測器尾端狀態燈 LED
    const s1LedMat = this._createSensorMat('s1', 0x334155, 0xef4444);
    const led = new THREE.Mesh(new THREE.SphereGeometry(0.065, 14, 14), s1LedMat);
    led.position.set(-1.06, 0.30, sz);
    s1Group.add(led);

    // 雷射 / LED 感應光束特效
    this.s1BeamMat = new THREE.MeshBasicMaterial({
      color: 0x38bdf8,
      transparent: true,
      opacity: 0.22,
    });
    this.s1Beam = new THREE.Mesh(new THREE.CylinderGeometry(0.018, 0.018, 0.65, 10), this.s1BeamMat);
    this.s1Beam.rotation.z = Math.PI / 2;
    this.s1Beam.position.set(-0.34, 0.30, sz);
    s1Group.add(this.s1Beam);

    // 感應光點
    this.s1HitDot = new THREE.Mesh(
      new THREE.SphereGeometry(0.055, 12, 12),
      new THREE.MeshBasicMaterial({ color: 0xf43f5e, transparent: true, opacity: 0.0 })
    );
    this.s1HitDot.position.set(-WP_LENGTH * 0.5, 0.28, sz);
    s1Group.add(this.s1HitDot);

    this.scene.add(s1Group);
  }

  _buildFixtureAndChute() {
    // 1. 定位治具：黑色底板 + 銀色 U 型鋁合金定位塊（正前方留出料缺口）
    const blackDeck = new THREE.Mesh(new THREE.BoxGeometry(3.4, 0.04, 3.6), this.mat.blackBoard);
    blackDeck.position.set(-0.95, 0.02, -0.45);
    blackDeck.receiveShadow = true;
    this.scene.add(blackDeck);

    const fixPad = new THREE.Mesh(new THREE.BoxGeometry(WP_LENGTH + 0.30, RAIL_FLOOR_Y, 0.92), this.mat.blackBoard);
    fixPad.position.set(0, RAIL_FLOOR_Y * 0.5, FIXTURE_Z);
    fixPad.receiveShadow = true;
    this.scene.add(fixPad);

    // 銀色 U 型鋁合金定位塊（左右限位 + 前方兩側肩擋，中央保留 0.76 寬出料缺口）
    const uBlockH = 0.24;
    const uBlockY = RAIL_FLOOR_Y + uBlockH * 0.5;
    for (const sx of [-(WP_LENGTH * 0.5 + 0.08), WP_LENGTH * 0.5 + 0.08]) {
      const sideStop = new THREE.Mesh(new THREE.BoxGeometry(0.14, uBlockH, 0.82), this.mat.aluminum);
      sideStop.position.set(sx, uBlockY, FIXTURE_Z + 0.04);
      sideStop.castShadow = true;
      sideStop.receiveShadow = true;
      this.scene.add(sideStop);
    }
    // 前方左右肩擋塊（中央留出料斜坡缺口）
    for (const sx of [-0.50, 0.50]) {
      const frontTab = new THREE.Mesh(new THREE.BoxGeometry(0.26, uBlockH, 0.14), this.mat.aluminum);
      frontTab.position.set(sx, uBlockY, FIXTURE_Z + 0.38);
      frontTab.castShadow = true;
      this.scene.add(frontTab);
    }

    // 左側黑板上的一排黑色端子台裝飾（對應實體機台端子台模組）
    const tbGroup = new THREE.Group();
    const tbX = -2.15;
    const dinRail = new THREE.Mesh(new THREE.BoxGeometry(0.24, 0.04, 2.45), this.mat.aluminum);
    dinRail.position.set(tbX, 0.06, -0.35);
    tbGroup.add(dinRail);

    const terminalCount = 14;
    for (let i = 0; i < terminalCount; i++) {
      const tz = -1.45 + i * 0.17;
      const block = new THREE.Mesh(new THREE.BoxGeometry(0.38, 0.22, 0.14), this.mat.rubber);
      block.position.set(tbX, 0.17, tz);
      block.castShadow = true;
      tbGroup.add(block);

      for (const sx of [-0.11, 0.11]) {
        const screw = new THREE.Mesh(new THREE.CylinderGeometry(0.032, 0.032, 0.02, 10), this.mat.steelChrome);
        screw.position.set(tbX + sx, 0.285, tz);
        tbGroup.add(screw);
      }
    }
    this.scene.add(tbGroup);

    // 2. 正前方 (+Z) 不鏽鋼 U 型出料斜坡（直接銜接定位治具前方缺口往下傾斜）
    const chuteLen = Math.hypot(CHUTE_END_Z - CHUTE_START_Z, CHUTE_START_Y - CHUTE_END_Y);
    const chuteMidZ = (CHUTE_START_Z + CHUTE_END_Z) * 0.5;
    const chuteMidY = (CHUTE_START_Y + CHUTE_END_Y) * 0.5;
    const chuteInnerW = WP_WIDTH + 0.14; // 0.74

    const chuteGroup = new THREE.Group();
    chuteGroup.position.set(0, chuteMidY, chuteMidZ);
    chuteGroup.rotation.x = CHUTE_SLOPE_ANGLE;

    // 不鏽鋼 U 型槽底板
    const deck = new THREE.Mesh(new THREE.BoxGeometry(chuteInnerW + 0.12, 0.06, chuteLen), this.mat.stainlessChute);
    deck.position.set(0, -0.03, 0);
    deck.receiveShadow = true;
    deck.castShadow = true;
    chuteGroup.add(deck);

    // 不鏽鋼 U 型兩側折邊護欄
    for (const sx of [-(chuteInnerW * 0.5 + 0.03), chuteInnerW * 0.5 + 0.03]) {
      const wall = new THREE.Mesh(new THREE.BoxGeometry(0.06, 0.22, chuteLen), this.mat.stainlessChute);
      wall.position.set(sx, 0.09, 0);
      wall.castShadow = true;
      chuteGroup.add(wall);
    }

    // 末端擋板
    const stopper = new THREE.Mesh(new THREE.BoxGeometry(chuteInnerW + 0.12, 0.22, 0.08), this.mat.stainlessChute);
    stopper.position.set(0, 0.09, chuteLen * 0.5 + 0.02);
    stopper.castShadow = true;
    chuteGroup.add(stopper);

    this.scene.add(chuteGroup);

    // 斜坡下方支撐腳
    const legSupport = new THREE.Mesh(new THREE.BoxGeometry(0.75, 0.42, 0.14), this.mat.aluminumDark);
    legSupport.position.set(0, -0.38, CHUTE_END_Z - 0.18);
    this.scene.add(legSupport);
  }

  _buildLiftAndRotaryModule() {
    // 1. 垂直導桿與機架支柱（右側換向模組）
    const guideX = 1.65;
    for (const gz of [-0.45, 0.45]) {
      const shaft = new THREE.Mesh(new THREE.CylinderGeometry(0.085, 0.085, 3.1, 18), this.mat.steelChrome);
      shaft.position.set(guideX, 1.55, gz);
      shaft.castShadow = true;
      this.scene.add(shaft);

      const collar = new THREE.Mesh(new THREE.CylinderGeometry(0.16, 0.16, 0.14, 16), this.mat.darkMetal);
      collar.position.set(guideX, 0.07, gz);
      this.scene.add(collar);
    }

    // 導桿頂座
    const topCap = new THREE.Mesh(new THREE.BoxGeometry(0.50, 0.18, 1.30), this.mat.aluminumDark);
    topCap.position.set(guideX, 3.12, 0);
    topCap.castShadow = true;
    this.scene.add(topCap);

    // 2. 直流馬達 M 與偏心凸輪 (Y7 驅動)
    const motorStand = new THREE.Mesh(new THREE.BoxGeometry(0.70, 0.95, 0.80), this.mat.darkMetal);
    motorStand.position.set(2.55, 0.475, 0.55);
    motorStand.castShadow = true;
    this.scene.add(motorStand);

    const motorBody = new THREE.Mesh(new THREE.CylinderGeometry(0.34, 0.34, 0.95, 22), this.mat.motorBlue);
    motorBody.rotation.x = Math.PI / 2;
    motorBody.position.set(2.55, 1.05, 0.58);
    motorBody.castShadow = true;
    this.scene.add(motorBody);

    // 偏心輪 / 凸輪
    this.camPivot = new THREE.Group();
    this.camPivot.position.set(2.55, 1.05, 0.0);
    const camDisc = new THREE.Mesh(new THREE.CylinderGeometry(0.32, 0.32, 0.16, 24), this.mat.aluminum);
    camDisc.rotation.x = Math.PI / 2;
    camDisc.position.set(0.12, 0, 0); // 偏心視覺
    camDisc.castShadow = true;
    this.camPivot.add(camDisc);

    const camPin = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 0.24, 14), this.mat.brass);
    camPin.rotation.x = Math.PI / 2;
    camPin.position.set(0.24, 0, 0);
    this.camPivot.add(camPin);
    this.scene.add(this.camPivot);

    // 3. 升降上下端點感測器柱 d0 (X6) / d1 (X7)
    const dPost = new THREE.Mesh(new THREE.BoxGeometry(0.12, 2.55, 0.16), this.mat.darkMetal);
    dPost.position.set(3.12, 1.275, 0);
    this.scene.add(dPost);

    const d0Led = this._createLimitLed('d0', 0x22c55e);
    d0Led.position.set(3.04, LIFT_TOP_Y, 0);
    this.scene.add(d0Led);

    const d1Led = this._createLimitLed('d1', 0x38bdf8);
    d1Led.position.set(3.04, LIFT_BOTTOM_Y, 0);
    this.scene.add(d1Led);

    // 4. 垂直升降模組橋架 D (liftGroup)
    this.liftGroup = new THREE.Group();
    this.liftGroup.position.set(0, LIFT_TOP_Y, 0);

    const bridgePlate = new THREE.Mesh(new THREE.BoxGeometry(3.40, 0.20, 1.15), this.mat.aluminum);
    bridgePlate.position.set(1.22, 0, 0);
    bridgePlate.castShadow = true;
    bridgePlate.receiveShadow = true;
    this.liftGroup.add(bridgePlate);

    // 線性軸承套
    for (const gz of [-0.45, 0.45]) {
      const bushing = new THREE.Mesh(new THREE.CylinderGeometry(0.15, 0.15, 0.42, 16), this.mat.aluminumDark);
      bushing.position.set(guideX, 0, gz);
      this.liftGroup.add(bushing);
    }

    // 感應觸發片（對準 d0/d1）
    const dFlag = new THREE.Mesh(new THREE.BoxGeometry(0.25, 0.08, 0.20), this.mat.brass);
    dFlag.position.set(2.96, 0, 0);
    this.liftGroup.add(dFlag);

    // 5. 迴轉缸 B (Y3 / Y4) — 固定在橋架左端正上方 (x=0, z=0)
    const rotaryHousing = new THREE.Mesh(new THREE.CylinderGeometry(0.38, 0.38, 0.52, 24), this.mat.aluminumDark);
    rotaryHousing.position.set(0, 0.36, 0);
    rotaryHousing.castShadow = true;
    this.liftGroup.add(rotaryHousing);

    // 迴轉缸三點端點感測器燈號：b0 (0°, 後), b1 (+90°, 右), b2 (-90°, 左)
    const b0Led = this._createLimitLed('b0', 0x22c55e);
    b0Led.position.set(0, 0.42, -0.42);
    this.liftGroup.add(b0Led);

    const b1Led = this._createLimitLed('b1', 0xf59e0b);
    b1Led.position.set(0.42, 0.42, 0);
    this.liftGroup.add(b1Led);

    const b2Led = this._createLimitLed('b2', 0x38bdf8);
    b2Led.position.set(-0.42, 0.42, 0);
    this.liftGroup.add(b2Led);

    // 迴轉軸 + 真空吸盤 C 群組 (rotaryGroup)
    this.rotaryGroup = new THREE.Group();
    this.rotaryGroup.position.set(0, 0, 0);

    // 頂部角度指針（方便俯視看出 -90° / 0° / +90°）
    const pointer = new THREE.Mesh(new THREE.BoxGeometry(0.08, 0.08, 0.38), this.mat.brass);
    pointer.position.set(0, 0.66, -0.14);
    this.rotaryGroup.add(pointer);

    // 垂直旋轉軸心
    const rotaryShaft = new THREE.Mesh(new THREE.CylinderGeometry(0.09, 0.09, 0.72, 16), this.mat.steelChrome);
    rotaryShaft.position.set(0, -0.08, 0);
    rotaryShaft.castShadow = true;
    this.rotaryGroup.add(rotaryShaft);

    // ===== 紅色陽極鋁合金「階梯形雙吸盤橫臂」（沿本地 Z 軸：-Z 低吸盤對凹槽、+Z 高吸盤對實心面）=====
    // 上層主橫臂（貫穿前後 -0.39 ~ +0.39）
    const redUpperArm = new THREE.Mesh(new THREE.BoxGeometry(0.22, 0.12, 0.78), this.mat.redAnodized);
    redUpperArm.position.set(0, -0.44, 0);
    redUpperArm.castShadow = true;
    this.rotaryGroup.add(redUpperArm);

    // 後側 (-Z) 階梯加厚段（厚/低側，讓低吸盤深入凹槽底面）
    const redLowStep = new THREE.Mesh(new THREE.BoxGeometry(0.22, 0.18, 0.36), this.mat.redAnodized);
    redLowStep.position.set(0, -0.59, -0.21);
    redLowStep.castShadow = true;
    this.rotaryGroup.add(redLowStep);

    // 建構帶彈簧緩衝桿的吸盤組輔助函式
    const cupOffsetZ = WP_LENGTH * 0.245; // ±0.257，精準對齊工件凹槽中心與實心面中心
    const buildCupAssembly = (zPos, armBottomY, cupTipY) => {
      const stemLen = armBottomY - (cupTipY + 0.085);
      const stemMidY = armBottomY - stemLen * 0.5;
      const stem = new THREE.Mesh(new THREE.CylinderGeometry(0.032, 0.032, stemLen, 14), this.mat.steelChrome);
      stem.position.set(0, stemMidY, zPos);
      this.rotaryGroup.add(stem);

      // 彈簧緩衝圈視覺（3 圈金屬環）
      for (let r = 0; r < 3; r++) {
        const coil = new THREE.Mesh(new THREE.TorusGeometry(0.048, 0.010, 8, 16), this.mat.aluminum);
        coil.rotation.x = Math.PI / 2;
        coil.position.set(0, armBottomY - 0.03 - r * 0.032, zPos);
        this.rotaryGroup.add(coil);
      }

      // 黃銅接頭螺母
      const nut = new THREE.Mesh(new THREE.CylinderGeometry(0.048, 0.048, 0.03, 6), this.mat.brass);
      nut.position.set(0, cupTipY + 0.095, zPos);
      this.rotaryGroup.add(nut);

      // 黑色橡膠吸盤
      const cup = new THREE.Mesh(new THREE.CylinderGeometry(0.048, 0.115, 0.085, 20), this.mat.rubber);
      cup.position.set(0, cupTipY + 0.0425, zPos);
      cup.castShadow = true;
      this.rotaryGroup.add(cup);
    };

    // 低吸盤 (-Z)：降下 d1 時 1.08 - 0.90 = 0.18，剛好貼合工件凹槽霧面黑底
    buildCupAssembly(-cupOffsetZ, -0.68, -0.90);
    // 高吸盤 (+Z)：降下 d1 時 1.08 - 0.70 = 0.38，剛好貼合工件實心頂面
    buildCupAssembly(+cupOffsetZ, -0.50, -0.70);

    // 藍色 Y 型三通氣壓接頭與雙氣管
    const yManifold = new THREE.Mesh(new THREE.CylinderGeometry(0.04, 0.04, 0.10, 12), this.mat.pneumaticBlue);
    yManifold.position.set(0.14, -0.34, 0);
    this.rotaryGroup.add(yManifold);

    for (const tz of [-cupOffsetZ, cupOffsetZ]) {
      const fitting = new THREE.Mesh(new THREE.CylinderGeometry(0.03, 0.03, 0.08, 10), this.mat.pneumaticBlue);
      fitting.position.set(0, -0.35, tz);
      this.rotaryGroup.add(fitting);

      const tubePath = new THREE.CatmullRomCurve3([
        new THREE.Vector3(0.14, -0.30, 0),
        new THREE.Vector3(0.14, -0.22, tz * 0.55),
        new THREE.Vector3(0, -0.31, tz),
      ]);
      const tubeGeo = new THREE.TubeGeometry(tubePath, 14, 0.018, 8, false);
      const tubeMesh = new THREE.Mesh(tubeGeo, this.mat.pneumaticBlue);
      this.rotaryGroup.add(tubeMesh);
    }

    // 真空壓力開關 ps1 (X5) 指示燈與雙吸盤吸氣光環
    const ps1Led = this._createLimitLed('ps1', 0x38bdf8);
    ps1Led.position.set(-0.15, -0.44, 0);
    this.rotaryGroup.add(ps1Led);

    this.suctionRingMat = new THREE.MeshBasicMaterial({
      color: 0x38bdf8,
      transparent: true,
      opacity: 0.0,
      side: THREE.DoubleSide,
    });
    const ringGeo = new THREE.RingGeometry(0.09, 0.17, 22);
    const lowRing = new THREE.Mesh(ringGeo, this.suctionRingMat);
    lowRing.rotation.x = -Math.PI / 2;
    lowRing.position.set(0, -0.895, -cupOffsetZ);
    this.rotaryGroup.add(lowRing);

    const highRing = new THREE.Mesh(ringGeo, this.suctionRingMat);
    highRing.rotation.x = -Math.PI / 2;
    highRing.position.set(0, -0.695, +cupOffsetZ);
    this.rotaryGroup.add(highRing);

    // 料件吸附掛載點（中心 y = -0.85 -> 1.08 - 0.85 = 0.23 = WP_CENTER_Y）
    this.suctionAttachPoint = new THREE.Group();
    this.suctionAttachPoint.position.set(0, -0.70 - WP_HEIGHT * 0.5, 0);
    this.rotaryGroup.add(this.suctionAttachPoint);

    this.liftGroup.add(this.rotaryGroup);
    this.scene.add(this.liftGroup);
  }

  _buildSignalTower() {
    // 機台三色警示燈塔：RL 紅燈 (Y15)、YL 黃燈 (Y16)、GL 綠燈 (Y17)
    const tower = new THREE.Group();
    tower.position.set(3.85, 0, -2.85);

    const base = new THREE.Mesh(new THREE.CylinderGeometry(0.24, 0.28, 0.14, 18), this.mat.darkMetal);
    base.position.y = 0.07;
    tower.add(base);

    const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.065, 0.065, 1.95, 16), this.mat.steelChrome);
    pole.position.y = 1.05;
    pole.castShadow = true;
    tower.add(pole);

    const lampBase = new THREE.Mesh(new THREE.CylinderGeometry(0.22, 0.18, 0.18, 20), this.mat.darkMetal);
    lampBase.position.y = 2.08;
    tower.add(lampBase);

    const makeTier = (key, y, offHex, onHex) => {
      const mat = new THREE.MeshStandardMaterial({
        color: offHex,
        emissive: onHex,
        emissiveIntensity: 0.08,
        roughness: 0.22,
        metalness: 0.1,
        transparent: true,
        opacity: 0.92,
      });
      const mesh = new THREE.Mesh(new THREE.CylinderGeometry(0.21, 0.21, 0.34, 24), mat);
      mesh.position.y = y;
      tower.add(mesh);

      const light = new THREE.PointLight(onHex, 0, 5.0, 2);
      light.position.set(0, y, 0);
      tower.add(light);

      return { mesh, mat, light };
    };

    this.towerLamps = {
      gl: makeTier('gl', 2.36, 0x14532d, 0x22c55e),
      yl: makeTier('yl', 2.72, 0x78350f, 0xf59e0b),
      rl: makeTier('rl', 3.08, 0x7f1d1d, 0xef4444),
    };

    const topCap = new THREE.Mesh(new THREE.CylinderGeometry(0.18, 0.22, 0.10, 20), this.mat.darkMetal);
    topCap.position.y = 3.30;
    tower.add(topCap);

    this.scene.add(tower);
  }

  _createLimitLed(key, onColor) {
    const group = new THREE.Group();
    const housing = new THREE.Mesh(new THREE.BoxGeometry(0.12, 0.10, 0.12), this.mat.darkMetal);
    group.add(housing);
    const ledMat = this._createSensorMat(key, 0x1e293b, onColor);
    const bulb = new THREE.Mesh(new THREE.SphereGeometry(0.055, 12, 12), ledMat);
    bulb.position.y = 0.05;
    group.add(bulb);
    return group;
  }

  /**
   * 輔助：建立圓角矩形 2D Shape 或 Path
   */
  _createRoundedRectPath(x, y, w, h, r, isShape = false) {
    const p = isShape ? new THREE.Shape() : new THREE.Path();
    const x0 = x - w * 0.5;
    const y0 = y - h * 0.5;
    const x1 = x + w * 0.5;
    const y1 = y + h * 0.5;
    p.moveTo(x0 + r, y0);
    p.lineTo(x1 - r, y0);
    p.quadraticCurveTo(x1, y0, x1, y0 + r);
    p.lineTo(x1, y1 - r);
    p.quadraticCurveTo(x1, y1, x1 - r, y1);
    p.lineTo(x0 + r, y1);
    p.quadraticCurveTo(x0, y1, x0, y1 - r);
    p.lineTo(x0, y0 + r);
    p.quadraticCurveTo(x0, y0, x0 + r, y0);
    return p;
  }

  /**
   * 建立機丙第三題真實規格長方形扁平料件（寬:長 ≈ 1:1.75，微倒角）：
   * - 左半 (-X)：圓角矩形深凹槽空腔 + 霧面黑色吸光底 (#181A1F)
   * - 右半 (+X)：實心平面 + 中央圓形小盲孔（黃色塑膠料外緣另帶淺壓線）
   * - notchSide === 'left'  => rotation.y = 0（凹槽在 -X 左側）
   * - notchSide === 'right' => rotation.y = Math.PI（凹槽在 +X 右側）
   * - 經 B 缸 ±90° 轉至 0° 後，凹槽統一朝 -Z（朝後）排列於出料斜坡！
   */
  _createWorkpieceMesh(notchSide = 'left', materialType = 'metal') {
    const isPlastic = materialType === 'plastic';
    const bodyMat = isPlastic ? this.mat.wpPlastic : this.mat.wpMetal;
    const group = new THREE.Group();

    const baseH = 0.085;
    const wallH = WP_HEIGHT - baseH; // 0.215 深凹槽壁高
    const cornerR = 0.045;

    // 1. 底部完整長方形底板（含微倒角）
    const baseShape = this._createRoundedRectPath(0, 0, WP_LENGTH, WP_WIDTH, cornerR, true);
    const baseGeo = new THREE.ExtrudeGeometry(baseShape, {
      depth: baseH,
      bevelEnabled: true,
      bevelThickness: 0.012,
      bevelSize: 0.012,
      bevelSegments: 2,
    });
    baseGeo.rotateX(-Math.PI / 2);
    baseGeo.translate(0, -WP_HEIGHT * 0.5, 0);
    const baseMesh = new THREE.Mesh(baseGeo, bodyMat);
    baseMesh.castShadow = true;
    baseMesh.receiveShadow = true;
    group.add(baseMesh);

    // 2. 上半部主體（挖出左半圓角矩形深凹槽空腔 + 右半中央圓形盲孔）
    const topShape = this._createRoundedRectPath(0, 0, WP_LENGTH, WP_WIDTH, cornerR, true);

    // 左半 (-X) 圓角矩形深凹槽空腔
    const cavW = WP_LENGTH * 0.41; // ~0.43
    const cavH = WP_WIDTH * 0.74;  // ~0.44
    const cavCenterX = -WP_LENGTH * 0.245;
    const cavityHole = this._createRoundedRectPath(cavCenterX, 0, cavW, cavH, 0.04, false);
    topShape.holes.push(cavityHole);

    // 右半 (+X) 實心平面中央圓形小盲孔
    const holeCenterX = WP_LENGTH * 0.245;
    const blindHoleRadius = 0.068;
    const blindHolePath = new THREE.Path();
    blindHolePath.absarc(holeCenterX, 0, blindHoleRadius, 0, Math.PI * 2, true);
    topShape.holes.push(blindHolePath);

    const topGeo = new THREE.ExtrudeGeometry(topShape, {
      depth: wallH - 0.012,
      bevelEnabled: true,
      bevelThickness: 0.012,
      bevelSize: 0.010,
      bevelSegments: 2,
    });
    topGeo.rotateX(-Math.PI / 2);
    topGeo.translate(0, -WP_HEIGHT * 0.5 + baseH, 0);
    const topMesh = new THREE.Mesh(topGeo, bodyMat);
    topMesh.castShadow = true;
    topMesh.receiveShadow = true;
    group.add(topMesh);

    // 3. 左半深凹槽內的霧面黑色吸光底板 (#181A1F)
    const cavFloorShape = this._createRoundedRectPath(cavCenterX, 0, cavW + 0.01, cavH + 0.01, 0.035, true);
    const cavFloorGeo = new THREE.ShapeGeometry(cavFloorShape);
    cavFloorGeo.rotateX(-Math.PI / 2);
    const cavFloorMesh = new THREE.Mesh(cavFloorGeo, this.mat.wpCavityFloor);
    cavFloorMesh.position.y = -WP_HEIGHT * 0.5 + baseH + 0.014;
    cavFloorMesh.receiveShadow = true;
    group.add(cavFloorMesh);

    // 4. 右半中央圓形盲孔內底面（營造真實凹陷陰影層次）
    const blindFloor = new THREE.Mesh(
      new THREE.CylinderGeometry(blindHoleRadius * 1.02, blindHoleRadius * 1.02, 0.02, 20),
      isPlastic ? this.mat.wpBlindHolePlastic : this.mat.wpBlindHoleMetal
    );
    blindFloor.position.set(holeCenterX, WP_HEIGHT * 0.5 - 0.075, 0);
    group.add(blindFloor);

    // 5. 黃色塑膠料實心面外緣淺壓線（呈現射出成型細節）
    if (isPlastic) {
      const gx = holeCenterX;
      const gw = WP_LENGTH * 0.40;
      const gh = WP_WIDTH * 0.78;
      const gt = 0.016;
      const gy = WP_HEIGHT * 0.5 + 0.002;
      const bars = [
        [gx, -gh * 0.5, gw, gt],
        [gx, gh * 0.5, gw, gt],
        [gx - gw * 0.5, 0, gt, gh],
        [gx + gw * 0.5, 0, gt, gh],
      ];
      for (const [bx, bz, bw, bd] of bars) {
        const line = new THREE.Mesh(new THREE.BoxGeometry(bw, 0.006, bd), this.mat.wpPlasticGroove);
        line.position.set(bx, gy, bz);
        group.add(line);
      }
    }

    group.rotation.y = notchSide === 'right' ? Math.PI : 0;
    return group;
  }

  // ===== 料件倉匣與排料控制公開 API =====

  setMagazineWorkpieces(specs) {
    // 清除舊倉匣料件
    for (const item of this.magazineItems) {
      this.scene.remove(item.mesh);
    }
    this.magazineItems = [];

    // 若傳入空陣列代表明確要求「清空入料槽」，連同停在倉匣/推料軌上的 activeWorkpiece 一併徹底清除
    if (specs.length === 0 && this.activeWorkpiece) {
      if (this.activeWorkpiece.mesh.parent) {
        this.activeWorkpiece.mesh.parent.remove(this.activeWorkpiece.mesh);
      } else {
        this.scene.remove(this.activeWorkpiece.mesh);
      }
      this.activeWorkpiece = null;
    }

    for (let i = 0; i < Math.min(specs.length, 4); i++) {
      const spec = specs[i];
      const mesh = this._createWorkpieceMesh(spec.notchSide, spec.material);
      const y = WP_CENTER_Y + i * (WP_HEIGHT + 0.025);
      mesh.position.set(0, y, MAG_Z);
      this.scene.add(mesh);
      this.magazineItems.push({
        mesh,
        notchSide: spec.notchSide,
        material: spec.material,
        targetY: y,
      });
    }
  }

  pushMagazineWorkpiece(notchSide, material = 'metal') {
    if (this.magazineItems.length >= 4) return false;
    const idx = this.magazineItems.length;
    const mesh = this._createWorkpieceMesh(notchSide, material);
    const targetY = WP_CENTER_Y + idx * (WP_HEIGHT + 0.025);
    mesh.position.set(0, targetY + 0.55, MAG_Z);
    this.scene.add(mesh);
    this.magazineItems.push({ mesh, notchSide, material, targetY });
    return true;
  }

  /**
   * 開始推出倉匣最底層料件（回傳該料件資訊；若倉匣為空則回傳 null）
   */
  popBottomForPush() {
    if (this.activeWorkpiece) {
      return this.activeWorkpiece;
    }
    if (this.magazineItems.length === 0) return null;

    const item = this.magazineItems.shift();
    // 確保推出時工件貼齊滑軌底面（避免剛入料尚未掉落完畢即被推出而懸空）
    item.mesh.position.y = WP_CENTER_Y;
    this.activeWorkpiece = {
      ...item,
      state: 'pushing', // 'pushing' | 'fixture' | 'attached'
    };

    // 剩餘堆疊料件依序下降一格
    this.magazineItems.forEach((wp, i) => {
      wp.targetY = WP_CENTER_Y + i * (WP_HEIGHT + 0.025);
    });

    return this.activeWorkpiece;
  }

  /**
   * 虛實同動時僅同步「已存在且尚未被吸取」之作業中料件的凹槽方向；
   * 嚴格禁止自動生成新工件（僅允許手動／視覺／Epson 入料）。
   */
  syncActiveWorkpieceNotch(notchSide = 'left') {
    if (this.activeWorkpiece && this.activeWorkpiece.state !== 'attached') {
      this.activeWorkpiece.notchSide = notchSide;
      this.activeWorkpiece.mesh.rotation.y = notchSide === 'right' ? Math.PI : 0;
    }
  }

  /**
   * 真空吸盤吸取料件（附著至吸盤）
   */
  attachActiveWorkpieceToCup() {
    if (!this.activeWorkpiece || this.activeWorkpiece.state === 'attached') return false;
    this.scene.updateMatrixWorld(true);
    this.suctionAttachPoint.attach(this.activeWorkpiece.mesh);
    // 微調位置置中於吸盤正下方
    this.activeWorkpiece.mesh.position.set(0, 0, 0);
    this.activeWorkpiece.state = 'attached';
    return true;
  }

  /**
   * 真空吸盤放氣：料件脫離吸盤並沿出料斜坡滑落至排料區
   */
  releaseWorkpieceToChute() {
    if (!this.activeWorkpiece || this.activeWorkpiece.state !== 'attached') return false;
    const wp = this.activeWorkpiece;
    this.activeWorkpiece = null;

    this.scene.updateMatrixWorld(true);
    this.scene.attach(wp.mesh);

    // 若排料區已有超過 4 顆（長方形料件長 1.05），移除最舊的一顆以保持不穿模
    if (this.dischargedItems.length >= 4) {
      const oldest = this.dischargedItems.shift();
      this.scene.remove(oldest.mesh);
      // 重新計算剩餘料件在斜坡上的排列槽位
      this.dischargedItems.forEach((item, idx) => {
        item.slotIndex = idx;
      });
    }

    const slotIndex = this.dischargedItems.length + this.slidingWorkpieces.length;
    this.slidingWorkpieces.push({
      mesh: wp.mesh,
      notchSide: wp.notchSide,
      progress: 0,
      slotIndex: Math.min(slotIndex, 3),
      startPos: wp.mesh.position.clone(),
      startRotY: wp.mesh.rotation.y,
    });
    return true;
  }

  clearDischargedWorkpieces() {
    for (const item of this.dischargedItems) {
      this.scene.remove(item.mesh);
    }
    for (const item of this.slidingWorkpieces) {
      this.scene.remove(item.mesh);
    }
    this.dischargedItems = [];
    this.slidingWorkpieces = [];
    if (this.onDischargeCountChange) {
      this.onDischargeCountChange(0);
    }
  }

  resetActiveWorkpiece() {
    if (this.activeWorkpiece) {
      if (this.activeWorkpiece.mesh.parent) {
        this.activeWorkpiece.mesh.parent.remove(this.activeWorkpiece.mesh);
      }
      this.activeWorkpiece = null;
    }
  }

  getDischargedCount() {
    return this.dischargedItems.length + this.slidingWorkpieces.length;
  }

  // ===== 攝影機視角控制 =====

  setCameraPreset(presetName) {
    const preset = CAMERA_PRESETS[presetName] || CAMERA_PRESETS.main;
    this.camLerp = {
      targetPos: preset.pos.clone(),
      targetLook: preset.target.clone(),
      alpha: 0,
    };
  }

  // ===== 每幀更新與渲染 =====

  updateAndRender(state) {
    const dt = Math.min(this.clock.getDelta(), 0.05);

    // 1. 攝影機平滑過渡
    if (this.camLerp) {
      const t = Math.min(1, dt * 6.5);
      this.camera.position.lerp(this.camLerp.targetPos, t);
      this.controls.target.lerp(this.camLerp.targetLook, t);
      if (
        this.camera.position.distanceTo(this.camLerp.targetPos) < 0.03 &&
        this.controls.target.distanceTo(this.camLerp.targetLook) < 0.03
      ) {
        this.camLerp = null;
      }
    }
    this.controls.update();

    // 2. 致動器平滑動畫
    const smooth = Math.min(1, dt * 12);
    this.pusherExt = THREE.MathUtils.lerp(this.pusherExt, state.pusherExt ?? 0, smooth);
    this.liftPos = THREE.MathUtils.lerp(this.liftPos, state.liftPos ?? 0, smooth);
    this.rotaryAngleDeg = THREE.MathUtils.lerp(this.rotaryAngleDeg, state.rotaryAngleDeg ?? 0, smooth);

    // 推料缸 A 行程 (0 -> 1.75)
    const pushTravel = this.pusherExt * (FIXTURE_Z - MAG_Z);
    this.pusherRodGroup.position.z = pushTravel;

    // 垂直升降模組 D
    this.liftGroup.position.y = THREE.MathUtils.lerp(LIFT_TOP_Y, LIFT_BOTTOM_Y, this.liftPos);

    // 偏心凸輪旋轉（當升降馬達 Y7 運轉時旋轉）
    if (state.motorSpinning) {
      this.camSpinAngle += dt * 7.5;
      this.camPivot.rotation.z = this.camSpinAngle;
      if (this.cadCamPivot) {
        this.cadCamPivot.rotation.z = this.camSpinAngle;
      }
    }

    // 迴轉缸 B（俯視順時針為 +90°，對應 Three.js rotation.y 負值）
    this.rotaryGroup.rotation.y = -(this.rotaryAngleDeg * Math.PI) / 180;

    // 3. 倉匣堆疊料件重力下降動畫
    for (const item of this.magazineItems) {
      if (Math.abs(item.mesh.position.y - item.targetY) > 0.004) {
        item.mesh.position.y = THREE.MathUtils.lerp(item.mesh.position.y, item.targetY, Math.min(1, dt * 10));
      } else {
        item.mesh.position.y = item.targetY;
      }
    }

    // 4. 推料中的料件跟隨推料塊移動至定位治具（並確保貼齊滑軌底面不懸空）
    if (this.activeWorkpiece && this.activeWorkpiece.state !== 'attached') {
      this.activeWorkpiece.mesh.position.y = WP_CENTER_Y;
      const targetZ = MAG_Z + pushTravel;
      if (targetZ > this.activeWorkpiece.mesh.position.z) {
        this.activeWorkpiece.mesh.position.z = Math.min(FIXTURE_Z, targetZ);
      }
      if (this.activeWorkpiece.mesh.position.z >= FIXTURE_Z - 0.02) {
        this.activeWorkpiece.state = 'fixture';
      }
    }

    // 5. 出料斜坡滑落動畫（長方形料件旋轉 ±90° 後沿 Z 軸長 1.05，凹槽統一朝 -Z）
    for (let i = this.slidingWorkpieces.length - 1; i >= 0; i--) {
      const sw = this.slidingWorkpieces[i];
      sw.progress += dt * 1.15;

      // 目標在斜坡上的靜止位置（從末端往前依序排列，間距 1.05 + 0.06）
      const slotZ = CHUTE_END_Z - WP_LENGTH * 0.5 - 0.08 - sw.slotIndex * (WP_LENGTH + 0.06);
      const tChute = THREE.MathUtils.clamp((slotZ - CHUTE_START_Z) / (CHUTE_END_Z - CHUTE_START_Z), 0, 1);
      const slotY = THREE.MathUtils.lerp(CHUTE_START_Y, CHUTE_END_Y, tChute) + WP_HEIGHT * 0.5 + 0.02;

      if (sw.progress < 0.25) {
        // 先平滑移至斜坡入口
        const k = sw.progress / 0.25;
        sw.mesh.position.lerpVectors(
          sw.startPos,
          new THREE.Vector3(0, CHUTE_START_Y + WP_HEIGHT * 0.5 + 0.03, CHUTE_START_Z + 0.25),
          k
        );
        sw.mesh.rotation.x = THREE.MathUtils.lerp(0, CHUTE_SLOPE_ANGLE, k);
      } else {
        // 沿斜坡平滑滑落到排料槽位
        const k = THREE.MathUtils.clamp((sw.progress - 0.25) / 0.75, 0, 1);
        const ease = 1 - Math.pow(1 - k, 2);
        const z = THREE.MathUtils.lerp(CHUTE_START_Z + 0.25, slotZ, ease);
        const y = THREE.MathUtils.lerp(CHUTE_START_Y + WP_HEIGHT * 0.5 + 0.03, slotY, ease);
        sw.mesh.position.set(0, y, z);
        sw.mesh.rotation.x = CHUTE_SLOPE_ANGLE;

        if (k >= 1) {
          this.slidingWorkpieces.splice(i, 1);
          this.dischargedItems.push({ mesh: sw.mesh, slotIndex: sw.slotIndex });
          if (this.onDischargeCountChange) {
            this.onDischargeCountChange(this.getDischargedCount());
          }
        }
      }
    }

    // 6. 更新感測器指示燈與 s1 雷射光束
    const s = state.sensors || {};
    this._setSensorLed('a1', !!s.a1);
    this._setSensorLed('a0', !!s.a0);
    this._setSensorLed('b0', !!s.b0);
    this._setSensorLed('b1', !!s.b1);
    this._setSensorLed('b2', !!s.b2);
    this._setSensorLed('ps1', !!s.ps1);
    this._setSensorLed('d0', !!s.d0);
    this._setSensorLed('d1', !!s.d1);
    this._setSensorLed('s1', !!s.s1);

    if (s.s1) {
      this.s1BeamMat.color.setHex(0xf43f5e);
      this.s1BeamMat.opacity = 0.85;
      this.s1HitDot.material.opacity = 0.95;
    } else {
      this.s1BeamMat.color.setHex(0x38bdf8);
      this.s1BeamMat.opacity = 0.22;
      this.s1HitDot.material.opacity = 0.0;
    }

    // 真空吸盤光環
    this.suctionRingMat.opacity = state.vacuumActive ? 0.65 : 0.0;

    // 7. 更新三色警示燈塔 (RL / YL / GL)
    const lamps = state.lamps || {};
    this._setTowerLamp('rl', !!lamps.rl);
    this._setTowerLamp('yl', !!lamps.yl);
    this._setTowerLamp('gl', !!lamps.gl);

    this.renderer.render(this.scene, this.camera);
  }

  _setSensorLed(key, isOn) {
    const entry = this.sensorMats[key];
    if (!entry) return;
    entry.mat.emissiveIntensity = isOn ? 1.8 : 0.0;
    entry.mat.color.setHex(isOn ? entry.onColor : entry.offColor);
  }

  _setTowerLamp(key, isOn) {
    const tier = this.towerLamps[key];
    if (!tier) return;
    tier.mat.emissiveIntensity = isOn ? 2.2 : 0.06;
    tier.light.intensity = isOn ? 2.4 : 0.0;
  }

  _onResize() {
    const w = this.container.clientWidth || window.innerWidth;
    const h = this.container.clientHeight || window.innerHeight;
    this.camera.aspect = w / h;
    this.camera.updateProjectionMatrix();
    this.renderer.setSize(w, h);
  }

  /**
   * 切換是否以 FreeCAD 匯出的 3D CAD 實體 (STL) 渲染機台機構（同樣支援虛實同動）。
   */
  async setCadModelMode(enabled) {
    if (enabled && !this.cadLoaded) {
      await this._loadFreeCadModels();
    }

    this.cadMode = !!enabled && this.cadLoaded;

    for (const mesh of this._cadMeshes) {
      mesh.visible = this.cadMode;
    }
    for (const mesh of this._proceduralActuatorMeshes) {
      mesh.visible = !this.cadMode;
    }

    return this.cadMode;
  }

  async _loadFreeCadModels() {
    const loader = new STLLoader();
    const loadStl = (url) =>
      new Promise((resolve, reject) => {
        loader.load(
          url,
          (geo) => {
            // FreeCAD (mm, Z-up) -> Three.js (1 unit = 100mm, Y-up)
            geo.rotateX(-Math.PI / 2);
            geo.scale(0.01, 0.01, 0.01);
            geo.computeVertexNormals();
            resolve(geo);
          },
          undefined,
          reject
        );
      });

    // 記錄原本程式幾何的可動機構 Mesh（保留吸盤掛載點、感測器 LED、燈塔與動態工件）
    const collectProceduralMeshes = (group) => {
      for (const child of group.children) {
        if (child === this.rotaryGroup || child === this.suctionAttachPoint) continue;
        if (child.isMesh && !child.userData?.isCadMesh) {
          this._proceduralActuatorMeshes.push(child);
        }
      }
    };
    collectProceduralMeshes(this.pusherRodGroup);
    collectProceduralMeshes(this.liftGroup);
    collectProceduralMeshes(this.rotaryGroup);

    const [
      baseAluGeo,
      baseBlackGeo,
      chuteSsGeo,
      camBlueGeo,
      pusherGeo,
      liftRedGeo,
      rotaryCylGeo,
      rotaryHeadRedGeo,
      suctionBlackGeo,
    ] = await Promise.all([
      loadStl('models/base_aluminum.stl'),
      loadStl('models/base_black.stl'),
      loadStl('models/chute_stainless.stl'),
      loadStl('models/cam_blue.stl'),
      loadStl('models/pusher_rod.stl'),
      loadStl('models/lift_bridge_red.stl'),
      loadStl('models/rotary_cyl_silver.stl'),
      loadStl('models/rotary_head_red.stl'),
      loadStl('models/suction_cups_black.stl'),
    ]);

    const makeCadMesh = (geo, mat) => {
      const mesh = new THREE.Mesh(geo, mat);
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      mesh.userData.isCadMesh = true;
      mesh.visible = false;
      this._cadMeshes.push(mesh);
      return mesh;
    };

    const matAlu = new THREE.MeshStandardMaterial({ color: 0xd8e0ea, metalness: 0.78, roughness: 0.28 });
    const matBlack = new THREE.MeshStandardMaterial({ color: 0x1e242d, metalness: 0.25, roughness: 0.58 });
    const matStainless = new THREE.MeshStandardMaterial({ color: 0xe2e8f0, metalness: 0.90, roughness: 0.18 });
    const matBlueCam = new THREE.MeshStandardMaterial({ color: 0x1d4ed8, metalness: 0.35, roughness: 0.36 });
    const matRedAnodized = new THREE.MeshStandardMaterial({ color: 0xdc2626, metalness: 0.65, roughness: 0.28 });
    const matChrome = new THREE.MeshStandardMaterial({ color: 0xf1f5f9, metalness: 0.88, roughness: 0.20 });
    const matRubber = new THREE.MeshStandardMaterial({ color: 0x18181b, metalness: 0.10, roughness: 0.78 });

    // 1. 固定底座、黑電木與端子台、不鏽鋼出料斜坡
    this.scene.add(makeCadMesh(baseAluGeo, matAlu));
    this.scene.add(makeCadMesh(baseBlackGeo, matBlack));
    this.scene.add(makeCadMesh(chuteSsGeo, matStainless));

    // 2. 藍色大偏心凸輪（跟隨馬達 Y7 旋轉）
    this.cadCamPivot = new THREE.Group();
    this.cadCamPivot.position.set(1.62, 1.52, 0.0);
    this.cadCamPivot.add(makeCadMesh(camBlueGeo, matBlueCam));
    this.scene.add(this.cadCamPivot);

    // 3. 可動機構：推料缸 A、紅色升降橋 D、銀色水平迴轉缸 B、紅色階梯雙吸盤與黑吸盤 C
    this.pusherRodGroup.add(makeCadMesh(pusherGeo, matChrome));
    this.liftGroup.add(makeCadMesh(liftRedGeo, matRedAnodized));
    this.liftGroup.add(makeCadMesh(rotaryCylGeo, matAlu));
    this.rotaryGroup.add(makeCadMesh(rotaryHeadRedGeo, matRedAnodized));
    this.rotaryGroup.add(makeCadMesh(suctionBlackGeo, matRubber));

    this.cadLoaded = true;
  }
}
