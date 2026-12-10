using Fx3uMonitor.Plc;

namespace Fx3uMonitor.Automation;

/// <summary>
/// 機電整合丙級第三題官方 SFC 狀態機控制器（步序 1~13、4'、# 暫停點與 22~25）。
/// 純邏輯類別，便於自動化單元測試與實體 PLC 差異同步。
/// </summary>
public sealed class Mech03Controller
{
    public const int ContinuousTargetCycles = 4;
    public static readonly TimeSpan MinHomingDuration = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan PostHomingCooldown = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan YellowLampBlinkHalfPeriod = TimeSpan.FromMilliseconds(500);
    private const int OriginLostDebounceThreshold = 3;

    private MachineState _state = MachineState.Uninitialized;
    private WorkSubMode _activeWorkSubMode = WorkSubMode.SingleCycle;
    private int _completedCycles;
    private bool _requiresHoming = true;
    private bool _prevStartReset;
    private int _originLostCount;
    private bool _liftConfirmedAtTop;

    private int _x10PulseCount;
    private bool _prevX10DuringPush;
    private bool _pickPlus90 = true;
    private bool _pickedDirectionLatched;

    private DateTimeOffset _homingStartTime;
    private DateTimeOffset _homingCompletedTime = DateTimeOffset.MinValue;
    private string? _pendingDirectionDecisionLog;
    private string _statusMessage = "系統已就緒，請先切至復歸模式 (COS1左切) 按下 ST/RST 回原點。";

    public MachineState CurrentState => _state;

    /// <summary>
    /// 原始機械原點條件：推料缸後位 (X1 a0)、升降模組上位 (X6 d0)、真空未吸料 (X5 ps1=OFF)。
    /// </summary>
    public static bool IsAtMechanicalOrigin(bool[] x)
    {
        return x[Mech03IoMap.X1_PusherBack_a0]
            && x[Mech03IoMap.X6_LiftTop_d0]
            && !x[Mech03IoMap.X5_VacuumSwitch_ps1];
    }

    public void Reset()
    {
        _state = MachineState.Uninitialized;
        _activeWorkSubMode = WorkSubMode.SingleCycle;
        _completedCycles = 0;
        _requiresHoming = true;
        _prevStartReset = false;
        _originLostCount = 0;
        _liftConfirmedAtTop = false;
        _x10PulseCount = 0;
        _prevX10DuringPush = false;
        _pickedDirectionLatched = false;
        _homingCompletedTime = DateTimeOffset.MinValue;
        _pendingDirectionDecisionLog = null;
        _statusMessage = "已重置控制器，請切至復歸模式 (COS1左切) 按下 ST/RST 回原點。";
    }

    public Mech03Snapshot Step(bool[] x, PanelInputs panel, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.Length != Fx3uProtocol.PointCount)
        {
            throw new ArgumentException($"X 狀態陣列長度必須為 {Fx3uProtocol.PointCount}。", nameof(x));
        }

        bool startRisingEdge = panel.StartResetPressed && !_prevStartReset;
        _prevStartReset = panel.StartResetPressed;

        bool atOrigin = IsAtEffectiveOrigin(x);
        bool[] desiredY = new bool[Fx3uProtocol.PointCount];
        _pendingDirectionDecisionLog = null;

        // ===== 最高優先權：步序 22 緊急停止 (EMS) =====
        if (panel.EmsTriggered)
        {
            if (_state != MachineState.Step22_EmergencyStop)
            {
                EnterEmergencyStop();
            }
            _statusMessage = "[步序 22] 緊急停止 (EMS)！推料缸後退 (Y0 OFF)、電磁閥與馬達斷電、燈號全滅。";
            return BuildSnapshot(atOrigin, desiredY);
        }

        // 解除急停後留在步序 22 等待切至復歸模式並按 ST/RST 進入步序 23
        if (_state == MachineState.Step22_EmergencyStop)
        {
            if (panel.MainMode == MainMode.Homing && startRisingEdge)
            {
                StartHomingStep23(now);
                HandleHoming(x, atOrigin, now, desiredY);
            }
            else
            {
                _statusMessage = "[步序 22] 急停已解除，請將 COS1 左切至「復歸模式」並按下 ST/RST 進入步序 23。";
            }
            ApplyIndicatorLamps(now, desiredY);
            return BuildSnapshot(atOrigin, desiredY);
        }

        switch (_state)
        {
            case MachineState.Uninitialized:
                HandleUninitialized(x, panel, startRisingEdge, atOrigin, now, desiredY);
                break;

            case MachineState.Step01_Standby:
                HandleStep01Standby(x, panel, startRisingEdge, atOrigin, now, desiredY);
                break;

            case MachineState.Step23_HomingLiftUp:
            case MachineState.Step24_HomingReleaseAndWaitT1:
            case MachineState.Step25_HomingComplete:
                HandleHoming(x, atOrigin, now, desiredY);
                break;

            default:
                HandleWork(x, panel, startRisingEdge, now, desiredY);
                break;
        }

        ApplyIndicatorLamps(now, desiredY);
        return BuildSnapshot(atOrigin, desiredY);
    }

    private void EnterEmergencyStop()
    {
        _state = MachineState.Step22_EmergencyStop;
        _requiresHoming = true;
        _liftConfirmedAtTop = false;
        _completedCycles = 0;
        _x10PulseCount = 0;
        _prevX10DuringPush = false;
        _pickedDirectionLatched = false;
        _pendingDirectionDecisionLog = null;
    }

    private bool IsAtEffectiveOrigin(bool[] x)
    {
        bool liftAtTop = x[Mech03IoMap.X6_LiftTop_d0]
            || (_liftConfirmedAtTop && !x[Mech03IoMap.X7_LiftBottom_d1]);

        return x[Mech03IoMap.X1_PusherBack_a0]
            && liftAtTop
            && !x[Mech03IoMap.X5_VacuumSwitch_ps1];
    }

    private void HandleUninitialized(bool[] x, PanelInputs panel, bool startRisingEdge, bool atOrigin, DateTimeOffset now, bool[] desiredY)
    {
        if (panel.MainMode == MainMode.Homing && startRisingEdge)
        {
            StartHomingStep23(now);
            HandleHoming(x, atOrigin, now, desiredY);
            return;
        }

        if (panel.MainMode == MainMode.Work && startRisingEdge)
        {
            _statusMessage = atOrigin
                ? "請先切至「復歸模式 (COS1左切)」按下 ST/RST 完成復歸確認後，再啟動工作模式。"
                : "機構尚未回到機械原點（需 a0=ON, d0=ON, ps1=OFF），無法啟動工作模式，請先執行復歸！";
        }
    }

    private void HandleStep01Standby(bool[] x, PanelInputs panel, bool startRisingEdge, bool atOrigin, DateTimeOffset now, bool[] desiredY)
    {
        if (!atOrigin)
        {
            _originLostCount++;
            if (_originLostCount >= OriginLostDebounceThreshold)
            {
                _originLostCount = 0;
                _state = MachineState.Uninitialized;
                _requiresHoming = true;
                _statusMessage = $"偵測到機構離開原點（X1={(x[Mech03IoMap.X1_PusherBack_a0] ? "ON" : "OFF")}, X6={(x[Mech03IoMap.X6_LiftTop_d0] ? "ON" : "OFF")}, X5={(x[Mech03IoMap.X5_VacuumSwitch_ps1] ? "ON" : "OFF")}），請先執行復歸。";
                return;
            }
        }
        else
        {
            _originLostCount = 0;
        }

        if (!startRisingEdge)
        {
            _statusMessage = "[步序 1] 系統初始／待機燈亮 (GL)／運轉燈滅 (RL)，等待工作模式 (COS1右切) & ST/RST。";
            return;
        }

        if (panel.MainMode == MainMode.Homing)
        {
            if (now - _homingCompletedTime < PostHomingCooldown)
            {
                return;
            }
            StartHomingStep23(now);
            HandleHoming(x, atOrigin, now, desiredY);
            return;
        }

        // 進入步序 2：鎖定本次工作模式（運轉中切換 COS2 無效）
        _activeWorkSubMode = panel.WorkSubMode;
        _completedCycles = 0;
        BeginStep02(x, desiredY);
    }

    private void BeginStep02(bool[] x, bool[] desiredY)
    {
        _x10PulseCount = 0;
        _prevX10DuringPush = false;
        _pickedDirectionLatched = false;
        _state = MachineState.Step02_PushAndCountK;
        HandleStep02(x, desiredY);
    }

    // ===== 復歸流程：步序 23 -> 24 -> 25 -> 1 =====

    private void StartHomingStep23(DateTimeOffset now)
    {
        _state = MachineState.Step23_HomingLiftUp;
        _homingStartTime = now;
        _liftConfirmedAtTop = false;
        _originLostCount = 0;
        _statusMessage = "[步序 23] 升降模組馬達旋轉 R1 上升 (Y7)／黃燈 0.5 秒閃爍 3~ 秒 T1，等待 d0 (X6)...";
    }

    private void HandleHoming(bool[] x, bool atOrigin, DateTimeOffset now, bool[] desiredY)
    {
        // 復歸期間維持推料缸後退 (Y0 OFF)
        desiredY[Mech03IoMap.Y0_PusherExtend_A] = false;

        switch (_state)
        {
            case MachineState.Step23_HomingLiftUp:
                if (!x[Mech03IoMap.X6_LiftTop_d0])
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = true;
                    _statusMessage = "[步序 23] 升降模組馬達旋轉 R1 上升 (Y7 ON)／黃燈閃爍 T1，等待上端點 d0 (X6)...";
                }
                else
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = false;
                    _liftConfirmedAtTop = true;
                    _state = MachineState.Step24_HomingReleaseAndWaitT1;
                    _statusMessage = "[步序 24] 吸盤放 C- (Y6 ON)，等待 /PS1 (X5=OFF) & T1 滿 3 秒...";
                }
                break;

            case MachineState.Step24_HomingReleaseAndWaitT1:
                // 確認推料缸後退且啟動吸盤放 C- (Y6) 直到 /PS1 & T1 滿 3 秒
                bool ps1Released = !x[Mech03IoMap.X5_VacuumSwitch_ps1];
                bool pusherBack = x[Mech03IoMap.X1_PusherBack_a0];
                TimeSpan elapsed = now - _homingStartTime;
                bool t1Done = elapsed >= MinHomingDuration;

                desiredY[Mech03IoMap.Y5_VacuumSuction_CPlus] = false;
                desiredY[Mech03IoMap.Y6_VacuumRelease_CMinus] = !ps1Released;

                if (ps1Released && pusherBack && t1Done)
                {
                    desiredY[Mech03IoMap.Y6_VacuumRelease_CMinus] = false;
                    _requiresHoming = false;
                    _originLostCount = 0;
                    _homingCompletedTime = now;
                    _state = MachineState.Step25_HomingComplete;
                    _statusMessage = "[步序 25] 機械停止（回機械原點）／待機燈亮 (GL)／黃燈滅 (YL) → 進入步序 1。";
                }
                else
                {
                    double remain = Math.Max(0, (MinHomingDuration - elapsed).TotalSeconds);
                    _statusMessage = $"[步序 24] 吸盤放 C-：等待 /PS1={(ps1Released ? "OK" : "有料")}、a0={(pusherBack ? "OK" : "退回中")}、T1 剩餘 {remain:F1}s...";
                }
                break;

            case MachineState.Step25_HomingComplete:
                // 步序 25 顯示一週期後自動轉入步序 1 待機
                _state = MachineState.Step01_Standby;
                _statusMessage = "[步序 1] 復歸完成，已回到機械原點待機（GL 綠燈亮）。";
                break;
        }
    }

    // ===== 工作模式動作流程：步序 2 -> 3 -> 4/4' -> 5 -> (#) -> 6 -> 7 -> 8 -> 9 -> 10 -> (#) -> 11 -> 12 -> 13 =====

    private void HandleWork(bool[] x, PanelInputs panel, bool startRisingEdge, DateTimeOffset now, bool[] desiredY)
    {
        switch (_state)
        {
            case MachineState.Step02_PushAndCountK:
                HandleStep02(x, desiredY);
                break;

            case MachineState.Step03_JudgeDirection:
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = true;
                // k = 2 (凹槽在左) -> 步序 4 (-90°)；k = 1 (凹槽在右) -> 步序 4' (+90°)
                bool grooveOnLeft = _x10PulseCount >= 2;
                _pickPlus90 = !grooveOnLeft;
                _pickedDirectionLatched = true;

                string openingSide = grooveOnLeft
                    ? "凹槽在左 (k=2) → 步序 4：轉 -90° (Y4 / b2)"
                    : "凹槽在右 (k=1) → 步序 4'：轉 +90° (Y3 / b1)";
                _pendingDirectionDecisionLog = $"★【步序 3 料件方向判別】計數器 k = {_x10PulseCount} 次 → 判定：{openingSide}";

                _state = grooveOnLeft
                    ? MachineState.Step04_RotateMinus90
                    : MachineState.Step04Prime_RotatePlus90;
                _statusMessage = $"[步序 3] {openingSide}";
                break;

            case MachineState.Step04_RotateMinus90:
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = true;
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = false;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;
                _statusMessage = "[步序 4] 迴轉缸轉至 -90° (Y4=ON)，等待 b2 (X4)...";

                if (x[Mech03IoMap.X4_RotaryMinus90_b2])
                {
                    _liftConfirmedAtTop = false;
                    _state = MachineState.Step05_LiftDownToPick;
                    _statusMessage = "[步序 5] 升降模組馬達旋轉 R1 下降 (Y7=ON)，等待 d1 (X7)...";
                }
                break;

            case MachineState.Step04Prime_RotatePlus90:
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = true;
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = false;
                _statusMessage = "[步序 4'] 迴轉缸轉至 +90° (Y3=ON)，等待 b1 (X3)...";

                if (x[Mech03IoMap.X3_RotaryPlus90_b1])
                {
                    _liftConfirmedAtTop = false;
                    _state = MachineState.Step05_LiftDownToPick;
                    _statusMessage = "[步序 5] 升降模組馬達旋轉 R1 下降 (Y7=ON)，等待 d1 (X7)...";
                }
                break;

            case MachineState.Step05_LiftDownToPick:
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = true;
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = _pickPlus90;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = !_pickPlus90;
                _liftConfirmedAtTop = false;

                if (!x[Mech03IoMap.X7_LiftBottom_d1])
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = true;
                    _statusMessage = "[步序 5] 升降模組馬達旋轉 R1 下降 (Y7=ON)，等待下端點 d1 (X7)...";
                }
                else
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = false;
                    if (_activeWorkSubMode == WorkSubMode.StepTuning)
                    {
                        _state = MachineState.Step05_TuningPause;
                        _statusMessage = "[# 調機暫停點 1] 步序 5 (d1 下降到位) 完成，請按 ST/RST 繼續執行步序 6 (真空吸盤吸)...";
                    }
                    else
                    {
                        _state = MachineState.Step06_VacuumSuction;
                        _statusMessage = "[步序 6] 真空吸盤吸 C+ (Y5=ON)，等待 ps1 (X5)...";
                    }
                }
                break;

            case MachineState.Step05_TuningPause:
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = true;
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = _pickPlus90;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = !_pickPlus90;
                if (startRisingEdge)
                {
                    _state = MachineState.Step06_VacuumSuction;
                    _statusMessage = "[步序 6] 真空吸盤吸 C+ (Y5=ON)，等待 ps1 (X5)...";
                }
                break;

            case MachineState.Step06_VacuumSuction:
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = true;
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = _pickPlus90;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = !_pickPlus90;
                desiredY[Mech03IoMap.Y5_VacuumSuction_CPlus] = true;
                desiredY[Mech03IoMap.Y6_VacuumRelease_CMinus] = false;
                _statusMessage = "[步序 6] 真空吸盤吸 C+ (Y5=ON)，等待真空壓力開關 ps1 (X5)...";

                if (x[Mech03IoMap.X5_VacuumSwitch_ps1])
                {
                    desiredY[Mech03IoMap.Y5_VacuumSuction_CPlus] = false;
                    _state = MachineState.Step07_PusherRetract;
                    _statusMessage = "[步序 7] 推料缸後退 (Y0=OFF)，等待後端點 a0 (X1)...";
                }
                break;

            case MachineState.Step07_PusherRetract:
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = false;
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = _pickPlus90;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = !_pickPlus90;
                _statusMessage = "[步序 7] 推料缸後退 (Y0=OFF)，等待後端點 a0 (X1)...";

                if (x[Mech03IoMap.X1_PusherBack_a0])
                {
                    _state = MachineState.Step08_LiftUpWithPart;
                    _statusMessage = "[步序 8] 升降模組馬達旋轉 R1 上升 (Y7=ON)，等待上端點 d0 (X6)...";
                }
                break;

            case MachineState.Step08_LiftUpWithPart:
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = false;
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = _pickPlus90;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = !_pickPlus90;

                if (!x[Mech03IoMap.X6_LiftTop_d0])
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = true;
                    _statusMessage = "[步序 8] 升降模組馬達旋轉 R1 上升 (Y7=ON)，等待上端點 d0 (X6)...";
                }
                else
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = false;
                    _liftConfirmedAtTop = true;
                    _state = MachineState.Step09_RotateToZero;
                    _statusMessage = "[步序 9] 迴轉缸轉至 0° (Y3+Y4 同啟)，等待 b0 (X2)...";
                }
                break;

            case MachineState.Step09_RotateToZero:
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;
                _statusMessage = "[步序 9] 迴轉缸轉至 0° 排料位 (Y3+Y4=ON)，等待 b0 (X2)...";

                if (x[Mech03IoMap.X2_RotaryZero_b0])
                {
                    _liftConfirmedAtTop = false;
                    _state = MachineState.Step10_LiftDownToDrop;
                    _statusMessage = "[步序 10] 升降模組馬達旋轉 R1 下降排料 (Y7=ON)，等待下端點 d1 (X7)...";
                }
                break;

            case MachineState.Step10_LiftDownToDrop:
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;
                _liftConfirmedAtTop = false;

                if (!x[Mech03IoMap.X7_LiftBottom_d1])
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = true;
                    _statusMessage = "[步序 10] 升降模組馬達旋轉 R1 下降排料 (Y7=ON)，等待下端點 d1 (X7)...";
                }
                else
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = false;
                    if (_activeWorkSubMode == WorkSubMode.StepTuning)
                    {
                        _state = MachineState.Step10_TuningPause;
                        _statusMessage = "[# 調機暫停點 2] 步序 10 (d1 排料下降到位) 完成，請按 ST/RST 繼續執行步序 11 (吸盤放)...";
                    }
                    else
                    {
                        _state = MachineState.Step11_VacuumRelease;
                        _statusMessage = "[步序 11] 吸盤放 C- (Y6=ON)，等待 /PS1 (X5=OFF)...";
                    }
                }
                break;

            case MachineState.Step10_TuningPause:
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;
                if (startRisingEdge)
                {
                    _state = MachineState.Step11_VacuumRelease;
                    _statusMessage = "[步序 11] 吸盤放 C- (Y6=ON)，等待 /PS1 (X5=OFF)...";
                }
                break;

            case MachineState.Step11_VacuumRelease:
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;
                desiredY[Mech03IoMap.Y5_VacuumSuction_CPlus] = false;
                desiredY[Mech03IoMap.Y6_VacuumRelease_CMinus] = true;
                _statusMessage = "[步序 11] 吸盤放 C- (Y6=ON)，等待 /PS1 (X5=OFF)...";

                if (!x[Mech03IoMap.X5_VacuumSwitch_ps1])
                {
                    desiredY[Mech03IoMap.Y6_VacuumRelease_CMinus] = false;
                    _state = MachineState.Step12_LiftUpAfterDrop;
                    _statusMessage = "[步序 12] 升降模組馬達旋轉 R1 上升回上位 (Y7=ON)，等待 d0 (X6)...";
                }
                break;

            case MachineState.Step12_LiftUpAfterDrop:
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;

                if (!x[Mech03IoMap.X6_LiftTop_d0])
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = true;
                    _statusMessage = "[步序 12] 升降模組馬達旋轉 R1 上升回上位 (Y7=ON)，等待上端點 d0 (X6)...";
                }
                else
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = false;
                    desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = false;
                    desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = false;
                    _liftConfirmedAtTop = true;
                    _completedCycles++;
                    _state = MachineState.Step13_ModeJudgeAndClear;
                    _statusMessage = $"[步序 13] 模式判別、清除記憶（目前已完成 {_completedCycles} 件）...";
                }
                break;

            case MachineState.Step13_ModeJudgeAndClear:
                if (_activeWorkSubMode == WorkSubMode.ContinuousCycle && _completedCycles < ContinuousTargetCycles)
                {
                    BeginStep02(x, desiredY);
                    _statusMessage = $"[步序 13 → 步序 2] 連續循環未滿 4 件（已完成 {_completedCycles}/4），自動開始下一件...";
                }
                else
                {
                    _x10PulseCount = 0;
                    _prevX10DuringPush = false;
                    _pickedDirectionLatched = false;
                    _state = MachineState.Step01_Standby;
                    _statusMessage = $"[步序 13 → 步序 1] {GetSubModeName(_activeWorkSubMode)}完成（共 {_completedCycles} 件），回到待機狀態（GL 綠燈亮）。";
                }
                break;
        }
    }

    private void HandleStep02(bool[] x, bool[] desiredY)
    {
        desiredY[Mech03IoMap.Y0_PusherExtend_A] = true;

        bool currentX10 = x[Mech03IoMap.X10_PartDirSensor_s1];
        if (currentX10 && !_prevX10DuringPush)
        {
            _x10PulseCount++;
        }
        _prevX10DuringPush = currentX10;

        _statusMessage = $"[步序 2] 推出工件 A (Y0=ON)／s1 驅動計數器 k={_x10PulseCount}，等待前端點 a1 (X0)...";

        if (x[Mech03IoMap.X0_PusherFront_a1])
        {
            _state = MachineState.Step03_JudgeDirection;
            _statusMessage = $"[步序 3] 料件方向判別（k={_x10PulseCount}）...";
        }
    }

    private void ApplyIndicatorLamps(DateTimeOffset now, bool[] desiredY)
    {
        switch (_state)
        {
            case MachineState.Step01_Standby:
            case MachineState.Step25_HomingComplete:
                desiredY[Mech03IoMap.Y17_GreenLamp_GL] = true;
                desiredY[Mech03IoMap.Y15_RedLamp_RL] = false;
                desiredY[Mech03IoMap.Y16_YellowLamp_YL] = false;
                break;

            case MachineState.Step23_HomingLiftUp:
            case MachineState.Step24_HomingReleaseAndWaitT1:
                long halfCycles = (long)((now - _homingStartTime).TotalMilliseconds / YellowLampBlinkHalfPeriod.TotalMilliseconds);
                desiredY[Mech03IoMap.Y16_YellowLamp_YL] = (halfCycles % 2) == 0;
                desiredY[Mech03IoMap.Y15_RedLamp_RL] = false;
                desiredY[Mech03IoMap.Y17_GreenLamp_GL] = false;
                break;

            case MachineState.Step02_PushAndCountK:
            case MachineState.Step03_JudgeDirection:
            case MachineState.Step04_RotateMinus90:
            case MachineState.Step04Prime_RotatePlus90:
            case MachineState.Step05_LiftDownToPick:
            case MachineState.Step05_TuningPause:
            case MachineState.Step06_VacuumSuction:
            case MachineState.Step07_PusherRetract:
            case MachineState.Step08_LiftUpWithPart:
            case MachineState.Step09_RotateToZero:
            case MachineState.Step10_LiftDownToDrop:
            case MachineState.Step10_TuningPause:
            case MachineState.Step11_VacuumRelease:
            case MachineState.Step12_LiftUpAfterDrop:
            case MachineState.Step13_ModeJudgeAndClear:
                desiredY[Mech03IoMap.Y15_RedLamp_RL] = true;
                desiredY[Mech03IoMap.Y16_YellowLamp_YL] = false;
                desiredY[Mech03IoMap.Y17_GreenLamp_GL] = false;
                break;

            case MachineState.Step22_EmergencyStop:
            case MachineState.Uninitialized:
            default:
                desiredY[Mech03IoMap.Y15_RedLamp_RL] = false;
                desiredY[Mech03IoMap.Y16_YellowLamp_YL] = false;
                desiredY[Mech03IoMap.Y17_GreenLamp_GL] = false;
                break;
        }
    }

    private Mech03Snapshot BuildSnapshot(bool atOrigin, bool[] desiredY)
    {
        int targetCycles = _activeWorkSubMode == WorkSubMode.ContinuousCycle ? ContinuousTargetCycles : 1;
        return new Mech03Snapshot(
            State: _state,
            SfcStepCode: GetSfcStepCode(_state),
            StateDisplayName: GetStateDisplayName(_state),
            StatusMessage: _statusMessage,
            IsAtOrigin: atOrigin,
            RequiresHoming: _requiresHoming,
            ActiveWorkSubMode: _activeWorkSubMode,
            CompletedCycles: _completedCycles,
            TargetCycles: targetCycles,
            DirectionPulseK: _x10PulseCount,
            PickDirectionPlus90: _pickedDirectionLatched ? _pickPlus90 : null,
            DirectionDecisionLog: _pendingDirectionDecisionLog,
            DesiredY: desiredY);
    }

    public static string GetSubModeName(WorkSubMode mode) => mode switch
    {
        WorkSubMode.SingleCycle => "單一循環",
        WorkSubMode.ContinuousCycle => "連續循環 (4件)",
        WorkSubMode.StepTuning => "指定功能 (調機 #)",
        _ => mode.ToString()
    };

    public static string GetSfcStepCode(MachineState state) => state switch
    {
        MachineState.Uninitialized => "INIT",
        MachineState.Step01_Standby => "1",
        MachineState.Step02_PushAndCountK => "2",
        MachineState.Step03_JudgeDirection => "3",
        MachineState.Step04_RotateMinus90 => "4",
        MachineState.Step04Prime_RotatePlus90 => "4'",
        MachineState.Step05_LiftDownToPick => "5",
        MachineState.Step05_TuningPause => "5#",
        MachineState.Step06_VacuumSuction => "6",
        MachineState.Step07_PusherRetract => "7",
        MachineState.Step08_LiftUpWithPart => "8",
        MachineState.Step09_RotateToZero => "9",
        MachineState.Step10_LiftDownToDrop => "10",
        MachineState.Step10_TuningPause => "10#",
        MachineState.Step11_VacuumRelease => "11",
        MachineState.Step12_LiftUpAfterDrop => "12",
        MachineState.Step13_ModeJudgeAndClear => "13",
        MachineState.Step22_EmergencyStop => "22",
        MachineState.Step23_HomingLiftUp => "23",
        MachineState.Step24_HomingReleaseAndWaitT1 => "24",
        MachineState.Step25_HomingComplete => "25",
        _ => "?"
    };

    public static string GetStateDisplayName(MachineState state) => state switch
    {
        MachineState.Uninitialized => "未復歸（請先復歸）",
        MachineState.Step01_Standby => "步序 1 [N] 系統初始／待機燈亮／運轉燈滅",
        MachineState.Step02_PushAndCountK => "步序 2 [S] 推出工件 A／s1 驅動計數器 k",
        MachineState.Step03_JudgeDirection => "步序 3 [S] 料件方向判別 (k=2左 / k=1右)",
        MachineState.Step04_RotateMinus90 => "步序 4 [S] 迴轉缸轉至 -90° (b2)",
        MachineState.Step04Prime_RotatePlus90 => "步序 4' [S] 迴轉缸轉至 +90° (b1)",
        MachineState.Step05_LiftDownToPick => "步序 5 [S] 升降馬達 R1 下降 (d1)",
        MachineState.Step05_TuningPause => "調機暫停點 # (步序 5→6，等待 ST)",
        MachineState.Step06_VacuumSuction => "步序 6 [S] 真空吸盤吸 C+ (ps1)",
        MachineState.Step07_PusherRetract => "步序 7 [S] 推料缸後退 (a0)",
        MachineState.Step08_LiftUpWithPart => "步序 8 [S] 升降馬達 R1 上升 (d0)",
        MachineState.Step09_RotateToZero => "步序 9 [S] 迴轉缸轉至 0° (Y3+Y4 / b0)",
        MachineState.Step10_LiftDownToDrop => "步序 10 [S] 升降馬達 R1 下降排料 (d1)",
        MachineState.Step10_TuningPause => "調機暫停點 # (步序 10→11，等待 ST)",
        MachineState.Step11_VacuumRelease => "步序 11 [S] 吸盤放 C- (/PS1)",
        MachineState.Step12_LiftUpAfterDrop => "步序 12 [S] 升降馬達 R1 上升 (d0)",
        MachineState.Step13_ModeJudgeAndClear => "步序 13 [S] 模式判別、清除記憶",
        MachineState.Step22_EmergencyStop => "步序 22 [E] 緊急停止／推料缸後退／燈號全滅",
        MachineState.Step23_HomingLiftUp => "步序 23 [R] 升降 R1 上升／黃燈 0.5s 閃爍 T1 (d0)",
        MachineState.Step24_HomingReleaseAndWaitT1 => "步序 24 [R] 吸盤放 C- (/PS1 & T1)",
        MachineState.Step25_HomingComplete => "步序 25 [N] 機械停止回原點／待機燈亮／黃燈滅",
        _ => state.ToString()
    };
}
