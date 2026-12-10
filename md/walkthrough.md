# 三菱 PLC FX3U 機台監控與機丙第三題自動控制系統 — 完工導覽 (Walkthrough)

## 完成項目總覽

已使用 **C# (.NET 10 / Windows Forms / Visual Studio 2026)** 完成 **Step 1（FX3U 序列埠監控）** 與 **Step 2（機丙第三題自動控制狀態機）**，並完成自動化單元測試驗證：

| 模組 | 實作檔案 | 說明 |
| --- | --- | --- |
| 獨立 Serial Port 通訊類別 | [Fx3uSerialClient.cs](../Fx3uMonitor/Plc/Fx3uSerialClient.cs) | `9600, 7, Even, 1`，STX 對齊、ACK/NAK 檢查與 `SemaphoreSlim` 讀寫互斥 |
| FX3U 協定編解碼 | [Fx3uProtocol.cs](../Fx3uMonitor/Plc/Fx3uProtocol.cs) | 讀取 X/Y 指令、32 筆 Y 強制 ON/OFF 指令、Checksum 與 16 點解析 |
| 內建模擬器 | [Fx3uSimulatorClient.cs](../Fx3uMonitor/Plc/Fx3uSimulatorClient.cs) | 無硬體測試通道，點擊 X 燈號即可模擬外部感測器切換 |
| 機丙第三題 I/O 與狀態機核心 | [Mech03IoMap.cs](../Fx3uMonitor/Automation/Mech03IoMap.cs)、[Mech03Types.cs](../Fx3uMonitor/Automation/Mech03Types.cs)、[Mech03Controller.cs](../Fx3uMonitor/Automation/Mech03Controller.cs) | 完整實作復歸防撞（黃燈 0.5s 閃爍滿 3 秒）、單一循環、連續 4 件（運轉中切換無效）、調機 `#` 步進與急停 (EMS) 保護 |
| 三色圓形指示燈元件 | [IndicatorLamp.cs](../Fx3uMonitor/Controls/IndicatorLamp.cs) | 支援綠/紅/黃三色，呈現 X/Y 狀態與 RL/YL/GL 面板燈 |
| 雙頁籤 WinForms 主介面 | [MainForm.cs](../Fx3uMonitor/MainForm.cs)、[MainForm.Designer.cs](../Fx3uMonitor/MainForm.Designer.cs) | 頁籤 1：手動 I/O 監控；頁籤 2：機丙第三題自動控制、實體/軟體面板、步序追蹤與差異輸出同步 |
| 自動化單元測試 | [Fx3uProtocolTests.cs](../Fx3uMonitor.Tests/Fx3uProtocolTests.cs)、[Mech03ControllerTests.cs](../Fx3uMonitor.Tests/Mech03ControllerTests.cs) | 共 **46 項**測試（協定 39 項 + 狀態機 7 項） |

---

## 驗證結果

- **建置驗證** (`dotnet build Fx3uMonitor.slnx`)：**建置成功，0 個警告，0 個錯誤**。
- **單元測試** (`dotnet test Fx3uMonitor.slnx`)：**46 項全數通過（失敗 0、略過 0，耗時 51 ms）**。
  - Step 1 協定：讀取 X/Y、32 筆強制 Y 指令、回傳封包 `5584` 解析、異常 Checksum 防護、模擬器一致性。
  - Step 2 狀態機：防撞復歸（含吸盤有料件先轉 0° 排料與黃燈 0.5s 閃爍滿 3 秒）、單一循環 (`X10=ON` 走 `+90°` / `X10=OFF` 走 `-90°`、`0°` 由 `Y3+Y4` 同啟)、連續循環滿 4 件且運轉中切換無效、調機 `#` 每步暫停、急停全斷電與解除後強制復歸、實體面板 `X13~X17` 解析。

---

## 操作指南

### 1. 模擬器模式快速測試機丙第三題流程
1. 啟動程式，選擇 **「模擬器模式 (無硬體測試)」** 並點擊 **「連線」**。
2. 切換至 **「機丙第三題自動控制 (Step 2)」** 頁籤，點擊 **「啟動自動控制」**（預設使用軟體控制面板）。
3. 點擊下方感測器燈號模擬原點：`X1 a0 推料後` = ON、`X6 d0 升降上` = ON（`X5 ps1 真空` 保持 OFF）。
4. 確認 `COS1` 在「復歸模式」，點擊 **「ST / RST」** → 觀察 `YL 黃燈` 以 0.5 秒閃爍滿 3 秒後自動切入待機狀態（`GL 綠燈` 亮）。
5. 將 `COS1` 切至「工作模式」，選擇「單一循環 / 連續循環 / 調機」，點擊 **「ST / RST」** 開始運轉，並依狀態提示點擊對應感測器 (`X0 → X10 → X3/X4 → X7 → X5 → X6+X1 → X2 → X5 OFF`) 即可完整驗證每一步動作！

### 2. 連接實體三菱 PLC FX3U
1. 接上 FX3U 程式口通訊線，選擇 **「實體 PLC (Serial Port)」** 與對應 COM Port（固定 `9600, 7, Even, 1`）後點擊「連線」。
2. 若使用實體機台按鈕面板，請在 Step 2 頁籤選擇 **「實體控制面板 (X13~X17)」**，點擊「啟動自動控制」即可由機台實體開關操作全流程。
