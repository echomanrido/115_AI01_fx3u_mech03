using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Fx3uMonitor.DigitalTwin;

/// <summary>
/// 3D 數位孿生與視覺辨識內建 Web Server（基於 ASP.NET Core Kestrel）。
/// 同時支援 HTTP / HTTPS、WebSocket (WS / WSS)、以及本機 / 區域網路 (0.0.0.0) 連線。
/// 提供 Web3D 靜態網頁資源、REST 狀態查詢 (/api/state)、視覺控制 (/api/vision)、
/// 原始碼反白查詢 (/api/source) 以及即時 WebSocket 推播 (/ws)。
/// </summary>
public sealed class DigitalTwinServer : IDisposable
{
    public const int DefaultPort = 5088;
    public const int DefaultHttpsPort = 5443;

    private readonly object _lifecycleLock = new();
    private readonly object _stateLock = new();
    private readonly string? _customWebRoot;
    private readonly ConcurrentDictionary<Guid, WebSocketClient> _clients = new();

    private WebApplication? _app;
    private X509Certificate2? _httpsCertificate;
    private CancellationTokenSource? _cts;
    private DigitalTwinStateDto _latestState;
    private byte[] _latestStateUtf8;
    private bool _isRunning;
    private bool _disposed;

    public int Port { get; }

    public int? HttpsPort { get; }

    public bool ListenOnAnyIp { get; }

    public bool IsHttpsEnabled => HttpsPort.HasValue;

    public string BaseUrl => $"http://localhost:{Port}/";

    public string? HttpsBaseUrl => HttpsPort.HasValue ? $"https://localhost:{HttpsPort.Value}/" : null;

    public bool IsRunning
    {
        get
        {
            lock (_lifecycleLock)
            {
                return _isRunning;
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

    public Func<string[]>? AvailablePortsProvider { get; set; }

    public Func<RemoteControlCommandDto, Task<RemoteControlResultDto>>? RemoteControlHandler { get; set; }

    public DigitalTwinServer(
        int port = DefaultPort,
        string? webRootDirectory = null,
        int? httpsPort = null,
        bool listenOnAnyIp = false)
    {
        if (port is <= 0 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "HTTP 連接埠號必須介於 1 與 65535 之間。");
        }

        if (httpsPort.HasValue && (httpsPort.Value is <= 0 or > 65535))
        {
            throw new ArgumentOutOfRangeException(nameof(httpsPort), "HTTPS 連接埠號必須介於 1 與 65535 之間。");
        }

        if (httpsPort.HasValue && httpsPort.Value == port)
        {
            throw new ArgumentException("HTTPS 連接埠號不可與 HTTP 連接埠號相同。", nameof(httpsPort));
        }

        Port = port;
        HttpsPort = httpsPort;
        ListenOnAnyIp = listenOnAnyIp;
        _customWebRoot = string.IsNullOrWhiteSpace(webRootDirectory) ? null : Path.GetFullPath(webRootDirectory);
        _latestState = DigitalTwinStateDto.CreateDefault();
        _latestStateUtf8 = JsonSerializer.SerializeToUtf8Bytes(_latestState, DigitalTwinStateDto.SerializerOptions);
    }

    /// <summary>
    /// 取得可供本機與區域網路連線的所有網址清單（含 3D 首頁與視覺頁面）。
    /// </summary>
    public IReadOnlyList<string> GetAccessibleUrls()
    {
        var urls = new List<string>();
        if (HttpsPort.HasValue)
        {
            urls.Add($"https://localhost:{HttpsPort.Value}/monitor.html");
            urls.Add($"https://localhost:{HttpsPort.Value}/");
            urls.Add($"https://localhost:{HttpsPort.Value}/vision.html");
        }

        urls.Add($"http://localhost:{Port}/monitor.html");
        urls.Add($"http://localhost:{Port}/");

        if (ListenOnAnyIp)
        {
            foreach (IPAddress ip in SelfSignedCertificateFactory.GetLocalLanIpv4Addresses())
            {
                if (HttpsPort.HasValue)
                {
                    urls.Add($"https://{ip}:{HttpsPort.Value}/monitor.html");
                    urls.Add($"https://{ip}:{HttpsPort.Value}/");
                    urls.Add($"https://{ip}:{HttpsPort.Value}/vision.html");
                }
                else
                {
                    urls.Add($"http://{ip}:{Port}/monitor.html");
                    urls.Add($"http://{ip}:{Port}/");
                }
            }
        }

        return urls;
    }

    /// <summary>
    /// 啟動 Kestrel HTTP / HTTPS 與 WebSocket 伺服器。若連接埠被佔用將拋出說明性的例外。
    /// </summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_lifecycleLock)
        {
            if (_isRunning)
            {
                return;
            }

            X509Certificate2? cert = null;
            WebApplication? app = null;
            CancellationTokenSource? cts = null;

            try
            {
                if (HttpsPort.HasValue)
                {
                    cert = SelfSignedCertificateFactory.CreateDevelopmentCertificate();
                }

                WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
                {
                    Args = Array.Empty<string>()
                });

                builder.Logging.ClearProviders();

                builder.WebHost.ConfigureKestrel(options =>
                {
                    options.AddServerHeader = false;

                    if (ListenOnAnyIp)
                    {
                        options.ListenAnyIP(Port);
                        if (HttpsPort.HasValue && cert is not null)
                        {
                            options.ListenAnyIP(HttpsPort.Value, listenOptions => listenOptions.UseHttps(cert));
                        }
                    }
                    else
                    {
                        options.ListenLocalhost(Port);
                        if (HttpsPort.HasValue && cert is not null)
                        {
                            options.ListenLocalhost(HttpsPort.Value, listenOptions => listenOptions.UseHttps(cert));
                        }
                    }
                });

                app = builder.Build();
                app.UseWebSockets(new WebSocketOptions
                {
                    KeepAliveInterval = TimeSpan.FromSeconds(25)
                });

                cts = new CancellationTokenSource();
                CancellationToken serverToken = cts.Token;
                app.Run(context => HandleHttpContextAsync(context, serverToken));

                app.StartAsync().GetAwaiter().GetResult();

                _app = app;
                _httpsCertificate = cert;
                _cts = cts;
                _isRunning = true;
            }
            catch (Exception ex)
            {
                try
                {
                    app?.DisposeAsync().AsTask().GetAwaiter().GetResult();
                }
                catch
                {
                    // 忽略失敗清理例外
                }
                cert?.Dispose();
                cts?.Dispose();

                string portDesc = HttpsPort.HasValue ? $"HTTP {Port} / HTTPS {HttpsPort.Value}" : $"HTTP {Port}";
                throw new InvalidOperationException(
                    $"無法啟動 Web Server ({portDesc})，連接埠可能已被其他程式佔用或防火牆阻擋：{ex.Message}",
                    ex);
            }
        }

        string httpsInfo = HttpsPort.HasValue ? $" | HTTPS：{HttpsBaseUrl}" : string.Empty;
        string lanInfo = ListenOnAnyIp ? "（已開放區域網路 0.0.0.0 連線）" : "（僅限本機 localhost）";
        EmitLog($"[Web Server] 伺服器已啟動：HTTP：{BaseUrl}{httpsInfo} {lanInfo}（Web3D 目錄：{ResolveWebRootDirectory() ?? "未找到"}）");
    }

    /// <summary>
    /// 安全停止伺服器並關閉所有 WebSocket 連線。
    /// </summary>
    public void Stop()
    {
        WebApplication? appToStop;
        X509Certificate2? certToDispose;
        CancellationTokenSource? ctsToCancel;

        lock (_lifecycleLock)
        {
            if (!_isRunning && _app is null)
            {
                return;
            }

            appToStop = _app;
            certToDispose = _httpsCertificate;
            ctsToCancel = _cts;

            _app = null;
            _httpsCertificate = null;
            _cts = null;
            _isRunning = false;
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

        // 關閉並清理所有 WebSocket 連線
        foreach (var kv in _clients.ToArray())
        {
            if (_clients.TryRemove(kv.Key, out var client))
            {
                client.AbortAndDispose();
            }
        }

        if (appToStop is not null)
        {
            try
            {
                using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                appToStop.StopAsync(stopTimeout.Token).GetAwaiter().GetResult();
            }
            catch
            {
                // 忽略停止逾時例外
            }

            try
            {
                appToStop.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            catch
            {
                // 忽略釋放例外
            }
        }

        certToDispose?.Dispose();
        ctsToCancel?.Dispose();

        EmitLog("[Web Server] 伺服器已停止。");
    }

    /// <summary>
    /// 更新最新機台狀態並以非同步方式推播至所有已連線之 WebSocket 前端。
    /// 執行緒安全，可供 WinForms UI 執行緒於輪詢週期直接呼叫（不阻塞 UI）。
    /// </summary>
    public void BroadcastState(DigitalTwinStateDto state)
    {
        ArgumentNullException.ThrowIfNull(state);

        // 確保 X/Y 陣列長度固定為 16，避免前端索引異常
        var normalized = new DigitalTwinStateDto
        {
            Timestamp = string.IsNullOrWhiteSpace(state.Timestamp) ? DateTimeOffset.Now.ToString("O") : state.Timestamp,
            Connected = state.Connected,
            ConnectionInfo = state.ConnectionInfo ?? string.Empty,
            AutoControlEnabled = state.AutoControlEnabled,
            X = DigitalTwinStateDto.NormalizePointArray(state.X),
            Y = DigitalTwinStateDto.NormalizePointArray(state.Y),
            SfcStepCode = state.SfcStepCode ?? "IDLE",
            StateName = state.StateName ?? string.Empty,
            StatusMessage = state.StatusMessage ?? string.Empty,
            WorkSubMode = state.WorkSubMode ?? "單一循環",
            CompletedCycles = state.CompletedCycles,
            TargetCycles = state.TargetCycles,
            DirectionPulseK = state.DirectionPulseK,
            PickDirectionPlus90 = state.PickDirectionPlus90,
            IsAtOrigin = state.IsAtOrigin,
            VisionEnabled = state.VisionEnabled,
            VisionLabel = DigitalTwinStateDto.NormalizeVisionLabel(state.VisionLabel),
            VisionConfidence = state.VisionConfidence,
            VisionFeedSeq = state.VisionFeedSeq,
            VisionFeedMaterial = state.VisionFeedMaterial,
            VisionFeedNotchSide = state.VisionFeedNotchSide,
            IsSimulator = state.IsSimulator,
            SoftEmsActive = state.SoftEmsActive,
            MainMode = string.IsNullOrWhiteSpace(state.MainMode) ? "homing" : state.MainMode,
            AutoTriggerSeq = state.AutoTriggerSeq
        };

        byte[] utf8Payload = JsonSerializer.SerializeToUtf8Bytes(normalized, DigitalTwinStateDto.SerializerOptions);

        lock (_stateLock)
        {
            _latestState = normalized;
            _latestStateUtf8 = utf8Payload;
        }

        if (_clients.IsEmpty)
        {
            return;
        }

        CancellationToken ct = _cts?.Token ?? CancellationToken.None;
        foreach (var kv in _clients)
        {
            _ = SendToClientSafeAsync(kv.Key, kv.Value, utf8Payload, ct);
        }
    }

    private async Task HandleHttpContextAsync(HttpContext context, CancellationToken serverToken)
    {
        string rawPath = context.Request.Path.Value ?? "/";
        string normalizedPath = rawPath.TrimEnd('/');
        if (string.IsNullOrEmpty(normalizedPath))
        {
            normalizedPath = "/";
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(serverToken, context.RequestAborted);
        CancellationToken ct = linkedCts.Token;

        try
        {
            // 1. WebSocket 路由：GET /ws（同時支援 ws:// 與 wss://）
            if (normalizedPath.Equals("/ws", StringComparison.OrdinalIgnoreCase))
            {
                await HandleWebSocketAsync(context, ct).ConfigureAwait(false);
                return;
            }

            // 2. REST 狀態查詢路由：GET /api/state
            if (normalizedPath.Equals("/api/state", StringComparison.OrdinalIgnoreCase))
            {
                await HandleApiStateAsync(context, ct).ConfigureAwait(false);
                return;
            }

            // 2.2. 視覺辨識控制路由：POST /api/vision
            if (normalizedPath.Equals("/api/vision", StringComparison.OrdinalIgnoreCase))
            {
                await HandleApiVisionAsync(context, ct).ConfigureAwait(false);
                return;
            }

            // 2.3. COM Port 列表查詢路由：GET /api/ports
            if (normalizedPath.Equals("/api/ports", StringComparison.OrdinalIgnoreCase))
            {
                await HandleApiPortsAsync(context, ct).ConfigureAwait(false);
                return;
            }

            // 2.4. 遠端監控控制路由：POST /api/control
            if (normalizedPath.Equals("/api/control", StringComparison.OrdinalIgnoreCase))
            {
                await HandleApiControlAsync(context, ct).ConfigureAwait(false);
                return;
            }

            // 2.5. 原始碼反白追蹤查詢路由：GET /api/source?lang=cs|js
            if (normalizedPath.Equals("/api/source", StringComparison.OrdinalIgnoreCase))
            {
                await HandleApiSourceAsync(context, ct).ConfigureAwait(false);
                return;
            }

            // 3. 靜態檔案路由：GET /, /index.html, /vision.html, /style.css, /app.js, /mech03_scene.js ...
            await HandleStaticFileAsync(context, rawPath, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            EmitLog($"[Web Server] 處理請求 {rawPath} 失敗：{ex.Message}");
            if (!context.Response.HasStarted)
            {
                await TrySendTextResponseAsync(context.Response, HttpStatusCode.InternalServerError, "Internal Server Error", ct).ConfigureAwait(false);
            }
        }
    }

    private async Task HandleApiStateAsync(HttpContext context, CancellationToken cancellationToken)
    {
        HttpResponse response = context.Response;
        response.Headers["Access-Control-Allow-Origin"] = "*";
        response.Headers["Access-Control-Allow-Methods"] = "GET, OPTIONS";
        response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
        response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";

        if (HttpMethods.IsOptions(context.Request.Method))
        {
            response.StatusCode = (int)HttpStatusCode.NoContent;
            return;
        }

        if (!HttpMethods.IsGet(context.Request.Method))
        {
            await TrySendTextResponseAsync(response, HttpStatusCode.MethodNotAllowed, "僅支援 GET /api/state。", cancellationToken).ConfigureAwait(false);
            return;
        }

        byte[] payload;
        lock (_stateLock)
        {
            payload = _latestStateUtf8;
        }

        response.StatusCode = (int)HttpStatusCode.OK;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength = payload.Length;
        await response.Body.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleApiVisionAsync(HttpContext context, CancellationToken cancellationToken)
    {
        HttpResponse response = context.Response;
        response.Headers["Access-Control-Allow-Origin"] = "*";
        response.Headers["Access-Control-Allow-Methods"] = "POST, OPTIONS";
        response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
        response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";

        if (HttpMethods.IsOptions(context.Request.Method))
        {
            response.StatusCode = (int)HttpStatusCode.NoContent;
            return;
        }

        if (!HttpMethods.IsPost(context.Request.Method))
        {
            await TrySendTextResponseAsync(response, HttpStatusCode.MethodNotAllowed, "僅支援 POST /api/vision。", cancellationToken).ConfigureAwait(false);
            return;
        }

        VisionCommandDto? cmd;
        try
        {
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
            string body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            cmd = JsonSerializer.Deserialize<VisionCommandDto>(body, DigitalTwinStateDto.SerializerOptions);
        }
        catch (Exception ex)
        {
            await TrySendTextResponseAsync(response, HttpStatusCode.BadRequest, $"無效的 JSON 格式：{ex.Message}", cancellationToken).ConfigureAwait(false);
            return;
        }

        if (cmd is null)
        {
            await TrySendTextResponseAsync(response, HttpStatusCode.BadRequest, "缺少視覺指令內容。", cancellationToken).ConfigureAwait(false);
            return;
        }

        cmd.Label = DigitalTwinStateDto.NormalizeVisionLabel(cmd.Label);
        VisionCommandReceived?.Invoke(cmd);

        byte[] okPayload = Encoding.UTF8.GetBytes("{\"ok\":true}");
        response.StatusCode = (int)HttpStatusCode.OK;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength = okPayload.Length;
        await response.Body.WriteAsync(okPayload, cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleApiPortsAsync(HttpContext context, CancellationToken cancellationToken)
    {
        HttpResponse response = context.Response;
        response.Headers["Access-Control-Allow-Origin"] = "*";
        response.Headers["Access-Control-Allow-Methods"] = "GET, OPTIONS";
        response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
        response.Headers["Cache-Control"] = "no-store";

        if (HttpMethods.IsOptions(context.Request.Method))
        {
            response.StatusCode = (int)HttpStatusCode.NoContent;
            return;
        }

        if (!HttpMethods.IsGet(context.Request.Method))
        {
            await TrySendTextResponseAsync(response, HttpStatusCode.MethodNotAllowed, "僅支援 GET /api/ports。", cancellationToken).ConfigureAwait(false);
            return;
        }

        string[] ports = AvailablePortsProvider?.Invoke() ?? Array.Empty<string>();
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new { ports }, DigitalTwinStateDto.SerializerOptions);
        response.StatusCode = (int)HttpStatusCode.OK;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength = payload.Length;
        await response.Body.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleApiControlAsync(HttpContext context, CancellationToken cancellationToken)
    {
        HttpResponse response = context.Response;
        response.Headers["Access-Control-Allow-Origin"] = "*";
        response.Headers["Access-Control-Allow-Methods"] = "POST, OPTIONS";
        response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
        response.Headers["Cache-Control"] = "no-store";

        if (HttpMethods.IsOptions(context.Request.Method))
        {
            response.StatusCode = (int)HttpStatusCode.NoContent;
            return;
        }

        if (!HttpMethods.IsPost(context.Request.Method))
        {
            await TrySendTextResponseAsync(response, HttpStatusCode.MethodNotAllowed, "僅支援 POST /api/control。", cancellationToken).ConfigureAwait(false);
            return;
        }

        RemoteControlCommandDto? cmd;
        try
        {
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
            string body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            cmd = JsonSerializer.Deserialize<RemoteControlCommandDto>(body, DigitalTwinStateDto.SerializerOptions);
        }
        catch (Exception ex)
        {
            await TrySendTextResponseAsync(response, HttpStatusCode.BadRequest, $"無效的 JSON 格式：{ex.Message}", cancellationToken).ConfigureAwait(false);
            return;
        }

        if (cmd is null || string.IsNullOrWhiteSpace(cmd.Action))
        {
            await TrySendTextResponseAsync(response, HttpStatusCode.BadRequest, "缺少控制指令 action。", cancellationToken).ConfigureAwait(false);
            return;
        }

        RemoteControlResultDto result;
        if (RemoteControlHandler is null)
        {
            result = RemoteControlResultDto.Fail("主程式尚未綁定遠端控制處理常式。");
        }
        else
        {
            try
            {
                result = await RemoteControlHandler(cmd).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                result = RemoteControlResultDto.Fail($"指令執行失敗：{ex.Message}");
            }
        }

        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(result, DigitalTwinStateDto.SerializerOptions);
        response.StatusCode = result.Ok ? (int)HttpStatusCode.OK : (int)HttpStatusCode.BadRequest;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength = payload.Length;
        await response.Body.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleApiSourceAsync(HttpContext context, CancellationToken cancellationToken)
    {
        HttpResponse response = context.Response;
        response.Headers["Access-Control-Allow-Origin"] = "*";
        response.Headers["Access-Control-Allow-Methods"] = "GET, OPTIONS";
        response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
        response.Headers["Cache-Control"] = "no-store";

        if (HttpMethods.IsOptions(context.Request.Method))
        {
            response.StatusCode = (int)HttpStatusCode.NoContent;
            return;
        }

        string lang = (context.Request.Query["lang"].FirstOrDefault() ?? "cs").Trim().ToLowerInvariant();
        bool isJs = lang is "js" or "javascript";

        string? filePath = isJs
            ? SourceCodeMapper.ResolveJavaScriptAppPath()
            : SourceCodeMapper.ResolveCSharpControllerPath();

        if (filePath is null || !File.Exists(filePath))
        {
            await TrySendTextResponseAsync(response, HttpStatusCode.NotFound, $"找不到原始碼檔案 ({lang})。", cancellationToken).ConfigureAwait(false);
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
        response.ContentLength = payload.Length;
        await response.Body.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleWebSocketAsync(HttpContext context, CancellationToken cancellationToken)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            await TrySendTextResponseAsync(context.Response, HttpStatusCode.BadRequest, "此端點僅接受 WebSocket 連線。", cancellationToken).ConfigureAwait(false);
            return;
        }

        WebSocket socket;
        try
        {
            socket = await context.WebSockets.AcceptWebSocketAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            EmitLog($"[Web Server] WebSocket 升級失敗：{ex.Message}");
            if (!context.Response.HasStarted)
            {
                await TrySendTextResponseAsync(context.Response, HttpStatusCode.InternalServerError, "WebSocket 升級失敗。", cancellationToken).ConfigureAwait(false);
            }
            return;
        }

        var clientId = Guid.NewGuid();
        var client = new WebSocketClient(socket);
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

            // 持續傾聽前端 Close 訊框以偵測斷線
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

    private async Task HandleStaticFileAsync(HttpContext context, string rawPath, CancellationToken cancellationToken)
    {
        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
        {
            await TrySendTextResponseAsync(context.Response, HttpStatusCode.MethodNotAllowed, "Method Not Allowed", cancellationToken).ConfigureAwait(false);
            return;
        }

        string? webRoot = ResolveWebRootDirectory();
        if (webRoot is null)
        {
            await TrySendTextResponseAsync(context.Response, HttpStatusCode.NotFound, "找不到 Web3D 靜態網頁資源目錄。", cancellationToken).ConfigureAwait(false);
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
            await TrySendTextResponseAsync(context.Response, HttpStatusCode.Forbidden, "Forbidden", cancellationToken).ConfigureAwait(false);
            return;
        }

        if (!File.Exists(candidatePath))
        {
            await TrySendTextResponseAsync(context.Response, HttpStatusCode.NotFound, $"找不到資源：{rawPath}", cancellationToken).ConfigureAwait(false);
            return;
        }

        byte[] content = await File.ReadAllBytesAsync(candidatePath, cancellationToken).ConfigureAwait(false);

        HttpResponse response = context.Response;
        response.StatusCode = (int)HttpStatusCode.OK;
        response.ContentType = GetContentType(candidatePath);
        response.Headers["Cache-Control"] = "no-cache";
        response.ContentLength = content.Length;

        if (!HttpMethods.IsHead(context.Request.Method))
        {
            await response.Body.WriteAsync(content, cancellationToken).ConfigureAwait(false);
        }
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
            ".stl" => "model/stl",
            ".step" or ".stp" => "application/step",
            ".glb" => "model/gltf-binary",
            _ => "application/octet-stream"
        };
    }

    private static async Task TrySendTextResponseAsync(HttpResponse response, HttpStatusCode statusCode, string message, CancellationToken cancellationToken)
    {
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(message);
            response.StatusCode = (int)statusCode;
            response.ContentType = "text/plain; charset=utf-8";
            response.ContentLength = bytes.Length;
            await response.Body.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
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
