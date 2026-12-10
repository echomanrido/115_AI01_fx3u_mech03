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

    public bool IsConnected => _isConnected;

    public string ConnectionInfo => _isConnected ? "模擬模式 (Virtual FX3U)" : "未連線";

    public event Action<string>? RawLogEmitted;

    public void Connect(string portName)
    {
        lock (_sync)
        {
            _isConnected = true;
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
            _yStates[pointIndex] = turnOn;
        }

        EmitLog($"[TX] Force {name} {(turnOn ? "ON" : "OFF")}: {Fx3uProtocol.ToHexString(command)}");
        EmitLog($"[RX] Force {name} {(turnOn ? "ON" : "OFF")}: 06 (ACK)");

        return Task.FromResult(true);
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
