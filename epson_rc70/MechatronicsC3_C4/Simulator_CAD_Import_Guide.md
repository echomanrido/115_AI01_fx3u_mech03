# Epson RC+ 7.0 機丙第三題 (MechatronicsC3_C4) 3D 環境與 C# 數位孿生連動指南

本專案已建立於：
- **Epson RC+ 7.0 專案路徑**：`C:\EpsonRC70\projects\MechatronicsC3_C4\MechatronicsC3_C4.sprj`
- **3D 模擬器虛擬控制器路徑**：`C:\EpsonRC70\Simulator\MechatronicsC3_C4\`（含預建好的彩色 3D 環境 `SimObjects.dat`）
- **FreeCAD 全彩色 STEP 模型**：`C:\EpsonRC70\projects\MechatronicsC3_C4\CAD\`

## 一、在 Epson RC+ 7.0 開啟專案並啟動 3D 環境
1. 開啟 **Epson RC+ 7.0**。
2. 點選 **專案 (Project) → 開啟 (Open)**，選擇 `C:\EpsonRC70\projects\MechatronicsC3_C4\MechatronicsC3_C4.sprj`。
3. 右上角連線選擇虛擬控制器 **`MechatronicsC3_C4`**（或 `C4 Sample`）。
4. 按 `F7` 編譯專案，再點選工具列 **模擬器 (Simulator)** 開啟 3D 環境：
   - 可直接看到 **Epson C4 手臂**、正前方的 **機丙第三題全彩色工作站（含入料倉、藍色偏心凸輪、紅色升降橋、不鏽鋼斜坡、三色燈塔）**，以及右側 **4 槽供料盤（2 黃塑膠、2 銀金屬）**。
   - 如需於模擬器手動再匯入高精度 FreeCAD STEP 檔，點選 **CAD → 匯入**，選擇 `CAD\mech03_full_assembly.step` 放置於 `(0, 260, 54)`（單位 mm）。

## 二、抓取工件並與 C# 數位孿生連線續動
1. 在 Epson RC+ 7.0 開啟 **執行視窗 (Run Window, F5)**，選擇 **`main`** 按 **開始 (Start)**（啟動 TCP/IP Server `127.0.0.1:2001`）。
2. 開啟 C# 主程式 **`Fx3uMonitor`**，切至 **`Epson RC+ 7.0 (C4 入料)`** 分頁，點選 **`連線 Epson RC+ 7.0`**。
3. 勾選 **`入料完成後自動啟動 C# / 3D 數位孿生繼續加工`**，接著點選任一抓取按鈕：
   - `YELLOW_LEFT`（黃色塑膠，凹槽朝左）
   - `YELLOW_RIGHT`（黃色塑膠，凹槽朝右）
   - `SILVER_LEFT`（銀色金屬，凹槽朝左）
   - `SILVER_RIGHT`（銀色金屬，凹槽朝右）
   - `ALL`（依序抓取 4 顆投入入料倉）
4. C4 手臂在 Epson 3D 模擬器將工件投入機丙三入料倉後，會回傳 `DONE:<TYPE>`；C# 收到後立即：
   - 在 **3D 數位孿生入料槽** 生成對應材質與凹槽方向的工件；
   - 自動觸發 **C# PLC 自動流程** 與 **Web3D 數位孿生** 繼續執行推料、方向判別、迴轉 ±90°、吸取與排料！
