using System.Diagnostics;
using Fx3uMonitor.Automation;

namespace Fx3uMonitor.Plc;

/// <summary>
/// 內建三菱 PLC FX3U 模擬器，方便在無實體 PLC 時測試 UI 燈號、強制按鈕與封包格式。
/// </summary>
public sealed class Fx3uSimulatorClient : IFx3uPlcClient
{
    private readonly object _sync = new();
    private readonly bool[] _xStates = new bool[Fx3uProtocol.PointCount];
    private readonly bool[] _yStates = new bool[Fx3uProtocol.PointCount];
    private bool _isConnected;

    // ===== 物理回饋模擬 (機丙第三題虛擬機構) =====
    private const int PhysicsTickMs = 40;
    private const int PusherStrokeMs = 600;
    private const int PusherRetractMs = 350;
    private const int RotaryMoveMs = 350;
    private const int LiftMoveMs = 450;
    private const int VacuumMoveMs = 200;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private System.Threading.Timer? _physicsTimer;

    private bool _pusherExtending;
    private long _pusherStartMs;
    private int _pusherPartK = 2;          // 本件料件方向：2=凹槽在左、1=凹槽在右（交替）
    private readonly Queue<int> _queuedPartK = new();
    private long _pusherRetractDueMs = -1;

    private int _rotaryCommand = 0;        // 0 / +1 / -1
    private long _rotaryDueMs = -1;

    private bool _liftMoving;
    private bool _liftMovingDown;
    private long _liftDueMs = -1;

    private bool _vacuumPending;
    private bool _vacuumTarget;
    private long _vacuumDueMs = -1;

    private double _simulationSpeed = 1.0;

    /// <summary>是否啟用背景物理回饋模擬（預設關閉，確保既有單元測試不受影響）。</summary>
    public bool EnablePhysicsSimulation { get; set; }

    /// <summary>模擬動作速度倍率（0.2x ~ 3.0x，預設 1.0x）。</summary>
    public double SimulationSpeed
    {
        get => _simulationSpeed;
        set => _simulationSpeed = Math.Clamp(value, 0.2, 3.0);
    }

    private int ScaledMs(int baseMs) => Math.Max(40, (int)Math.Round(baseMs / _simulationSpeed));

    /// <summary>
    /// 外部（Epson RC+ 7.0 或視覺辨識）投入工件至入料倉時，排入對應的真實凹槽方向：
    /// notchSide == "left" -> k = 2（凹槽在左，轉 -90°）；notchSide == "right" -> k = 1（凹槽在右，轉 +90°）。
    /// </summary>
    public void EnqueueWorkpieceDirection(string notchSide)
    {
        int k = string.Equals(notchSide, "right", StringComparison.OrdinalIgnoreCase) ? 1 : 2;
        lock (_sync)
        {
            _queuedPartK.Enqueue(k);
        }
    }

    /// <summary>
    /// 清空已排隊的外部入料方向佇列。
    /// </summary>
    public void ClearQueuedWorkpieces()
    {
        lock (_sync)
        {
            _queuedPartK.Clear();
        }
    }

    public Fx3uSimulatorClient(bool enablePhysicsSimulation = false)
    {
        EnablePhysicsSimulation = enablePhysicsSimulation;
    }

    public bool IsConnected => _isConnected;

    public string ConnectionInfo => _isConnected ? "模擬模式 (Virtual FX3U)" : "未連線";

    public event Action<string>? RawLogEmitted;

    public void Connect(string portName)
    {
        lock (_sync)
        {
            _isConnected = true;
            if (EnablePhysicsSimulation)
            {
                InitializePhysicsLocked();
                _physicsTimer = new System.Threading.Timer(_ => PhysicsTick(), null, PhysicsTickMs, PhysicsTickMs);
            }
        }
        EmitLog("[連線] 已啟動 FX3U 模擬器模式 (9600, 7, Even, 1 虛擬通道)");
    }

    public void Disconnect()
    {
        lock (_sync)
        {
            if (!_isConnected)
            {
                return;
            }
            _isConnected = false;
            _physicsTimer?.Dispose();
            _physicsTimer = null;
        }
        EmitLog("[斷線] 已關閉 FX3U 模擬器模式");
    }

    /// <summary>
    /// 模擬外部感測器切換指定 X 接點狀態。
    /// </summary>
    public bool ToggleSimulatedX(int pointIndex)
    {
        if (pointIndex < 0 || pointIndex >= Fx3uProtocol.PointCount)
        {
            throw new ArgumentOutOfRangeException(nameof(pointIndex));
        }

        bool newState;
        lock (_sync)
        {
            _xStates[pointIndex] = !_xStates[pointIndex];
            newState = _xStates[pointIndex];
        }

        string name = Fx3uProtocol.GetPointName('X', pointIndex);
        EmitLog($"[模擬輸入] {name} -> {(newState ? "ON" : "OFF")}");
        return newState;
    }

    public Task<bool[]> ReadX0ToX17Async(CancellationToken cancellationToken = default)
    {
        EnsureConnected();
        cancellationToken.ThrowIfCancellationRequested();

        byte[] response;
        lock (_sync)
        {
            UpdatePhysicsLocked();
            response = Fx3uProtocol.Build16PointsResponse(_xStates);
        }

        EmitLog($"[TX] Read X0~X17: {Fx3uProtocol.ToHexString(Fx3uProtocol.ReadX0ToX17Command)}");
        EmitLog($"[RX] Read X0~X17: {Fx3uProtocol.ToHexString(response)}");

        return Task.FromResult(Fx3uProtocol.Parse16PointsResponse(response, validateChecksum: true));
    }

    public Task<bool[]> ReadY0ToY17Async(CancellationToken cancellationToken = default)
    {
        EnsureConnected();
        cancellationToken.ThrowIfCancellationRequested();

        byte[] response;
        lock (_sync)
        {
            UpdatePhysicsLocked();
            response = Fx3uProtocol.Build16PointsResponse(_yStates);
        }

        EmitLog($"[TX] Read Y0~Y17: {Fx3uProtocol.ToHexString(Fx3uProtocol.ReadY0ToY17Command)}");
        EmitLog($"[RX] Read Y0~Y17: {Fx3uProtocol.ToHexString(response)}");

        return Task.FromResult(Fx3uProtocol.Parse16PointsResponse(response, validateChecksum: true));
    }

    public Task<bool> ForceYAsync(int pointIndex, bool turnOn, CancellationToken cancellationToken = default)
    {
        EnsureConnected();
        cancellationToken.ThrowIfCancellationRequested();

        byte[] command = Fx3uProtocol.BuildForceYCommand(pointIndex, turnOn);
        string name = Fx3uProtocol.GetPointName('Y', pointIndex);

        lock (_sync)
        {
            UpdatePhysicsLocked();
            bool previous = _yStates[pointIndex];
            _yStates[pointIndex] = turnOn;
            if (previous != turnOn)
            {
                OnYChangedLocked(pointIndex, turnOn);
            }
        }

        EmitLog($"[TX] Force {name} {(turnOn ? "ON" : "OFF")}: {Fx3uProtocol.ToHexString(command)}");
        EmitLog($"[RX] Force {name} {(turnOn ? "ON" : "OFF")}: 06 (ACK)");

        return Task.FromResult(true);
    }

    // ===== 物理回饋模擬實作 (呼叫端須持有 _sync 鎖) =====

    private void InitializePhysicsLocked()
    {
        Array.Clear(_xStates);
        Array.Clear(_yStates);
        _xStates[Mech03IoMap.X1_PusherBack_a0] = true;
        _xStates[Mech03IoMap.X6_LiftTop_d0] = true;
        _xStates[Mech03IoMap.X2_RotaryZero_b0] = true;
        _xStates[Mech03IoMap.X17_Ems_NC] = true;

        _pusherExtending = false;
        _pusherPartK = 2;
        _pusherRetractDueMs = -1;
        _rotaryCommand = 0;
        _rotaryDueMs = -1;
        _liftMoving = false;
        _liftDueMs = -1;
        _vacuumPending = false;
        _vacuumDueMs = -1;
    }

    private void PhysicsTick()
    {
        lock (_sync)
        {
            if (_isConnected)
            {
                UpdatePhysicsLocked();
            }
        }
    }

    private void OnYChangedLocked(int index, bool on)
    {
        if (!EnablePhysicsSimulation)
        {
            return;
        }

        long now = _clock.ElapsedMilliseconds;
        switch (index)
        {
            case Mech03IoMap.Y0_PusherExtend_A:
                if (on)
                {
                    if (_queuedPartK.Count > 0)
                    {
                        _pusherPartK = _queuedPartK.Dequeue();
                    }
                    _pusherExtending = true;
                    _pusherStartMs = now;
                    _pusherRetractDueMs = -1;
                    _xStates[Mech03IoMap.X1_PusherBack_a0] = false;
                }
                else
                {
                    _pusherExtending = false;
                    _xStates[Mech03IoMap.X0_PusherFront_a1] = false;
                    _xStates[Mech03IoMap.X10_PartDirSensor_s1] = false;
                    _pusherRetractDueMs = now + ScaledMs(PusherRetractMs);
                }
                break;

            case Mech03IoMap.Y3_RotaryPlus90_B1:
            case Mech03IoMap.Y4_RotaryMinus90_B2:
                bool y3 = _yStates[Mech03IoMap.Y3_RotaryPlus90_B1];
                bool y4 = _yStates[Mech03IoMap.Y4_RotaryMinus90_B2];
                int? command = y3 && y4 ? 0 : y3 ? 1 : y4 ? -1 : null;
                if (command is int cmd && cmd != _rotaryCommand)
                {
                    _rotaryCommand = cmd;
                    _xStates[Mech03IoMap.X2_RotaryZero_b0] = false;
                    _xStates[Mech03IoMap.X3_RotaryPlus90_b1] = false;
                    _xStates[Mech03IoMap.X4_RotaryMinus90_b2] = false;
                    _rotaryDueMs = now + ScaledMs(RotaryMoveMs);
                }
                break;

            case Mech03IoMap.Y7_LiftMotor_R1:
                if (on)
                {
                    if (!_liftMoving)
                    {
                        _liftMovingDown = _xStates[Mech03IoMap.X6_LiftTop_d0];
                        _xStates[Mech03IoMap.X6_LiftTop_d0] = false;
                        _xStates[Mech03IoMap.X7_LiftBottom_d1] = false;
                        _liftMoving = true;
                        _liftDueMs = now + ScaledMs(LiftMoveMs);
                    }
                }
                else
                {
                    // 中途斷電：停在中間位置（兩端點皆 OFF）
                    _liftMoving = false;
                    _liftDueMs = -1;
                }
                break;

            case Mech03IoMap.Y5_VacuumSuction_CPlus:
                if (on)
                {
                    _vacuumPending = true;
                    _vacuumTarget = true;
                    _vacuumDueMs = now + ScaledMs(VacuumMoveMs);
                }
                else if (_vacuumPending && _vacuumTarget)
                {
                    _vacuumPending = false;
                }
                break;

            case Mech03IoMap.Y6_VacuumRelease_CMinus:
                if (on)
                {
                    _vacuumPending = true;
                    _vacuumTarget = false;
                    _vacuumDueMs = now + ScaledMs(VacuumMoveMs);
                }
                else if (_vacuumPending && !_vacuumTarget)
                {
                    _vacuumPending = false;
                }
                break;
        }
    }

    private void UpdatePhysicsLocked()
    {
        if (!EnablePhysicsSimulation || !_isConnected)
        {
            return;
        }

        long now = _clock.ElapsedMilliseconds;

        // 推料缸 A：伸出行程與 s1 脈衝（依模擬速度倍率縮放）
        if (_pusherExtending)
        {
            double t = (now - _pusherStartMs) * _simulationSpeed;
            bool s1;
            if (_pusherPartK >= 2)
            {
                // k=2：ON(180~270) OFF(270~350) ON(350~430) OFF(430~)，每階段 >= 80ms
                s1 = (t >= 180 && t < 270) || (t >= 350 && t < 430);
            }
            else
            {
                // k=1：ON(220~330) OFF(330~)
                s1 = t >= 220 && t < 330;
            }
            _xStates[Mech03IoMap.X10_PartDirSensor_s1] = s1;

            if (t >= PusherStrokeMs)
            {
                _xStates[Mech03IoMap.X0_PusherFront_a1] = true;
            }
        }
        else if (_pusherRetractDueMs >= 0 && now >= _pusherRetractDueMs)
        {
            _pusherRetractDueMs = -1;
            _xStates[Mech03IoMap.X1_PusherBack_a0] = true;
            _pusherPartK = _pusherPartK >= 2 ? 1 : 2; // 切換下一件料件方向
        }

        // 迴轉缸 B
        if (_rotaryDueMs >= 0 && now >= _rotaryDueMs)
        {
            _rotaryDueMs = -1;
            _xStates[Mech03IoMap.X2_RotaryZero_b0] = _rotaryCommand == 0;
            _xStates[Mech03IoMap.X3_RotaryPlus90_b1] = _rotaryCommand == 1;
            _xStates[Mech03IoMap.X4_RotaryMinus90_b2] = _rotaryCommand == -1;
        }

        // 升降模組 D
        if (_liftMoving && now >= _liftDueMs)
        {
            _liftMoving = false;
            _liftDueMs = -1;
            _xStates[_liftMovingDown ? Mech03IoMap.X7_LiftBottom_d1 : Mech03IoMap.X6_LiftTop_d0] = true;
        }

        // 真空吸盤 C
        if (_vacuumPending && now >= _vacuumDueMs)
        {
            _vacuumPending = false;
            _xStates[Mech03IoMap.X5_VacuumSwitch_ps1] = _vacuumTarget;
        }
    }

    private void EnsureConnected()
    {
        if (!_isConnected)
        {
            throw new InvalidOperationException("模擬器尚未連線。");
        }
    }

    private void EmitLog(string message)
    {
        RawLogEmitted?.Invoke(message);
    }

    public void Dispose()
    {
        Disconnect();
    }
}
