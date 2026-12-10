namespace Fx3uMonitor.Automation;

/// <summary>
/// 控制面板訊號來源。
/// </summary>
public enum ControlSourceMode
{
    HardwarePanel,
    SoftwarePanel
}

/// <summary>
/// COS1 主模式選擇。
/// </summary>
public enum MainMode
{
    Homing,
    Work
}

/// <summary>
/// COS2 工作子模式選擇。
/// </summary>
public enum WorkSubMode
{
    SingleCycle,
    ContinuousCycle,
    StepTuning
}

/// <summary>
/// 機丙第三題官方 SFC 動作流程步序（對齊步序 1~13、4'、# 暫停點與 22~25）。
/// </summary>
public enum MachineState
{
    /// <summary>開機未復歸前狀態</summary>
    Uninitialized,

    /// <summary>步序 1 [N]：系統初始／待機燈亮／運轉燈滅</summary>
    Step01_Standby,

    /// <summary>步序 2 [S]：推出工件 A／運轉燈亮／待機燈滅／s1 驅動計數器 k</summary>
    Step02_PushAndCountK,

    /// <summary>步序 3 [S]：料件方向判別（k=2 凹槽在左 → 4；k=1 凹槽在右 → 4'）</summary>
    Step03_JudgeDirection,

    /// <summary>步序 4 [S]：迴轉缸轉至 -90° (Y4, 等 b2 X4)</summary>
    Step04_RotateMinus90,

    /// <summary>步序 4' [S]：迴轉缸轉至 +90° (Y3, 等 b1 X3)</summary>
    Step04Prime_RotatePlus90,

    /// <summary>步序 5 [S]：升降模組馬達旋轉 R1 下降 (Y7, 等 d1 X7)</summary>
    Step05_LiftDownToPick,

    /// <summary>調機暫停點 #1：步序 5 完成後，等待 COS2 左切 & ST 才進入步序 6</summary>
    Step05_TuningPause,

    /// <summary>步序 6 [S]：真空吸盤吸 C+ (Y5, 等 ps1 X5)</summary>
    Step06_VacuumSuction,

    /// <summary>步序 7 [S]：推料缸後退 (Y0 OFF, 等 a0 X1)</summary>
    Step07_PusherRetract,

    /// <summary>步序 8 [S]：升降模組馬達旋轉 R1 上升 (Y7, 等 d0 X6)</summary>
    Step08_LiftUpWithPart,

    /// <summary>步序 9 [S]：迴轉缸轉至 0° (Y3+Y4 同啟, 等 b0 X2)</summary>
    Step09_RotateToZero,

    /// <summary>步序 10 [S]：升降模組馬達旋轉 R1 下降排料 (Y7, 等 d1 X7)</summary>
    Step10_LiftDownToDrop,

    /// <summary>調機暫停點 #2：步序 10 完成後，等待 COS2 左切 & ST 才進入步序 11</summary>
    Step10_TuningPause,

    /// <summary>步序 11 [S]：吸盤放 C- (Y6, 等 /PS1 X5=OFF)</summary>
    Step11_VacuumRelease,

    /// <summary>步序 12 [S]：升降模組馬達旋轉 R1 上升回上位 (Y7, 等 d0 X6)</summary>
    Step12_LiftUpAfterDrop,

    /// <summary>步序 13 [S]：模式判別、清除記憶（單一/調機/滿4件→1；連續未滿4件→2）</summary>
    Step13_ModeJudgeAndClear,

    /// <summary>步序 22 [E]：緊急停止／推料缸後退／燈號全滅</summary>
    Step22_EmergencyStop,

    /// <summary>步序 23 [R]：升降模組馬達旋轉 R1 上升／黃燈 0.5 秒閃爍 3~ 秒 T1 (等 d0 X6)</summary>
    Step23_HomingLiftUp,

    /// <summary>步序 24 [R]：吸盤放 C- (Y6, 等 /PS1 & T1 滿 3 秒)</summary>
    Step24_HomingReleaseAndWaitT1,

    /// <summary>步序 25 [N]：機械停止（回機械原點）／待機燈亮／黃燈 YL 滅 → 轉步序 1</summary>
    Step25_HomingComplete
}

/// <summary>
/// 單一掃描週期的控制面板輸入訊號快照。
/// </summary>
public readonly record struct PanelInputs(
    MainMode MainMode,
    WorkSubMode WorkSubMode,
    bool StartResetPressed,
    bool EmsTriggered)
{
    /// <summary>
    /// 從 PLC 實體輸入 X0~X17 解析控制面板訊號。
    /// </summary>
    public static PanelInputs FromPlcInputs(bool[] x)
    {
        MainMode mainMode = x[Mech03IoMap.X13_Cos1_Mode] ? MainMode.Work : MainMode.Homing;

        WorkSubMode subMode = WorkSubMode.SingleCycle;
        if (x[Mech03IoMap.X14_Cos2_Tuning])
        {
            subMode = WorkSubMode.StepTuning;
        }
        else if (x[Mech03IoMap.X15_Cos2_Continuous])
        {
            subMode = WorkSubMode.ContinuousCycle;
        }

        bool startReset = x[Mech03IoMap.X16_StartReset];
        // EMS 為 NC 接點：ON=正常、OFF=急停觸發
        bool emsTriggered = !x[Mech03IoMap.X17_Ems_NC];

        return new PanelInputs(mainMode, subMode, startReset, emsTriggered);
    }
}

/// <summary>
/// 狀態機單次掃描輸出結果，提供 UI 與 SFC 流程圖即時反白使用。
/// </summary>
public sealed record Mech03Snapshot(
    MachineState State,
    string SfcStepCode,
    string StateDisplayName,
    string StatusMessage,
    bool IsAtOrigin,
    bool RequiresHoming,
    WorkSubMode ActiveWorkSubMode,
    int CompletedCycles,
    int TargetCycles,
    int DirectionPulseK,
    bool? PickDirectionPlus90,
    string? DirectionDecisionLog,
    bool[] DesiredY);
