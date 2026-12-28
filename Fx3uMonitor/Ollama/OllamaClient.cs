using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Fx3uMonitor.Ollama;

/// <summary>
/// 通用 Ollama RESTful API 客戶端（支援 GET / POST / PUT / DELETE 等 HTTP 方法）。
/// 預設連線至 http://127.0.0.1:11434，封裝 /api/tags、/api/generate、/api/chat。
/// </summary>
public sealed class OllamaClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private bool _disposed;

    public string BaseUrl { get; private set; }

    public event Action<string>? LogEmitted;

    public OllamaClient(
        string baseUrl = OllamaApiDefaults.DefaultBaseUrl,
        HttpMessageHandler? handler = null,
        TimeSpan? timeout = null)
    {
        BaseUrl = NormalizeBaseUrl(baseUrl);
        _httpClient = handler is null
            ? new HttpClient()
            : new HttpClient(handler, disposeHandler: false);
        _ownsHttpClient = true;
        _httpClient.Timeout = timeout ?? TimeSpan.FromMinutes(3);
    }

    public void SetBaseUrl(string baseUrl)
    {
        BaseUrl = NormalizeBaseUrl(baseUrl);
    }

    /// <summary>
    /// 呼叫 GET /api/tags 取得本機已安裝的 Ollama 模型清單。
    /// </summary>
    public Task<RestApiResult<OllamaTagsResponse>> GetTagsAsync(CancellationToken cancellationToken = default) =>
        SendJsonAsync<OllamaTagsResponse>(HttpMethod.Get, OllamaApiDefaults.TagsEndpoint, jsonBody: null, cancellationToken);

    /// <summary>
    /// 呼叫 POST /api/generate 執行單次文字生成。
    /// </summary>
    public Task<RestApiResult<OllamaGenerateResponse>> GenerateAsync(
        OllamaGenerateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string json = JsonSerializer.Serialize(request, OllamaApiDefaults.JsonOptions);
        return SendJsonAsync<OllamaGenerateResponse>(HttpMethod.Post, OllamaApiDefaults.GenerateEndpoint, json, cancellationToken);
    }

    /// <summary>
    /// 呼叫 POST /api/chat 執行多輪/含系統提示詞對話。
    /// </summary>
    public Task<RestApiResult<OllamaChatResponse>> ChatAsync(
        OllamaChatRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string json = JsonSerializer.Serialize(request, OllamaApiDefaults.JsonOptions);
        return SendJsonAsync<OllamaChatResponse>(HttpMethod.Post, OllamaApiDefaults.ChatEndpoint, json, cancellationToken);
    }

    /// <summary>
    /// 通用 RESTful API 請求（支援 GET / POST / PUT / DELETE / PATCH 等 HTTP 方法與自訂 JSON Body）。
    /// </summary>
    public async Task<RestApiResult> SendRawAsync(
        HttpMethod method,
        string endpoint,
        string? jsonBody = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(method);

        string targetUrl = BuildTargetUrl(endpoint);
        var sw = Stopwatch.StartNew();

        try
        {
            using var req = new HttpRequestMessage(method, targetUrl);
            req.Headers.Accept.ParseAdd("application/json");

            if (!string.IsNullOrWhiteSpace(jsonBody) &&
                method != HttpMethod.Get &&
                method != HttpMethod.Head)
            {
                req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
            }

            EmitLog($"[REST API] {method.Method} {targetUrl}");

            using HttpResponseMessage resp = await _httpClient
                .SendAsync(req, HttpCompletionOption.ResponseContentRead, cancellationToken)
                .ConfigureAwait(false);

            string body = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            sw.Stop();

            bool ok = resp.IsSuccessStatusCode;
            EmitLog($"[REST API] ← {(int)resp.StatusCode} {resp.ReasonPhrase} ({sw.ElapsedMilliseconds} ms)");

            return new RestApiResult
            {
                IsSuccess = ok,
                StatusCode = (int)resp.StatusCode,
                ReasonPhrase = resp.ReasonPhrase ?? string.Empty,
                RequestMethod = method.Method,
                RequestUrl = targetUrl,
                RawBody = body,
                ErrorMessage = ok ? null : $"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}",
                ElapsedMs = sw.ElapsedMilliseconds
            };
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            string msg = $"請求逾時（{sw.ElapsedMilliseconds} ms）：{ex.Message}";
            EmitLog($"[REST API] 錯誤：{msg}");
            return new RestApiResult
            {
                IsSuccess = false,
                StatusCode = 0,
                RequestMethod = method.Method,
                RequestUrl = targetUrl,
                ErrorMessage = msg,
                ElapsedMs = sw.ElapsedMilliseconds
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            string msg = ex.Message;
            EmitLog($"[REST API] 錯誤：{msg}");
            return new RestApiResult
            {
                IsSuccess = false,
                StatusCode = 0,
                RequestMethod = method.Method,
                RequestUrl = targetUrl,
                ErrorMessage = msg,
                ElapsedMs = sw.ElapsedMilliseconds
            };
        }
    }

    private async Task<RestApiResult<T>> SendJsonAsync<T>(
        HttpMethod method,
        string endpoint,
        string? jsonBody,
        CancellationToken cancellationToken)
    {
        RestApiResult raw = await SendRawAsync(method, endpoint, jsonBody, cancellationToken).ConfigureAwait(false);

        T? parsed = default;
        string? error = raw.ErrorMessage;

        if (raw.IsSuccess && !string.IsNullOrWhiteSpace(raw.RawBody))
        {
            try
            {
                parsed = JsonSerializer.Deserialize<T>(raw.RawBody, OllamaApiDefaults.JsonOptions);
            }
            catch (Exception ex)
            {
                error = $"JSON 解析失敗：{ex.Message}";
                EmitLog($"[REST API] {error}");
            }
        }

        return new RestApiResult<T>
        {
            IsSuccess = raw.IsSuccess && error is null,
            StatusCode = raw.StatusCode,
            ReasonPhrase = raw.ReasonPhrase,
            RequestMethod = raw.RequestMethod,
            RequestUrl = raw.RequestUrl,
            RawBody = raw.RawBody,
            ErrorMessage = error,
            ElapsedMs = raw.ElapsedMs,
            Data = parsed
        };
    }

    private string BuildTargetUrl(string endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return BaseUrl;
        }

        string trimmed = endpoint.Trim();
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        return trimmed.StartsWith('/')
            ? BaseUrl + trimmed
            : $"{BaseUrl}/{trimmed}";
    }

    public static string NormalizeBaseUrl(string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return OllamaApiDefaults.DefaultBaseUrl;
        }

        string trimmed = baseUrl.Trim().TrimEnd('/');
        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "http://" + trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out _))
        {
            throw new ArgumentException($"無效的 Ollama 位址：{baseUrl}", nameof(baseUrl));
        }

        return trimmed;
    }

    private void EmitLog(string message) => LogEmitted?.Invoke(message);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }
}
