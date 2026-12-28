using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Fx3uMonitor.Ollama;

namespace Fx3uMonitor.LmStudio;

/// <summary>
/// 通用 LM Studio RESTful API 客戶端（支援 GET / POST / PUT / DELETE）。
/// 預設連線至 http://127.0.0.1:1234，封裝 /api/v1/models、/api/v1/chat、/v1/chat/completions。
/// </summary>
public sealed class LmStudioClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private bool _disposed;

    public string BaseUrl { get; private set; }

    public event Action<string>? LogEmitted;

    public LmStudioClient(
        string baseUrl = LmStudioDefaults.DefaultBaseUrl,
        HttpMessageHandler? handler = null,
        TimeSpan? timeout = null)
    {
        BaseUrl = OllamaClient.NormalizeBaseUrl(baseUrl);
        _httpClient = handler is null
            ? new HttpClient()
            : new HttpClient(handler, disposeHandler: false);
        _ownsHttpClient = true;
        _httpClient.Timeout = timeout ?? TimeSpan.FromMinutes(3);
    }

    public void SetBaseUrl(string baseUrl)
    {
        BaseUrl = OllamaClient.NormalizeBaseUrl(baseUrl);
    }

    /// <summary>
    /// 呼叫 GET /api/v1/models 取得 LM Studio 可用模型清單。
    /// </summary>
    public Task<RestApiResult<LmStudioModelsResponse>> GetModelsAsync(CancellationToken cancellationToken = default) =>
        SendJsonAsync<LmStudioModelsResponse>(HttpMethod.Get, LmStudioDefaults.ModelsEndpoint, jsonBody: null, cancellationToken);

    /// <summary>
    /// 呼叫 POST /api/v1/chat（LM Studio 原生對話 API）。
    /// </summary>
    public Task<RestApiResult<LmStudioChatResponse>> ChatAsync(
        LmStudioChatRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string json = JsonSerializer.Serialize(request, LmStudioDefaults.JsonOptions);
        return SendJsonAsync<LmStudioChatResponse>(HttpMethod.Post, LmStudioDefaults.ChatEndpoint, json, cancellationToken);
    }

    /// <summary>
    /// 呼叫 POST /v1/chat/completions（OpenAI 相容對話 API）。
    /// </summary>
    public Task<RestApiResult<LmStudioChatCompletionsResponse>> ChatCompletionsAsync(
        LmStudioChatCompletionsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string json = JsonSerializer.Serialize(request, LmStudioDefaults.JsonOptions);
        return SendJsonAsync<LmStudioChatCompletionsResponse>(HttpMethod.Post, LmStudioDefaults.ChatCompletionsEndpoint, json, cancellationToken);
    }

    /// <summary>
    /// 通用 RESTful API 請求（支援 GET / POST / PUT / DELETE）。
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

            EmitLog($"[LM Studio] {method.Method} {targetUrl}");

            using HttpResponseMessage resp = await _httpClient
                .SendAsync(req, HttpCompletionOption.ResponseContentRead, cancellationToken)
                .ConfigureAwait(false);

            string body = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            sw.Stop();

            bool ok = resp.IsSuccessStatusCode;
            EmitLog($"[LM Studio] ← {(int)resp.StatusCode} {resp.ReasonPhrase} ({sw.ElapsedMilliseconds} ms)");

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
            EmitLog($"[LM Studio] 錯誤：{msg}");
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
            EmitLog($"[LM Studio] 錯誤：{msg}");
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
                parsed = JsonSerializer.Deserialize<T>(raw.RawBody, LmStudioDefaults.JsonOptions);
            }
            catch (Exception ex)
            {
                error = $"JSON 解析失敗：{ex.Message}";
                EmitLog($"[LM Studio] {error}");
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
