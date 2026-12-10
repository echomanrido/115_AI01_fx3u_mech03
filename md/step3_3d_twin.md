# Step 3：3D 數位孿生系統（機電整合丙級第三題）

本文件說明 **Step 3：機電整合丙級第三題（方形料件方向判別與排列機構）3D 數位孿生系統** 的整體架構、前後端 JSON 通訊協定、3D 機構模型與雙模式操作方式。

---

## 1. 系統架構概覽

系統採 **「C# WinForms 本機伺服器 + Three.js 瀏覽器 3D 數位孿生前端」** 混合架構，不依賴任何第三方 .NET 套件，直接透過 .NET 內建 `System.Net.HttpListener` 與 `System.Net.WebSockets` 提供本機網頁與即時狀態推播：

```text
┌──────────────────────────────────────────────────────────┐
│  Fx3uMonitor (C# WinForms, net10.0-windows)              │
│  ├─ MainForm.cs                                          │
│  │   ├─ FX3U PLC 通訊 (實體 COM / 模擬器)                │
│  │   ├─ Mech03Controller (機丙第三題 SFC 狀態機)          │
│  │   └─ 「3D 數位孿生」按鈕 → 啟動伺服器並開啟瀏覽器      │
│  └─ DigitalTwin/                                         │
│      ├─ DigitalTwinStateDto.cs (15 欄位 camelCase DTO)   │
│      └─ DigitalTwinServer.cs (http://localhost:5088/)    │
│          ├─ GET / , /index.html , /style.css , /*.js     │
│          ├─ GET /api/state (REST JSON + CORS)            │
│          └─ GET /ws (WebSocket 即時推播)                  │
└──────────────────────────┬───────────────────────────────┘
                           │ HTTP / WebSocket (JSON)
                           ▼
┌──────────────────────────────────────────────────────────┐
│  Web3D 前端 (Three.js 0.170.0 ES Module + OrbitControls) │
│  ├─ index.html       双模式切換、視角預設、HUD、控制台     │
│  ├─ style.css        深色工業風玻璃擬態 HUD 樣式          │
│  ├─ mech03_scene.js  3D 鋁擠型機台與 7 大機構物理視覺化   │
│  └─ app.js           虛實同動 (Live) + 單純模擬 (Sim)     │
└──────────────────────────────────────────────────────────┘
```

### 相關檔案清單
| 檔案路徑 | 職責 |
| --- | --- |
| `Fx3uMonitor/DigitalTwin/DigitalTwinStateDto.cs` | 前後端共用的 15 欄位 camelCase 狀態 DTO，確保 `x`/`y` 陣列長度固定為 16 |
| `Fx3uMonitor/DigitalTwin/DigitalTwinServer.cs` | 內建 HTTP 靜態資源伺服器、`/api/state` REST 端點與 `/ws` WebSocket 廣播伺服器 |
| `Fx3uMonitor/Fx3uMonitor.csproj` | 設定 `Web3D\**` 自動複製到輸出目錄 (`CopyToOutputDirectory=PreserveNewest`) |
| `Fx3uMonitor/MainForm.Designer.cs` / `MainForm.cs` | 頂部新增「3D 數位孿生」按鈕、管理伺服器生命週期與即時狀態廣播 |
| `Fx3uMonitor/Web3D/index.html` | 3D 數位孿生網頁結構、Three.js Import Map、HUD 與模擬控制台 |
| `Fx3uMonitor/Web3D/style.css` | 工業深色玻璃擬態樣式、X/Y LED 燈號與可收合側邊面板 |
| `Fx3uMonitor/Web3D/mech03_scene.js` | Three.js 3D 場景、燈光、攝影機視角與機丙第三題機構模型 |
| `Fx3uMonitor/Web3D/app.js` | `LiveSyncClient`（WS + HTTP 降級輪詢）與 `StandaloneSimulator`（離線 SFC 引擎） |
| `Fx3uMonitor.Tests/DigitalTwinServerTests.cs` | 伺服器啟動、靜態檔案、`/api/state` Schema 與 `/ws` 廣播單元測試 |

---

## 2. 本機伺服器路由與 JSON 通訊協定

預設監聽位址：`http://localhost:5088/`（若埠號被佔用會顯示友善提示，不影響主程式運作）。

### 2.1 HTTP / WebSocket 路由
| 路由 | 方法 | 說明 | Content-Type / 標頭 |
| --- | --- | --- | --- |
| `/` 或 `/index.html` | GET / HEAD | 3D 數位孿生主頁面 | `text/html; charset=utf-8` |
| `/style.css` | GET / HEAD | HUD 與控制列樣式表 | `text/css; charset=utf-8` |
| `/app.js`, `/mech03_scene.js` | GET / HEAD | ES Module 主程式與 3D 場景模組 | `application/javascript; charset=utf-8` |
| `/api/state` | GET / OPTIONS | 取得最新一筆機台狀態 JSON（亦作為 WS 斷線時的降級輪詢端點） | `application/json; charset=utf-8`<br>`Access-Control-Allow-Origin: *` |
| `/ws` | GET (Upgrade) | WebSocket 即時推播通道；連線成功即立刻回傳最新狀態，後續由 `BroadcastState()` 即時推送 | WebSocket Text Frame (UTF-8 JSON) |

> 靜態資源目錄會優先讀取 `AppContext.BaseDirectory/Web3D`，若在開發環境下找不到則自動向上回退尋找專案目錄下的 `Fx3uMonitor/Web3D`，並內建路徑穿越（Path Traversal）防護。

### 2.2 狀態 JSON Schema（camelCase，共 15 欄位）
```json
{
  "timestamp": "2026-12-10T15:00:00.0000000+08:00",
  "connected": true,
  "connectionInfo": "COM3 (9600,7,E,1)",
  "autoControlEnabled": true,
  "x": [false, true, true, false, false, false, true, false, false, false, false, true, false, false, false, true],
  "y": [false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, true],
  "sfcStepCode": "1",
  "stateName": "步序 1 [N] 系統初始／待機燈亮／運轉燈滅",
  "statusMessage": "機械原點就緒",
  "workSubMode": "單一循環",
  "completedCycles": 0,
  "targetCycles": 1,
  "directionPulseK": 0,
  "pickDirectionPlus90": null,
  "isAtOrigin": true
}
```

| 欄位名稱 | 型別 | 說明 |
| --- | --- | --- |
| `timestamp` | `string` | ISO-8601 時間戳記 |
| `connected` | `bool` | PLC 是否已連線（實體或內建模擬器） |
| `connectionInfo` | `string` | 連線描述文字 |
| `autoControlEnabled` | `bool` | 機丙第三題自動控制是否啟用 |
| `x` | `bool[16]` | 輸入接點 `X0~X7` (0~7)、`X10~X17` (8~15) |
| `y` | `bool[16]` | 輸出接點 `Y0~Y7` (0~7)、`Y10~Y17` (8~15) |
| `sfcStepCode` | `string` | SFC 步序代碼（`IDLE`/`INIT`/`1`~`13`/`4'`/`5#`/`10#`/`22`~`25`） |
| `stateName` | `string` | 目前狀態名稱 |
| `statusMessage` | `string` | 即時狀態與診斷說明 |
| `workSubMode` | `string` | 作業模式（單一循環 / 連續循環 / 指定功能調機） |
| `completedCycles` | `int` | 已完成件數 |
| `targetCycles` | `int` | 目標循環件數（1 或 4） |
| `directionPulseK` | `int` | 方向感測器 `s1` (`X10`) 累積脈波數 (`k=2` 凹槽在左 / `k=1` 凹槽在右) |
| `pickDirectionPlus90` | `bool \| null` | 判別結果：`true` (+90° 凹槽在右)、`false` (-90° 凹槽在左)、`null` 尚未判別 |
| `isAtOrigin` | `bool` | 是否位於機械原點 (`a0 & d0 & !ps1`) |

---

## 3. 3D 機台機構與視覺化項目

`Fx3uMonitor/Web3D/mech03_scene.js` 完整建立機電整合丙級第三題的 3D 工業機台：
1. **鋁擠型框架與工作台**：棚燈、陰影、OrbitControls 自由旋轉縮放，頂部提供「主視角／俯視／感測器特寫／排料區／重置」5 組視角快捷按鈕。
2. **堆疊倉匣與方形料件**：最多可堆疊 4 件，料件具備明顯凹槽缺口特徵（鋁件凹槽在左 / 塑件凹槽在右）。
3. **推料氣壓缸 A (`Y0`)**：平滑伸出/縮回，附前後端點感測 LED (`X0 a1` / `X1 a0`)。
4. **方向感測器 `s1` (`X10`)**：位於推料通道側邊，料件通過時觸發雷射光束與感應亮燈。
5. **垂直升降模組 D (`Y7`)**：直流馬達與偏心凸輪帶動滑座升降，附上下端點指示 (`X6 d0` / `X7 d1`)。
6. **迴轉缸 B (`Y3 +90°`, `Y4 -90°`, `Y3+Y4=0°`)**：平滑旋轉至 `-90°`、`0°`、`+90°`，附端點指示 (`X2 b0` / `X3 b1` / `X4 b2`)。
7. **真空吸盤 C (`Y5` 吸 / `Y6` 放 / `X5 ps1`)**：吸取時料件附著於吸盤跟隨升降旋轉；放氣時沿出料斜坡滑落至排料區，達成「凹槽統一朝後」整齊排列。
8. **三色警示燈塔**：`RL` 紅燈 (`Y15`)、`YL` 黃燈 (`Y16`)、`GL` 綠燈 (`Y17`) 真實發光。

---

## 4. 操作說明

### 模式一：虛實同動模式 (Live Sync)
1. 啟動 `Fx3uMonitor.exe`，點擊頂部工具列的 **「3D 數位孿生」** 按鈕。
2. 程式會自動啟動 `http://localhost:5088/` 伺服器並以系統預設瀏覽器開啟 3D 頁面，頁面透過 `http://` 開啟時會自動進入 **虛實同動 (Live)** 模式並連線 `ws://localhost:5088/ws`。
3. 在 WinForms 連線實體 FX3U PLC 或使用內建模擬器操作自動/手動控制時，3D 機台與左側 SFC/IO HUD 會即時同步動作。
4. 若 WebSocket 短暫中斷，前端會自動降級為每 250ms 輪詢 `/api/state` 並於背景每 2.5 秒自動重連 WebSocket。

### 模式二：單純模擬模式 (Standalone Simulation)
- 不需連線實體 PLC（即使未啟動 C# 主程式也可切換或獨立使用），於頂部工具列切換至 **「單純模擬 (Sim)」**：
  - **倉匣入料**：可指定加入「凹槽在左 (鋁)」、「凹槽在右 (塑)」、「隨機補滿 4 件」或「清空排料區」。
  - **SFC 自動控制**：支援 **復歸 (`23→25→1`，含 0.5s 黃燈閃爍 3 秒)**、**單一循環**、**連續循環 (4 件)**、**調機步進 (`5#`/`10#` 暫停並按 `▶ 調機繼續 (ST)` 推進)**、**緊急停止 (EMS 步序 22)** 與模擬倍速調整 (`0.5x ~ 2.5x`)。
  - **手動單動測試 (Jog)**：可單獨控制推料缸 A、迴轉缸 B (`-90°/0°/+90°`)、升降模組 D (`d0/d1`) 與真空吸盤 C (`C+/C-`)。
