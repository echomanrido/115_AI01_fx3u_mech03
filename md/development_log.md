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

---

## 3. Step 2：機丙第三題自動控制流程實作（2026-12-10）

### 需求對齊 (`/grill-me` 三輪訪談)
- 採 **C# 主控狀態機**（讀 `X0~X17`，差異同步強制寫入 `Y0~Y17`），並以雙頁籤保留 Step 1 手動 I/O 監控。
- 同時支援實體面板 (`X13~X17`) 與軟體控制面板；維持簡單模擬器（手動點擊 X 燈號測試）。
- 確認硬體邏輯：`X10=ON -> +90° (Y3)`、`X10=OFF -> -90° (Y4)`、`0° 排料 -> Y3+Y4 同啟 (Y2 無功能)`；吸盤為雙線圈保持閥；排料採上位直接放氣；調機模式每步 `#` 暫停；復歸採安全防撞順序（`d0 → a0 → 若有料先轉 0° 放氣 → 黃燈 0.5s 閃爍滿 3 秒`）。

### 實作檔案
- `Fx3uMonitor/Automation/Mech03IoMap.cs`：機丙第三題 X/Y 點位索引與中文標籤常數。
- `Fx3uMonitor/Automation/Mech03Types.cs`：控制來源、模式列舉、狀態機步序、`PanelInputs`（含實體 X13~X17 解析）與 `Mech03Snapshot`。
- `Fx3uMonitor/Automation/Mech03Controller.cs`：純 C# 狀態機控制核心（急停最高優先權、防撞復歸、黃燈 0.5s 閃爍滿 3 秒、單一/連續 4 件/調機 `#` 步進）。
- `Fx3uMonitor/Controls/IndicatorLamp.cs`：新增 `OnColor` 屬性（附 `DesignerSerializationVisibility.Visible`），支援紅/黃/綠三色指示燈。
- `Fx3uMonitor/MainForm.Designer.cs` & `MainForm.cs`：整合雙頁籤介面（手動監控 + 機丙第三題自動控制）、軟體面板、狀態看板、步序高亮清單、快速感測器列與 `SyncDesiredYOutputsAsync` 差異輸出同步。
- `Fx3uMonitor.Tests/Mech03ControllerTests.cs`：新增 7 組完整狀態機單元測試。

### 驗證結果
- 修正 `WFO1000` (`OnColor` 序列化標註) 與進入復歸/工作狀態同週期立即輸出優化。
- `dotnet build Fx3uMonitor.slnx`：**0 個警告、0 個錯誤**。
- `dotnet test Fx3uMonitor.slnx`：**通過 46 / 失敗 0 / 總計 46（耗時 51 ms）**。

---

## 4. 新增獨立「動作流程監控視窗」與復歸診斷增強（2026-12-10）
- 強化 `Mech03Controller.HandleHoming` 步驟 2 狀態訊息，直接顯示即時讀到的 `X0 / X1 / X6 / X5` 感測器數值以利現場排錯。
- 新增 `Fx3uMonitor/WorkflowMonitorForm.cs`：
  - 獨立非強制回應視窗，可由主畫面頂部「動作流程視窗」按鈕開啟。
  - 以 2×2 四區塊同時條列 **復歸模式 (H0~H6)**、**單一循環 (S0~S8)**、**連續循環 (C0~C8)**、**指定功能/調機模式 (T0~T8)** 全部步驟。
  - 頂部即時橫幅與對應區塊即時以 `▶`（執行中藍底）、`⏸`（調機 `#` 暫停橘底）、`✓`（已完成綠字）、`⚠`（急停紅底）明確指出目前所在步驟。
- 驗證：`dotnet build Fx3uMonitor.slnx` 0 警告、0 錯誤；`dotnet test Fx3uMonitor.slnx` 46/46 全數通過。

---

## 5. Step 3：3D 數位孿生系統（C# 本機伺服器 + Three.js 前端）（2026-12-10）

### 系統設計與分工實作
- **C# 本機伺服器與 WinForms 整合**：
  - 新增 `Fx3uMonitor/DigitalTwin/DigitalTwinStateDto.cs`：定義前後端共用之 15 欄位 camelCase JSON DTO（確保 `x`/`y` 固定 16 點，`pickDirectionPlus90` 保留 `null` 輸出）。
  - 新增 `Fx3uMonitor/DigitalTwin/DigitalTwinServer.cs`：採用 .NET 內建 `HttpListener` + `WebSockets`（零額外 NuGet），預設監聽 `http://localhost:5088/`，提供 Web3D 靜態檔案（含目錄穿越防護與正確 Content-Type）、`GET /api/state`（含 CORS 標頭）與 `GET /ws`（連線立即推送初始狀態、`BroadcastState` 廣播並自動清理斷線客戶端）。
  - 更新 `Fx3uMonitor/Fx3uMonitor.csproj`：設定 `Web3D\**` `CopyToOutputDirectory=PreserveNewest`。
  - 更新 `Fx3uMonitor/MainForm.Designer.cs` 與 `MainForm.cs`：頂部控制列新增「3D 數位孿生」按鈕（點擊啟動伺服器並開啟瀏覽器，含埠號衝突容錯提示）；於輪詢、斷線、手動切換 Y、自動控制與推料測試時即時廣播狀態；關閉視窗安全停止並 Dispose 伺服器。
- **Three.js 3D 數位孿生前端 (`Fx3uMonitor/Web3D/`)**：
  - 新增 `index.html`、`style.css`、`mech03_scene.js`、`app.js`，載入 Three.js `0.170.0` (ES Module + OrbitControls)。
  - 完整建構鋁擠型機台、4 件堆疊倉匣與凹槽特徵料件、推料氣壓缸 A、方向感測器 `s1` 雷射光束特效、垂直升降模組 D、迴轉缸 B (`-90°/0°/+90°`)、真空吸盤 C（附著搬運與出料斜坡統一凹槽朝後排列）與三色警示燈塔 (`RL/YL/GL`)。
  - 支援 **虛實同動 (Live Sync)**（WebSocket 自動重連 + `/api/state` 降級輪詢）與 **單純模擬 (Standalone Simulation)**（獨立 SFC 引擎：復歸 23→25→1、單一/連續 4 件/調機 `#1/#2` 步進/急停 EMS 與手動單動 Jog）。
- **驗證與文件**：
  - 新增 `Fx3uMonitor.Tests/DigitalTwinServerTests.cs`（5 項單元測試：建構子驗證、啟動停止冪等性、`/api/state` 15 欄位 camelCase Schema 與 CORS、靜態資源 Content-Type 與 404、多客戶端 WebSocket 初始推送／廣播／斷線清理，皆使用動態空閒埠避免與 5088 衝突）。
  - 新增說明文件 [step3_3d_twin.md](step3_3d_twin.md)。

### 驗證結果
- 前後端協定核對：C# `DigitalTwinStateDto` 與前端 `app.js` 之 15 個 camelCase 欄位、`x`/`y` 16 點索引、以及 `/`, `/api/state`, `/ws` 路由 100% 一致；靜態資源參照完整無缺。
- JavaScript 語法檢查：`node --check Fx3uMonitor/Web3D/mech03_scene.js` 與 `app.js` 皆通過（0 錯誤）。
- 建置與單元測試（註：`bin\Debug\net10.0-windows\Fx3uMonitor.exe` 由執行中程式鎖定，改以 Release 組態完整驗證）：
  - `dotnet build Fx3uMonitor.slnx -c Release`：**0 個警告、0 個錯誤**（`Web3D/` 已正確複製至輸出目錄）。
  - `dotnet test Fx3uMonitor.slnx -c Release --no-build`：**通過 51 / 失敗 0 / 總計 51（耗時 577 ms）**。

---

## 6. 第一階段後續擴充：總覽主頁、C#/JS 程式碼即時反白、拖拉縮放與模擬速度調整（2026-12-13）

### 需求與對談摘要
1. 新增 `README.md` 與專案總覽主網頁 `index.html`，將原本的 `vibe_coding_journey.html` 與 `vibe_coding_full_archive.html` 改名為 `md/stage1_journey.html` 與 `md/stage1_full_archive.html`（第一階段），並建立雙向導覽連結。
2. 實作「**程式執行時，source code 執行哪一行要反白（含 C# 與 JavaScript）**」：
   - 新增 `Fx3uMonitor/SourceCodeTraceForm.cs`（含 `SourceCodeMapper` 動態行號解析與 C#/JS 雙語言切換）及 `MainForm` 頂部「程式碼追蹤」按鈕。
   - 更新 `Fx3uMonitor.csproj` 將 `Automation\Mech03Controller.cs` 複製至輸出目錄 `SourceCode\`。
   - 更新 `DigitalTwinServer.cs` 新增 `GET /api/source?lang=cs|js` API 端點。
   - 更新 `Web3D/index.html`、`style.css`、`app.js` 新增浮動 `</> 程式碼追蹤` 面板（支援 JS 與 C# 切換、自動捲動與高亮 `▶` 反白）。
3. 依使用者回饋與截圖優化：
   - 修正 `BuildJavaScriptStepLineMap` 與 `buildFallbackJsMap` 誤命中字串表第 983 行的問題，改用行首精確前綴比對。
   - Web3D `#source-drawer` 新增**標題列拖拉移動、右下角把手拖曳放大縮小、一鍵最大化/還原 (`⤢`)**。
   - `Fx3uSimulatorClient.cs` 新增 `SimulationSpeed` 倍率 (`0.2x ~ 3.0x`)、`MainForm` 新增 `模擬速度(x)` 控制項、`Web3D` 速度滑桿擴充至 `0.2x ~ 3.0x` 並新增 `0.25x / 0.5x / 1x / 2x / 3x` 快捷鍵。
4. 將最新實測截圖複製為 `md/images/result_step3_source_trace.jpg`，並整理至 `md/stage1_journey.html` 畫廊與階段三擴充紀錄卡片。

### 驗證結果
- `node --check Fx3uMonitor\Web3D\app.js`：**0 錯誤**。
- `dotnet build Fx3uMonitor.slnx -c Release`：**0 個警告、0 個錯誤**。
- `dotnet test Fx3uMonitor.slnx -c Release --no-build`：**通過 51 / 失敗 0 / 總計 51**。
