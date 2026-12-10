# 三菱 PLC FX3U 機台監控介面 — 實作計畫 (Implementation Plan)

## 目標說明 (Goal Description)

使用 **C# (.NET 10 / Windows Forms / Visual Studio 2026)** 建立連接真實 **三菱 PLC FX3U** 的機台監控桌面應用程式，依據 [Step1.機丙機台監控_FX3U.txt](../需求/Step1.機丙機台監控_FX3U.txt)。

主要功能：
1. **獨立 FX3U Serial Port 通訊類別 (`Fx3uSerialClient`)**：序列埠參數固定 `9600 bps, 7 Data Bits, Even Parity, 1 Stop Bit`，並透過 `Fx3uProtocol` 實作封包組裝、Checksum 驗證與位元解析。
2. **32 點狀態監控燈號**：顯示 `X0~X7`、`X10~X17`、`Y0~Y7`、`Y10~Y17` 共 32 個接點狀態（ON 亮綠燈、OFF 熄滅）。
3. **16 點 Y 接點強制輸出控制**：按下按鈕時依據目前畫面上讀取到的 Y 狀態決定送出 ON（目前 OFF）或 OFF（目前 ON）指令。
4. **連線與測試支援**：支援 COM Port 選擇、自動定時輪詢（預設 200ms），以及內建**模擬器模式**（無實體 PLC 亦可完整測試）。

## 系統架構

```mermaid
flowchart TD
    UI["MainForm (WinForms UI)"]
    Timer["自動輪詢計時器 (預設 200ms)"]
    Interface["IFx3uPlcClient (通訊介面)"]
    Serial["Fx3uSerialClient (9600, 7, Even, 1)"]
    Sim["Fx3uSimulatorClient (模擬器模式)"]
    Proto["Fx3uProtocol (封包編解碼與 Checksum)"]

    Timer --> UI
    UI --> Interface
    Interface --> Serial
    Interface --> Sim
    Serial --> Proto
    Sim --> Proto
```

## 檢閱備註
- 需求檔第 30 行「ASCII 5 表示 X4:ON 和 X7:ON」屬文件筆誤，依標準二進位 `0x5 = 0101₂` 為 **X4:ON 與 X6:ON**，程式採標準位元對應。
- 透過 `SemaphoreSlim(1, 1)` 保護序列埠讀寫，避免自動輪詢與按鈕強制指令互相衝突。
