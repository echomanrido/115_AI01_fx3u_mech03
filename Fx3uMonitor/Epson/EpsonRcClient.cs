using System.Globalization;
using System.Net.Sockets;
using System.Text;

namespace Fx3uMonitor.Epson;

/// <summary>
/// Epson RC+ 7.0 雙視覺三變異檢測結果封包（來自 VIS_RESULT:...）。
/// </summary>
public sealed record EpsonVisionResult(
    string Mode,
    string Workpiece,
    double InDx,
    double InDy,
    double InDu,
    double PickDx,
    double PickDy,
    double PickDu,
    double FixDx,
    double FixDy,
    double FixDu,
    double ErrDx,
    double ErrDy,
    double ErrDist,
    double ErrDu,
    string Judgment,
    DateTimeOffset Timestamp);

/// <summary>
/// Epson RC+ 7.0 (SPEL+ Port #201 TCP/IP Server) 異步連線客戶端。
/// 負責發送抓取與擺放指令（YELLOW_LEFT / YELLOW_RIGHT / SILVER_LEFT / SILVER_RIGHT / ALL / HOME / VIS_ON / VIS_OFF / VIS_COMPARE / STATUS），
/// 並在手臂將工件放入機丙第三題入料倉後接收 DONE:&lt;TYPE&gt; 與 VIS_RESULT:... 視覺精度檢測通知事件。
/// </summary>
public sealed class EpsonRcClient : IDisposable
{
    public const string DefaultHost = "127.0.0.1";
    public const int DefaultPort = 2001;

    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveLoopTask;
    private bool _disposed;

    public bool IsConnected => _tcpClient is { Connected: true } && _stream is not null;

    public string EndpointInfo { get; private set; } = "尚未連線";

    public event Action<string>? LogEmitted;

    public event Action<bool, string>? ConnectionStateChanged;

    /// <summary>
    /// 當 Epson RC+ 7.0 完成抓取並將工件放入機丙第三題入料倉時觸發：
    /// (material: "plastic"|"metal", notchSide: "left"|"right", rawToken: "YELLOW_LEFT"|...)
    /// </summary>
    public event Action<string, string, string>? WorkpieceFed;

    /// <summary>
    /// 當 Epson RC+ 7.0 回傳上視覺補償開關狀態（VIS_STATE:ON/OFF 或 DONE:VIS_ON/OFF）時觸發。
    /// </summary>
    public event Action<bool>? TopVisionStateChanged;

    /// <summary>
    /// 當 Epson RC+ 7.0 完成一次雙視覺三變異檢測與入料/貼合時觸發。
    /// </summary>
    public event Action<EpsonVisionResult>? VisionResultReceived;

    public event Action<string>? RawLineReceived;

    public async Task ConnectAsync(string host = DefaultHost, int port = DefaultPort, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Disconnect();

        string normalizedHost = string.IsNullOrWhiteSpace(host) ? DefaultHost : host.Trim();
        var client = new TcpClient();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

        try
        {
            await client.ConnectAsync(normalizedHost, port, timeoutCts.Token).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            throw;
        }

        _tcpClient = client;
        _stream = client.GetStream();
        _receiveCts = new CancellationTokenSource();
        EndpointInfo = $"{normalizedHost}:{port}";

        LogEmitted?.Invoke($"[Epson RC+ 7.0] 已連線至 {EndpointInfo}");
        ConnectionStateChanged?.Invoke(true, EndpointInfo);

        _receiveLoopTask = Task.Run(() => ReceiveLoopAsync(_stream, _receiveCts.Token));
    }

    public void Disconnect()
    {
        bool wasConnected = IsConnected;

        try
        {
            _receiveCts?.Cancel();
        }
        catch
        {
            // 忽略取消例外
        }

        try
        {
            _stream?.Dispose();
        }
        catch
        {
            // 忽略關閉例外
        }

        try
        {
            _tcpClient?.Close();
            _tcpClient?.Dispose();
        }
        catch
        {
            // 忽略關閉例外
        }

        _stream = null;
        _tcpClient = null;
        _receiveCts?.Dispose();
        _receiveCts = null;
        _receiveLoopTask = null;
        EndpointInfo = "尚未連線";

        if (wasConnected)
        {
            LogEmitted?.Invoke("[Epson RC+ 7.0] 已斷開連線。");
            ConnectionStateChanged?.Invoke(false, EndpointInfo);
        }
    }

    public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!IsConnected || _stream is null)
        {
            throw new InvalidOperationException("尚未連線至 Epson RC+ 7.0 TCP Server。");
        }

        string cleanCmd = command.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(cleanCmd))
        {
            return;
        }

        byte[] bytes = Encoding.ASCII.GetBytes(cleanCmd + "\r\n");

        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_stream is null)
            {
                throw new InvalidOperationException("連線已中斷。");
            }

            await _stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            LogEmitted?.Invoke($"[Epson TX] {cleanCmd}");
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>
    /// 解析 Epson RC+ 7.0 回傳的 DONE:&lt;TOKEN&gt; 字串為材質與凹槽方向。
    /// </summary>
    public static bool TryParseFedWorkpiece(string line, out string material, out string notchSide, out string token)
    {
        material = string.Empty;
        notchSide = string.Empty;
        token = string.Empty;

        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        string trimmed = line.Trim().ToUpperInvariant();
        if (!trimmed.StartsWith("DONE:", StringComparison.Ordinal))
        {
            return false;
        }

        token = trimmed["DONE:".Length..].Trim();
        switch (token)
        {
            case "YELLOW_LEFT":
                material = "plastic";
                notchSide = "left";
                return true;
            case "YELLOW_RIGHT":
                material = "plastic";
                notchSide = "right";
                return true;
            case "SILVER_LEFT":
                material = "metal";
                notchSide = "left";
                return true;
            case "SILVER_RIGHT":
                material = "metal";
                notchSide = "right";
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// 解析 Epson RC+ 7.0 回傳的上視覺補償開關狀態（VIS_STATE:ON/OFF 或 DONE:VIS_ON/OFF）。
    /// </summary>
    public static bool TryParseTopVisionState(string line, out bool enabled)
    {
        enabled = false;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        string trimmed = line.Trim().ToUpperInvariant();
        if (trimmed is "VIS_STATE:ON" or "DONE:VIS_ON")
        {
            enabled = true;
            return true;
        }

        if (trimmed is "VIS_STATE:OFF" or "DONE:VIS_OFF")
        {
            enabled = false;
            return true;
        }

        return false;
    }

    /// <summary>
    /// 解析 Epson RC+ 7.0 回傳的雙視覺三變異檢測結果：
    /// VIS_RESULT:&lt;MODE&gt;|&lt;WORKPIECE&gt;|&lt;IN_X,Y,U&gt;|&lt;PICK_X,Y,U&gt;|&lt;FIX_X,Y,U&gt;|&lt;ERR_X,Y,DIST,U&gt;|&lt;PASS|NG&gt;
    /// </summary>
    public static bool TryParseVisionResult(string line, out EpsonVisionResult result)
    {
        result = null!;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        string trimmed = line.Trim();
        const string prefix = "VIS_RESULT:";
        if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string payload = trimmed[prefix.Length..];
        string[] parts = payload.Split('|');
        if (parts.Length < 7)
        {
            return false;
        }

        static bool TryParseVector(string text, int expectedCount, out double[] values)
        {
            values = Array.Empty<double>();
            string[] tokens = text.Split(',');
            if (tokens.Length < expectedCount)
            {
                return false;
            }

            var parsed = new double[expectedCount];
            for (int i = 0; i < expectedCount; i++)
            {
                if (!double.TryParse(tokens[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed[i]))
                {
                    return false;
                }
            }

            values = parsed;
            return true;
        }

        if (!TryParseVector(parts[2], 3, out double[] inVec) ||
            !TryParseVector(parts[3], 3, out double[] pickVec) ||
            !TryParseVector(parts[4], 3, out double[] fixVec) ||
            !TryParseVector(parts[5], 4, out double[] errVec))
        {
            return false;
        }

        result = new EpsonVisionResult(
            Mode: parts[0].Trim().ToUpperInvariant(),
            Workpiece: parts[1].Trim().ToUpperInvariant(),
            InDx: inVec[0],
            InDy: inVec[1],
            InDu: inVec[2],
            PickDx: pickVec[0],
            PickDy: pickVec[1],
            PickDu: pickVec[2],
            FixDx: fixVec[0],
            FixDy: fixVec[1],
            FixDu: fixVec[2],
            ErrDx: errVec[0],
            ErrDy: errVec[1],
            ErrDist: errVec[2],
            ErrDu: errVec[3],
            Judgment: parts[6].Trim().ToUpperInvariant(),
            Timestamp: DateTimeOffset.Now);

        return true;
    }

    private async Task ReceiveLoopAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        try
        {
            using var reader = new StreamReader(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
            while (!cancellationToken.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                string trimmed = line.Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                LogEmitted?.Invoke($"[Epson RX] {trimmed}");
                RawLineReceived?.Invoke(trimmed);

                if (TryParseTopVisionState(trimmed, out bool topVisionEnabled))
                {
                    TopVisionStateChanged?.Invoke(topVisionEnabled);
                }

                if (TryParseVisionResult(trimmed, out EpsonVisionResult visionResult))
                {
                    VisionResultReceived?.Invoke(visionResult);
                }

                if (TryParseFedWorkpiece(trimmed, out string material, out string notchSide, out string token))
                {
                    WorkpieceFed?.Invoke(material, notchSide, token);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 正常斷線
        }
        catch (Exception ex)
        {
            LogEmitted?.Invoke($"[Epson 錯誤] 接收中斷：{ex.Message}");
        }
        finally
        {
            if (!_disposed && !cancellationToken.IsCancellationRequested)
            {
                Disconnect();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Disconnect();
        _sendLock.Dispose();
    }
}
