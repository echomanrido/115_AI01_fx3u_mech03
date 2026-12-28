using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Fx3uMonitor.Ollama;

namespace Fx3uMonitor.Gemini;

/// <summary>
/// 通用 Google Gemini RESTful API 客戶端（支援 GET / POST / PUT / DELETE）。
/// 自動於請求 URL 附加 ?key={ApiKey}（若尚未指定）。
/// </summary>
public sealed class GeminiClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private bool _disposed;

    public string BaseUrl { get; private set; }

    public string ApiKey { get; private set; }

    public event Action<string>? LogEmitted;

    public GeminiClient(
        string baseUrl = GeminiDefaults.DefaultBaseUrl,
        string? apiKey = null,
        HttpMessageHandler? handler = null,
        TimeSpan? timeout = null)
    {
        BaseUrl = OllamaClient.NormalizeBaseUrl(baseUrl);
        ApiKey = apiKey is null
            ? GeminiDefaults.LoadApiKey()
            : apiKey.Trim();
        _httpClient = handler is null
            ? new HttpClient()
            : new HttpClient(handler, disposeHandler: false);
        _ownsHttpClient = true;
        _httpClient.Timeout = timeout ?? TimeSpan.FromMinutes(3);
    }

    public void Configure(string baseUrl, string apiKey)
    {
        BaseUrl = OllamaClient.NormalizeBaseUrl(baseUrl);
        ApiKey = apiKey?.Trim() ?? string.Empty;
    }

    /// <summary>
    /// 呼叫 GET /v1beta/models 列出所有可用 Gemini 模型。
    /// </summary>
    public Task<RestApiResult<GeminiModelsResponse>> ListModelsAsync(CancellationToken cancellationToken = default) =>
        SendJsonAsync<GeminiModelsResponse>(HttpMethod.Get, GeminiDefaults.ModelsEndpoint, jsonBody: null, cancellationToken);

    /// <summary>
    /// 呼叫 POST /v1beta/models/{model}:generateContent 產生內容。
    /// </summary>
    public Task<RestApiResult<GeminiGenerateResponse>> GenerateContentAsync(
        string model,
        GeminiGenerateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string endpoint = GeminiDefaults.BuildGenerateContentEndpoint(model);
        string json = JsonSerializer.Serialize(request, GeminiDefaults.JsonOptions);
        return SendJsonAsync<GeminiGenerateResponse>(HttpMethod.Post, endpoint, json, cancellationToken);
    }

    /// <summary>
    /// 通用 RESTful API 請求（自動附加 ?key= API Key，支援 GET / POST / PUT / DELETE）。
    /// </summary>
    public async Task<RestApiResult> SendRawAsync(
        HttpMethod method,
        string endpoint,
        string? jsonBody = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(method);

        string targetUrl = BuildTargetUrlWithKey(endpoint);
        string logUrl = MaskApiKey(targetUrl);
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

            EmitLog($"[Gemini] {method.Method} {logUrl}");

            using HttpResponseMessage resp = await _httpClient
                .SendAsync(req, HttpCompletionOption.ResponseContentRead, cancellationToken)
                .ConfigureAwait(false);

            string body = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            sw.Stop();

            bool ok = resp.IsSuccessStatusCode;
            EmitLog($"[Gemini] ← {(int)resp.StatusCode} {resp.ReasonPhrase} ({sw.ElapsedMilliseconds} ms)");

            return new RestApiResult
            {
                IsSuccess = ok,
                StatusCode = (int)resp.StatusCode,
                ReasonPhrase = resp.ReasonPhrase ?? string.Empty,
                RequestMethod = method.Method,
                RequestUrl = logUrl,
                RawBody = body,
                ErrorMessage = ok ? null : $"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}",
                ElapsedMs = sw.ElapsedMilliseconds
            };
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            string msg = $"請求逾時（{sw.ElapsedMilliseconds} ms）：{ex.Message}";
            EmitLog($"[Gemini] 錯誤：{msg}");
            return new RestApiResult
            {
                IsSuccess = false,
                StatusCode = 0,
                RequestMethod = method.Method,
                RequestUrl = logUrl,
                ErrorMessage = msg,
                ElapsedMs = sw.ElapsedMilliseconds
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            string msg = ex.Message;
            EmitLog($"[Gemini] 錯誤：{msg}");
            return new RestApiResult
            {
                IsSuccess = false,
                StatusCode = 0,
                RequestMethod = method.Method,
                RequestUrl = logUrl,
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
                parsed = JsonSerializer.Deserialize<T>(raw.RawBody, GeminiDefaults.JsonOptions);
            }
            catch (Exception ex)
            {
                error = $"JSON 解析失敗：{ex.Message}";
                EmitLog($"[Gemini] {error}");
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

    private string BuildTargetUrlWithKey(string endpoint)
    {
        string url;
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            url = BaseUrl;
        }
        else
        {
            string trimmed = endpoint.Trim();
            if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = trimmed;
            }
            else
            {
                url = trimmed.StartsWith('/')
                    ? BaseUrl + trimmed
                    : $"{BaseUrl}/{trimmed}";
            }
        }

        if (!string.IsNullOrWhiteSpace(ApiKey) &&
            !url.Contains("key=", StringComparison.OrdinalIgnoreCase))
        {
            string separator = url.Contains('?') ? "&" : "?";
            url = $"{url}{separator}key={Uri.EscapeDataString(ApiKey)}";
        }

        return url;
    }

    private static string MaskApiKey(string url)
    {
        int idx = url.IndexOf("key=", StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return url;
        }

        int valueStart = idx + 4;
        int ampIdx = url.IndexOf('&', valueStart);
        return ampIdx < 0
            ? url[..valueStart] + "***"
            : url[..valueStart] + "***" + url[ampIdx..];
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
