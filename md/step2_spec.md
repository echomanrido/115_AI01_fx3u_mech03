# Step 2 規格與設計決策 — 機丙第三題自動控制流程

依據 [Step2.機丙_第三題_動作流程.txt](../需求/Step2.機丙_第三題_動作流程.txt) 與三輪 `/grill-me` 訪談共識整理。

## 1. 系統定位
- **C# 作為主控制器**：週期讀取 PLC `X0~X17`、`Y0~Y17`，由 `Mech03Controller` 運算狀態機並以**差異同步**方式僅強制寫入變動的 `Y` 接點。
- **保留 Step 1 手動監控**：以雙頁籤區隔，自動控制啟用時鎖定手動 Y 按鈕以防誤觸。
- **雙控制來源**：支援「實體控制面板 (`X13~X17`)」與「軟體控制面板」。

## 2. 確認後之硬體 I/O 對應與邏輯
- **迴轉缸與料件方向**：
  - `X10 (s1) = ON` → 轉至 `+90°`（`Y3=ON, Y4=OFF`，等待 `X3 b1=ON`）
  - `X10 (s1) = OFF` → 轉至 `-90°`（`Y3=OFF, Y4=ON`，等待 `X4 b2=ON`）
  - 轉至 `0°` 排料位置 → **`Y3=ON` 且 `Y4=ON` 同時啟動**（等待 `X2 b0=ON`），`Y2` 無功能
- **真空吸盤**：雙線圈保持型電磁閥（`Y5 C+` 吸、`Y6 C-` 放），急停時 `Y0~Y7` 全斷電，吸盤自然保持不掉落。
- **控制面板**：`X13` (OFF=復歸 / ON=工作)、`X14` (ON=調機)、`X15` (ON=連續)、`X14&X15 皆 OFF` (單一循環)、`X16` (ST/RST 上升緣)、`X17` (EMS NC：ON=正常 / OFF=急停)。

## 3. 狀態機流程圖

```mermaid
stateDiagram-v2
    [*] --> Uninitialized
    Uninitialized --> Homing_LiftUp : COS1=復歸 + ST/RST
    Homing_LiftUp --> Homing_RetractPusher : X6(d0)=ON
    Homing_RetractPusher --> Homing_RotateToZero : X1(a0)=ON 且 X5(ps1)=ON
    Homing_RetractPusher --> Homing_WaitMinDuration : X1(a0)=ON 且 X5=OFF
    Homing_RotateToZero --> Homing_ReleasePart : X2(b0)=ON
    Homing_ReleasePart --> Homing_WaitMinDuration : X5=OFF + 0.5s
    Homing_WaitMinDuration --> Standby : 原點成立且滿 3 秒 (YL閃爍結束, GL亮)

    Standby --> Work_S1_PushOut : COS1=工作 + ST/RST (RL亮, GL滅)
    Work_S1_PushOut --> Work_S2_RotateToPick : X0(a1)=ON (#)
    Work_S2_RotateToPick --> Work_S3_LiftDown : X3(b1) 或 X4(b2)=ON (#)
    Work_S3_LiftDown --> Work_S4_VacuumPick : X7(d1)=ON (#)
    Work_S4_VacuumPick --> Work_S5_LiftUpAndRetract : X5(ps1)=ON (#)
    Work_S5_LiftUpAndRetract --> Work_S6_RotateToZero : X6(d0) 且 X1(a0)=ON (#)
    Work_S6_RotateToZero --> Work_S7_ReleasePart : X2(b0)=ON (#)
    Work_S7_ReleasePart --> Work_S1_PushOut : 連續循環且未滿 4 件
    Work_S7_ReleasePart --> Standby : 單一/調機完成 或 連續滿 4 件

    EmergencyStop --> Uninitialized : 解除 EMS (強制須重新復歸)
```
