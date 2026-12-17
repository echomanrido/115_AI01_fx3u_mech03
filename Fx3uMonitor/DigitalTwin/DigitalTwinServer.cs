using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Fx3uMonitor.DigitalTwin;

/// <summary>
/// 3D 數位孿生本機 HTTP + WebSocket 伺服器。
/// 提供 Web3D 靜態網頁資源、REST 狀態查詢 (/api/state) 以及即時 WebSocket 推播 (/ws)。
/// </summary>
public sealed class DigitalTwinServer : IDisposable
{
    public const int DefaultPort = 5088;

    private readonly object _lifecycleLock = new();
    private readonly object _stateLock = new();
    private readonly string? _customWebRoot;
    private readonly ConcurrentDictionary<Guid, WebSocketClient> _clients = new();

    private HttpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoopTask;
    private DigitalTwinStateDto _latestState;
    private byte[] _latestStateUtf8;
    private bool _disposed;

    public int Port { get; }

    public string BaseUrl => $"http://localhost:{Port}/";

    public bool IsRunning
    {
        get
        {
            lock (_lifecycleLock)
            {
                return _listener is { IsListening: true };
            }
        }
    }

    public int ConnectedWebSocketCount => _clients.Count;

    public DigitalTwinStateDto LatestState
    {
        get
        {
            lock (_stateLock)
            {
                return _latestState;
            }
        }
    }

    public event Action<string>? LogEmitted;

    public event Action<VisionCommandDto>? VisionCommandReceived;

    public DigitalTwinServer(int port = DefaultPort, string? webRootDirectory = null)
    {
        if (port is <= 0 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "連接埠號必須介於 1 與 65535 之間。");
        }

        Port = port;
        _customWebRoot = string.IsNullOrWhiteSpace(webRootDirectory) ? null : Path.GetFullPath(webRootDirectory);
        _latestState = DigitalTwinStateDto.CreateDefault();
        _latestStateUtf8 = JsonSerializer.SerializeToUtf8Bytes(_latestState, DigitalTwinStateDto.SerializerOptions);
    }

    /// <summary>
    /// 啟動本機 HTTP 與 WebSocket 監聽伺服器。若連接埠被佔用將拋出說明性的例外。
    /// </summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_lifecycleLock)
        {
            if (_listener is { IsListening: true })
            {
                return;
            }

            var listener = new HttpListener();
            listener.Prefixes.Add(BaseUrl);

            try
            {
                listener.Start();
            }
            catch (HttpListenerException ex)
            {
                listener.Close();
                throw new InvalidOperationException(
                    $"無法啟動 3D 數位孿生伺服器 ({BaseUrl})，連接埠 {Port} 可能已被其他程式佔用或權限不足：{ex.Message}",
                    ex);
            }

            _listener = listener;
            _cts = new CancellationTokenSource();
            _acceptLoopTask = Task.Run(() => AcceptLoopAsync(listener, _cts.Token));
        }

        EmitLog($"[3D 數位孿生] 伺服器已啟動：{BaseUrl}（Web3D 目錄：{ResolveWebRootDirectory() ?? "未找到"}）");
    }

    /// <summary>
    /// 安全停止伺服器並關閉所有 WebSocket 連線。
    /// </summary>
    public void Stop()
    {
        HttpListener? listenerToClose;
        CancellationTokenSource? ctsToCancel;
        Task? loopTask;

        lock (_lifecycleLock)
        {
            listenerToClose = _listener;
            ctsToCancel = _cts;
            loopTask = _acceptLoopTask;

            _listener = null;
            _cts = null;
            _acceptLoopTask = null;
        }

        if (ctsToCancel is not null)
        {
            try
            {
                ctsToCancel.Cancel();
            }
            catch
            {
                // 忽略重複取消例外
            }
        }

        if (listenerToClose is not null)
        {
            try
            {
                if (listenerToClose.IsListening)
                {
                    listenerToClose.Stop();
                }
                listenerToClose.Close();
            }
            catch
            {
                // 忽略關閉時的例外
            }
        }

        // 關閉所有現存 WebSocket 客戶端
        foreach (var kvp in _clients)
        {
            if (_clients.TryRemove(kvp.Key, out var client))
            {
                client.AbortAndDispose();
            }
        }

        if (loopTask is not null)
        {
            try
            {
                loopTask.Wait(TimeSpan.FromSeconds(1));
            }
            catch
            {
                // 忽略背景工作取消例外
            }
        }

        ctsToCancel?.Dispose();

        if (listenerToClose is not null)
        {
            EmitLog($"[3D 數位孿生] 伺服器已停止 ({BaseUrl})。");
        }
    }

    /// <summary>
    /// 更新最新機台狀態，並即時廣播 JSON 給所有連線中的 WebSocket 客戶端。
    /// </summary>
    public void BroadcastState(DigitalTwinStateDto state)
    {
        ArgumentNullException.ThrowIfNull(state);

        // 確保 X/Y 陣列長度一定為 16
        state.X = DigitalTwinStateDto.NormalizePointArray(state.X);
        state.Y = DigitalTwinStateDto.NormalizePointArray(state.Y);

        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(state, DigitalTwinStateDto.SerializerOptions);

        lock (_stateLock)
        {
            _latestState = state;
            _latestStateUtf8 = payload;
        }

        if (_clients.IsEmpty)
        {
            return;
        }

        CancellationToken token = _cts?.Token ?? CancellationToken.None;
        foreach (var kvp in _clients)
        {
            Guid clientId = kvp.Key;
            WebSocketClient client = kvp.Value;
            _ = SendToClientSafeAsync(clientId, client, payload, token);
        }
    }

    private async Task AcceptLoopAsync(HttpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (HttpListenerException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (InvalidOperationException)
            {
                break;
            }
            catch (Exception ex)
            {
                EmitLog($"[3D 數位孿生] 接收連線異常：{ex.Message}");
                continue;
            }

            _ = Task.Run(() => HandleRequestAsync(context, cancellationToken), cancellationToken);
        }
    }

    private async Task HandleRequestAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        string rawPath = context.Request.Url?.AbsolutePath ?? "/";
        string normalizedPath = rawPath.TrimEnd('/');
        if (string.IsNullOrEmpty(normalizedPath))
        {
            normalizedPath = "/";
        }

        try
        {
            // 1. WebSocket 路由：GET /ws
            if (normalizedPath.Equals("/ws", StringComparison.OrdinalIgnoreCase))
            {
                await HandleWebSocketAsync(context, cancellationToken).ConfigureAwait(false);
                return;
            }

            // 2. REST 狀態查詢路由：GET /api/state
            if (normalizedPath.Equals("/api/state", StringComparison.OrdinalIgnoreCase))
            {
                await HandleApiStateAsync(context, cancellationToken).ConfigureAwait(false);
                return;
            }

            // 2.2. 視覺辨識控制路由：POST /api/vision
            if (normalizedPath.Equals("/api/vision", StringComparison.OrdinalIgnoreCase))
            {
                await HandleApiVisionAsync(context, cancellationToken).ConfigureAwait(false);
                return;
            }

            // 2.5. 原始碼反白追蹤查詢路由：GET /api/source?lang=cs|js
            if (normalizedPath.Equals("/api/source", StringComparison.OrdinalIgnoreCase))
            {
                await HandleApiSourceAsync(context, cancellationToken).ConfigureAwait(false);
                return;
            }

            // 3. 靜態檔案路由：GET /, /index.html, /style.css, /app.js, /mech03_scene.js ...
            await HandleStaticFileAsync(context, rawPath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            EmitLog($"[3D 數位孿生] 處理請求 {rawPath} 失敗：{ex.Message}");
            TrySendTextResponse(context.Response, HttpStatusCode.InternalServerError, "Internal Server Error");
        }
    }

    private async Task HandleApiStateAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        HttpListenerResponse response = context.Response;
        response.Headers["Access-Control-Allow-Origin"] = "*";
        response.Headers["Access-Control-Allow-Methods"] = "GET, OPTIONS";
        response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
        response.Headers["Cache-Control"] = "no-store";

        if (context.Request.HttpMethod.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
        {
            response.StatusCode = (int)HttpStatusCode.NoContent;
            response.Close();
            return;
        }

        byte[] payload;
        lock (_stateLock)
        {
            payload = _latestStateUtf8;
        }

        response.StatusCode = (int)HttpStatusCode.OK;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength64 = payload.Length;
        await response.OutputStream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
        response.Close();
    }

    private async Task HandleApiVisionAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        HttpListenerResponse response = context.Response;
        response.Headers["Access-Control-Allow-Origin"] = "*";
        response.Headers["Access-Control-Allow-Methods"] = "POST, OPTIONS";
        response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
        response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";

        if (context.Request.HttpMethod.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
        {
            response.StatusCode = (int)HttpStatusCode.NoContent;
            response.Close();
            return;
        }

        if (!context.Request.HttpMethod.Equals("POST", StringComparison.OrdinalIgnoreCase))
        {
            TrySendTextResponse(response, HttpStatusCode.MethodNotAllowed, "僅支援 POST /api/vision。");
            return;
        }

        VisionCommandDto? cmd;
        try
        {
            using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding ?? Encoding.UTF8);
            string body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            cmd = JsonSerializer.Deserialize<VisionCommandDto>(body, DigitalTwinStateDto.SerializerOptions);
        }
        catch (Exception ex)
        {
            TrySendTextResponse(response, HttpStatusCode.BadRequest, $"無效的 JSON 格式：{ex.Message}");
            return;
        }

        if (cmd is null)
        {
            TrySendTextResponse(response, HttpStatusCode.BadRequest, "缺少視覺指令內容。");
            return;
        }

        cmd.Label = DigitalTwinStateDto.NormalizeVisionLabel(cmd.Label);
        VisionCommandReceived?.Invoke(cmd);

        byte[] okPayload = Encoding.UTF8.GetBytes("{\"ok\":true}");
        response.StatusCode = (int)HttpStatusCode.OK;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength64 = okPayload.Length;
        await response.OutputStream.WriteAsync(okPayload, cancellationToken).ConfigureAwait(false);
        response.Close();
    }

    private async Task HandleApiSourceAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        HttpListenerResponse response = context.Response;
        response.Headers["Access-Control-Allow-Origin"] = "*";
        response.Headers["Access-Control-Allow-Methods"] = "GET, OPTIONS";
        response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
        response.Headers["Cache-Control"] = "no-store";

        if (context.Request.HttpMethod.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
        {
            response.StatusCode = (int)HttpStatusCode.NoContent;
            response.Close();
            return;
        }

        string lang = (context.Request.QueryString["lang"] ?? "cs").Trim().ToLowerInvariant();
        bool isJs = lang is "js" or "javascript";

        string? filePath = isJs
            ? SourceCodeMapper.ResolveJavaScriptAppPath()
            : SourceCodeMapper.ResolveCSharpControllerPath();

        if (filePath is null || !File.Exists(filePath))
        {
            TrySendTextResponse(response, HttpStatusCode.NotFound, $"找不到原始碼檔案 ({lang})。");
            return;
        }

        string[] lines = await File.ReadAllLinesAsync(filePath, cancellationToken).ConfigureAwait(false);
        Dictionary<string, int> stepLineMap = isJs
            ? SourceCodeMapper.BuildJavaScriptStepLineMap(lines)
            : SourceCodeMapper.BuildCSharpStepLineMap(lines);

        var dto = new
        {
            lang = isJs ? "js" : "cs",
            fileName = isJs ? "Fx3uMonitor/Web3D/app.js" : "Fx3uMonitor/Automation/Mech03Controller.cs",
            lines,
            stepLineMap
        };

        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(dto, DigitalTwinStateDto.SerializerOptions);
        response.StatusCode = (int)HttpStatusCode.OK;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength64 = payload.Length;
        await response.OutputStream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
        response.Close();
    }

    private async Task HandleWebSocketAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        if (!context.Request.IsWebSocketRequest)
        {
            TrySendTextResponse(context.Response, HttpStatusCode.BadRequest, "此端點僅接受 WebSocket 連線。");
            return;
        }

        HttpListenerWebSocketContext wsContext;
        try
        {
            wsContext = await context.AcceptWebSocketAsync(subProtocol: null).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            EmitLog($"[3D 數位孿生] WebSocket 升級失敗：{ex.Message}");
            TrySendTextResponse(context.Response, HttpStatusCode.InternalServerError, "WebSocket 升級失敗。");
            return;
        }

        var clientId = Guid.NewGuid();
        var client = new WebSocketClient(wsContext.WebSocket);
        _clients[clientId] = client;

        try
        {
            // 連線成功後立刻推送一次最新狀態
            byte[] initialPayload;
            lock (_stateLock)
            {
                initialPayload = _latestStateUtf8;
            }

            await client.SendAsync(initialPayload, cancellationToken).ConfigureAwait(false);

            // 持續傾聽前端 Close 訊框（或心跳訊息）以偵測斷線
            byte[] receiveBuffer = new byte[1024];
            while (client.Socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                WebSocketReceiveResult result = await client.Socket
                    .ReceiveAsync(new ArraySegment<byte>(receiveBuffer), cancellationToken)
                    .ConfigureAwait(false);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    if (client.Socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    {
                        await client.Socket
                            .CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed by client", CancellationToken.None)
                            .ConfigureAwait(false);
                    }
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 伺服器停止時正常退出
        }
        catch (WebSocketException)
        {
            // 瀏覽器分頁關閉或網路中斷屬正常現象
        }
        finally
        {
            if (_clients.TryRemove(clientId, out var removed))
            {
                removed.AbortAndDispose();
            }
        }
    }

    private async Task HandleStaticFileAsync(HttpListenerContext context, string rawPath, CancellationToken cancellationToken)
    {
        if (!context.Request.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase)
            && !context.Request.HttpMethod.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
        {
            TrySendTextResponse(context.Response, HttpStatusCode.MethodNotAllowed, "Method Not Allowed");
            return;
        }

        string? webRoot = ResolveWebRootDirectory();
        if (webRoot is null)
        {
            TrySendTextResponse(context.Response, HttpStatusCode.NotFound, "找不到 Web3D 靜態資源目錄。");
            return;
        }

        string relativePath = rawPath == "/" ? "index.html" : rawPath.TrimStart('/');
        relativePath = Uri.UnescapeDataString(relativePath);

        string candidatePath = Path.GetFullPath(Path.Combine(webRoot, relativePath));
        string normalizedRoot = Path.GetFullPath(webRoot);
        if (!normalizedRoot.EndsWith(Path.DirectorySeparatorChar))
        {
            normalizedRoot += Path.DirectorySeparatorChar;
        }

        // 防止目錄穿越攻擊 (Path Traversal)
        if (!candidatePath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            TrySendTextResponse(context.Response, HttpStatusCode.Forbidden, "Forbidden");
            return;
        }

        if (!File.Exists(candidatePath))
        {
            TrySendTextResponse(context.Response, HttpStatusCode.NotFound, $"找不到資源：{rawPath}");
            return;
        }

        byte[] content = await File.ReadAllBytesAsync(candidatePath, cancellationToken).ConfigureAwait(false);

        HttpListenerResponse response = context.Response;
        response.StatusCode = (int)HttpStatusCode.OK;
        response.ContentType = GetContentType(candidatePath);
        response.Headers["Cache-Control"] = "no-cache";
        response.ContentLength64 = content.Length;

        if (!context.Request.HttpMethod.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
        {
            await response.OutputStream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
        }

        response.Close();
    }

    private async Task SendToClientSafeAsync(Guid clientId, WebSocketClient client, byte[] payload, CancellationToken cancellationToken)
    {
        try
        {
            if (client.Socket.State != WebSocketState.Open)
            {
                if (_clients.TryRemove(clientId, out var stale))
                {
                    stale.AbortAndDispose();
                }
                return;
            }

            await client.SendAsync(payload, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            if (_clients.TryRemove(clientId, out var broken))
            {
                broken.AbortAndDispose();
            }
        }
    }

    /// <summary>
    /// 優先從 AppContext.BaseDirectory/Web3D 尋找靜態檔案目錄；若找不到則向上回退至專案目錄的 Web3D。
    /// </summary>
    internal string? ResolveWebRootDirectory()
    {
        if (_customWebRoot is not null && Directory.Exists(_customWebRoot))
        {
            return _customWebRoot;
        }

        string baseWeb3D = Path.Combine(AppContext.BaseDirectory, "Web3D");
        if (Directory.Exists(baseWeb3D))
        {
            return baseWeb3D;
        }

        // 開發階段回退：向上搜尋 Fx3uMonitor/Web3D 或 Web3D
        DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 6 && dir is not null; i++)
        {
            string directCandidate = Path.Combine(dir.FullName, "Web3D");
            if (Directory.Exists(directCandidate))
            {
                return directCandidate;
            }

            string projectCandidate = Path.Combine(dir.FullName, "Fx3uMonitor", "Web3D");
            if (Directory.Exists(projectCandidate))
            {
                return projectCandidate;
            }

            dir = dir.Parent;
        }

        return null;
    }

    private static string GetContentType(string filePath)
    {
        return Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".html" or ".htm" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" or ".mjs" => "application/javascript; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".ico" => "image/x-icon",
            _ => "application/octet-stream"
        };
    }

    private static void TrySendTextResponse(HttpListenerResponse response, HttpStatusCode statusCode, string message)
    {
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(message);
            response.StatusCode = (int)statusCode;
            response.ContentType = "text/plain; charset=utf-8";
            response.ContentLength64 = bytes.Length;
            response.OutputStream.Write(bytes, 0, bytes.Length);
            response.Close();
        }
        catch
        {
            // 忽略回應已關閉時的例外
        }
    }

    private void EmitLog(string message)
    {
        LogEmitted?.Invoke(message);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }

    private sealed class WebSocketClient
    {
        private readonly SemaphoreSlim _sendLock = new(1, 1);
        private int _disposed;

        public WebSocket Socket { get; }

        public WebSocketClient(WebSocket socket)
        {
            Socket = socket;
        }

        public async Task SendAsync(byte[] payload, CancellationToken cancellationToken)
        {
            if (Volatile.Read(ref _disposed) != 0 || Socket.State != WebSocketState.Open)
            {
                return;
            }

            await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (Volatile.Read(ref _disposed) != 0 || Socket.State != WebSocketState.Open)
                {
                    return;
                }

                await Socket.SendAsync(
                    new ArraySegment<byte>(payload),
                    WebSocketMessageType.Text,
                    endOfMessage: true,
                    cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        public void AbortAndDispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            try
            {
                Socket.Abort();
            }
            catch
            {
                // 忽略中止例外
            }

            try
            {
                Socket.Dispose();
            }
            catch
            {
                // 忽略釋放例外
            }

            _sendLock.Dispose();
        }
    }
}
