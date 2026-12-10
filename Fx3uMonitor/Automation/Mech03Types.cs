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
/// 機丙第三題完整控制狀態機步序。
/// </summary>
public enum MachineState
{
    Uninitialized,
    EmergencyStop,
    Homing_LiftUp,
    Homing_RetractPusher,
    Homing_RotateToZero,
    Homing_ReleasePart,
    Homing_WaitMinDuration,
    Standby,
    Work_S1_PushOut,
    Work_S2_RotateToPick,
    Work_S3_LiftDown,
    Work_S4_VacuumPick,
    Work_S5_LiftUpAndRetract,
    Work_S6_RotateToZero,
    Work_S7_ReleasePart,
    Work_WaitNextStep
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
/// 狀態機單次掃描輸出結果，提供 UI 顯示與 PLC 差異同步使用。
/// </summary>
public sealed record Mech03Snapshot(
    MachineState State,
    string StateDisplayName,
    string StatusMessage,
    bool IsAtOrigin,
    bool RequiresHoming,
    WorkSubMode ActiveWorkSubMode,
    int CompletedCycles,
    int TargetCycles,
    bool? PickDirectionPlus90,
    string? DirectionDecisionLog,
    MachineState? NextStepAfterPause,
    bool[] DesiredY);
