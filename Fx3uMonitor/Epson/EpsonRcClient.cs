using System.Net.Sockets;
using System.Text;

namespace Fx3uMonitor.Epson;

/// <summary>
/// Epson RC+ 7.0 (SPEL+ Port #201 TCP/IP Server) 異步連線客戶端。
/// 負責發送抓取與擺放指令（YELLOW_LEFT / YELLOW_RIGHT / SILVER_LEFT / SILVER_RIGHT / ALL / HOME / STATUS），
/// 並在手臂將工件放入機丙第三題入料倉後接收 DONE:&lt;TYPE&gt; 通知事件。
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
