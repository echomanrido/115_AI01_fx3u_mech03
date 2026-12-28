/**
 * 機電整合丙級第三題 3D 數位孿生 — 主控邏輯 (虛實同動 + 單純模擬)
 */
import { Mech03Scene } from './mech03_scene.js?v=20261219b';

// ===== I/O 索引常數（與 C# Mech03IoMap.cs 完全一致）=====
const IO = {
  X0_A1: 0,
  X1_A0: 1,
  X2_B0: 2,
  X3_B1: 3,
  X4_B2: 4,
  X5_PS1: 5,
  X6_D0: 6,
  X7_D1: 7,
  X10_S1: 8,
  X13_COS1: 11,
  X14_COS2_L: 12,
  X15_COS2_R: 13,
  X16_ST_RST: 14,
  X17_EMS_NC: 15,

  Y0_PUSHER: 0,
  Y3_ROT_P90: 3,
  Y4_ROT_M90: 4,
  Y5_VAC_ON: 5,
  Y6_VAC_OFF: 6,
  Y7_LIFT: 7,
  Y15_RL: 13,
  Y16_YL: 14,
  Y17_GL: 15,
};

const X_HUD_ITEMS = [
  { idx: IO.X0_A1, label: 'X0 a1 推料前', cls: 'led-cyan' },
  { idx: IO.X1_A0, label: 'X1 a0 推料後', cls: '' },
  { idx: IO.X2_B0, label: 'X2 b0 旋轉0°', cls: '' },
  { idx: IO.X3_B1, label: 'X3 b1 +90°', cls: 'led-amber' },
  { idx: IO.X4_B2, label: 'X4 b2 -90°', cls: 'led-cyan' },
  { idx: IO.X5_PS1, label: 'X5 ps1 真空', cls: 'led-cyan' },
  { idx: IO.X6_D0, label: 'X6 d0 升降上', cls: '' },
  { idx: IO.X7_D1, label: 'X7 d1 升降下', cls: 'led-cyan' },
  { idx: IO.X10_S1, label: 'X10 s1 方向', cls: 'led-red' },
  { idx: IO.X13_COS1, label: 'X13 COS1', cls: '' },
  { idx: IO.X14_COS2_L, label: 'X14 COS2_L', cls: '' },
  { idx: IO.X15_COS2_R, label: 'X15 COS2_R', cls: '' },
  { idx: IO.X16_ST_RST, label: 'X16 ST/RST', cls: 'led-cyan' },
  { idx: IO.X17_EMS_NC, label: 'X17 EMS(NC)', cls: '' },
];

const Y_HUD_ITEMS = [
  { idx: IO.Y0_PUSHER, label: 'Y0 A 推料伸', cls: 'led-cyan' },
  { idx: IO.Y3_ROT_P90, label: 'Y3 B1 +90°', cls: 'led-amber' },
  { idx: IO.Y4_ROT_M90, label: 'Y4 B2 -90°', cls: 'led-cyan' },
  { idx: IO.Y5_VAC_ON, label: 'Y5 C+ 吸盤吸', cls: 'led-cyan' },
  { idx: IO.Y6_VAC_OFF, label: 'Y6 C- 吸盤放', cls: 'led-amber' },
  { idx: IO.Y7_LIFT, label: 'Y7 D 升降馬達', cls: 'led-cyan' },
  { idx: IO.Y15_RL, label: 'Y15 RL 紅燈', cls: 'led-red' },
  { idx: IO.Y16_YL, label: 'Y16 YL 黃燈', cls: 'led-amber' },
  { idx: IO.Y17_GL, label: 'Y17 GL 綠燈', cls: '' },
];

// ===== 單純模擬引擎（完整實作機丙第三題 SFC 與物理機構）=====
class StandaloneSimulator {
  constructor(scene) {
    this.scene = scene;
    this.speed = 1.0;

    // 倉匣排隊清單（索引 0 為最底層，下一個推出）
    this.magQueue = [];

    // 物理位置狀態
    this.pusherExt = 0;       // 0 (a0) ~ 1 (a1)
    this.liftPos = 0;         // 0 (d0 上) ~ 1 (d1 下)
    this.rotaryAngle = 0;     // -90, 0, +90
    this.vacuumHeld = false;  // ps1 真空保持狀態
    this.motorSpinning = false;

    // 目標位置（供手動單動與自動流程共用）
    this.targetPusher = 0;
    this.targetLift = 0;
    this.targetRotary = 0;

    // SFC 狀態機變數
    this.stepCode = 'INIT';
    this.stateName = '未復歸（請先復歸）';
    this.statusMessage = '系統已就緒，請先點擊「復歸 (23→25→1)」回機械原點，或使用手動測試。';
    this.workSubMode = '單一循環';
    this.completedCycles = 0;
    this.targetCycles = 1;
    this.directionPulseK = 0;
    this.pickDirectionPlus90 = null;
    this.emsLatched = false;
    this.manualJogActive = false;

    // 內部計時與邊緣偵測
    this.homingElapsed = 0;
    this.stepTimer = 0;
    this.prevS1 = false;
    this.activePartNotch = 'left';

    this.x = new Array(16).fill(false);
    this.y = new Array(16).fill(false);

    // 預設空入料倉（不自動生料，僅由手動／視覺／Epson 入料）
    this.materialMode = 'mixed'; // 'metal' | 'plastic' | 'mixed'
    this.visionOverride = null;  // null | 'Yellow' | 'Silver' | 'NULL'
    this.magQueue = [];
    this.scene.setMagazineWorkpieces([]);
    this._syncIoFromPhysics(0);
  }

  _resolveMaterial(index = 0) {
    if (this.materialMode === 'metal') return 'metal';
    if (this.materialMode === 'plastic') return 'plastic';
    return index % 2 === 0 ? 'metal' : 'plastic';
  }

  fillRandomMagazine(alternating = false) {
    this.magQueue = [];
    for (let i = 0; i < 4; i++) {
      const notchSide = alternating
        ? (i % 2 === 0 ? 'left' : 'right')
        : (Math.random() < 0.5 ? 'left' : 'right');
      const material = this.materialMode === 'mixed' && !alternating
        ? (Math.random() < 0.5 ? 'metal' : 'plastic')
        : this._resolveMaterial(i);
      this.magQueue.push({ notchSide, material });
    }
    this.scene.setMagazineWorkpieces(this.magQueue);
  }

  addWorkpiece(notchSide, explicitMaterial = null) {
    if (this.magQueue.length >= 4) return false;
    const material = explicitMaterial
      || (this.materialMode === 'mixed'
        ? (Math.random() < 0.5 ? 'metal' : 'plastic')
        : this.materialMode);
    this.magQueue.push({ notchSide, material });
    this.scene.pushMagazineWorkpiece(notchSide, material);
    return true;
  }

  clearMagazine() {
    this.magQueue = [];
    this.scene.setMagazineWorkpieces([]);
  }

  // ===== 自動指令 =====
  startHoming() {
    if (this.emsLatched) {
      this.statusMessage = '[步序 22] 請先再次點擊「緊急停止 (EMS)」解除急停後再復歸！';
      return;
    }
    this.manualJogActive = false;
    this.stepCode = '23';
    this.stateName = '步序 23 [R] 升降 R1 上升／黃燈 0.5s 閃爍 T1 (d0)';
    this.statusMessage = '執行自動復歸：升降回上位 (d0)、黃燈 0.5 秒閃爍 3 秒 (T1)...';
    this.homingElapsed = 0;
    this.completedCycles = 0;
    this.directionPulseK = 0;
    this.pickDirectionPlus90 = null;
    this.targetPusher = 0;
    this.targetLift = 0;
    this.targetRotary = 0;
  }

  startCycle(mode) {
    if (this.emsLatched) {
      this.statusMessage = '[步序 22] 緊急停止中，無法啟動循環。';
      return;
    }
    if (this.stepCode !== '1') {
      this.statusMessage = '請先完成「復歸 (23→25→1)」回到步序 1 待機狀態再啟動！';
      return;
    }
    if (this.magQueue.length === 0) {
      this.statusMessage = '入料槽目前無工件，請先手動／視覺／Epson 入料後再啟動！';
      return;
    }

    this.manualJogActive = false;
    if (mode === 'single') {
      this.workSubMode = '單一循環';
      this.targetCycles = 1;
    } else if (mode === 'continuous') {
      this.workSubMode = '連續循環 (4件)';
      this.targetCycles = Math.min(4, this.magQueue.length);
    } else {
      this.workSubMode = '指定功能 (調機 #)';
      this.targetCycles = 1;
    }

    this.completedCycles = 0;
    this._enterStep02Push();
  }

  continueTuning() {
    if (this.stepCode === '5#') {
      this._enterStep06Suction();
    } else if (this.stepCode === '10#') {
      this._enterStep11Release();
    }
  }

  toggleEms() {
    this.emsLatched = !this.emsLatched;
    if (this.emsLatched) {
      this.manualJogActive = false;
      this.stepCode = '22';
      this.stateName = '步序 22 [E] 緊急停止／推料缸後退／燈號全滅';
      this.statusMessage = '[步序 22] 緊急停止 (EMS)！推料缸後退 (Y0 OFF)、馬達斷電、燈號全滅。';
      this.targetPusher = 0;
      this.motorSpinning = false;
      this.completedCycles = 0;
      this.directionPulseK = 0;
      this.pickDirectionPlus90 = null;
    } else {
      this.statusMessage = '[步序 22] 急停已解除，請按下「復歸 (23→25→1)」回機械原點。';
    }
  }

  // ===== 手動單動測試 (Jog) =====
  jogPusher(extend) {
    if (this.emsLatched) return;
    this.manualJogActive = true;
    this.stepCode = 'INIT';
    this.stateName = '手動單動測試模式';
    if (extend) {
      if (!this.scene.activeWorkpiece && this.magQueue.length > 0) {
        const next = this.magQueue.shift();
        this.activePartNotch = next.notchSide;
        this.scene.popBottomForPush();
      }
      this.targetPusher = 1;
      this.statusMessage = '手動測試：推料缸 A 伸出 (Y0 ON)';
    } else {
      this.targetPusher = 0;
      this.statusMessage = '手動測試：推料缸 A 縮回 (Y0 OFF)';
    }
  }

  jogRotary(deg) {
    if (this.emsLatched) return;
    this.manualJogActive = true;
    this.stepCode = 'INIT';
    this.stateName = '手動單動測試模式';
    this.targetRotary = deg;
    this.statusMessage = `手動測試：迴轉缸 B 轉至 ${deg > 0 ? '+90°' : deg < 0 ? '-90°' : '0°'}`;
  }

  jogLift(down) {
    if (this.emsLatched) return;
    this.manualJogActive = true;
    this.stepCode = 'INIT';
    this.stateName = '手動單動測試模式';
    this.targetLift = down ? 1 : 0;
    this.statusMessage = down ? '手動測試：升降模組 D 下降至 d1' : '手動測試：升降模組 D 上升至 d0';
  }

  jogVacuum(suck) {
    if (this.emsLatched) return;
    this.manualJogActive = true;
    this.stepCode = 'INIT';
    this.stateName = '手動單動測試模式';
    if (suck) {
      this.vacuumHeld = true;
      if (this.liftPos > 0.75) {
        this.scene.attachActiveWorkpieceToCup();
      }
      this.statusMessage = '手動測試：真空吸盤 C+ 吸取 (Y5 ON / ps1 ON)';
    } else {
      this.vacuumHeld = false;
      this.scene.releaseWorkpieceToChute();
      this.statusMessage = '手動測試：真空吸盤 C- 放氣 (Y6 ON / ps1 OFF)';
    }
  }

  // ===== 內部步序轉移 =====
  _enterStep02Push() {
    if (this.magQueue.length === 0) {
      this.stepCode = '1';
      this.stateName = '步序 1 [N] 系統初始／待機燈亮／運轉燈滅';
      this.statusMessage = '入料槽已空，停止自動補料；請手動／視覺／Epson 入料後再啟動。';
      this.targetPusher = 0;
      return;
    }
    const next = this.magQueue.shift();
    this.activePartNotch = next.notchSide;
    this.scene.popBottomForPush();

    this.stepCode = '2';
    this.stateName = '步序 2 [S] 推出工件 A／s1 驅動計數器 k';
    this.statusMessage = `推出第 ${this.completedCycles + 1} 顆料件，感測器 s1 偵測凹槽脈波中...`;
    this.directionPulseK = 0;
    this.pickDirectionPlus90 = null;
    this.prevS1 = false;
    this.targetPusher = 1;
    this.stepTimer = 0;
  }

  _enterStep06Suction() {
    this.stepCode = '6';
    this.stateName = '步序 6 [S] 真空吸盤吸 C+ (ps1)';
    this.statusMessage = '真空吸盤啟動吸取 (Y5)，等待真空開關 ps1 ON...';
    this.stepTimer = 0;
  }

  _enterStep11Release() {
    this.stepCode = '11';
    this.stateName = '步序 11 [S] 吸盤放 C- (/PS1)';
    this.statusMessage = '真空吸盤放氣 (Y6)，料件沿出料斜坡滑落排料區！';
    this.vacuumHeld = false;
    this.scene.releaseWorkpieceToChute();
    this.stepTimer = 0;
  }

  // ===== 每幀物理與狀態機更新 =====
  tick(rawDt) {
    const dt = rawDt * this.speed;
    this.stepTimer += dt;

    // 1. 致動器物理速度模擬
    const pushSpeed = 1.45;
    const liftSpeed = 1.35;
    const rotSpeed = 195; // deg/s

    if (this.stepCode !== '22' || this.targetPusher < this.pusherExt) {
      this.pusherExt = moveToward(this.pusherExt, this.targetPusher, pushSpeed * dt);
    }

    if (this.stepCode !== '22') {
      const prevLift = this.liftPos;
      this.liftPos = moveToward(this.liftPos, this.targetLift, liftSpeed * dt);
      this.motorSpinning = Math.abs(this.liftPos - prevLift) > 0.0001;
      this.rotaryAngle = moveToward(this.rotaryAngle, this.targetRotary, rotSpeed * dt);
    } else {
      this.motorSpinning = false;
    }

    // 2. 物理模擬姿勢感測器 s1 (X10) 訊號：當料件推經 z = -0.85 (pusherExt ≈ 0.25 ~ 0.78)
    let s1Now = false;
    if (this.scene.activeWorkpiece && this.scene.activeWorkpiece.state !== 'attached') {
      const p = this.pusherExt;
      if (this.activePartNotch === 'left') {
        // 凹槽在左（面對 s1）：前實牆 (0.24~0.44) → 凹槽缺口 (0.44~0.60 OFF) → 後實牆 (0.60~0.78) => 產生 2 個脈波 (k=2)
        s1Now = (p >= 0.24 && p <= 0.44) || (p >= 0.60 && p <= 0.78);
      } else {
        // 凹槽在右（左側為連續實面）：全程感應 (0.24~0.78) => 產生 1 個脈波 (k=1)
        s1Now = p >= 0.24 && p <= 0.78;
      }
    }

    if (this.stepCode === '2') {
      if (s1Now && !this.prevS1) {
        this.directionPulseK += 1;
      }
      this.prevS1 = s1Now;
    } else {
      this.prevS1 = s1Now;
    }

    // 3. SFC 狀態機推進
    switch (this.stepCode) {
      case '23': {
        this.homingElapsed += dt;
        this.targetLift = 0;
        this.targetPusher = 0;
        this.targetRotary = 0;
        if (this.liftPos <= 0.01) {
          this.stepCode = '24';
          this.stateName = '步序 24 [R] 吸盤放 C- (/PS1 & T1)';
          this.statusMessage = '已達上位 d0，執行吸盤放氣 C- 並等待復歸計時 T1 (3 秒)...';
          this.vacuumHeld = false;
          this.scene.releaseWorkpieceToChute();
        }
        break;
      }
      case '24': {
        this.homingElapsed += dt;
        if (!this.vacuumHeld && this.homingElapsed >= 3.0) {
          this.stepCode = '25';
          this.stateName = '步序 25 [N] 機械停止回原點／待機燈亮／黃燈滅';
          this.statusMessage = '復歸完成！回到機械原點，轉入步序 1 待機。';
          this.stepTimer = 0;
        }
        break;
      }
      case '25': {
        if (this.stepTimer >= 0.35) {
          this.stepCode = '1';
          this.stateName = '步序 1 [N] 系統初始／待機燈亮／運轉燈滅';
          this.statusMessage = '機械原點就緒 (GL 亮)，請選擇單一循環、連續循環或調機步進。';
        }
        break;
      }
      case '2': {
        if (this.pusherExt >= 0.99) {
          this.stepCode = '3';
          this.stateName = '步序 3 [S] 料件方向判別 (k=2左 / k=1右)';
          this.stepTimer = 0;
          const isLeft = this.directionPulseK >= 2;
          this.pickDirectionPlus90 = !isLeft;
          this.statusMessage = isLeft
            ? `判別完成：k=${this.directionPulseK} (凹槽在左) → 進入步序 4 轉 -90°`
            : `判別完成：k=${this.directionPulseK} (凹槽在右) → 進入步序 4' 轉 +90°`;
        }
        break;
      }
      case '3': {
        if (this.stepTimer >= 0.30) {
          if (this.pickDirectionPlus90 === false) {
            this.stepCode = '4';
            this.stateName = '步序 4 [S] 迴轉缸轉至 -90° (b2)';
            this.statusMessage = '迴轉缸轉至 -90° (Y4)，等待端點 b2 (X4)...';
            this.targetRotary = -90;
          } else {
            this.stepCode = "4'";
            this.stateName = "步序 4' [S] 迴轉缸轉至 +90° (b1)";
            this.statusMessage = '迴轉缸轉至 +90° (Y3)，等待端點 b1 (X3)...';
            this.targetRotary = 90;
          }
        }
        break;
      }
      case '4':
      case "4'": {
        if (Math.abs(this.rotaryAngle - this.targetRotary) < 1.0) {
          this.stepCode = '5';
          this.stateName = '步序 5 [S] 升降馬達 R1 下降 (d1)';
          this.statusMessage = '升降模組下降 (Y7) 準備吸料，等待下端點 d1 (X7)...';
          this.targetLift = 1;
        }
        break;
      }
      case '5': {
        if (this.liftPos >= 0.99) {
          if (this.workSubMode.includes('調機')) {
            this.stepCode = '5#';
            this.stateName = '調機暫停點 #1 (步序 5→6，等待 ST)';
            this.statusMessage = '【調機暫停 #1】已下降至吸料位，請點擊「▶ 調機繼續 (ST)」進入步序 6 吸料。';
          } else {
            this._enterStep06Suction();
          }
        }
        break;
      }
      case '6': {
        if (this.stepTimer >= 0.35) {
          this.vacuumHeld = true;
          this.scene.attachActiveWorkpieceToCup();
          this.stepCode = '7';
          this.stateName = '步序 7 [S] 推料缸後退 (a0)';
          this.statusMessage = '已吸取料件 (ps1 ON)，推料缸退回後位 a0 (X1)...';
          this.targetPusher = 0;
        }
        break;
      }
      case '7': {
        if (this.pusherExt <= 0.01) {
          this.stepCode = '8';
          this.stateName = '步序 8 [S] 升降馬達 R1 上升 (d0)';
          this.statusMessage = '升降模組帶料上升 (Y7) 至上位 d0 (X6)...';
          this.targetLift = 0;
        }
        break;
      }
      case '8': {
        if (this.liftPos <= 0.01) {
          this.stepCode = '9';
          this.stateName = '步序 9 [S] 迴轉缸轉至 0° (Y3+Y4 / b0)';
          this.statusMessage = '迴轉缸轉正至 0° (凹槽統一朝後)，等待 b0 (X2)...';
          this.targetRotary = 0;
        }
        break;
      }
      case '9': {
        if (Math.abs(this.rotaryAngle) < 1.0) {
          this.stepCode = '10';
          this.stateName = '步序 10 [S] 升降馬達 R1 下降排料 (d1)';
          this.statusMessage = '升降模組下降 (Y7) 至排料位 d1 (X7)...';
          this.targetLift = 1;
        }
        break;
      }
      case '10': {
        if (this.liftPos >= 0.99) {
          if (this.workSubMode.includes('調機')) {
            this.stepCode = '10#';
            this.stateName = '調機暫停點 #2 (步序 10→11，等待 ST)';
            this.statusMessage = '【調機暫停 #2】已下降至排料位，請點擊「▶ 調機繼續 (ST)」放氣排料。';
          } else {
            this._enterStep11Release();
          }
        }
        break;
      }
      case '11': {
        if (this.stepTimer >= 0.45) {
          this.stepCode = '12';
          this.stateName = '步序 12 [S] 升降馬達 R1 上升 (d0)';
          this.statusMessage = '排料完成，升降模組上升回上位 d0 (X6)...';
          this.targetLift = 0;
        }
        break;
      }
      case '12': {
        if (this.liftPos <= 0.01) {
          this.completedCycles += 1;
          this.stepCode = '13';
          this.stateName = '步序 13 [S] 模式判別、清除記憶';
          this.statusMessage = `已完成 ${this.completedCycles} / ${this.targetCycles} 件。`;
          this.stepTimer = 0;
        }
        break;
      }
      case '13': {
        if (this.stepTimer >= 0.35) {
          if (this.completedCycles < this.targetCycles) {
            this._enterStep02Push();
          } else {
            this.stepCode = '1';
            this.stateName = '步序 1 [N] 系統初始／待機燈亮／運轉燈滅';
            this.statusMessage = `循環完成 (${this.completedCycles} 件)！已統一凹槽朝後排列於出料區。`;
          }
        }
        break;
      }
      default:
        break;
    }

    this._syncIoFromPhysics(s1Now);
  }

  _syncIoFromPhysics(s1Now) {
    const x = this.x.fill(false);
    const y = this.y.fill(false);

    // 輸入 X
    x[IO.X0_A1] = this.pusherExt >= 0.96;
    x[IO.X1_A0] = this.pusherExt <= 0.04;
    x[IO.X2_B0] = Math.abs(this.rotaryAngle) <= 2.5;
    x[IO.X3_B1] = this.rotaryAngle >= 87.5;
    x[IO.X4_B2] = this.rotaryAngle <= -87.5;
    x[IO.X5_PS1] = this.vacuumHeld;
    x[IO.X6_D0] = this.liftPos <= 0.04;
    x[IO.X7_D1] = this.liftPos >= 0.96;
    x[IO.X10_S1] = !!s1Now;
    x[IO.X13_COS1] = !['INIT', '22', '23', '24', '25'].includes(this.stepCode);
    x[IO.X14_COS2_L] = this.workSubMode.includes('調機');
    x[IO.X15_COS2_R] = this.workSubMode.includes('連續');
    x[IO.X17_EMS_NC] = !this.emsLatched;

    // 輸出 Y
    y[IO.Y0_PUSHER] = this.targetPusher > 0.5 && this.stepCode !== '22';
    if (this.stepCode !== '22') {
      if (this.targetRotary > 45) y[IO.Y3_ROT_P90] = true;
      else if (this.targetRotary < -45) y[IO.Y4_ROT_M90] = true;
      else if (this.stepCode === '9' || (this.manualJogActive && Math.abs(this.rotaryAngle) > 2)) {
        y[IO.Y3_ROT_P90] = true;
        y[IO.Y4_ROT_M90] = true;
      }
    }
    y[IO.Y5_VAC_ON] = this.stepCode === '6' || (this.manualJogActive && this.vacuumHeld);
    y[IO.Y6_VAC_OFF] = this.stepCode === '11' || this.stepCode === '24';
    y[IO.Y7_LIFT] = this.motorSpinning;

    // 三色警示燈塔
    if (this.stepCode === '1' || this.stepCode === '25') {
      y[IO.Y17_GL] = true;
    } else if (this.stepCode === '23' || this.stepCode === '24') {
      // 0.5s 閃爍黃燈
      y[IO.Y16_YL] = Math.floor(this.homingElapsed / 0.5) % 2 === 0;
    } else if (
      ['2', '3', '4', "4'", '5', '5#', '6', '7', '8', '9', '10', '10#', '11', '12', '13'].includes(this.stepCode)
    ) {
      y[IO.Y15_RL] = true;
    }

    // 視覺辨識覆寫三色燈號：Yellow -> 亮黃燈，Silver -> 亮紅燈，NULL -> 不亮燈
    if (this.visionOverride !== null) {
      y[IO.Y15_RL] = this.visionOverride === 'Silver';
      y[IO.Y16_YL] = this.visionOverride === 'Yellow';
      y[IO.Y17_GL] = false;
    }
  }

  getDto() {
    const isAtOrigin = this.x[IO.X1_A0] && this.x[IO.X6_D0] && !this.x[IO.X5_PS1];
    return {
      timestamp: new Date().toISOString(),
      connected: true,
      connectionInfo: 'Standalone Simulator',
      autoControlEnabled: !this.manualJogActive,
      x: [...this.x],
      y: [...this.y],
      sfcStepCode: this.stepCode,
      stateName: this.stateName,
      statusMessage: this.statusMessage,
      workSubMode: this.workSubMode,
      completedCycles: this.completedCycles,
      targetCycles: this.targetCycles,
      directionPulseK: this.directionPulseK,
      pickDirectionPlus90: this.pickDirectionPlus90,
      isAtOrigin,
    };
  }

  getSceneVisualState() {
    return {
      pusherExt: this.pusherExt,
      liftPos: this.liftPos,
      rotaryAngleDeg: this.rotaryAngle,
      motorSpinning: this.motorSpinning,
      vacuumActive: this.vacuumHeld,
      lamps: {
        rl: this.y[IO.Y15_RL],
        yl: this.y[IO.Y16_YL],
        gl: this.y[IO.Y17_GL],
      },
      sensors: {
        a1: this.x[IO.X0_A1],
        a0: this.x[IO.X1_A0],
        b0: this.x[IO.X2_B0],
        b1: this.x[IO.X3_B1],
        b2: this.x[IO.X4_B2],
        ps1: this.x[IO.X5_PS1],
        d0: this.x[IO.X6_D0],
        d1: this.x[IO.X7_D1],
        s1: this.x[IO.X10_S1],
      },
    };
  }
}

// ===== 虛實同動連線管理器 (WebSocket + HTTP 輪詢降級) =====
class LiveSyncClient {
  constructor(scene, onStateUpdate, onConnStatusChange) {
    this.scene = scene;
    this.onStateUpdate = onStateUpdate;
    this.onConnStatusChange = onConnStatusChange;

    this.active = false;
    this.ws = null;
    this.reconnectTimer = null;
    this.pollTimer = null;
    this.transport = 'disconnected'; // 'ws' | 'polling' | 'disconnected'

    // 供 3D 場景使用的即時目標與邊緣偵測
    this.latestDto = null;
    this.livePusher = 0;
    this.liveLift = 0;
    this.liveRotary = 0;
    this.prevY0 = false;
    this.prevPs1 = false;
    this.prevStep = '';
    this.lastVisionFeedSeq = null;
    this.localFeedSkipCount = 0;

    const host = window.location.protocol.startsWith('http') && window.location.host
      ? window.location.host
      : 'localhost:5088';
    const wsProto = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
    const httpProto = window.location.protocol === 'https:' ? 'https:' : 'http:';
    this.wsUrl = `${wsProto}//${host}/ws`;
    this.apiUrl = `${httpProto}//${host}/api/state`;
  }

  start() {
    if (this.active) return;
    this.active = true;
    this._connectWs();
  }

  stop() {
    this.active = false;
    this._clearTimers();
    if (this.ws) {
      try {
        this.ws.close();
      } catch (_) {
        // 忽略關閉例外
      }
      this.ws = null;
    }
    this._setTransport('disconnected');
  }

  reconnectNow() {
    this.stop();
    this.start();
  }

  _clearTimers() {
    if (this.reconnectTimer) {
      clearTimeout(this.reconnectTimer);
      this.reconnectTimer = null;
    }
    if (this.pollTimer) {
      clearInterval(this.pollTimer);
      this.pollTimer = null;
    }
  }

  _setTransport(mode) {
    this.transport = mode;
    if (this.onConnStatusChange) {
      this.onConnStatusChange(mode, this.wsUrl);
    }
  }

  _connectWs() {
    if (!this.active) return;
    try {
      this.ws = new WebSocket(this.wsUrl);
    } catch (_) {
      this._startFallbackPolling();
      this._scheduleReconnect();
      return;
    }

    this.ws.onopen = () => {
      if (!this.active) return;
      if (this.pollTimer) {
        clearInterval(this.pollTimer);
        this.pollTimer = null;
      }
      this._setTransport('ws');
    };

    this.ws.onmessage = (ev) => {
      if (!this.active) return;
      try {
        const dto = JSON.parse(ev.data);
        this._handleDto(dto);
      } catch (_) {
        // 忽略非 JSON 訊息
      }
    };

    this.ws.onerror = () => {
      // onclose 會接著觸發重連與降級輪詢
    };

    this.ws.onclose = () => {
      this.ws = null;
      if (!this.active) return;
      this._startFallbackPolling();
      this._scheduleReconnect();
    };
  }

  _scheduleReconnect() {
    if (!this.active || this.reconnectTimer) return;
    this.reconnectTimer = setTimeout(() => {
      this.reconnectTimer = null;
      this._connectWs();
    }, 2500);
  }

  _startFallbackPolling() {
    if (this.pollTimer || !this.active) return;
    this._pollOnce();
    this.pollTimer = setInterval(() => this._pollOnce(), 250);
  }

  async _pollOnce() {
    if (!this.active || this.transport === 'ws') return;
    try {
      const res = await fetch(this.apiUrl, { cache: 'no-store' });
      if (!res.ok) throw new Error('HTTP error');
      const dto = await res.json();
      if (this.transport !== 'ws') {
        this._setTransport('polling');
      }
      this._handleDto(dto);
    } catch (_) {
      if (this.transport !== 'ws') {
        this._setTransport('disconnected');
      }
    }
  }

  _handleDto(dto) {
    this.latestDto = dto;
    const x = Array.isArray(dto.x) ? dto.x : new Array(16).fill(false);
    const y = Array.isArray(dto.y) ? dto.y : new Array(16).fill(false);
    const step = dto.sfcStepCode || '';

    // 1. 推料缸目標
    if (x[IO.X0_A1]) this.livePusher = 1;
    else if (x[IO.X1_A0]) this.livePusher = 0;
    else this.livePusher = y[IO.Y0_PUSHER] ? 1 : 0;

    // 2. 升降模組目標
    if (x[IO.X7_D1]) this.liveLift = 1;
    else if (x[IO.X6_D0]) this.liveLift = 0;
    else if (y[IO.Y7_LIFT]) {
      if (step === '5' || step === '10') this.liveLift = 1;
      else if (step === '8' || step === '12' || step === '23') this.liveLift = 0;
    }

    // 3. 迴轉缸目標
    if (x[IO.X2_B0] || (y[IO.Y3_ROT_P90] && y[IO.Y4_ROT_M90])) this.liveRotary = 0;
    else if (x[IO.X3_B1] || y[IO.Y3_ROT_P90]) this.liveRotary = 90;
    else if (x[IO.X4_B2] || y[IO.Y4_ROT_M90]) this.liveRotary = -90;

    // 4. 先同步跨視窗／Epson 入料事件（確保入料與自動續動同時到達時，先入料再推料，不留殘料）
    const feedSeq = Number(dto.visionFeedSeq ?? 0);
    if (this.lastVisionFeedSeq === null) {
      this.lastVisionFeedSeq = feedSeq;
    } else if (feedSeq > this.lastVisionFeedSeq) {
      const delta = feedSeq - this.lastVisionFeedSeq;
      this.lastVisionFeedSeq = feedSeq;
      for (let i = 0; i < delta; i++) {
        if (this.localFeedSkipCount > 0) {
          this.localFeedSkipCount--;
        } else {
          const mat = dto.visionFeedMaterial === 'plastic' ? 'plastic' : 'metal';
          const notch = dto.visionFeedNotchSide === 'right' ? 'right' : 'left';
          this.scene.pushMagazineWorkpiece(notch, mat);
        }
      }
    }

    // 5. 虛實同動料件生命週期追蹤（嚴格不自動生料，僅推出倉匣內已有之工件）
    const y0 = !!y[IO.Y0_PUSHER];
    const ps1 = !!x[IO.X5_PS1];
    const y6 = !!y[IO.Y6_VAC_OFF];

    if ((y0 && !this.prevY0) || (step === '2' && this.prevStep !== '2')) {
      this.scene.popBottomForPush();
    }

    // 僅在吸取前步序 (2~5#) 且已存在 activeWorkpiece 時同步方向，絕不自動產生新工件
    const isPrePickStep = ['2', '3', '4', "4'", '5', '5#'].includes(step);
    if (isPrePickStep && (dto.pickDirectionPlus90 === true || (step === '3' && dto.directionPulseK === 1))) {
      this.scene.syncActiveWorkpieceNotch('right');
    } else if (isPrePickStep && (dto.pickDirectionPlus90 === false || (step === '3' && dto.directionPulseK >= 2))) {
      this.scene.syncActiveWorkpieceNotch('left');
    }

    if (ps1 && !this.prevPs1) {
      this.scene.attachActiveWorkpieceToCup();
    } else if ((!ps1 && this.prevPs1) || (y6 && this.scene.activeWorkpiece?.state === 'attached')) {
      this.scene.releaseWorkpieceToChute();
    }

    this.prevY0 = y0;
    this.prevPs1 = ps1;
    this.prevStep = step;

    if (this.onStateUpdate) {
      this.onStateUpdate(dto);
    }
  }

  getSceneVisualState() {
    const dto = this.latestDto;
    const x = dto?.x || new Array(16).fill(false);
    const y = dto?.y || new Array(16).fill(false);
    return {
      pusherExt: this.livePusher,
      liftPos: this.liveLift,
      rotaryAngleDeg: this.liveRotary,
      motorSpinning: !!y[IO.Y7_LIFT],
      vacuumActive: !!x[IO.X5_PS1],
      lamps: {
        rl: !!y[IO.Y15_RL],
        yl: !!y[IO.Y16_YL],
        gl: !!y[IO.Y17_GL],
      },
      sensors: {
        a1: !!x[IO.X0_A1],
        a0: !!x[IO.X1_A0],
        b0: !!x[IO.X2_B0],
        b1: !!x[IO.X3_B1],
        b2: !!x[IO.X4_B2],
        ps1: !!x[IO.X5_PS1],
        d0: !!x[IO.X6_D0],
        d1: !!x[IO.X7_D1],
        s1: !!x[IO.X10_S1],
      },
    };
  }
}

// ===== Google Teachable Machine 視覺辨識控制器 =====
class TeachableMachineVisionController {
  constructor({ onDecision, onProbabilities, onStatusChange }) {
    this.onDecision = onDecision;
    this.onProbabilities = onProbabilities;
    this.onStatusChange = onStatusChange;

    this.model = null;
    this.loadedModelUrl = '';
    this.webcam = null;
    this.running = false;
    this.rafId = null;
    this.lastPredictAt = 0;
    this.predictBusy = false;

    this.stableLabel = null; // 'Yellow' | 'Silver' | 'NULL' | null
    this.candidateLabel = null;
    this.candidateStreak = 0;
    this.confidenceThreshold = 0.75;
    this.requiredStreak = 2;
  }

  _normalizeBaseUrl(url) {
    let clean = String(url || '').trim();
    if (!clean) clean = 'https://teachablemachine.withgoogle.com/models/ggur8OhP8/';
    if (!clean.endsWith('/')) clean += '/';
    return clean;
  }

  _normalizeClassName(name) {
    const raw = String(name || '').trim().toLowerCase();
    if (raw === 'yellow') return 'Yellow';
    if (raw === 'silver') return 'Silver';
    return 'NULL';
  }

  async start(modelUrl) {
    if (this.running) return;
    if (typeof window.tmImage === 'undefined') {
      throw new Error('尚未載入 Teachable Machine 函式庫，請確認網路連線。');
    }

    const baseUrl = this._normalizeBaseUrl(modelUrl);
    this.onStatusChange?.('載入模型中…', 'idle');

    if (!this.model || this.loadedModelUrl !== baseUrl) {
      this.model = await window.tmImage.load(`${baseUrl}model.json`, `${baseUrl}metadata.json`);
      this.loadedModelUrl = baseUrl;
    }

    this.onStatusChange?.('啟動攝影機…', 'idle');
    const webcam = new window.tmImage.Webcam(224, 224, true);
    await webcam.setup();
    await webcam.play();
    this.webcam = webcam;
    this.running = true;
    this.candidateLabel = null;
    this.candidateStreak = 0;

    this.onStatusChange?.('辨識中', 'null', webcam.canvas);
    this._loop();
  }

  stop() {
    this.running = false;
    if (this.rafId !== null) {
      cancelAnimationFrame(this.rafId);
      this.rafId = null;
    }
    if (this.webcam) {
      try {
        this.webcam.stop();
      } catch (_) {}
      this.webcam = null;
    }
    this.onStatusChange?.('未啟動', 'idle', null);
  }

  triggerManual(label, confidence = 1.0) {
    const normalized = this._normalizeClassName(label);
    const probs = {
      Yellow: normalized === 'Yellow' ? confidence : 0,
      Silver: normalized === 'Silver' ? confidence : 0,
      NULL: normalized === 'NULL' ? confidence : 0,
    };
    this.onProbabilities?.(probs);
    this._applyStableDecision(normalized, confidence, true);
  }

  _loop = () => {
    if (!this.running || !this.webcam) return;
    this.webcam.update();

    const now = performance.now();
    if (!this.predictBusy && now - this.lastPredictAt >= 150) {
      this.lastPredictAt = now;
      this.predictBusy = true;
      this._predictOnce().finally(() => {
        this.predictBusy = false;
      });
    }

    this.rafId = requestAnimationFrame(this._loop);
  };

  async _predictOnce() {
    if (!this.model || !this.webcam || !this.running) return;
    const predictions = await this.model.predict(this.webcam.canvas);

    const probs = { Yellow: 0, Silver: 0, NULL: 0 };
    let topLabel = 'NULL';
    let topProb = -1;

    for (const p of predictions) {
      const key = this._normalizeClassName(p.className);
      probs[key] = Math.max(probs[key], p.probability || 0);
      if (p.probability > topProb) {
        topProb = p.probability;
        topLabel = key;
      }
    }

    this.onProbabilities?.(probs);

    if (topProb < this.confidenceThreshold) {
      return;
    }

    if (topLabel === this.candidateLabel) {
      this.candidateStreak += 1;
    } else {
      this.candidateLabel = topLabel;
      this.candidateStreak = 1;
    }

    if (this.candidateStreak >= this.requiredStreak) {
      this._applyStableDecision(topLabel, topProb, false);
    }
  }

  _applyStableDecision(label, confidence, forceEmit) {
    const prev = this.stableLabel;
    const changed = prev !== label;
    this.stableLabel = label;

    const badgeKind = label === 'Yellow' ? 'yellow' : label === 'Silver' ? 'silver' : 'null';
    this.onStatusChange?.(label, badgeKind);

    if (changed || forceEmit) {
      const shouldFeed = (label === 'Yellow' || label === 'Silver') && (changed || forceEmit);
      this.onDecision?.({
        label,
        confidence,
        isNewWorkpiece: shouldFeed,
      });
    }
  }
}

// ===== 工具函式 =====
function moveToward(current, target, maxDelta) {
  if (Math.abs(target - current) <= maxDelta) return target;
  return current + Math.sign(target - current) * maxDelta;
}

// ===== 主程式初始化與 UI 綁定 =====
function bootstrap() {
  const container = document.getElementById('viewport-container');
  let scene;
  try {
    scene = new Mech03Scene(container);
  } catch (err) {
    console.error('初始化 3D 場景失敗：', err);
    document.getElementById('load-error-banner')?.classList.remove('hidden');
    return;
  }

  // 建立 X / Y 燈號 DOM
  const xGrid = document.getElementById('io-x-grid');
  const yGrid = document.getElementById('io-y-grid');
  const xElMap = new Map();
  const yElMap = new Map();

  for (const item of X_HUD_ITEMS) {
    const div = document.createElement('div');
    div.className = `io-item ${item.cls}`;
    div.innerHTML = `<span class="io-led"></span><span>${item.label}</span>`;
    xGrid.appendChild(div);
    xElMap.set(item.idx, div);
  }
  for (const item of Y_HUD_ITEMS) {
    const div = document.createElement('div');
    div.className = `io-item ${item.cls}`;
    div.innerHTML = `<span class="io-led"></span><span>${item.label}</span>`;
    yGrid.appendChild(div);
    yElMap.set(item.idx, div);
  }

  // UI 元件參考
  const elStepCode = document.getElementById('hud-step-code');
  const elStateName = document.getElementById('hud-state-name');
  const elOriginTag = document.getElementById('hud-origin-tag');
  const elModeTag = document.getElementById('hud-mode-tag');
  const elCycleTag = document.getElementById('hud-cycle-tag');
  const elStatusMsg = document.getElementById('hud-status-msg');
  const elPulseK = document.getElementById('hud-pulse-k');
  const elDirResult = document.getElementById('hud-dir-result');
  const stepChips = Array.from(document.querySelectorAll('#sfc-strip .step-chip'));

  const elConnPill = document.getElementById('conn-pill');
  const elConnLabel = document.getElementById('conn-label');
  const elLiveInfoBox = document.getElementById('live-info-box');
  const elSimControls = document.getElementById('sim-controls-wrap');
  const elRightTitle = document.getElementById('right-panel-title');
  const elFooterStats = document.getElementById('footer-stats');

  const btnContinue = document.getElementById('btn-sim-continue');
  const btnEms = document.getElementById('btn-sim-ems');

  scene.onDischargeCountChange = (cnt) => {
    elFooterStats.textContent = `排料區：${cnt} 件 · 凹槽統一朝後排列`;
  };

  // 初始化模擬器與連線客戶端
  const sim = new StandaloneSimulator(scene);

  // ===== 程式碼即時反白追蹤器 (JS / C#) =====
  const elSrcToggleBtn = document.getElementById('btn-toggle-source');
  const elSrcDrawer = document.getElementById('source-drawer');
  const elSrcBtnJs = document.getElementById('btn-src-js');
  const elSrcBtnCs = document.getElementById('btn-src-cs');
  const elSrcStatus = document.getElementById('source-status');
  const elSrcBody = document.getElementById('source-code-body');
  const elSrcAutoScroll = document.getElementById('chk-src-autoscroll');
  const elSrcClose = document.getElementById('btn-close-source');

  const sourceTracer = {
    open: false,
    lang: 'js', // 'js' | 'cs'
    cache: { js: null, cs: null },
    lineEls: [],
    activeIdx: -1,
    lastStep: 'INIT',
    lastMsg: '',

    async load(lang) {
      if (this.cache[lang]) return this.cache[lang];
      try {
        const res = await fetch(`/api/source?lang=${lang}`, { cache: 'no-store' });
        if (res.ok) {
          const data = await res.json();
          this.cache[lang] = data;
          return data;
        }
      } catch {
        // 離線或未啟動 C# API 時的 JS 回退：直接抓取 /app.js
      }

      if (lang === 'js') {
        try {
          const res = await fetch('app.js', { cache: 'no-store' });
          if (res.ok) {
            const text = await res.text();
            const lines = text.split(/\r?\n/);
            const map = this.buildFallbackJsMap(lines);
            const data = { lang: 'js', fileName: 'Fx3uMonitor/Web3D/app.js', lines, stepLineMap: map };
            this.cache.js = data;
            return data;
          }
        } catch {
          // ignore
        }
      }

      return {
        lang,
        fileName: lang === 'cs' ? 'Mech03Controller.cs (無法連線 C# /api/source)' : 'app.js (無法載入)',
        lines: [`// 無法載入 ${lang.toUpperCase()} 原始碼，請透過 Fx3uMonitor 本機伺服器 (http://localhost:5088/) 開啟此頁面。`],
        stepLineMap: {},
      };
    },

    buildFallbackJsMap(lines) {
      const map = {};
      const markers = {
        INIT: ["this.stepCode = 'INIT';"],
        1: ["case '1':", "this.stepCode = '1';"],
        2: ["case '2':"],
        3: ["case '3':"],
        4: ["case '4':"],
        "4'": ['case "4\'":'],
        5: ["case '5':"],
        '5#': ["case '5#':", "if (this.stepCode === '5#')"],
        6: ["case '6':"],
        7: ["case '7':"],
        8: ["case '8':"],
        9: ["case '9':"],
        10: ["case '10':"],
        '10#': ["case '10#':", "else if (this.stepCode === '10#')"],
        11: ["case '11':"],
        12: ["case '12':"],
        13: ["case '13':"],
        22: ['toggleEms()'],
        23: ["case '23':"],
        24: ["case '24':"],
        25: ["case '25':"],
      };
      for (const [step, prefixes] of Object.entries(markers)) {
        for (const prefix of prefixes) {
          const idx = lines.findIndex((l) => l.trimStart().startsWith(prefix));
          if (idx >= 0) {
            map[step] = idx + 1;
            break;
          }
        }
      }
      return map;
    },

    async renderLang(lang) {
      this.lang = lang;
      elSrcBtnJs.classList.toggle('active', lang === 'js');
      elSrcBtnCs.classList.toggle('active', lang === 'cs');

      const data = await this.load(lang);
      const frag = document.createDocumentFragment();
      this.lineEls = [];
      this.activeIdx = -1;

      data.lines.forEach((raw, i) => {
        const row = document.createElement('div');
        row.className = 'src-line';
        const ln = document.createElement('span');
        ln.className = 'src-ln';
        ln.textContent = String(i + 1);
        const code = document.createElement('span');
        code.className = 'src-code';
        code.textContent = raw;
        row.appendChild(ln);
        row.appendChild(code);
        frag.appendChild(row);
        this.lineEls.push(row);
      });

      elSrcBody.innerHTML = '';
      elSrcBody.appendChild(frag);
      this.applyHighlight(this.lastStep, this.lastMsg, true);
    },

    applyHighlight(stepCode, statusMsg, force = false) {
      this.lastStep = stepCode || 'INIT';
      this.lastMsg = statusMsg || '';
      if (!this.open) return;

      const data = this.cache[this.lang];
      if (!data || !this.lineEls.length) return;

      const lineNo = data.stepLineMap?.[this.lastStep];
      const nextIdx = typeof lineNo === 'number' && lineNo >= 1 && lineNo <= this.lineEls.length
        ? lineNo - 1
        : -1;

      if (!force && nextIdx === this.activeIdx) {
        return;
      }

      const activeClass = this.lang === 'cs' ? 'active-cs' : 'active-js';
      if (this.activeIdx >= 0 && this.lineEls[this.activeIdx]) {
        const prevRow = this.lineEls[this.activeIdx];
        prevRow.classList.remove('active-cs', 'active-js');
        prevRow.firstChild.textContent = String(this.activeIdx + 1);
      }

      this.activeIdx = nextIdx;
      if (nextIdx >= 0 && this.lineEls[nextIdx]) {
        const row = this.lineEls[nextIdx];
        row.classList.add(activeClass);
        row.firstChild.textContent = `▶${nextIdx + 1}`;
        elSrcStatus.textContent = `▶ ${data.fileName}  |  步序 ${this.lastStep}  |  L${nextIdx + 1}`;
        if (elSrcAutoScroll.checked) {
          row.scrollIntoView({ block: 'center', behavior: 'smooth' });
        }
      } else {
        elSrcStatus.textContent = `${data.fileName}  |  步序 ${this.lastStep}`;
      }
    },

    async toggle(forceOpen) {
      const target = typeof forceOpen === 'boolean' ? forceOpen : !this.open;
      this.open = target;
      elSrcDrawer.classList.toggle('hidden', !target);
      elSrcToggleBtn.classList.toggle('active', target);
      if (target) {
        if (!this.lineEls.length) {
          await this.renderLang(appMode === 'live' ? 'cs' : 'js');
        } else {
          this.applyHighlight(this.lastStep, this.lastMsg, true);
        }
      }
    },
  };

  elSrcToggleBtn.addEventListener('click', () => sourceTracer.toggle());
  elSrcClose.addEventListener('click', () => sourceTracer.toggle(false));
  elSrcBtnJs.addEventListener('click', () => sourceTracer.renderLang('js'));
  elSrcBtnCs.addEventListener('click', () => sourceTracer.renderLang('cs'));

  // ===== 程式碼視窗：拖拉移動 / 拖曳放大縮小 / 最大化還原 =====
  const elSrcHeader = document.getElementById('source-drawer-header');
  const elSrcResize = document.getElementById('source-resize-handle');
  const elSrcMaxBtn = document.getElementById('btn-src-max');
  let srcMaximized = false;

  elSrcMaxBtn.addEventListener('click', () => {
    srcMaximized = !srcMaximized;
    elSrcDrawer.classList.toggle('maximized', srcMaximized);
    elSrcMaxBtn.textContent = srcMaximized ? '❐' : '⤢';
  });

  // 拖拉標題列移動視窗
  let dragState = null;
  elSrcHeader.addEventListener('pointerdown', (e) => {
    if (srcMaximized || e.target.closest('button, input, label')) return;
    const rect = elSrcDrawer.getBoundingClientRect();
    elSrcDrawer.style.left = `${rect.left}px`;
    elSrcDrawer.style.top = `${rect.top}px`;
    elSrcDrawer.style.width = `${rect.width}px`;
    elSrcDrawer.style.height = `${rect.height}px`;
    elSrcDrawer.style.bottom = 'auto';
    elSrcDrawer.style.right = 'auto';
    elSrcDrawer.style.transform = 'none';
    dragState = { dx: e.clientX - rect.left, dy: e.clientY - rect.top };
    elSrcHeader.setPointerCapture(e.pointerId);
  });
  elSrcHeader.addEventListener('pointermove', (e) => {
    if (!dragState) return;
    const maxLeft = Math.max(0, window.innerWidth - 120);
    const maxTop = Math.max(0, window.innerHeight - 60);
    const nextLeft = Math.min(Math.max(0, e.clientX - dragState.dx), maxLeft);
    const nextTop = Math.min(Math.max(0, e.clientY - dragState.dy), maxTop);
    elSrcDrawer.style.left = `${nextLeft}px`;
    elSrcDrawer.style.top = `${nextTop}px`;
  });
  elSrcHeader.addEventListener('pointerup', () => { dragState = null; });
  elSrcHeader.addEventListener('pointercancel', () => { dragState = null; });

  // 拖曳右下角把手放大縮小
  let resizeState = null;
  elSrcResize.addEventListener('pointerdown', (e) => {
    if (srcMaximized) return;
    e.stopPropagation();
    const rect = elSrcDrawer.getBoundingClientRect();
    elSrcDrawer.style.left = `${rect.left}px`;
    elSrcDrawer.style.top = `${rect.top}px`;
    elSrcDrawer.style.width = `${rect.width}px`;
    elSrcDrawer.style.height = `${rect.height}px`;
    elSrcDrawer.style.bottom = 'auto';
    elSrcDrawer.style.right = 'auto';
    elSrcDrawer.style.transform = 'none';
    resizeState = { startX: e.clientX, startY: e.clientY, startW: rect.width, startH: rect.height };
    elSrcResize.setPointerCapture(e.pointerId);
  });
  elSrcResize.addEventListener('pointermove', (e) => {
    if (!resizeState) return;
    const w = Math.max(360, Math.min(window.innerWidth - 16, resizeState.startW + (e.clientX - resizeState.startX)));
    const h = Math.max(160, Math.min(window.innerHeight - 40, resizeState.startH + (e.clientY - resizeState.startY)));
    elSrcDrawer.style.width = `${w}px`;
    elSrcDrawer.style.height = `${h}px`;
  });
  elSrcResize.addEventListener('pointerup', () => { resizeState = null; });
  elSrcResize.addEventListener('pointercancel', () => { resizeState = null; });

  function renderHudFromDto(dto) {
    if (!dto) return;
    const step = dto.sfcStepCode || 'INIT';
    elStepCode.textContent = step;
    elStateName.textContent = dto.stateName || '—';
    elStatusMsg.textContent = dto.statusMessage || '';
    sourceTracer.applyHighlight(step, dto.statusMessage || '');

    elOriginTag.textContent = dto.isAtOrigin ? '機械原點' : '非原點';
    elOriginTag.className = `tag ${dto.isAtOrigin ? 'tag-ok' : 'tag-warn'}`;

    elModeTag.textContent = dto.workSubMode || '單一循環';
    elCycleTag.textContent = `${dto.completedCycles ?? 0} / ${dto.targetCycles ?? 1} 件`;
    elPulseK.textContent = String(dto.directionPulseK ?? 0);

    if (dto.pickDirectionPlus90 === true) {
      elDirResult.textContent = '凹槽在右 (+90°)';
    } else if (dto.pickDirectionPlus90 === false) {
      elDirResult.textContent = '凹槽在左 (-90°)';
    } else {
      elDirResult.textContent = '—';
    }

    for (const chip of stepChips) {
      chip.classList.toggle('active', chip.dataset.step === step);
    }

    const x = dto.x || [];
    const y = dto.y || [];
    for (const [idx, el] of xElMap.entries()) {
      el.classList.toggle('on', !!x[idx]);
    }
    for (const [idx, el] of yElMap.entries()) {
      el.classList.toggle('on', !!y[idx]);
    }

    // 調機繼續按鈕狀態
    const waitingTuning = appMode === 'sim' && (step === '5#' || step === '10#');
    btnContinue.disabled = !waitingTuning;
    btnContinue.classList.toggle('pulse', waitingTuning);

    // 急停鎖定外觀
    btnEms.classList.toggle('latched', appMode === 'sim' && sim.emsLatched);
    btnEms.textContent = appMode === 'sim' && sim.emsLatched ? '🔓 解除急停 (EMS)' : '⚠ 緊急停止 (EMS)';

    // Live 資訊欄更新
    if (appMode === 'live') {
      document.getElementById('live-plc-conn').textContent = dto.connected
        ? `已連線 (${dto.connectionInfo || 'FX3U'})`
        : 'PLC 未連線';
      document.getElementById('live-auto-ctrl').textContent = dto.autoControlEnabled ? '啟用中' : '關閉';
      document.getElementById('live-timestamp').textContent = dto.timestamp
        ? new Date(dto.timestamp).toLocaleTimeString('zh-TW', { hour12: false })
        : '—';
    }
  }

  function renderMagQueueUi() {
    const queueEl = document.getElementById('sim-mag-queue');
    const countEl = document.getElementById('sim-mag-count');
    countEl.textContent = `${sim.magQueue.length} / 4`;
    queueEl.innerHTML = '';
    for (let i = 0; i < 4; i++) {
      const slot = document.createElement('div');
      const item = sim.magQueue[i];
      if (item) {
        const matCls = item.material === 'plastic' ? 'mat-plastic' : 'mat-metal';
        const matLabel = item.material === 'plastic' ? '黃' : '銀';
        slot.className = `mag-slot ${item.notchSide === 'left' ? 'filled-left' : 'filled-right'} ${matCls}`;
        slot.textContent = `#${i + 1} ${item.notchSide === 'left' ? '左' : '右'}·${matLabel}`;
      } else {
        slot.className = 'mag-slot';
        slot.textContent = `#${i + 1} 空`;
      }
      queueEl.appendChild(slot);
    }
  }

  const liveClient = new LiveSyncClient(
    scene,
    (dto) => {
      if (appMode === 'live') {
        renderHudFromDto(dto);
      }
    },
    (transport, wsUrl) => {
      document.getElementById('live-endpoint').textContent = wsUrl;
      const transportTextMap = {
        ws: 'WebSocket 即時推播',
        polling: 'HTTP 輪詢 (降級模式)',
        disconnected: '未連線（自動重試中…）',
      };
      document.getElementById('live-transport').textContent = transportTextMap[transport] || transport;

      elConnPill.className = `conn-pill ${transport === 'ws' ? 'connected' : transport === 'polling' ? 'polling' : 'disconnected'}`;
      elConnLabel.textContent =
        transport === 'ws' ? 'WS 已連線' : transport === 'polling' ? 'HTTP 輪詢' : '未連線';
    }
  );

  // ===== 雙模式切換 =====
  let appMode = window.location.protocol.startsWith('http') ? 'live' : 'sim';

  function setAppMode(mode) {
    appMode = mode;
    document.getElementById('btn-mode-live').classList.toggle('active', mode === 'live');
    document.getElementById('btn-mode-sim').classList.toggle('active', mode === 'sim');

    if (mode === 'live') {
      elLiveInfoBox.classList.remove('hidden');
      elSimControls.classList.add('hidden');
      elRightTitle.textContent = '虛實同動連線狀態';
      elConnPill.classList.remove('hidden');
      liveClient.start();
    } else {
      elLiveInfoBox.classList.add('hidden');
      elSimControls.classList.remove('hidden');
      elRightTitle.textContent = '單純模擬控制台';
      liveClient.stop();
      elConnPill.className = 'conn-pill connected';
      elConnLabel.textContent = '本機模擬中';
      sim.magQueue = scene.magazineItems.map((item) => ({
        notchSide: item.notchSide,
        material: item.material,
      }));
      renderMagQueueUi();
      renderHudFromDto(sim.getDto());
    }
  }

  // ===== 事件綁定 =====
  document.getElementById('btn-mode-live').addEventListener('click', () => setAppMode('live'));
  document.getElementById('btn-mode-sim').addEventListener('click', () => setAppMode('sim'));
  document.getElementById('btn-switch-to-sim').addEventListener('click', () => setAppMode('sim'));
  document.getElementById('btn-reconnect').addEventListener('click', () => {
    if (appMode === 'live') liveClient.reconnectNow();
  });

  // 視角切換
  const camBtns = Array.from(document.querySelectorAll('.cam-btn'));
  for (const btn of camBtns) {
    btn.addEventListener('click', () => {
      const preset = btn.dataset.cam;
      scene.setCameraPreset(preset);
      camBtns.forEach((b) => b.classList.toggle('active', b === btn && preset !== 'reset'));
      if (preset === 'reset') {
        document.querySelector('.cam-btn[data-cam="main"]')?.classList.add('active');
      }
    });
  }

  // FreeCAD 3D 實體 (STL) 切換
  const btnToggleCad = document.getElementById('btn-toggle-cad');
  if (btnToggleCad) {
    btnToggleCad.addEventListener('click', async () => {
      const next = !scene.cadMode;
      btnToggleCad.disabled = true;
      try {
        const active = await scene.setCadModelMode(next);
        btnToggleCad.classList.toggle('active', active);
      } catch (err) {
        alert(`載入 FreeCAD 3D 實體失敗：${err?.message || err}\n請確認透過 Web Server (http/https) 開啟頁面。`);
      } finally {
        btnToggleCad.disabled = false;
      }
    });
  }

  // 左右面板打開／隱藏（支援頂部按鈕、貼邊按鈕、標題列與收合鈕；手機版預設隱藏且互斥展開）
  const mobileMq = window.matchMedia('(max-width: 768px)');
  const isMobileViewport = () => mobileMq.matches;
  const panelControls = {
    left: {
      panel: document.getElementById('panel-left'),
      collapseBtn: document.getElementById('btn-toggle-left'),
      barBtn: document.getElementById('btn-bar-toggle-left'),
      edgeBtn: document.getElementById('edge-open-left'),
      other: 'right',
    },
    right: {
      panel: document.getElementById('panel-right'),
      collapseBtn: document.getElementById('btn-toggle-right'),
      barBtn: document.getElementById('btn-bar-toggle-right'),
      edgeBtn: document.getElementById('edge-open-right'),
      other: 'left',
    },
  };

  const setPanelCollapsed = (side, shouldCollapse) => {
    const cfg = panelControls[side];
    if (!cfg || !cfg.panel) return;
    cfg.panel.classList.toggle('collapsed', shouldCollapse);
    if (cfg.collapseBtn) {
      cfg.collapseBtn.textContent = shouldCollapse ? '+' : '−';
      cfg.collapseBtn.title = shouldCollapse ? '展開面板' : '隱藏面板';
    }
    if (cfg.barBtn) {
      cfg.barBtn.classList.toggle('active', !shouldCollapse);
      cfg.barBtn.setAttribute('aria-expanded', String(!shouldCollapse));
    }
    if (cfg.edgeBtn) {
      cfg.edgeBtn.classList.toggle('hidden', !shouldCollapse);
    }
  };

  const togglePanel = (side, forceState = null) => {
    const cfg = panelControls[side];
    if (!cfg || !cfg.panel) return;
    const currentlyCollapsed = cfg.panel.classList.contains('collapsed');
    const nextCollapsed = forceState === null ? !currentlyCollapsed : forceState;
    setPanelCollapsed(side, nextCollapsed);
    if (!nextCollapsed && isMobileViewport()) {
      setPanelCollapsed(cfg.other, true);
    }
  };

  for (const side of ['left', 'right']) {
    const cfg = panelControls[side];
    if (!cfg.panel) continue;
    cfg.collapseBtn?.addEventListener('click', (ev) => {
      ev.stopPropagation();
      togglePanel(side);
    });
    cfg.panel.querySelector('.panel-header')?.addEventListener('click', () => {
      togglePanel(side);
    });
    cfg.barBtn?.addEventListener('click', () => {
      togglePanel(side);
    });
    cfg.edgeBtn?.addEventListener('click', () => {
      togglePanel(side, false);
    });
  }

  // 初始化狀態：手機版預設隱藏兩邊面板，桌面版預設打開
  const applyInitialPanelState = () => {
    if (isMobileViewport()) {
      setPanelCollapsed('left', true);
      setPanelCollapsed('right', true);
    } else {
      setPanelCollapsed('left', false);
      setPanelCollapsed('right', false);
    }
  };
  applyInitialPanelState();

  // 視窗跨過 768px 斷點時自動整理面板，避免手機旋轉或縮小視窗造成重疊
  if (typeof mobileMq.addEventListener === 'function') {
    mobileMq.addEventListener('change', (ev) => {
      if (ev.matches) {
        setPanelCollapsed('left', true);
        setPanelCollapsed('right', true);
      }
    });
  }

  // 料件材質選擇（銀色金屬 / 黃色塑膠 / 混合隨機）
  const matBtns = Array.from(document.querySelectorAll('.mat-btn'));
  for (const btn of matBtns) {
    btn.addEventListener('click', () => {
      sim.materialMode = btn.dataset.mat || 'mixed';
      matBtns.forEach((b) => b.classList.toggle('active', b === btn));
    });
  }

  // 倉匣與排料操作
  document.getElementById('btn-add-left').addEventListener('click', () => {
    sim.addWorkpiece('left');
    renderMagQueueUi();
  });
  document.getElementById('btn-add-right').addEventListener('click', () => {
    sim.addWorkpiece('right');
    renderMagQueueUi();
  });
  document.getElementById('btn-fill-random').addEventListener('click', () => {
    sim.fillRandomMagazine(false);
    renderMagQueueUi();
  });
  document.getElementById('btn-clear-mag').addEventListener('click', () => {
    sim.clearMagazine();
    renderMagQueueUi();
    document.getElementById('vision-mag-status').textContent = `${scene.magazineItems.length} / 4`;
  });
  document.getElementById('btn-clear-chute').addEventListener('click', () => scene.clearDischargedWorkpieces());
  document.getElementById('btn-live-clear-mag').addEventListener('click', () => {
    sim.clearMagazine();
    renderMagQueueUi();
    document.getElementById('vision-mag-status').textContent = `${scene.magazineItems.length} / 4`;
  });
  document.getElementById('btn-live-clear-chute').addEventListener('click', () => scene.clearDischargedWorkpieces());

  // SFC 自動控制
  document.getElementById('btn-sim-home').addEventListener('click', () => sim.startHoming());
  document.getElementById('btn-sim-single').addEventListener('click', () => {
    sim.startCycle('single');
    renderMagQueueUi();
  });
  document.getElementById('btn-sim-cont').addEventListener('click', () => {
    sim.startCycle('continuous');
    renderMagQueueUi();
  });
  document.getElementById('btn-sim-tuning').addEventListener('click', () => {
    sim.startCycle('tuning');
    renderMagQueueUi();
  });
  btnContinue.addEventListener('click', () => sim.continueTuning());
  btnEms.addEventListener('click', () => sim.toggleEms());

  // 模擬速度滑桿與快捷鍵
  const speedInput = document.getElementById('sim-speed');
  const speedVal = document.getElementById('sim-speed-val');
  const speedChips = Array.from(document.querySelectorAll('.speed-chip'));
  const applySimSpeed = (val) => {
    const clamped = Math.max(0.2, Math.min(3.0, Number(val) || 1.0));
    sim.speed = clamped;
    speedInput.value = String(clamped);
    speedVal.textContent = `${clamped.toFixed(2).replace(/\.00$/, '.0').replace(/(\.\d)0$/, '$1')}x`;
    speedChips.forEach((c) => {
      c.classList.toggle('active', Math.abs(parseFloat(c.dataset.speed) - clamped) < 0.03);
    });
  };
  speedInput.addEventListener('input', () => applySimSpeed(speedInput.value));
  speedChips.forEach((chip) => {
    chip.addEventListener('click', () => applySimSpeed(chip.dataset.speed));
  });

  // 手動單動按鈕
  document.getElementById('btn-jog-push-ext').addEventListener('click', () => {
    sim.jogPusher(true);
    renderMagQueueUi();
  });
  document.getElementById('btn-jog-push-ret').addEventListener('click', () => sim.jogPusher(false));
  document.getElementById('btn-jog-rot-m90').addEventListener('click', () => sim.jogRotary(-90));
  document.getElementById('btn-jog-rot-0').addEventListener('click', () => sim.jogRotary(0));
  document.getElementById('btn-jog-rot-p90').addEventListener('click', () => sim.jogRotary(90));
  document.getElementById('btn-jog-lift-up').addEventListener('click', () => sim.jogLift(false));
  document.getElementById('btn-jog-lift-down').addEventListener('click', () => sim.jogLift(true));
  document.getElementById('btn-jog-vac-on').addEventListener('click', () => sim.jogVacuum(true));
  document.getElementById('btn-jog-vac-off').addEventListener('click', () => sim.jogVacuum(false));

  // 啟動初始模式
  setAppMode(appMode);
  renderMagQueueUi();

  // ===== Teachable Machine 視覺辨識初始化與事件 =====
  const elVisionBadge = document.getElementById('vision-state-badge');
  const elVisionUrl = document.getElementById('vision-model-url');
  const btnVisionToggle = document.getElementById('btn-vision-toggle');
  const btnVisionRelease = document.getElementById('btn-vision-release');
  const chkVisionAutoFeed = document.getElementById('chk-vision-auto-feed');
  const elVisionWrap = document.getElementById('vision-webcam-wrap');
  const elVisionMagStatus = document.getElementById('vision-mag-status');

  const updateVisionBars = (probs) => {
    const setBar = (barId, pctId, val) => {
      const pct = Math.round(Math.max(0, Math.min(1, val || 0)) * 100);
      document.getElementById(barId).style.width = `${pct}%`;
      document.getElementById(pctId).textContent = `${pct}%`;
    };
    setBar('vision-bar-yellow', 'vision-prob-yellow', probs.Yellow);
    setBar('vision-bar-silver', 'vision-prob-silver', probs.Silver);
    setBar('vision-bar-null', 'vision-prob-null', probs.NULL);
  };

  const postVisionCommandToServer = async (payload) => {
    if (appMode !== 'live') return;
    try {
      await fetch('/api/vision', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload),
      });
    } catch (_) {
      // 單純模擬或尚未啟動後端時略過
    }
  };

  const applyVisionAction = ({ label, confidence, isNewWorkpiece }) => {
    // 1. 燈號控制（Sim 與 Live 皆同步）
    sim.visionOverride = label;
    btnVisionRelease.disabled = false;

    let addedWorkpiece = false;
    let material = null;
    let notchSide = null;

    // 2. 增加工件到入料槽（Yellow -> 黃色塑膠，Silver -> 銀色金屬，NULL -> 不增加）
    if (isNewWorkpiece && chkVisionAutoFeed.checked && (label === 'Yellow' || label === 'Silver')) {
      material = label === 'Yellow' ? 'plastic' : 'metal';
      notchSide = Math.random() < 0.5 ? 'left' : 'right';

      if (appMode === 'sim') {
        addedWorkpiece = sim.addWorkpiece(notchSide, material);
        if (!addedWorkpiece) {
          sim.statusMessage = '[視覺入料] 入料槽已滿 (4/4)，請先點擊「清空入料槽」再投入新工件。';
        }
        renderMagQueueUi();
      } else {
        addedWorkpiece = scene.pushMagazineWorkpiece(notchSide, material);
        if (addedWorkpiece) {
          liveClient.localFeedSkipCount += 1;
        }
      }
      elVisionMagStatus.textContent = `${scene.magazineItems.length} / 4`;
    }

    // 3. 虛實同動模式：將視覺結果傳送至 C# 後端控制 PLC 黃燈 / 紅燈 / 不亮燈
    postVisionCommandToServer({
      enabled: true,
      label,
      confidence,
      addWorkpiece: addedWorkpiece,
      material,
      notchSide,
    });
  };

  const visionCtrl = new TeachableMachineVisionController({
    onDecision: applyVisionAction,
    onProbabilities: updateVisionBars,
    onStatusChange: (text, kind, canvas) => {
      elVisionBadge.textContent = text;
      elVisionBadge.className = `badge-count vision-badge-${kind}`;
      if (canvas !== undefined) {
        elVisionWrap.innerHTML = '';
        if (canvas) {
          elVisionWrap.appendChild(canvas);
        } else {
          const span = document.createElement('span');
          span.className = 'vision-placeholder';
          span.textContent = '點擊「開啟視覺鏡頭」載入模型並辨識';
          elVisionWrap.appendChild(span);
        }
      }
    },
  });

  btnVisionToggle.addEventListener('click', async () => {
    if (visionCtrl.running) {
      visionCtrl.stop();
      btnVisionToggle.textContent = '📷 開啟視覺鏡頭';
      return;
    }

    btnVisionToggle.disabled = true;
    btnVisionToggle.textContent = '載入中…';
    try {
      await visionCtrl.start(elVisionUrl.value);
      btnVisionToggle.textContent = '⏹ 停止視覺鏡頭';
      btnVisionRelease.disabled = false;
    } catch (err) {
      elVisionWrap.innerHTML = `<span class="vision-placeholder">無法啟動鏡頭：${err?.message || err}</span>`;
      elVisionBadge.textContent = '啟動失敗';
      elVisionBadge.className = 'badge-count vision-badge-silver';
      btnVisionToggle.textContent = '📷 開啟視覺鏡頭';
    } finally {
      btnVisionToggle.disabled = false;
    }
  });

  btnVisionRelease.addEventListener('click', () => {
    visionCtrl.stableLabel = null;
    sim.visionOverride = null;
    btnVisionRelease.disabled = true;
    updateVisionBars({ Yellow: 0, Silver: 0, NULL: 0 });
    elVisionBadge.textContent = visionCtrl.running ? '辨識中' : '未啟動';
    elVisionBadge.className = `badge-count vision-badge-${visionCtrl.running ? 'null' : 'idle'}`;
    postVisionCommandToServer({
      enabled: false,
      label: 'NULL',
      confidence: 0,
      addWorkpiece: false,
    });
  });

  document.getElementById('btn-vision-test-yellow').addEventListener('click', () => visionCtrl.triggerManual('Yellow'));
  document.getElementById('btn-vision-test-silver').addEventListener('click', () => visionCtrl.triggerManual('Silver'));
  document.getElementById('btn-vision-test-null').addEventListener('click', () => visionCtrl.triggerManual('NULL'));

  // 即使在「單純模擬 (Sim)」模式，若由 http://localhost:5088 開啟，仍持續監聽外部視覺頁 (vision.html) 與 Epson RC+ 7.0 的入料與續動事件
  if (window.location.protocol.startsWith('http')) {
    let simLastVisionEnabled = false;
    let simLastAutoTriggerSeq = null;
    setInterval(async () => {
      if (appMode !== 'sim') return;
      try {
        const res = await fetch('/api/state', { cache: 'no-store' });
        if (!res.ok) return;
        const dto = await res.json();

        const feedSeq = Number(dto.visionFeedSeq ?? 0);
        if (liveClient.lastVisionFeedSeq === null) {
          liveClient.lastVisionFeedSeq = feedSeq;
        } else if (feedSeq > liveClient.lastVisionFeedSeq) {
          const delta = feedSeq - liveClient.lastVisionFeedSeq;
          liveClient.lastVisionFeedSeq = feedSeq;
          for (let i = 0; i < delta; i++) {
            const mat = dto.visionFeedMaterial === 'plastic' ? 'plastic' : 'metal';
            const notch = dto.visionFeedNotchSide === 'right' ? 'right' : 'left';
            const ok = sim.addWorkpiece(notch, mat);
            if (!ok) {
              sim.statusMessage = '[入料通知] 入料槽已滿 (4/4)，請先點擊「清空入料槽」再投入新工件。';
            }
          }
          renderMagQueueUi();
          elVisionMagStatus.textContent = `${scene.magazineItems.length} / 4`;
        }

        // Epson RC+ 7.0 入料完成後自動續動 3D 數位孿生加工
        const trigSeq = Number(dto.autoTriggerSeq ?? 0);
        if (simLastAutoTriggerSeq === null) {
          simLastAutoTriggerSeq = trigSeq;
        } else if (trigSeq > simLastAutoTriggerSeq) {
          simLastAutoTriggerSeq = trigSeq;
          if (!sim.emsLatched && sim.magQueue.length > 0) {
            if (sim.stepCode === 'INIT') {
              sim.stepCode = '1';
              sim.stateName = '步序 1 待機中（Epson 入料自動就緒）';
              sim.targetPusher = 0;
              sim.targetLift = 0;
              sim.targetRotary = 0;
            }
            if (sim.stepCode === '1') {
              sim.startCycle('single');
              renderMagQueueUi();
            }
          }
        }

        if (dto.visionEnabled) {
          simLastVisionEnabled = true;
          sim.visionOverride = dto.visionLabel || 'NULL';
          btnVisionRelease.disabled = false;
          const kind = sim.visionOverride === 'Yellow' ? 'yellow' : sim.visionOverride === 'Silver' ? 'silver' : 'null';
          elVisionBadge.textContent = sim.visionOverride;
          elVisionBadge.className = `badge-count vision-badge-${kind}`;
        } else if (simLastVisionEnabled) {
          simLastVisionEnabled = false;
          sim.visionOverride = null;
          btnVisionRelease.disabled = true;
          elVisionBadge.textContent = visionCtrl.running ? '辨識中' : '未啟動';
          elVisionBadge.className = `badge-count vision-badge-${visionCtrl.running ? 'null' : 'idle'}`;
        }
      } catch (_) {
        // 本機伺服器未開啟時略過
      }
    }, 300);
  }

  // ===== 主動畫迴圈 =====
  let lastTime = performance.now();
  let hudAccum = 0;

  function animate(now) {
    requestAnimationFrame(animate);
    const dt = Math.min((now - lastTime) / 1000, 0.05);
    lastTime = now;

    if (appMode === 'sim') {
      sim.tick(dt);
      scene.updateAndRender(sim.getSceneVisualState());
      hudAccum += dt;
      if (hudAccum >= 0.06) {
        hudAccum = 0;
        renderHudFromDto(sim.getDto());
        renderMagQueueUi();
        elVisionMagStatus.textContent = `${scene.magazineItems.length} / 4`;
      }
    } else {
      scene.updateAndRender(liveClient.getSceneVisualState());
      hudAccum += dt;
      if (hudAccum >= 0.15) {
        hudAccum = 0;
        elVisionMagStatus.textContent = `${scene.magazineItems.length} / 4`;
      }
    }
  }

  requestAnimationFrame(animate);
}

bootstrap();
