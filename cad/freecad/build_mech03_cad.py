# -*- coding: utf-8 -*-
r"""
機電整合丙級第三題（方形料件方向判別與排列機構）FreeCAD 高擬真 3D 實體建模與匯出腳本
完全依據 `需求/3D參考` 實體照片與機構圖重繪：
1. 鋁擠型 T 槽基板 + 黑色電木主底板 + 端子台 + 左側氣源調理組(FRL)與電磁閥組
2. U 形 CNC 鋁合金倉匣 + 白色推料導板 + 下置推料缸 A + L 形支架姿勢感測器 S1
3. L 形銀色鋁定位治具 + U 形折彎不鏽鋼出料斜坡 + 透明集料盒
4. 右側雙光軸導柱升降模組 D + 直流減速馬達 M + 藍色大偏心凸輪 + 紅色陽極水平升降橋
5. 橋架上方雙活塞水平迴轉缸 B + 軸套 + 紅色階梯形雙吸盤橫臂 + 長/短雙真空吸盤 C
6. 真實比例方形單側大圓角深凹槽工件 (105 x 60 x 30 mm，實心側帶 Ø9 mm 圓孔)

座標系對齊：
- FreeCAD / Epson RC+ 7.0：單位 mm，Z 軸向上，X 軸向右，-Y 軸朝前（出料斜坡方向）。
- Web3D (Three.js)：載入 STL 後套用 scale = 0.01 與 rotation.x = -PI/2 即可與 Three.js 座標 100% 重合。

執行方式：
  & "C:\Program Files\FreeCAD 26.3\bin\freecadcmd.exe" "cad\freecad\build_mech03_cad.py"
"""

import json
import math
import os

import FreeCAD
import MeshPart
import Part

HAS_GUI = bool(getattr(FreeCAD, "GuiUp", False))
if HAS_GUI:
    import ImportGui
else:
    ImportGui = None

# ===== 關鍵尺寸參數 (單位：mm，1 Three.js unit = 100 mm) =====
RAIL_FLOOR_Z = 8.0
WP_LENGTH = 105.0    # X 方向長邊
WP_WIDTH = 60.0      # Y 方向短邊
WP_HEIGHT = 30.0     # Z 方向厚度
WP_CENTER_Z = RAIL_FLOOR_Z + WP_HEIGHT * 0.5  # 23.0

MAG_Y = 175.0        # Three.js MAG_Z = -1.75 -> Y = +175 mm
FIXTURE_Y = 0.0      # Three.js FIXTURE_Z = 0.0 -> Y = 0 mm
LIFT_TOP_Z = 218.0   # Three.js LIFT_TOP_Y = 2.18 -> Z = 218 mm
LIFT_BOTTOM_Z = 108.0

# 升降模組右側雙光軸與藍色偏心凸輪中心（對齊 Three.js 結構）
LIFT_COLUMN_X = 210.0
CAM_CENTER_X = 162.0
CAM_CENTER_Y = 0.0
CAM_CENTER_Z = 152.0

CHUTE_START_Y = -44.0
CHUTE_END_Y = -465.0
CHUTE_START_Z = 6.0
CHUTE_END_Z = -58.0


def resolve_repo_root():
    script_dir = os.path.dirname(os.path.abspath(__file__))
    return os.path.abspath(os.path.join(script_dir, "..", ".."))


def make_box(dx, dy, dz, cx, cy, cz):
    return Part.makeBox(
        dx, dy, dz,
        FreeCAD.Vector(cx - dx * 0.5, cy - dy * 0.5, cz - dz * 0.5)
    )


def make_cyl_z(radius, height, cx, cy, cz):
    return Part.makeCylinder(
        radius, height,
        FreeCAD.Vector(cx, cy, cz - height * 0.5),
        FreeCAD.Vector(0, 0, 1)
    )


def make_cyl_y(radius, height, cx, cy, cz):
    return Part.makeCylinder(
        radius, height,
        FreeCAD.Vector(cx, cy - height * 0.5, cz),
        FreeCAD.Vector(0, 1, 0)
    )


def make_cyl_x(radius, height, cx, cy, cz):
    return Part.makeCylinder(
        radius, height,
        FreeCAD.Vector(cx - height * 0.5, cy, cz),
        FreeCAD.Vector(1, 0, 0)
    )


def build_base_aluminum_shape():
    """銀色鋁合金固定結構：T 型槽鋁擠型基板、U 形 CNC 倉匣、L 形定位治具、雙光軸立柱與頂板、馬達座、S1 支架、燈塔柱。"""
    shapes = []

    # 1. 底部 T 型槽鋁擠型工作基板（多條溝槽質感）
    for i in range(9):
        gy = -100.0 + i * 52.0
        shapes.append(make_box(620.0, 46.0, 20.0, 45.0, gy, -54.0))
    # 基板前後兩條邊框鋁條
    shapes.append(make_box(620.0, 16.0, 28.0, 45.0, -132.0, -54.0))
    shapes.append(make_box(620.0, 16.0, 28.0, 45.0, 344.0, -54.0))

    # 2. 黑色電木主底板下方鋁支撐座（將加工台架高至 Z = 0）
    for sx in (-125.0, 75.0):
        for sy in (-35.0, 195.0):
            shapes.append(make_box(24.0, 24.0, 40.0, sx, sy, -24.0))

    # 3. U 形厚實 CNC 鋁合金倉匣（依實體照片 01/04/05：左牆、右牆、後牆厚實，前方開放供推料）
    wall_t = 14.0
    mag_h = 108.0
    mag_cz = RAIL_FLOOR_Z + mag_h * 0.5
    inner_half_x = WP_LENGTH * 0.5 + 3.0  # 55.5 mm
    inner_half_y = WP_WIDTH * 0.5 + 3.0   # 33.0 mm

    # 左牆與右牆
    shapes.append(make_box(wall_t, WP_WIDTH + 32.0, mag_h, -(inner_half_x + wall_t * 0.5), MAG_Y + 2.0, mag_cz))
    shapes.append(make_box(wall_t, WP_WIDTH + 32.0, mag_h, +(inner_half_x + wall_t * 0.5), MAG_Y + 2.0, mag_cz))
    # 後牆（底部留 34 mm 缺口讓推料塊穿過）
    back_h = mag_h - 36.0
    shapes.append(make_box(WP_LENGTH + 34.0, wall_t, back_h, 0.0, MAG_Y + inner_half_y + wall_t * 0.5, RAIL_FLOOR_Z + 36.0 + back_h * 0.5))
    # 倉匣後方白色/銀色延伸平盤（對照實體圖 01/02 標示「推料缸」之平台）
    shapes.append(make_box(134.0, 110.0, 12.0, 0.0, MAG_Y + 95.0, RAIL_FLOOR_Z + 2.0))

    # 4. 倉匣前側至定位治具的兩條 L 形銀色 CNC 導軌與定位限位塊（對照實體圖 05 與 相對位置_01/02）
    rail_h = 26.0
    rail_cz = RAIL_FLOOR_Z + rail_h * 0.5
    # 左導軌條
    shapes.append(make_box(18.0, 185.0, rail_h, -(inner_half_x + 9.0), 50.0, rail_cz))
    # 右導軌條
    shapes.append(make_box(18.0, 185.0, rail_h, +(inner_half_x + 9.0), 50.0, rail_cz))
    # 前方左右內折定位檔塊（留出中間 68 mm 寬度供旋轉後工件落入出料槽）
    shapes.append(make_box(36.0, 20.0, rail_h, -55.0, -40.0, rail_cz))
    shapes.append(make_box(36.0, 20.0, rail_h, +55.0, -40.0, rail_cz))

    # 5. 姿勢感測器 S1 (X10) L 形鋁支架與感測頭（對照實體圖 04：位於倉匣前左緣）
    shapes.append(make_box(10.0, 26.0, 48.0, -76.0, 112.0, 32.0))
    shapes.append(make_box(34.0, 18.0, 10.0, -64.0, 112.0, 54.0))
    shapes.append(make_cyl_x(5.5, 22.0, -56.0, 112.0, 28.0))

    # 6. 下置推料缸 A 本體與前後固定座（對照實體圖 01/05：位於黑基板下方）
    shapes.append(make_cyl_y(16.0, 140.0, -96.0, 190.0, -20.0))
    shapes.append(make_box(42.0, 16.0, 42.0, -96.0, 115.0, -20.0))
    shapes.append(make_box(42.0, 16.0, 42.0, -96.0, 265.0, -20.0))

    # 7. 右側垂直升降模組 D 固定結構（對照實體圖 03_前視圖：雙鍍鉻光軸導柱 + 中央立柱 + 頂板 + 直流馬達）
    # 升降底座板
    shapes.append(make_box(96.0, 130.0, 16.0, LIFT_COLUMN_X, 0.0, -36.0))
    # 兩根平行鍍鉻圓形導柱（前後 Y = ±45 mm，高度至 Z = 325 mm）
    for gy in (-45.0, 45.0):
        shapes.append(make_cyl_z(11.0, 360.0, LIFT_COLUMN_X, gy, 148.0))
    # 頂部銀色鎖固頂板
    shapes.append(make_box(84.0, 126.0, 16.0, LIFT_COLUMN_X, 0.0, 330.0))
    # 中央支撐鋁柱（支撐馬達與凸輪軸承座）
    shapes.append(make_box(34.0, 42.0, 240.0, CAM_CENTER_X, 0.0, 82.0))
    # 直流減速馬達 M（對照實體圖 01/04：水平鎖在中央立柱後方，朝向藍色偏心凸輪）
    shapes.append(make_cyl_y(28.0, 86.0, CAM_CENTER_X, 68.0, CAM_CENTER_Z))
    shapes.append(make_cyl_y(10.0, 40.0, CAM_CENTER_X, 18.0, CAM_CENTER_Z))

    # 8. 三色警示燈塔金屬立柱（右後方 X = 290, Y = 220）
    shapes.append(make_cyl_z(20.0, 14.0, 290.0, 220.0, -37.0))
    shapes.append(make_cyl_z(7.0, 210.0, 290.0, 220.0, 75.0))
    shapes.append(make_cyl_z(19.0, 18.0, 290.0, 220.0, 186.0))

    return Part.makeCompound(shapes)


def build_base_black_plate_shape():
    """黑色電木主平台、左側端子台、左側氣源調理組(FRL)與電磁閥塊。"""
    shapes = []

    # 1. 黑色電木加工主底板（倉匣與定位治具底面，留出前方排料缺口）
    main_plate = make_box(236.0, 275.0, 12.0, -34.0, 92.0, 2.0)
    # 挖掉前方排料口缺口（X: -36~+36, Y: -46~+18）
    chute_cutout = make_box(72.0, 66.0, 20.0, 0.0, -14.0, 2.0)
    shapes.append(main_plate.cut(chute_cutout))

    # 2. 左側接線端子台（對照實體圖 01/05：黑基板左前側一排黑色端子排）
    shapes.append(make_box(38.0, 110.0, 22.0, -118.0, 22.0, 19.0))
    # 端子分隔片特徵
    for k in range(8):
        shapes.append(make_box(40.0, 3.0, 26.0, -118.0, -26.0 + k * 14.0, 21.0))

    # 3. 左後方氣源調理組 (FRL) 與 4 聯電磁閥組（對照實體圖 01/02）
    shapes.append(make_box(58.0, 120.0, 36.0, -210.0, 150.0, -26.0))
    for v in range(4):
        shapes.append(make_box(20.0, 56.0, 30.0, -238.0 + v * 22.0, 62.0, -29.0))
    shapes.append(make_cyl_z(18.0, 58.0, -215.0, 240.0, -14.0))

    return Part.makeCompound(shapes)


def build_chute_stainless_shape():
    """U 形折彎不鏽鋼出料斜坡（對照實體圖 03/05：光面不鏽鋼 U 槽 + 兩側外翻固定翼板）。"""
    chute_dy = CHUTE_START_Y - CHUTE_END_Y
    chute_dz = CHUTE_START_Z - CHUTE_END_Z
    chute_len = math.hypot(chute_dy, chute_dz)
    chute_mid_y = (CHUTE_START_Y + CHUTE_END_Y) * 0.5
    chute_mid_z = (CHUTE_START_Z + CHUTE_END_Z) * 0.5
    chute_angle_deg = math.degrees(math.atan2(chute_dz, chute_dy))
    inner_w = WP_WIDTH + 12.0  # 72 mm

    deck = make_box(inner_w + 8.0, chute_len, 4.0, 0, 0, 0)
    wall_l = make_box(4.0, chute_len, 26.0, -(inner_w * 0.5 + 2.0), 0, 13.0)
    wall_r = make_box(4.0, chute_len, 26.0, +(inner_w * 0.5 + 2.0), 0, 13.0)
    # 兩側外翻折耳（實體圖 05 上方特徵）
    flange_l = make_box(12.0, chute_len * 0.85, 4.0, -(inner_w * 0.5 + 8.0), 10.0, 25.0)
    flange_r = make_box(12.0, chute_len * 0.85, 4.0, +(inner_w * 0.5 + 8.0), 10.0, 25.0)
    stopper = make_box(inner_w + 8.0, 5.0, 24.0, 0, -chute_len * 0.5 - 1.0, 12.0)

    chute = Part.makeCompound([deck, wall_l, wall_r, flange_l, flange_r, stopper])
    chute.rotate(FreeCAD.Vector(0, 0, 0), FreeCAD.Vector(1, 0, 0), chute_angle_deg)
    chute.translate(FreeCAD.Vector(0, chute_mid_y, chute_mid_z))

    # 斜坡末端支撐腳
    leg = make_box(34.0, 18.0, 32.0, 0.0, CHUTE_END_Y + 20.0, -70.0)
    return Part.makeCompound([chute, leg])


def build_eccentric_cam_shape():
    """
    可動件：藍色大圓形偏心凸輪（對照實體圖 03_前視圖 與 05_前視圖）。
    以局部原點 (0, 0, 0) 對應馬達轉軸中心，實際組裝位於 (CAM_CENTER_X, CAM_CENTER_Y, CAM_CENTER_Z)。
    """
    # 偏心大圓盤（半徑 44 mm，中心偏離轉軸 Z+12 mm）
    cam_disc = make_cyl_y(44.0, 22.0, 0.0, -18.0, 12.0)
    # 軸心固定法蘭與兩個螺絲凹孔特徵
    hub = make_cyl_y(16.0, 28.0, 0.0, -18.0, 0.0)
    return cam_disc.fuse(hub)


def build_pusher_rod_shape():
    """可動件：推料缸 A 推料連桿與推塊（縮回原點，行程沿 -Y 移動 175 mm）。"""
    # 倉匣底部扁平推塊（伸入倉匣後牆下方缺口推動最底層工件）
    pusher_block = make_box(92.0, 16.0, 22.0, 0.0, MAG_Y + WP_WIDTH * 0.5 + 10.0, WP_CENTER_Z - 1.0)
    # 連接至下方氣缸桿的 L 形傳動臂
    bridge = make_box(112.0, 14.0, 14.0, -48.0, MAG_Y + WP_WIDTH * 0.5 + 24.0, WP_CENTER_Z - 1.0)
    drop_arm = make_box(16.0, 14.0, 48.0, -96.0, MAG_Y + WP_WIDTH * 0.5 + 24.0, 2.0)
    rod = make_cyl_y(8.0, 110.0, -96.0, MAG_Y + WP_WIDTH * 0.5 + 78.0, -20.0)
    return Part.makeCompound([pusher_block, bridge, drop_arm, rod])


def build_lift_bridge_red_shape():
    """
    可動件：紅色陽極鋁合金水平升降橫橋（對照實體圖 01/03）。
    局部原點 (0,0,0) 對應升降參考點 (0, 0, LIFT_TOP_Z=218 mm)，向下行程 110 mm。
    """
    # 紅色主橫橋板（橫跨左端迴轉缸 X=0 到右側雙光軸 X=210）
    bridge_plate = make_box(295.0, 74.0, 18.0, 118.0, 0.0, 0.0)
    # 兩組法蘭線性軸承套（套在右側雙光軸上）
    bushing_f = make_cyl_z(20.0, 38.0, LIFT_COLUMN_X, -45.0, 0.0)
    bushing_b = make_cyl_z(20.0, 38.0, LIFT_COLUMN_X, +45.0, 0.0)
    # 下方壓輪頂塊（與藍色偏心凸輪上緣接觸）
    cam_follower = make_box(36.0, 32.0, 14.0, CAM_CENTER_X, -18.0, -16.0)
    return Part.makeCompound([bridge_plate, bushing_f, bushing_b, cam_follower])


def build_rotary_cylinder_silver_shape():
    """
    固定於紅色升降橋左端上方的銀色雙活塞水平氣動迴轉缸 B（對照實體圖 01/02/03 貼有黃色「迴轉缸」標籤）。
    掛載於 liftGroup，局部原點 (0, 0, 0)。
    """
    # 長條形銀色雙缸體（沿 Y 軸水平配置於紅色橋架正上方）
    body = make_box(66.0, 148.0, 48.0, 0.0, 0.0, 34.0)
    # 前端兩根緩衝調整螺桿與六角螺母（實體圖 01/02 特徵）
    adj_l = make_cyl_y(5.5, 26.0, -16.0, -86.0, 34.0)
    adj_r = make_cyl_y(5.5, 26.0, +16.0, -86.0, 34.0)
    # 頂部氣管快插接頭
    fitting = make_cyl_z(7.0, 16.0, 0.0, 0.0, 64.0)
    return Part.makeCompound([body, adj_l, adj_r, fitting])


def build_rotary_head_red_shape():
    """
    可動件：迴轉缸軸套＋紅色陽極「階梯形雙吸盤橫臂」（對照實體圖 相對位置_01/02 與 05_前視圖！）。
    局部原點 (0,0,0) 對應迴轉軸心，繞 Z 軸旋轉 -90° / 0° / +90°。
    設計對齊：Three.js 吸盤底面在 local y = -0.70 (-70 mm)。
    - 後側 (+Y 對應 Three.js -Z)：加厚低段（長吸盤，伸入工件大方形深凹槽底面）
    - 前側 (-Y 對應 Three.js +Z)：薄段高側（短吸盤，吸取工件實心平面）
    """
    # 紅色陽極圓柱軸套（對照實體圖 05 貼有黃色標籤之紅圓柱）
    red_sleeve = make_cyl_z(15.0, 46.0, 0.0, 0.0, -26.0)
    # 上層紅色主橫臂（沿 Y 軸貫穿 -39 ~ +39 mm）
    upper_arm = make_box(24.0, 78.0, 12.0, 0.0, 0.0, -44.0)
    # 階梯加厚低段（+Y 側，對應低吸盤對準凹槽）
    low_step = make_box(24.0, 38.0, 16.0, 0.0, +20.0, -56.0)
    return Part.makeCompound([red_sleeve, upper_arm, low_step])


def build_suction_cups_black_shape():
    """
    可動件：長／短雙真空吸盤 C（鎖在紅色階梯橫臂上的兩個帶彈簧導桿與黑色橡膠吸盤杯）。
    掛載於 rotaryGroup，底面精準對應 local Z = -70 mm（接觸工件實心頂面）與 -82 mm（深入凹槽底面）。
    """
    shapes = []
    # 1. 高側短吸盤（位於 Y = -24 mm，對準工件實心面，底面 Z = -70 mm）
    shapes.append(make_cyl_z(8.0, 10.0, 0.0, -24.0, -35.0))   # 頂部固定螺母
    shapes.append(make_cyl_z(5.5, 22.0, 0.0, -24.0, -56.0))   # 彈簧緩衝桿
    shapes.append(Part.makeCone(13.0, 6.0, 8.0, FreeCAD.Vector(0, -24.0, -70.0), FreeCAD.Vector(0, 0, 1)))

    # 2. 低側長吸盤（位於 Y = +24 mm，深入工件方形凹槽底面，底面 Z = -82 mm）
    shapes.append(make_cyl_z(8.0, 10.0, 0.0, +24.0, -35.0))   # 頂部固定螺母
    shapes.append(make_cyl_z(5.5, 22.0, 0.0, +24.0, -68.0))   # 彈簧緩衝桿
    shapes.append(Part.makeCone(13.0, 6.0, 8.0, FreeCAD.Vector(0, +24.0, -82.0), FreeCAD.Vector(0, 0, 1)))

    return Part.makeCompound(shapes)


def build_workpiece_shape():
    """
    可動件：完全依據實體照片 `01.實體圖_工件_02_料件(鋁).png` 與 `03_料件(塑).png` 建立的方形工件！
    尺寸：105 mm (X) × 60 mm (Y) × 30 mm (Z)，中心在局部原點 (0, 0, 0)。
    - 左半側 (X < 0)：大型方形圓角深凹槽（四周留 6 mm 邊框，槽深 16 mm）
    - 右半側 (X > 0)：實心平面，中央帶有 Ø9 mm 定位圓孔特徵
    """
    body = make_box(WP_LENGTH, WP_WIDTH, WP_HEIGHT, 0.0, 0.0, 0.0)

    # 左半側大方形深凹槽（X: -46.5 ~ -3.5 -> 寬 43 mm；Y: -24 ~ +24 -> 長 48 mm；深 16 mm）
    pocket_dx = 43.0
    pocket_dy = 48.0
    pocket_dz = 17.0
    pocket_cx = -WP_LENGTH * 0.5 + 6.0 + pocket_dx * 0.5  # -25.0 mm
    pocket = make_box(pocket_dx, pocket_dy, pocket_dz, pocket_cx, 0.0, WP_HEIGHT * 0.5 - pocket_dz * 0.5 + 1.0)
    # 凹槽四角圓角（以四個邊做導圓角，若邊篩選失敗則保持俐落方槽）
    try:
        vertical_edges = [
            e for e in pocket.Edges
            if abs(e.Vertexes[0].X - e.Vertexes[1].X) < 1e-4 and abs(e.Vertexes[0].Y - e.Vertexes[1].Y) < 1e-4
        ]
        if vertical_edges:
            pocket = pocket.makeFillet(5.0, vertical_edges)
    except Exception:
        pass

    # 右半側實心面中央 Ø9 mm 小圓孔（實體圖 02/03 明顯特徵）
    hole_cx = +WP_LENGTH * 0.5 - 26.0  # +26.5 mm
    hole = make_cyl_z(4.5, 10.0, hole_cx, 0.0, WP_HEIGHT * 0.5 - 4.0)

    return body.cut(pocket).cut(hole)


def export_step_and_stl(shape, step_path, stl_path, linear_deflection=0.45, gui_objects=None):
    if HAS_GUI and ImportGui is not None and gui_objects:
        ImportGui.export(gui_objects, step_path)
    else:
        shape.exportStep(step_path)
    mesh = MeshPart.meshFromShape(
        Shape=shape,
        LinearDeflection=linear_deflection,
        AngularDeflection=0.35,
        Relative=False
    )
    mesh.write(stl_path)


def export_web_stl(shape, stl_path, linear_deflection=0.55):
    mesh = MeshPart.meshFromShape(
        Shape=shape,
        LinearDeflection=linear_deflection,
        AngularDeflection=0.38,
        Relative=False
    )
    mesh.write(stl_path)


def add_part_feature(doc, name, shape, placement=None, color=None, transparency=0):
    obj = doc.addObject("Part::Feature", name)
    obj.Shape = shape
    if placement is not None:
        obj.Placement = placement
    vo = getattr(obj, "ViewObject", None)
    if vo is not None:
        if color is not None:
            r, g, b = float(color[0]), float(color[1]), float(color[2])
            try:
                vo.ShapeColor = (r, g, b)
            except Exception:
                pass
            if hasattr(vo, "ShapeAppearance"):
                try:
                    mat = FreeCAD.Material()
                    mat.DiffuseColor = (r, g, b, 0.0)
                    vo.ShapeAppearance = (mat,)
                except Exception:
                    pass
        if transparency > 0 and hasattr(vo, "Transparency"):
            try:
                vo.Transparency = int(transparency)
            except Exception:
                pass
    return obj


def main():
    repo_root = resolve_repo_root()
    out_root = os.path.join(repo_root, "cad", "freecad", "output")
    epson_dir = os.path.join(out_root, "epson_rc70")
    web3d_models_dir = os.path.join(repo_root, "Fx3uMonitor", "Web3D", "models")

    os.makedirs(out_root, exist_ok=True)
    os.makedirs(epson_dir, exist_ok=True)
    os.makedirs(web3d_models_dir, exist_ok=True)

    print("[FreeCAD] 依據 3D 參考實體圖重建高擬真 3D 實體模型...")

    base_alu = build_base_aluminum_shape()
    base_black = build_base_black_plate_shape()
    chute_ss = build_chute_stainless_shape()
    cam_blue = build_eccentric_cam_shape()
    pusher_rod = build_pusher_rod_shape()
    lift_bridge_red = build_lift_bridge_red_shape()
    rotary_cyl_silver = build_rotary_cylinder_silver_shape()
    rotary_head_red = build_rotary_head_red_shape()
    suction_cups_black = build_suction_cups_black_shape()
    workpiece = build_workpiece_shape()

    # 1. 建立 FreeCAD 完整多色組裝檔 (.FCStd)
    doc = FreeCAD.newDocument("Mech03_DigitalTwin_Real")

    # 額外補上燈塔三色燈罩（綠/黃/紅）與斜坡末端透明集料盒，使 3D 實體配色更完整逼真
    lamp_green_shape = make_cyl_z(18.0, 24.0, 290.0, 220.0, 208.0)
    lamp_yellow_shape = make_cyl_z(18.0, 24.0, 290.0, 220.0, 234.0)
    lamp_red_shape = make_cyl_z(18.0, 24.0, 290.0, 220.0, 260.0)
    bin_outer = make_box(130.0, 140.0, 72.0, 0.0, CHUTE_END_Y - 58.0, -96.0)
    bin_inner = make_box(122.0, 132.0, 68.0, 0.0, CHUTE_END_Y - 58.0, -92.0)
    catch_bin_shape = bin_outer.cut(bin_inner)
    catch_sponge_shape = make_box(118.0, 128.0, 12.0, 0.0, CHUTE_END_Y - 58.0, -124.0)

    obj_base_alu = add_part_feature(doc, "Base_Aluminum_Frame", base_alu, color=(0.78, 0.82, 0.87))
    obj_base_black = add_part_feature(doc, "Base_Black_Bakelite_And_FRL", base_black, color=(0.12, 0.14, 0.18))
    obj_chute = add_part_feature(doc, "Chute_Stainless_Steel", chute_ss, color=(0.88, 0.91, 0.95))
    obj_lamp_g = add_part_feature(doc, "Tower_Lamp_Green", lamp_green_shape, color=(0.13, 0.77, 0.37))
    obj_lamp_y = add_part_feature(doc, "Tower_Lamp_Yellow", lamp_yellow_shape, color=(0.96, 0.72, 0.08))
    obj_lamp_r = add_part_feature(doc, "Tower_Lamp_Red", lamp_red_shape, color=(0.92, 0.20, 0.20))
    obj_bin = add_part_feature(doc, "Catch_Bin_Clear", catch_bin_shape, color=(0.80, 0.90, 0.96), transparency=65)
    obj_sponge = add_part_feature(doc, "Catch_Bin_Sponge", catch_sponge_shape, color=(0.96, 0.85, 0.35))

    obj_cam = add_part_feature(
        doc, "Eccentric_Cam_Blue", cam_blue,
        placement=FreeCAD.Placement(FreeCAD.Vector(CAM_CENTER_X, CAM_CENTER_Y, CAM_CENTER_Z), FreeCAD.Rotation()),
        color=(0.10, 0.36, 0.90)
    )
    obj_pusher = add_part_feature(doc, "Pusher_Rod_A", pusher_rod, color=(0.48, 0.56, 0.66))
    obj_lift_red = add_part_feature(
        doc, "Lift_Bridge_Red_D", lift_bridge_red,
        placement=FreeCAD.Placement(FreeCAD.Vector(0, 0, LIFT_TOP_Z), FreeCAD.Rotation()),
        color=(0.84, 0.14, 0.16)
    )
    obj_rot_cyl = add_part_feature(
        doc, "Rotary_Cylinder_Silver_B", rotary_cyl_silver,
        placement=FreeCAD.Placement(FreeCAD.Vector(0, 0, LIFT_TOP_Z), FreeCAD.Rotation()),
        color=(0.84, 0.87, 0.91)
    )
    obj_rot_red = add_part_feature(
        doc, "Rotary_StepArm_Red_C", rotary_head_red,
        placement=FreeCAD.Placement(FreeCAD.Vector(0, 0, LIFT_TOP_Z), FreeCAD.Rotation()),
        color=(0.88, 0.12, 0.15)
    )
    obj_cups = add_part_feature(
        doc, "Suction_Cups_Black_C", suction_cups_black,
        placement=FreeCAD.Placement(FreeCAD.Vector(0, 0, LIFT_TOP_Z), FreeCAD.Rotation()),
        color=(0.14, 0.16, 0.20)
    )
    obj_wp_silver = add_part_feature(
        doc, "Workpiece_Aluminum_Silver", workpiece,
        placement=FreeCAD.Placement(FreeCAD.Vector(0, MAG_Y, WP_CENTER_Z), FreeCAD.Rotation()),
        color=(0.82, 0.86, 0.90)
    )
    obj_wp_yellow = add_part_feature(
        doc, "Workpiece_Plastic_Yellow", workpiece,
        placement=FreeCAD.Placement(
            FreeCAD.Vector(0, MAG_Y, WP_CENTER_Z + WP_HEIGHT + 2.5),
            FreeCAD.Rotation(FreeCAD.Vector(0, 0, 1), 180)
        ),
        color=(0.98, 0.78, 0.08)
    )

    doc.recompute()
    fcstd_path = os.path.join(out_root, "mech03_assembly.FCStd")
    doc.saveAs(fcstd_path)
    print(f"[FreeCAD] 已儲存全彩色組裝檔：{fcstd_path} (GUI={HAS_GUI})")

    # 2. 匯出 Epson RC+ 7.0 專用「彩色 STEP (AP214)」+ STL（依固定件與可動軸拆分）
    # 建立局部原點對齊的暫存彩色物件，確保各可動件 STEP 皆保留完整顏色與局部原點 (0,0,0)
    export_doc = FreeCAD.newDocument("Mech03_ColorExportTemp")
    ex_base = [
        add_part_feature(export_doc, "BaseAlu", base_alu, color=(0.78, 0.82, 0.87)),
        add_part_feature(export_doc, "BaseBlack", base_black, color=(0.12, 0.14, 0.18)),
        add_part_feature(export_doc, "ChuteSS", chute_ss, color=(0.88, 0.91, 0.95)),
        add_part_feature(export_doc, "LampG", lamp_green_shape, color=(0.13, 0.77, 0.37)),
        add_part_feature(export_doc, "LampY", lamp_yellow_shape, color=(0.96, 0.72, 0.08)),
        add_part_feature(export_doc, "LampR", lamp_red_shape, color=(0.92, 0.20, 0.20)),
        add_part_feature(export_doc, "CatchBin", catch_bin_shape, color=(0.80, 0.90, 0.96)),
        add_part_feature(export_doc, "CatchSponge", catch_sponge_shape, color=(0.96, 0.85, 0.35)),
    ]
    ex_pusher = [add_part_feature(export_doc, "PusherRod", pusher_rod, color=(0.48, 0.56, 0.66))]
    ex_lift = [
        add_part_feature(export_doc, "LiftBridgeRed", lift_bridge_red, color=(0.84, 0.14, 0.16)),
        add_part_feature(export_doc, "RotaryCylSilver", rotary_cyl_silver, color=(0.84, 0.87, 0.91)),
    ]
    ex_rotary = [
        add_part_feature(export_doc, "RotaryArmRed", rotary_head_red, color=(0.88, 0.12, 0.15)),
        add_part_feature(export_doc, "SuctionCupsBlack", suction_cups_black, color=(0.14, 0.16, 0.20)),
    ]
    ex_wp_silver = [add_part_feature(export_doc, "WorkpieceSilver", workpiece, color=(0.82, 0.86, 0.90))]
    ex_wp_yellow = [add_part_feature(export_doc, "WorkpieceYellow", workpiece, color=(0.98, 0.78, 0.08))]
    ex_cam = [add_part_feature(export_doc, "EccentricCamBlue", cam_blue, color=(0.10, 0.36, 0.90))]
    export_doc.recompute()

    base_combined = Part.makeCompound([base_alu, base_black, chute_ss, lamp_green_shape, lamp_yellow_shape, lamp_red_shape])
    lift_combined = Part.makeCompound([lift_bridge_red, rotary_cyl_silver])
    rotary_combined = Part.makeCompound([rotary_head_red, suction_cups_black])

    epson_exports = [
        ("01_base_frame_and_chute", base_combined, ex_base),
        ("02_pusher_rod", pusher_rod, ex_pusher),
        ("03_lift_carriage", lift_combined, ex_lift),
        ("04_rotary_vacuum_head", rotary_combined, ex_rotary),
        ("05_workpiece_notched", workpiece, ex_wp_silver),
        ("05b_workpiece_yellow", workpiece, ex_wp_yellow),
        ("06_eccentric_cam", cam_blue, ex_cam),
    ]
    for name, shp, gui_objs in epson_exports:
        export_step_and_stl(
            shp,
            os.path.join(epson_dir, f"{name}.step"),
            os.path.join(epson_dir, f"{name}.stl"),
            gui_objects=gui_objs
        )
        print(f"[Epson RC+ 7.0] 已匯出彩色 STEP / STL：{name}")

    # 整機全彩色組裝檔（直接匯出 doc 內所有已定位彩色零件）
    all_assembly_objs = [
        obj_base_alu, obj_base_black, obj_chute,
        obj_lamp_g, obj_lamp_y, obj_lamp_r, obj_bin, obj_sponge,
        obj_cam, obj_pusher, obj_lift_red, obj_rot_cyl,
        obj_rot_red, obj_cups, obj_wp_silver, obj_wp_yellow
    ]
    cam_placed = cam_blue.copy()
    cam_placed.translate(FreeCAD.Vector(CAM_CENTER_X, CAM_CENTER_Y, CAM_CENTER_Z))
    lift_placed = lift_combined.copy()
    lift_placed.translate(FreeCAD.Vector(0, 0, LIFT_TOP_Z))
    rotary_placed = rotary_combined.copy()
    rotary_placed.translate(FreeCAD.Vector(0, 0, LIFT_TOP_Z))
    wp_placed = workpiece.copy()
    wp_placed.translate(FreeCAD.Vector(0, MAG_Y, WP_CENTER_Z))

    full_asm = Part.makeCompound([base_combined, cam_placed, pusher_rod, lift_placed, rotary_placed, wp_placed])
    export_step_and_stl(
        full_asm,
        os.path.join(epson_dir, "mech03_full_assembly.step"),
        os.path.join(epson_dir, "mech03_full_assembly.stl"),
        linear_deflection=0.6,
        gui_objects=all_assembly_objs
    )
    FreeCAD.closeDocument(export_doc.Name)

    # 3. 匯出多色分件 STL 至 Web3D/models 供數位孿生高擬真渲染與虛實同動
    web_exports = {
        "base_aluminum.stl": base_alu,
        "base_black.stl": base_black,
        "chute_stainless.stl": chute_ss,
        "cam_blue.stl": cam_blue,
        "pusher_rod.stl": pusher_rod,
        "lift_bridge_red.stl": lift_bridge_red,
        "rotary_cyl_silver.stl": rotary_cyl_silver,
        "rotary_head_red.stl": rotary_head_red,
        "suction_cups_black.stl": suction_cups_black,
        "workpiece.stl": workpiece,
    }
    for filename, shp in web_exports.items():
        export_web_stl(shp, os.path.join(web3d_models_dir, filename))

    manifest = {
        "generator": "FreeCAD 26.3 (Real Reference Rebuild)",
        "cadUnits": "mm",
        "threeJsScale": 0.01,
        "threeJsRotationXRad": -math.pi / 2.0,
        "camCenterMm": [CAM_CENTER_X, CAM_CENTER_Y, CAM_CENTER_Z],
        "epsonRc70Compatible": True,
        "parts": {k.replace(".stl", ""): f"models/{k}" for k in web_exports}
    }
    with open(os.path.join(web3d_models_dir, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)

    FreeCAD.closeDocument(doc.Name)
    print("[FreeCAD] 重繪建模與全部匯出完成！")
    if HAS_GUI and os.environ.get("FREECAD_AUTO_EXIT") == "1":
        os._exit(0)


if __name__ in ("__main__", "build_mech03_cad"):
    main()
