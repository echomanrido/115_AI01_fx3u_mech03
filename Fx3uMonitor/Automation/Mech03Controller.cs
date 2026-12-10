using Fx3uMonitor.Plc;

namespace Fx3uMonitor.Automation;

/// <summary>
/// 機電整合丙級第三題（方形料件方向判別與排列機構）核心狀態機控制器。
/// 純邏輯類別，不直接相依 UI 或硬體，便於自動化單元測試與實體 PLC 差異同步。
/// </summary>
public sealed class Mech03Controller
{
    public const int ContinuousTargetCycles = 4;
    public static readonly TimeSpan MinHomingDuration = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan PostHomingCooldown = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan ReleaseSettleDelay = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan YellowLampBlinkHalfPeriod = TimeSpan.FromMilliseconds(500);
    private const int OriginLostDebounceThreshold = 3;

    private MachineState _state = MachineState.Uninitialized;
    private WorkSubMode _activeWorkSubMode = WorkSubMode.SingleCycle;
    private int _completedCycles;
    private bool _requiresHoming = true;
    private bool _prevStartReset;
    private int _originLostCount;
    private bool _liftConfirmedAtTop;

    private bool _pickPlus90 = true;
    private bool _pickedDirectionLatched;
    private int _x10PulseCount;
    private bool _prevX10DuringPush;
    private bool _holdPusherExtended;
    private bool _holdRotaryTarget;
    private bool _holdRotaryZero;

    private MachineState? _nextStepAfterPause;
    private DateTimeOffset _homingStartTime;
    private DateTimeOffset _homingCompletedTime = DateTimeOffset.MinValue;
    private DateTimeOffset? _releaseConfirmStartTime;
    private string? _pendingDirectionDecisionLog;
    private string _statusMessage = "系統已就緒，請先確認原點或執行復歸模式。";

    public MachineState CurrentState => _state;

    /// <summary>
    /// 判斷機構是否位於機械原點：推料缸後位 (X1 a0)、升降模組上位 (X6 d0)、真空吸盤未吸料 (X5 ps1=OFF)。
    /// 旋轉缸停於任意位置皆符合原點定義。
    /// </summary>
    public static bool IsAtMechanicalOrigin(bool[] x)
    {
        return x[Mech03IoMap.X1_PusherBack_a0]
            && x[Mech03IoMap.X6_LiftTop_d0]
            && !x[Mech03IoMap.X5_VacuumSwitch_ps1];
    }

    /// <summary>
    /// 重置控制器至未復歸初始狀態。
    /// </summary>
    public void Reset()
    {
        _state = MachineState.Uninitialized;
        _activeWorkSubMode = WorkSubMode.SingleCycle;
        _completedCycles = 0;
        _requiresHoming = true;
        _prevStartReset = false;
        _originLostCount = 0;
        _liftConfirmedAtTop = false;
        _pickedDirectionLatched = false;
        _x10PulseCount = 0;
        _prevX10DuringPush = false;
        _holdPusherExtended = false;
        _holdRotaryTarget = false;
        _holdRotaryZero = false;
        _nextStepAfterPause = null;
        _homingCompletedTime = DateTimeOffset.MinValue;
        _releaseConfirmStartTime = null;
        _pendingDirectionDecisionLog = null;
        _statusMessage = "已重置控制器，請切至復歸模式按下 ST/RST 回原點。";
    }

    /// <summary>
    /// 執行一次狀態機掃描，根據目前感測器 X0~X17、控制面板訊號與時間，回傳期望輸出 Y0~Y17 與狀態快照。
    /// </summary>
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

        // ===== 1. 最高優先權：緊急停止 (EMS) =====
        if (panel.EmsTriggered)
        {
            if (_state != MachineState.EmergencyStop)
            {
                EnterEmergencyStop();
            }
            _statusMessage = "緊急停止 (EMS) 觸發！電磁閥與馬達已全數斷電（雙線圈吸盤自然保持），解除前 ST/RST 無效。";
            return BuildSnapshot(atOrigin, desiredY);
        }

        // 解除急停後轉入未復歸狀態，強制先執行復歸才可啟動工作模式
        if (_state == MachineState.EmergencyStop)
        {
            _state = MachineState.Uninitialized;
            _requiresHoming = true;
            _statusMessage = "急停已解除，請切至「復歸模式」並按下 ST/RST 執行自動復歸。";
        }

        // ===== 2. 狀態分派 =====
        switch (_state)
        {
            case MachineState.Uninitialized:
                HandleUninitialized(x, panel, startRisingEdge, atOrigin, now, desiredY);
                break;

            case MachineState.Standby:
                HandleStandby(x, panel, startRisingEdge, atOrigin, now, desiredY);
                break;

            case MachineState.Homing_LiftUp:
            case MachineState.Homing_RetractPusher:
            case MachineState.Homing_RotateToZero:
            case MachineState.Homing_ReleasePart:
            case MachineState.Homing_WaitMinDuration:
                HandleHoming(x, atOrigin, now, desiredY);
                break;

            case MachineState.Work_S1_PushOut:
            case MachineState.Work_S2_RotateToPick:
            case MachineState.Work_S3_LiftDown:
            case MachineState.Work_S4_VacuumPick:
            case MachineState.Work_S5_LiftUpAndRetract:
            case MachineState.Work_S6_RotateToZero:
            case MachineState.Work_S7_ReleasePart:
            case MachineState.Work_WaitNextStep:
                HandleWork(x, startRisingEdge, now, desiredY);
                break;
        }

        // 依最終狀態設定三色指示燈 (RL / YL / GL)
        ApplyIndicatorLamps(now, desiredY);

        return BuildSnapshot(atOrigin, desiredY);
    }

    private void EnterEmergencyStop()
    {
        _state = MachineState.EmergencyStop;
        _requiresHoming = true;
        _liftConfirmedAtTop = false;
        _completedCycles = 0;
        _pickedDirectionLatched = false;
        _x10PulseCount = 0;
        _prevX10DuringPush = false;
        _holdPusherExtended = false;
        _holdRotaryTarget = false;
        _holdRotaryZero = false;
        _nextStepAfterPause = null;
        _releaseConfirmStartTime = null;
        _pendingDirectionDecisionLog = null;
    }

    private void HandleUninitialized(bool[] x, PanelInputs panel, bool startRisingEdge, bool atOrigin, DateTimeOffset now, bool[] desiredY)
    {
        if (panel.MainMode == MainMode.Homing && startRisingEdge)
        {
            StartHoming(now);
            HandleHoming(x, atOrigin, now, desiredY);
            return;
        }

        if (panel.MainMode == MainMode.Work && startRisingEdge)
        {
            _statusMessage = atOrigin
                ? "請先切至「復歸模式」按下 ST/RST 完成復歸確認後，再啟動工作模式。"
                : "機構尚未回到機械原點（需 a0=ON, d0=ON, ps1=OFF），無法啟動工作模式，請先執行復歸！";
        }
    }

    private void HandleStandby(bool[] x, PanelInputs panel, bool startRisingEdge, bool atOrigin, DateTimeOffset now, bool[] desiredY)
    {
        if (!atOrigin)
        {
            _originLostCount++;
            if (_originLostCount >= OriginLostDebounceThreshold)
            {
                _originLostCount = 0;
                _state = MachineState.Uninitialized;
                _requiresHoming = true;
                _statusMessage = $"偵測到機構離開原點（X1={(x[Mech03IoMap.X1_PusherBack_a0] ? "ON" : "OFF")}, X6={(x[Mech03IoMap.X6_LiftTop_d0] ? "ON" : "OFF")}, X5={(x[Mech03IoMap.X5_VacuumSwitch_ps1] ? "ON" : "OFF")}），請先執行復歸模式回原點。";
                return;
            }
        }
        else
        {
            _originLostCount = 0;
        }

        if (!startRisingEdge)
        {
            _statusMessage = "待機中（機械原點就緒），可切至工作模式並依 COS2 選擇功能後按下 ST/RST 啟動。";
            return;
        }

        if (panel.MainMode == MainMode.Homing)
        {
            // 復歸剛完成 1 秒內忽略重複觸發，防止按鈕彈跳導致重頭再跑一次
            if (now - _homingCompletedTime < PostHomingCooldown)
            {
                return;
            }

            StartHoming(now);
            HandleHoming(x, atOrigin, now, desiredY);
            return;
        }

        // 工作模式啟動：鎖定本次執行的子模式（運轉中切換 COS2 無效）
        _activeWorkSubMode = panel.WorkSubMode;
        _completedCycles = 0;
        _pickedDirectionLatched = false;
        _x10PulseCount = 0;
        _prevX10DuringPush = false;
        _holdPusherExtended = false;
        _holdRotaryTarget = false;
        _holdRotaryZero = false;
        _nextStepAfterPause = null;
        _releaseConfirmStartTime = null;

        _state = MachineState.Work_S1_PushOut;
        HandleWork(x, startRisingEdge: false, now, desiredY);
    }

    private bool IsAtEffectiveOrigin(bool[] x)
    {
        bool liftAtTop = x[Mech03IoMap.X6_LiftTop_d0]
            || (_liftConfirmedAtTop && !x[Mech03IoMap.X7_LiftBottom_d1]);

        return x[Mech03IoMap.X1_PusherBack_a0]
            && liftAtTop
            && !x[Mech03IoMap.X5_VacuumSwitch_ps1];
    }

    private void StartHoming(DateTimeOffset now)
    {
        _state = MachineState.Homing_LiftUp;
        _homingStartTime = now;
        _liftConfirmedAtTop = false;
        _releaseConfirmStartTime = null;
        _holdPusherExtended = false;
        _holdRotaryTarget = false;
        _holdRotaryZero = false;
        _nextStepAfterPause = null;
        _statusMessage = "[復歸中] 步驟 1/4：確認升降模組升至上端點 (X6 d0)...";
    }

    private void HandleHoming(bool[] x, bool atOrigin, DateTimeOffset now, bool[] desiredY)
    {
        switch (_state)
        {
            case MachineState.Homing_LiftUp:
                if (!x[Mech03IoMap.X6_LiftTop_d0])
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = true;
                    _statusMessage = "[復歸中] 步驟 1/4：啟動升降馬達 (Y7) 升至上端點 (X6 d0)...";
                }
                else
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = false;
                    _liftConfirmedAtTop = true;
                    _state = MachineState.Homing_RetractPusher;
                    _statusMessage = "[復歸中] 步驟 2/4：推料缸退回後端點 (X1 a0)...";
                }
                break;

            case MachineState.Homing_RetractPusher:
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = false;
                if (x[Mech03IoMap.X1_PusherBack_a0])
                {
                    if (x[Mech03IoMap.X5_VacuumSwitch_ps1])
                    {
                        _state = MachineState.Homing_RotateToZero;
                        _statusMessage = "[復歸中] 步驟 3/4：偵測到吸盤有料，旋轉缸轉至 0° (Y3+Y4 -> X2 b0) 安全排料...";
                    }
                    else
                    {
                        _state = MachineState.Homing_WaitMinDuration;
                        _statusMessage = "[復歸中] 步驟 4/4：機構已回原點，等待黃燈閃爍滿 3 秒...";
                    }
                }
                else
                {
                    _statusMessage = $"[復歸中] 步驟 2/4：等待推料缸後端點 X1(a0)=ON（目前 X0={(x[Mech03IoMap.X0_PusherFront_a1] ? "ON" : "OFF")}, X1={(x[Mech03IoMap.X1_PusherBack_a0] ? "ON" : "OFF")}, X6={(x[Mech03IoMap.X6_LiftTop_d0] ? "ON" : "OFF")}, X5={(x[Mech03IoMap.X5_VacuumSwitch_ps1] ? "ON" : "OFF")}）";
                }
                break;

            case MachineState.Homing_RotateToZero:
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;
                if (x[Mech03IoMap.X2_RotaryZero_b0])
                {
                    _releaseConfirmStartTime = null;
                    _state = MachineState.Homing_ReleasePart;
                    _statusMessage = "[復歸中] 步驟 3/4：已到 0°，真空吸盤放氣 (Y6) 排料...";
                }
                break;

            case MachineState.Homing_ReleasePart:
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;
                desiredY[Mech03IoMap.Y5_VacuumSuction_CPlus] = false;
                desiredY[Mech03IoMap.Y6_VacuumRelease_CMinus] = true;

                if (!x[Mech03IoMap.X5_VacuumSwitch_ps1])
                {
                    _releaseConfirmStartTime ??= now;
                    if (now - _releaseConfirmStartTime.Value >= ReleaseSettleDelay)
                    {
                        desiredY[Mech03IoMap.Y6_VacuumRelease_CMinus] = false;
                        desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = false;
                        desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = false;
                        _releaseConfirmStartTime = null;
                        _state = MachineState.Homing_WaitMinDuration;
                        _statusMessage = "[復歸中] 步驟 4/4：料件已安全排出，等待黃燈閃爍滿 3 秒...";
                    }
                }
                else
                {
                    _releaseConfirmStartTime = null;
                }
                break;

            case MachineState.Homing_WaitMinDuration:
                if (!atOrigin)
                {
                    _originLostCount++;
                    if (_originLostCount >= OriginLostDebounceThreshold)
                    {
                        _originLostCount = 0;
                        _state = MachineState.Homing_LiftUp;
                        _statusMessage = $"[復歸中] 等待期間原點條件連續喪失（X1={(x[Mech03IoMap.X1_PusherBack_a0] ? "ON" : "OFF")}, X6={(x[Mech03IoMap.X6_LiftTop_d0] ? "ON" : "OFF")}, X5={(x[Mech03IoMap.X5_VacuumSwitch_ps1] ? "ON" : "OFF")}），重新檢查原點...";
                        break;
                    }
                }
                else
                {
                    _originLostCount = 0;
                }

                TimeSpan elapsed = now - _homingStartTime;
                if (atOrigin && elapsed >= MinHomingDuration)
                {
                    _requiresHoming = false;
                    _originLostCount = 0;
                    _homingCompletedTime = now;
                    _state = MachineState.Standby;
                    _statusMessage = "復歸完成！機構已回到機械原點，進入待機狀態（GL 綠燈亮）。";
                }
                else
                {
                    double remain = Math.Max(0, (MinHomingDuration - elapsed).TotalSeconds);
                    _statusMessage = $"[復歸中] 機構已回原點，黃燈閃爍倒數 {remain:F1} 秒...";
                }
                break;
        }
    }

    private void HandleWork(bool[] x, bool startRisingEdge, DateTimeOffset now, bool[] desiredY)
    {
        switch (_state)
        {
            case MachineState.Work_WaitNextStep:
                ApplyHeldWorkOutputs(desiredY);
                if (startRisingEdge && _nextStepAfterPause.HasValue)
                {
                    _state = _nextStepAfterPause.Value;
                    _nextStepAfterPause = null;
                    _statusMessage = $"[調機步進] 繼續執行 {GetStateDisplayName(_state)}...";
                }
                break;

            case MachineState.Work_S1_PushOut:
                _holdPusherExtended = true;
                _holdRotaryTarget = false;
                _holdRotaryZero = false;
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = true;

                // 高速偵測 X10 上升緣次數（凹槽經過會觸發 2 次，實體面只觸發 1 次）
                bool currentX10 = x[Mech03IoMap.X10_PartDirSensor_s1];
                if (currentX10 && !_prevX10DuringPush)
                {
                    _x10PulseCount++;
                }
                _prevX10DuringPush = currentX10;

                _statusMessage = $"[{GetSubModeName(_activeWorkSubMode)}] S1 推料伸出 (Y0=ON)，高速監測 X10 次數={_x10PulseCount}，等待 X0 (a1)...";

                if (x[Mech03IoMap.X0_PusherFront_a1])
                {
                    _pickedDirectionLatched = false;
                    TransitionWorkStep(MachineState.Work_S2_RotateToPick, $"S1 推料到位完成（X10 偵測 {_x10PulseCount} 次）");
                }
                break;

            case MachineState.Work_S2_RotateToPick:
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = true;
                if (!_pickedDirectionLatched)
                {
                    // X10 偵測到 2 次以上（凹槽側）-> 開口朝右 (-90°, Y4=ON)；小於 2 次（實體面）-> 開口朝左 (+90°, Y3=ON)
                    bool detectedTwoPulses = _x10PulseCount >= 2;
                    _pickPlus90 = !detectedTwoPulses;
                    _pickedDirectionLatched = true;
                    string openingSide = _pickPlus90 ? "開口朝左 (+90°, Y3=ON)" : "開口朝右 (-90°, Y4=ON)";
                    _pendingDirectionDecisionLog = $"★【開口方向判別】X10(s1) 推料途中偵測次數 = {_x10PulseCount} 次（>=2次為凹槽朝右 / <2次為朝左）→ 判定：{openingSide}";
                }

                _holdRotaryTarget = true;
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = _pickPlus90;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = !_pickPlus90;

                string dirText = _pickPlus90 ? "開口朝左 → +90° (Y3=ON, 等 X3 b1)" : "開口朝右 → -90° (Y4=ON, 等 X4 b2)";
                _statusMessage = $"[{GetSubModeName(_activeWorkSubMode)}] S2 方向判別 (X10={_x10PulseCount}次)：{dirText}...";

                bool reachedPickAngle = _pickPlus90
                    ? x[Mech03IoMap.X3_RotaryPlus90_b1]
                    : x[Mech03IoMap.X4_RotaryMinus90_b2];

                if (reachedPickAngle)
                {
                    TransitionWorkStep(MachineState.Work_S3_LiftDown, $"S2 迴轉至 {(_pickPlus90 ? "+90°" : "-90°")} 到位");
                }
                break;

            case MachineState.Work_S3_LiftDown:
                _liftConfirmedAtTop = false;
                ApplyHeldWorkOutputs(desiredY);
                if (!x[Mech03IoMap.X7_LiftBottom_d1])
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = true;
                    _statusMessage = $"[{GetSubModeName(_activeWorkSubMode)}] S3 升降模組下降 (Y7=ON)，等待下端點 X7 (d1)...";
                }
                else
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = false;
                    TransitionWorkStep(MachineState.Work_S4_VacuumPick, "S3 升降下降到位");
                }
                break;

            case MachineState.Work_S4_VacuumPick:
                ApplyHeldWorkOutputs(desiredY);
                desiredY[Mech03IoMap.Y5_VacuumSuction_CPlus] = true;
                desiredY[Mech03IoMap.Y6_VacuumRelease_CMinus] = false;
                _statusMessage = $"[{GetSubModeName(_activeWorkSubMode)}] S4 真空吸盤吸料 (Y5=ON)，等待真空壓力開關 X5 (ps1)...";

                if (x[Mech03IoMap.X5_VacuumSwitch_ps1])
                {
                    desiredY[Mech03IoMap.Y5_VacuumSuction_CPlus] = false;
                    TransitionWorkStep(MachineState.Work_S5_LiftUpAndRetract, "S4 真空吸料完成");
                }
                break;

            case MachineState.Work_S5_LiftUpAndRetract:
                _holdPusherExtended = false;
                ApplyHeldWorkOutputs(desiredY);
                desiredY[Mech03IoMap.Y0_PusherExtend_A] = false;

                bool liftAtTop = x[Mech03IoMap.X6_LiftTop_d0];
                bool pusherAtBack = x[Mech03IoMap.X1_PusherBack_a0];
                desiredY[Mech03IoMap.Y7_LiftMotor_R1] = !liftAtTop;

                _statusMessage = $"[{GetSubModeName(_activeWorkSubMode)}] S5 升降上升 (d0={liftAtTop}) 並推料退回 (a0={pusherAtBack})...";

                if (liftAtTop && pusherAtBack)
                {
                    desiredY[Mech03IoMap.Y7_LiftMotor_R1] = false;
                    _liftConfirmedAtTop = true;
                    TransitionWorkStep(MachineState.Work_S6_RotateToZero, "S5 升降上位與推料退回完成");
                }
                break;

            case MachineState.Work_S6_RotateToZero:
                _holdRotaryTarget = false;
                _holdRotaryZero = true;
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;
                _statusMessage = $"[{GetSubModeName(_activeWorkSubMode)}] S6 迴轉缸轉至 0° 排料位 (Y3+Y4=ON)，等待 X2 (b0)...";

                if (x[Mech03IoMap.X2_RotaryZero_b0])
                {
                    _releaseConfirmStartTime = null;
                    TransitionWorkStep(MachineState.Work_S7_ReleasePart, "S6 迴轉至 0° 排料位完成");
                }
                break;

            case MachineState.Work_S7_ReleasePart:
                desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
                desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;
                desiredY[Mech03IoMap.Y5_VacuumSuction_CPlus] = false;
                desiredY[Mech03IoMap.Y6_VacuumRelease_CMinus] = true;
                _statusMessage = $"[{GetSubModeName(_activeWorkSubMode)}] S7 上位放氣排料 (Y6=ON)，等待 X5 (ps1)=OFF 並滑落...";

                if (!x[Mech03IoMap.X5_VacuumSwitch_ps1])
                {
                    _releaseConfirmStartTime ??= now;
                    if (now - _releaseConfirmStartTime.Value >= ReleaseSettleDelay)
                    {
                        desiredY[Mech03IoMap.Y6_VacuumRelease_CMinus] = false;
                        desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = false;
                        desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = false;
                        _holdRotaryZero = false;
                        _releaseConfirmStartTime = null;

                        _completedCycles++;
                        if (_activeWorkSubMode == WorkSubMode.ContinuousCycle && _completedCycles < ContinuousTargetCycles)
                        {
                            _x10PulseCount = 0;
                            _prevX10DuringPush = false;
                            _state = MachineState.Work_S1_PushOut;
                            _statusMessage = $"[連續循環] 已完成 {_completedCycles}/{ContinuousTargetCycles} 件，自動開始下一循環 S1...";
                        }
                        else
                        {
                            _state = MachineState.Standby;
                            _statusMessage = $"[{GetSubModeName(_activeWorkSubMode)}] 動作完成（共 {_completedCycles} 件），回到待機狀態（GL 綠燈亮）。";
                        }
                    }
                }
                else
                {
                    _releaseConfirmStartTime = null;
                }
                break;
        }
    }

    private void TransitionWorkStep(MachineState nextState, string completedStepMessage)
    {
        if (_activeWorkSubMode == WorkSubMode.StepTuning)
        {
            _nextStepAfterPause = nextState;
            _state = MachineState.Work_WaitNextStep;
            _statusMessage = $"[調機 # 暫停] {completedStepMessage}，請再次按下 ST/RST 執行下一步：{GetStateDisplayName(nextState)}";
        }
        else
        {
            _state = nextState;
        }
    }

    private void ApplyHeldWorkOutputs(bool[] desiredY)
    {
        if (_holdPusherExtended)
        {
            desiredY[Mech03IoMap.Y0_PusherExtend_A] = true;
        }

        if (_holdRotaryZero)
        {
            desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = true;
            desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = true;
        }
        else if (_holdRotaryTarget)
        {
            desiredY[Mech03IoMap.Y3_RotaryPlus90_B1] = _pickPlus90;
            desiredY[Mech03IoMap.Y4_RotaryMinus90_B2] = !_pickPlus90;
        }
    }

    private void ApplyIndicatorLamps(DateTimeOffset now, bool[] desiredY)
    {
        switch (_state)
        {
            case MachineState.Standby:
                desiredY[Mech03IoMap.Y17_GreenLamp_GL] = true;
                desiredY[Mech03IoMap.Y15_RedLamp_RL] = false;
                desiredY[Mech03IoMap.Y16_YellowLamp_YL] = false;
                break;

            case MachineState.Homing_LiftUp:
            case MachineState.Homing_RetractPusher:
            case MachineState.Homing_RotateToZero:
            case MachineState.Homing_ReleasePart:
            case MachineState.Homing_WaitMinDuration:
                long halfCycles = (long)((now - _homingStartTime).TotalMilliseconds / YellowLampBlinkHalfPeriod.TotalMilliseconds);
                desiredY[Mech03IoMap.Y16_YellowLamp_YL] = (halfCycles % 2) == 0;
                desiredY[Mech03IoMap.Y15_RedLamp_RL] = false;
                desiredY[Mech03IoMap.Y17_GreenLamp_GL] = false;
                break;

            case MachineState.Work_S1_PushOut:
            case MachineState.Work_S2_RotateToPick:
            case MachineState.Work_S3_LiftDown:
            case MachineState.Work_S4_VacuumPick:
            case MachineState.Work_S5_LiftUpAndRetract:
            case MachineState.Work_S6_RotateToZero:
            case MachineState.Work_S7_ReleasePart:
            case MachineState.Work_WaitNextStep:
                desiredY[Mech03IoMap.Y15_RedLamp_RL] = true;
                desiredY[Mech03IoMap.Y16_YellowLamp_YL] = false;
                desiredY[Mech03IoMap.Y17_GreenLamp_GL] = false;
                break;

            case MachineState.EmergencyStop:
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
            StateDisplayName: GetStateDisplayName(_state),
            StatusMessage: _statusMessage,
            IsAtOrigin: atOrigin,
            RequiresHoming: _requiresHoming,
            ActiveWorkSubMode: _activeWorkSubMode,
            CompletedCycles: _completedCycles,
            TargetCycles: targetCycles,
            PickDirectionPlus90: _pickedDirectionLatched ? _pickPlus90 : null,
            DirectionDecisionLog: _pendingDirectionDecisionLog,
            NextStepAfterPause: _nextStepAfterPause,
            DesiredY: desiredY);
    }

    public static string GetSubModeName(WorkSubMode mode) => mode switch
    {
        WorkSubMode.SingleCycle => "單一循環",
        WorkSubMode.ContinuousCycle => "連續循環 (4件)",
        WorkSubMode.StepTuning => "調機功能 (#步進)",
        _ => mode.ToString()
    };

    public static string GetStateDisplayName(MachineState state) => state switch
    {
        MachineState.Uninitialized => "未復歸 / 待機前確認",
        MachineState.EmergencyStop => "緊急停止 (EMS)",
        MachineState.Homing_LiftUp => "復歸 1/4：升降升至上端點 (d0)",
        MachineState.Homing_RetractPusher => "復歸 2/4：推料缸退回後端點 (a0)",
        MachineState.Homing_RotateToZero => "復歸 3/4：旋轉至 0° 安全排料",
        MachineState.Homing_ReleasePart => "復歸 3/4：吸盤放氣排料",
        MachineState.Homing_WaitMinDuration => "復歸 4/4：等待黃燈閃爍滿 3 秒",
        MachineState.Standby => "待機狀態 (GL 綠燈)",
        MachineState.Work_S1_PushOut => "S1 推料伸出 (#)",
        MachineState.Work_S2_RotateToPick => "S2 方向判別與迴轉定位 (#)",
        MachineState.Work_S3_LiftDown => "S3 升降下降至下端點 (#)",
        MachineState.Work_S4_VacuumPick => "S4 真空吸盤吸取料件 (#)",
        MachineState.Work_S5_LiftUpAndRetract => "S5 升降上升與推料退回 (#)",
        MachineState.Work_S6_RotateToZero => "S6 迴轉至 0° 排料位 (#)",
        MachineState.Work_S7_ReleasePart => "S7 上位放氣排料 (#)",
        MachineState.Work_WaitNextStep => "調機 # 暫停（等待 ST/RST）",
        _ => state.ToString()
    };
}
