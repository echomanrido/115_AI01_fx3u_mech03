# 三菱 PLC FX3U 機台監控介面 — 完工導覽 (Walkthrough)

## 完成項目總覽

已使用 **C# (.NET 10 / Windows Forms / Visual Studio 2026)** 完成三菱 PLC FX3U 機台監控介面與自動化單元測試，所有需求項目皆已實作並驗證通過：

| 需求項目 | 實作檔案 | 說明 |
| --- | --- | --- |
| 獨立 Serial Port 通訊類別 (`9600, 7, Even, 1`) | [Fx3uSerialClient.cs](../Fx3uMonitor/Plc/Fx3uSerialClient.cs) | 封裝序列埠連線、逾時控制、STX 對齊、ACK/NAK 驗證與 `SemaphoreSlim` 執行緒同步 |
| FX3U 協定封包編解碼 | [Fx3uProtocol.cs](../Fx3uMonitor/Plc/Fx3uProtocol.cs) | 讀取 X/Y 指令、32 筆 Y 強制 ON/OFF 指令、Checksum 計算與 4 碼 ASCII Hex 位元解析 |
| 內建模擬器模式 | [Fx3uSimulatorClient.cs](../Fx3uMonitor/Plc/Fx3uSimulatorClient.cs) | 無實體 PLC 時可測試所有 Y 強制按鈕、點擊模擬 X 感測器輸入並觀察標準 Hex 封包 |
| 32 點狀態指示燈 (X0~X17, Y0~Y17) | [IndicatorLamp.cs](../Fx3uMonitor/Controls/IndicatorLamp.cs) | 自訂圓形指示燈元件，ON 亮綠燈、OFF 熄滅 |
| 16 點 Y 強制反相按鈕與自動輪詢介面 | [MainForm.cs](../Fx3uMonitor/MainForm.cs) | 依畫面目前讀取到的 Y 狀態自動決定送出 ON 或 OFF 指令，並立即回讀同步 |
| 協定與模擬器單元測試 | [Fx3uProtocolTests.cs](../Fx3uMonitor.Tests/Fx3uProtocolTests.cs) | 39 項測試案例，逐位元組驗證需求文件所有指令與回應解析 |

---

## 驗證結果

- **建置驗證** (`dotnet build Fx3uMonitor.slnx`)：
  - 結果：**建置成功，0 個警告，0 個錯誤**。
- **單元測試** (`dotnet test Fx3uMonitor.slnx --no-build`)：
  - 結果：**39 項測試全數通過（失敗 0，略過 0）**。
  - 涵蓋項目：
    - 讀取 `Y0~Y17` 與 `X0~X17` 指令位元組比對
    - 全部 **32 組** `Y0~Y17` 強制 ON/OFF 指令逐位元組比對
    - 回傳封包 `5584` 解碼驗證（`0, 2, 4, 6, 12, 17` 為 ON）
    - Checksum 與 STX/ETX 異常封包防護測試
    - 16 點來回編解碼 Round-Trip 與模擬器狀態同步測試

---

## 操作指南

### 1. 使用 Visual Studio 2026 開啟或指令列啟動
- 直接以 Visual Studio 2026 開啟 [Fx3uMonitor.slnx](../Fx3uMonitor.slnx) 並按 `F5` 執行。
- 或於專案目錄執行：
  ```powershell
  dotnet run --project Fx3uMonitor\Fx3uMonitor.csproj
  ```

### 2. 無實體 PLC 測試（模擬器模式）
1. 在主畫面上方選擇 **「模擬器模式 (無硬體測試)」**，點擊 **「連線」**。
2. 點擊下方任意 **Y0~Y17 按鈕**：目前 OFF 時會送出 ON 指令並點亮綠燈，再按一次則送出 OFF 指令並熄滅。
3. 直接點擊上方任意 **X0~X17 指示燈**，可模擬外部輸入訊號 ON/OFF 變化。
4. 可勾選「顯示輪詢詳細封包」觀察完整 TX/RX Hex 封包內容。

### 3. 連接實體三菱 PLC FX3U
1. 接上 FX3U 程式口通訊線（USB 轉 RS-422 / RS-232）。
2. 選擇 **「實體 PLC (Serial Port)」**，點擊 **「重新整理」** 後選擇對應的 **COM Port**（通訊參數已鎖定為 `9600, 7, Even, 1`）。
3. 點擊 **「連線」**，程式將立即讀取並依設定間隔（預設 `200 ms`）自動輪詢更新 32 顆 X/Y 燈號，並可點擊 16 顆按鈕強制控制 Y0~Y17。
