# Epson RC+ 7.0 3D 實體匯入指南（機電整合丙級第三題）

本資料夾內所有 3D CAD 檔案皆由 **FreeCAD 26.3** 依統一工程單位（**mm**、**Z-up 右手座標系**）參數化建模並自動匯出，可直接匯入 **Epson RC+ 7.0 Simulator (3D View)** 與 **CAD to Point**，同時與本專案之 **Web3D 數位孿生** 100% 座標對齊。

---

## 1. 檔案清單與可動軸向對照

| 檔案名稱（同時提供 `.step` 與 `.stl`） | 類型 | 局部原點 / 基準位置 (mm) | Epson RC+ 7.0 可動軸向與行程 |
|---|---|---|---|
| `mech03_full_assembly.step` / `.stl` | 整機靜態組裝 | `(0, 0, 0)` | 固定背景機台（快速測試用） |
| `01_base_frame_and_chute.step` / `.stl` | 固定件 | `(0, 0, 0)` | 底座、倉匣、導軌、感測器座、排料滑道、燈塔立柱 |
| `02_pusher_rod.step` / `.stl` | 可動件（推料缸 A） | `(0, 0, 0)`（縮回原點） | 沿 **-Y 軸** 平移 **0 → -175 mm**（Y0 推料伸出） |
| `03_lift_carriage.step` / `.stl` | 可動件（升降模組 D） | 放置於 `(0, 0, 218)` | 沿 **Z 軸** 平移 **218 → 108 mm**（行程 110 mm） |
| `04_rotary_vacuum_head.step` / `.stl` | 可動件（紅色階梯雙吸盤臂 + 長/短黑吸盤 C） | 掛載於升降模組 `(0, 0, 218)` | 繞 **Z 軸** 旋轉 **-90° / 0° / +90°**（Y3 / Y4） |
| `05_workpiece_notched.step` / `.stl` | 可動件（大圓角方形深凹槽＋Ø9 圓孔工件） | 局部中心 `(0, 0, 0)` | 尺寸 `105 × 60 × 30 mm`；入料倉底層中心 `(0, 175, 23)` |
| `06_eccentric_cam.step` / `.stl` | 可動件（藍色大圓形偏心凸輪） | 放置於 `(162, 0, 152)` | 繞 **Y 軸** 連續旋轉（由直流減速馬達 M / Y7 驅動） |

> **建議格式**：在 Epson RC+ 7.0 中，優先匯入 **`.step`**（保留精確 B-Rep 實體面，支援 CAD to Point 精準取點）；若需較快渲染效能，可使用同名的 **`.stl`**。

---

## 2. 匯入 Epson RC+ 7.0 3D Simulator 步驟

1. 開啟 **Epson RC+ 7.0**，建立或開啟含虛擬控制器 (Virtual Controller) 的專案。
2. 點選上方工具列 **Tools → Simulator** 開啟 3D 模擬視窗。
3. 在左側 **Layout Objects** 樹狀清單中：
   - **快速整機匯入**：於 `Objects` 點右鍵 → **Add CAD Object...** → 選擇 `mech03_full_assembly.step`，Scale 保持 `1.0`（單位 `mm`）。
   - **數位孿生可動分件匯入**：
     1. 先以 `Add CAD Object...` 匯入 `01_base_frame_and_chute.step`，位置設為 `(0, 0, 0)`。
     2. 匯入 `02_pusher_rod.step`，位置設為 `(0, 0, 0)`（可透過 SPEL+ `SimSet` 或 I/O 綁定沿 `-Y` 移動 `175 mm`）。
     3. 匯入 `03_lift_carriage.step`，位置設為 `(0, 0, 218)`。
     4. 匯入 `04_rotary_vacuum_head.step`，設為 `03_lift_carriage` 的子物件，相對位置 `(0, 0, 0)`。
     5. 匯入 `05_workpiece_notched.step` 作為模擬工件，可複製多份分別設定銀色（金屬）與黃色（塑膠），堆疊於倉匣 `(0, 175, 23)`、`(0, 175, 55.5)`。
4. 確認座標系方向：FreeCAD 預設 **Z 軸向上**，與 Epson RC+ 7.0 World 座標一致，匯入後無需額外翻轉。

---

## 3. 修改模型並重新產生

如需調整機構尺寸，請直接編輯 `cad/freecad/build_mech03_cad.py` 頂端參數，再執行：

```powershell
& "C:\Program Files\FreeCAD 26.3\bin\freecadcmd.exe" "cad\freecad\build_mech03_cad.py"
```

腳本將自動重新產生 `.FCStd`、Epson RC+ 7.0 專用 `.step` / `.stl` 與 Web3D 數位孿生 `.stl` 模型。
