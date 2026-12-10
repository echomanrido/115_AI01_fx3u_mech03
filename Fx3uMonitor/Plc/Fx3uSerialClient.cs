using System.IO.Ports;

namespace Fx3uMonitor.Plc;

/// <summary>
/// 獨立的三菱 PLC FX3U Serial Port 通訊類別。
/// 通訊參數固定為：9600 bps / 7 Data Bits / Even Parity / 1 Stop Bit。
/// </summary>
public sealed class Fx3uSerialClient : IFx3uPlcClient
{
    public const int DefaultBaudRate = 9600;
    public const int DefaultDataBits = 7;
    public const Parity DefaultParity = Parity.Even;
    public const StopBits DefaultStopBits = StopBits.One;

    private readonly SemaphoreSlim _ioLock = new(1, 1);
    private readonly int _timeoutMs;
    private SerialPort? _serialPort;
    private bool _disposed;

    public Fx3uSerialClient(int timeoutMs = 800)
    {
        _timeoutMs = timeoutMs;
    }

    public bool IsConnected => _serialPort is { IsOpen: true };

    public string ConnectionInfo => IsConnected && _serialPort is not null
        ? $"{_serialPort.PortName} ({DefaultBaudRate}, {DefaultDataBits}, Even, 1)"
        : "未連線";

    public event Action<string>? RawLogEmitted;

    public static string[] GetAvailablePorts()
    {
        return SerialPort.GetPortNames()
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public void Connect(string portName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(portName))
        {
            throw new ArgumentException("請選擇有效的 COM Port。", nameof(portName));
        }

        Disconnect();

        var port = new SerialPort(portName.Trim(), DefaultBaudRate, DefaultParity, DefaultDataBits, DefaultStopBits)
        {
            Handshake = Handshake.None,
            ReadTimeout = _timeoutMs,
            WriteTimeout = _timeoutMs,
            DtrEnable = true,
            RtsEnable = true
        };

        port.Open();
        port.DiscardInBuffer();
        port.DiscardOutBuffer();

        _serialPort = port;
        EmitLog($"[連線] 已開啟 {ConnectionInfo}");
    }

    public void Disconnect()
    {
        if (_serialPort is null)
        {
            return;
        }

        string portName = _serialPort.PortName;
        try
        {
            if (_serialPort.IsOpen)
            {
                _serialPort.Close();
            }
        }
        finally
        {
            _serialPort.Dispose();
            _serialPort = null;
            EmitLog($"[斷線] 已關閉 {portName}");
        }
    }

    public async Task<bool[]> ReadX0ToX17Async(CancellationToken cancellationToken = default)
    {
        byte[] response = await SendAndReceiveFrameAsync(
            Fx3uProtocol.ReadX0ToX17Command,
            "Read X0~X17",
            cancellationToken).ConfigureAwait(false);

        return Fx3uProtocol.Parse16PointsResponse(response, validateChecksum: true);
    }

    public async Task<bool[]> ReadY0ToY17Async(CancellationToken cancellationToken = default)
    {
        byte[] response = await SendAndReceiveFrameAsync(
            Fx3uProtocol.ReadY0ToY17Command,
            "Read Y0~Y17",
            cancellationToken).ConfigureAwait(false);

        return Fx3uProtocol.Parse16PointsResponse(response, validateChecksum: true);
    }

    public async Task<bool> ForceYAsync(int pointIndex, bool turnOn, CancellationToken cancellationToken = default)
    {
        byte[] command = Fx3uProtocol.BuildForceYCommand(pointIndex, turnOn);
        string pointName = Fx3uProtocol.GetPointName('Y', pointIndex);
        string actionLabel = $"Force {pointName} {(turnOn ? "ON" : "OFF")}";

        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            SerialPort port = EnsureConnectedPort();
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                port.DiscardInBuffer();

                EmitLog($"[TX] {actionLabel}: {Fx3uProtocol.ToHexString(command)}");
                port.Write(command, 0, command.Length);

                int reply = port.ReadByte();
                byte replyByte = (byte)reply;
                EmitLog($"[RX] {actionLabel}: {replyByte:X2} ({(replyByte == Fx3uProtocol.Ack ? "ACK" : replyByte == Fx3uProtocol.Nak ? "NAK" : "UNKNOWN")})");

                return replyByte == Fx3uProtocol.Ack;
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    private async Task<byte[]> SendAndReceiveFrameAsync(
        byte[] command,
        string label,
        CancellationToken cancellationToken)
    {
        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            SerialPort port = EnsureConnectedPort();
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                port.DiscardInBuffer();

                EmitLog($"[TX] {label}: {Fx3uProtocol.ToHexString(command)}");
                port.Write(command, 0, command.Length);

                byte[] buffer = ReadStxFrame(port, Fx3uProtocol.ReadResponseLength, cancellationToken);
                EmitLog($"[RX] {label}: {Fx3uProtocol.ToHexString(buffer)}");

                return buffer;
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    private static byte[] ReadStxFrame(SerialPort port, int expectedLength, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[expectedLength];
        int received = 0;

        // 先對齊起始位元組 STX (0x02)，略過可能的線路雜訊
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int b = port.ReadByte();
            if (b == Fx3uProtocol.Stx)
            {
                buffer[0] = Fx3uProtocol.Stx;
                received = 1;
                break;
            }

            if (b == Fx3uProtocol.Nak)
            {
                throw new IOException("PLC 回傳 NAK (0x15)，拒絕此指令。");
            }
        }

        while (received < expectedLength)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int count = port.Read(buffer, received, expectedLength - received);
            if (count <= 0)
            {
                throw new TimeoutException("讀取 PLC 回應逾時，資料不完整。");
            }
            received += count;
        }

        return buffer;
    }

    private SerialPort EnsureConnectedPort()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_serialPort is null || !_serialPort.IsOpen)
        {
            throw new InvalidOperationException("尚未連線至三菱 PLC FX3U。");
        }
        return _serialPort;
    }

    private void EmitLog(string message)
    {
        RawLogEmitted?.Invoke(message);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Disconnect();
        _ioLock.Dispose();
        _disposed = true;
    }
}
