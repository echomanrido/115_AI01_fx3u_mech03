# 115_AI01_fx3u_mech03 — 三菱 PLC FX3U 機台監控、機丙第三題自動控制與 Three.js 3D 數位孿生

本專案使用 **C# (.NET 10 / Windows Forms / Visual Studio 2026)** 與 **Three.js**，透過 AI Vibe Coding 流程從零建置連接真實 **三菱 PLC FX3U** 的機台監控系統、**機電整合丙級第三題（方形料件方向判別與排列機構）**自動控制狀態機，以及支援 **虛實同動／單純模擬** 雙模式的 **3D 數位孿生**。

---

## 🌐 專案入口與各階段網頁

- **線上展示網站（GitHub Pages）**：https://echomanrido.github.io/115_AI01_fx3u_mech03/
- **本機入口**：直接以瀏覽器開啟根目錄主頁 **[index.html](index.html)**，即可統一導覽各個開發階段的網頁與文件。

| 階段 | 狀態 | 簡介簡報版（含流程圖、Prompt、Debug 技巧與截圖） | 100% 完整對話與 CoT 檔案庫 |
| --- | --- | --- | --- |
| **第一階段**：FX3U 監控 → 機丙第三題自動控制 → 3D 數位孿生 | ✔ 已完成 | [md/stage1_journey.html](md/stage1_journey.html)（[線上版](https://echomanrido.github.io/115_AI01_fx3u_mech03/md/stage1_journey.html)） | [md/stage1_full_archive.html](md/stage1_full_archive.html)（[線上版](https://echomanrido.github.io/115_AI01_fx3u_mech03/md/stage1_full_archive.html)） |
| **第二階段**：預留擴充 | ⏳ 待新增 | — | — |
| **第三階段**：預留擴充 | ⏳ 待新增 | — | — |

---

## ✨ 核心功能亮點

1. **獨立三菱 FX3U Serial Port 通訊類別 (`Fx3uSerialClient`)**
   - 固定序列埠參數：`9600 bps, 7 Data Bits, Even Parity, 1 Stop Bit`
   - 支援讀取 `X0~X17` / `Y0~Y17`（32 點綠燈顯示）、16 點 `Y0~Y17` 強制 ON/OFF 切換、`SemaphoreSlim` 讀寫互斥鎖與 TX/RX Hex 封包紀錄。
2. **機電整合丙級第三題自動控制 (`Mech03Controller`)**
   - **對齊官方 SFC 動作流程圖**：完整實作工作模式步序 **`1 ~ 13`**（含 `4 / 4'` 方向分支與 **`5#` / `10#` 調機暫停點**）及急停復歸步序 **`22 ~ 25`**。
   - **高速脈波偵測**：推料期間以 15ms 極速輪詢捕捉 `s1 (X10)` 計數器 `k`（`k=2` 凹槽在左 → `-90°`；`k=1` 凹槽在右 → `+90°`）。
   - **獨立視覺化工具**：內建 **官方 SFC 動作流程圖即時反白視窗**（附一鍵複製毫秒級動作 Log）與 **「推料開口專測」** 按鈕。
   - **虛擬機台物理回饋模擬器 (`Fx3uSimulatorClient`)**：無實體 PLC 亦可自動模擬氣缸、馬達、極限開關、真空開關與 `X10` 脈波，完整跑完自動流程。
3. **Three.js 3D 數位孿生 (`Fx3uMonitor/Web3D/`)**
   - 內建本機 HTTP + WebSocket 伺服器 (`http://localhost:5088/`)。
   - **雙模式運作**：支援與 C# 程式／實體 PLC 即時同步的 **「虛實同動 (Live)」**，以及免連線即可獨立運轉的 **「單純模擬 (Sim)」**。
   - **依實體機台照 1:1 建模**：包含銀色金屬料／黃色塑膠料凹槽工件、U 型鋁合金定位治具、端子台、不鏽鋼出料斜坡與 **紅色階梯形「一高一低」雙吸盤旋轉頭**。

---

## 📂 專案目錄結構

```text
115_AI01_fx3u_mech03/
├── index.html                        # 專案總覽主網頁（串接各階段網頁）
├── README.md                         # 本專案說明文件
├── Fx3uMonitor.slnx                  # Visual Studio 2026 / .NET 10 解決方案
├── Fx3uMonitor/                      # WinForms 主專案 (net10.0-windows)
│   ├── Plc/                          # FX3U 協定、SerialPort 通訊與物理模擬器
│   ├── Automation/                   # 機丙第三題 I/O 定義與 SFC 狀態機核心
│   ├── DigitalTwin/                  # 本機 HTTP / WebSocket 數位孿生伺服器
│   ├── Controls/                     # 三色圓形指示燈元件 (IndicatorLamp)
│   ├── Web3D/                        # Three.js 3D 數位孿生前端 (HTML/CSS/JS)
│   ├── MainForm.cs                   # 主畫面邏輯（手動監控 + 自動控制 + 專測）
│   └── WorkflowMonitorForm.cs        # 官方 SFC 動作流程圖即時反白視窗
├── Fx3uMonitor.Tests/                # xUnit 單元測試專案 (51 項測試)
├── md/                               # 過程紀錄、規格文件、第一階段網頁與實機截圖
│   ├── stage1_journey.html           # 第一階段簡介簡報版
│   ├── stage1_full_archive.html      # 第一階段 100% 完整對話與 CoT 檔案庫
│   ├── implementation_plan.md        # Step 1 實作計畫
│   ├── step2_spec.md                 # Step 2 規格與狀態機設計
│   ├── step3_3d_twin.md              # Step 3 3D 數位孿生架構與 WebSocket 協定
│   ├── development_log.md            # 開發與實機除錯歷程
│   ├── walkthrough.md                # 完工導覽
│   └── images/                       # 實機執行結果與 Debug 工具截圖
└── 需求/                             # Step 1 ~ Step 3 原始需求規格檔
```

---

## 🚀 建置、測試與啟動

### 環境需求
- Windows 10 / 11
- [.NET 10 SDK](https://dotnet.microsoft.com/)（支援 `net10.0-windows`）或 Visual Studio 2026

### 常用指令

```powershell
# 1. 建置解決方案 (Release)
dotnet build Fx3uMonitor.slnx -c Release

# 2. 執行全部單元測試 (共 51 項：協定 39 + 狀態機 7 + 數位孿生伺服器 5)
dotnet test Fx3uMonitor.slnx -c Release --no-build

# 3. 啟動 WinForms 主程式
dotnet run --project Fx3uMonitor\Fx3uMonitor.csproj
```

### 不接實體 PLC 快速體驗（模擬器＋3D 聯動）
1. 啟動 `Fx3uMonitor` 後，頂部選擇 **「模擬器模式 (無硬體測試)」** → 點擊 **「連線」**。
2. 點擊頂部 **「動作流程視窗」**（SFC 即時反白）與 **「3D 數位孿生」**（瀏覽器開啟 `http://localhost:5088/`）。
3. 切換至 **「機丙第三題自動控制 (Step 2)」** 頁籤，點擊 **「啟動自動控制」** → 依序操作復歸與工作模式，即可看到三方同步運作。
