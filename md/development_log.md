# 開發過程紀錄 (Development Log)

- **日期**：2026-12-10
- **專案名稱**：三菱 PLC FX3U 機台監控系統 (`Fx3uMonitor`)
- **需求來源**：[Step1.機丙機台監控_FX3U.txt](../需求/Step1.機丙機台監控_FX3U.txt)

---

## 1. 環境檢查與需求確認
- 本機環境：Windows / .NET SDK `10.0.401` / MSBuild `18.9.11` (Visual Studio 2026) / `Microsoft.WindowsDesktop.App 10.0.12`。
- 使用者設計偏好確認：
  1. UI 框架：**Windows Forms (WinForms)**
  2. 連線與讀取模式：**COM Port 選擇 + 自動定時輪詢 (預設 200ms) + 內建模擬器模式**
- 協定核對結果：
  - 讀取 Y0~Y17 (`02 30 30 30 41 30 30 32 03 36 36`) 與 X0~X17 (`02 30 30 30 38 30 30 32 03 35 44`) 皆符合標準 FX 程式口協定。
  - 強制 Y0~Y17 ON/OFF 共 32 條指令之位址與 Checksum 皆符合標準演算法 (`0500h`~`050Fh` 低位元組在前)。
  - 註記需求檔第 30 行文字筆誤：`0x5 (0101₂)` 應對應 `X4` 與 `X6`（非 `X7`），程式以標準位元權重實作。

---

## 2. 專案建立與實作步驟

### Step 1：建立解決方案與專案架構
- 建立 `Fx3uMonitor.slnx`、`Fx3uMonitor` (`net10.0-windows` WinForms) 與 `Fx3uMonitor.Tests` (`net10.0-windows` xUnit)。
- 安裝 NuGet 套件 `System.IO.Ports` (`11.0.1`) 至 `Fx3uMonitor`，並設定測試專案參考。

### Step 2：實作 FX3U 協定與獨立通訊類別
- `Fx3uMonitor/Plc/Fx3uProtocol.cs`：實作讀取 X/Y 指令常數、強制 Y 指令組裝、Checksum 計算、8-byte 回應封包解析（含 Checksum 驗證與八進位點位名稱轉換）。
- `Fx3uMonitor/Plc/IFx3uPlcClient.cs`：定義統一通訊介面。
- `Fx3uMonitor/Plc/Fx3uSerialClient.cs`：獨立 SerialPort 通訊類別，參數鎖定 `9600, 7, Even, 1`，以 `SemaphoreSlim` 防止讀寫競爭，支援 STX 框線對齊與 ACK/NAK 檢查。
- `Fx3uMonitor/Plc/Fx3uSimulatorClient.cs`：內建模擬器，支援 Y 接點強制輸出與手動模擬 X 接點輸入，並輸出完全一致的 TX/RX Hex 封包紀錄。

### Step 3：實作 WinForms 指示燈與主監控介面
- `Fx3uMonitor/Controls/IndicatorLamp.cs`：自訂工業風圓形指示燈元件，ON 亮綠燈帶柔和光暈、OFF 呈暗灰熄滅。
- `Fx3uMonitor/MainForm.Designer.cs` & `MainForm.cs`：
  - 頂部連線列：實體 PLC / 模擬器模式切換、COM Port 選擇與重新整理、參數提示、連線/斷線、自動輪詢與間隔調整、單次讀取。
  - 輸入監控區：16 顆指示燈 (`X0~X7`, `X10~X17`)，模擬模式下可點擊燈號切換模擬輸入。
  - 輸出監控與控制區：16 顆指示燈 + 16 顆按鈕 (`Y0~Y7`, `Y10~Y17`)，按下時依據目前記錄的 Y 狀態反相送出強制指令並立即回讀同步。
  - 底部通訊紀錄區：顯示 TX/RX Hex 封包與系統訊息，支援切換是否顯示高頻輪詢封包。

### Step 4：單元測試與建置驗證
- 撰寫 `Fx3uMonitor.Tests/Fx3uProtocolTests.cs`，涵蓋 39 項測試案例（包含全部 32 筆 Y 強制指令逐位元組比對、讀取指令比對、`5584` 回應解析、錯誤封包例外處理、模擬器測試）。
- 首次建置發現 `MainForm.Designer.cs` 出現 1 筆 `CS8669` 警告，已於檔頭補上 `#nullable enable` 修正。
- 最終驗證結果：
  - `dotnet build Fx3uMonitor.slnx`：**建置成功（0 個警告、0 個錯誤）**
  - `dotnet test Fx3uMonitor.slnx --no-build`：**通過 39 / 失敗 0 / 總計 39（耗時 398 ms）**
