namespace Fx3uMonitor.Automation;

/// <summary>
/// 機電整合丙級第三題（方形料件方向判別與排列機構）I/O 點位索引對照表。
/// 陣列索引 0~7 對應 PLC 0~7，索引 8~15 對應 PLC 10~17（八進位）。
/// </summary>
public static class Mech03IoMap
{
    // ===== 輸入 X =====
    public const int X0_PusherFront_a1 = 0;       // X0  a1 推料缸前端點
    public const int X1_PusherBack_a0 = 1;        // X1  a0 推料缸後端點
    public const int X2_RotaryZero_b0 = 2;        // X2  b0 迴轉缸 0° 端點
    public const int X3_RotaryPlus90_b1 = 3;      // X3  b1 迴轉缸 +90° 端點
    public const int X4_RotaryMinus90_b2 = 4;     // X4  b2 迴轉缸 -90° 端點
    public const int X5_VacuumSwitch_ps1 = 5;     // X5  ps1 真空壓力開關
    public const int X6_LiftTop_d0 = 6;           // X6  d0 升降模組上端點
    public const int X7_LiftBottom_d1 = 7;        // X7  d1 升降模組下端點
    public const int X10_PartDirSensor_s1 = 8;    // X10 s1 料件方向感測器
    public const int X13_Cos1_Mode = 11;          // X13 COS1 復歸模式(OFF)/工作模式(ON)
    public const int X14_Cos2_Tuning = 12;        // X14 COS2_L 指定功能(調機)
    public const int X15_Cos2_Continuous = 13;    // X15 COS2_R 連續循環
    public const int X16_StartReset = 14;         // X16 ST/RST 啟動鈕/復歸鈕
    public const int X17_Ems_NC = 15;             // X17 EMS 緊急停止開關(NC: ON=正常, OFF=急停)

    // ===== 輸出 Y =====
    public const int Y0_PusherExtend_A = 0;       // Y0  A 推料缸伸出
    public const int Y2_AuxLock_Unused = 2;       // Y2  R2 本機台無功能
    public const int Y3_RotaryPlus90_B1 = 3;      // Y3  B1 迴轉缸轉至 +90°（與 Y4 同啟為 0°）
    public const int Y4_RotaryMinus90_B2 = 4;     // Y4  B2 迴轉缸轉至 -90°（與 Y3 同啟為 0°）
    public const int Y5_VacuumSuction_CPlus = 5;  // Y5  C+ 真空吸盤吸（雙線圈保持）
    public const int Y6_VacuumRelease_CMinus = 6; // Y6  C- 真空吸盤放（雙線圈保持）
    public const int Y7_LiftMotor_R1 = 7;         // Y7  R1 升降模組馬達旋轉 (M+)
    public const int Y15_RedLamp_RL = 13;         // Y15 RL 紅燈（運轉燈）
    public const int Y16_YellowLamp_YL = 14;      // Y16 YL 黃燈（復歸燈 0.5s 閃爍）
    public const int Y17_GreenLamp_GL = 15;       // Y17 GL 綠燈（待機燈）

    public static readonly IReadOnlyDictionary<int, string> XDescriptions = new Dictionary<int, string>
    {
        [X0_PusherFront_a1] = "X0 a1 推料前",
        [X1_PusherBack_a0] = "X1 a0 推料後",
        [X2_RotaryZero_b0] = "X2 b0 旋轉0°",
        [X3_RotaryPlus90_b1] = "X3 b1 +90°",
        [X4_RotaryMinus90_b2] = "X4 b2 -90°",
        [X5_VacuumSwitch_ps1] = "X5 ps1 真空",
        [X6_LiftTop_d0] = "X6 d0 升降上",
        [X7_LiftBottom_d1] = "X7 d1 升降下",
        [X10_PartDirSensor_s1] = "X10 s1 方向",
        [X13_Cos1_Mode] = "X13 COS1",
        [X14_Cos2_Tuning] = "X14 COS2_L",
        [X15_Cos2_Continuous] = "X15 COS2_R",
        [X16_StartReset] = "X16 ST/RST",
        [X17_Ems_NC] = "X17 EMS(NC)"
    };

    public static readonly IReadOnlyDictionary<int, string> YDescriptions = new Dictionary<int, string>
    {
        [Y0_PusherExtend_A] = "Y0 A 推料伸出",
        [Y2_AuxLock_Unused] = "Y2 (無功能)",
        [Y3_RotaryPlus90_B1] = "Y3 B1 0°/+90°",
        [Y4_RotaryMinus90_B2] = "Y4 B2 0°/-90°",
        [Y5_VacuumSuction_CPlus] = "Y5 C+ 吸盤吸",
        [Y6_VacuumRelease_CMinus] = "Y6 C- 吸盤放",
        [Y7_LiftMotor_R1] = "Y7 R1 升降馬達",
        [Y15_RedLamp_RL] = "Y15 RL 紅燈",
        [Y16_YellowLamp_YL] = "Y16 YL 黃燈",
        [Y17_GreenLamp_GL] = "Y17 GL 綠燈"
    };
}
