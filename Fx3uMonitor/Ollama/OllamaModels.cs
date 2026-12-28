using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fx3uMonitor.Ollama;

/// <summary>
/// Ollama RESTful API 序列化設定與範例範本。
/// </summary>
public static class OllamaApiDefaults
{
    public const string DefaultBaseUrl = "http://127.0.0.1:11434";
    public const string DefaultModel = "gemma4:e4b";

    /// <summary>
    /// 預設支援的 Ollama 模型清單。
    /// </summary>
    public static readonly IReadOnlyList<string> SupportedModels =
    [
        "qwen3-coder:latest",
        "gemma4:e4b",
        "llama3.2-vision:latest",
        "gemma3:27b"
    ];

    public static bool IsSupportedModel(string? modelName) =>
        !string.IsNullOrWhiteSpace(modelName) &&
        SupportedModels.Any(m => string.Equals(m, modelName.Trim(), StringComparison.OrdinalIgnoreCase));

    public const string TagsEndpoint = "/api/tags";
    public const string GenerateEndpoint = "/api/generate";
    public const string ChatEndpoint = "/api/chat";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static OllamaGenerateRequest CreateSampleGenerateRequest(string model = DefaultModel) => new()
    {
        Model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim(),
        Prompt = "一句話介紹五股",
        Stream = false
    };

    public static OllamaChatRequest CreateSampleChatRequest(string model = DefaultModel) => new()
    {
        Model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim(),
        Messages =
        [
            new OllamaChatMessage
            {
                Role = "system",
                Content = "你是一個專業且幽默的繁體中文 AI 智慧助理。"
            },
            new OllamaChatMessage
            {
                Role = "user",
                Content = "請用簡潔的繁體中文，介紹新北市五股區的地理環境與特色。"
            }
        ],
        Stream = false
    };

    public static string ToPrettyJson<T>(T value) =>
        JsonSerializer.Serialize(value, JsonOptions);

    public static string TryFormatJson(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        try
        {
            using var doc = JsonDocument.Parse(raw);
            return JsonSerializer.Serialize(doc.RootElement, JsonOptions);
        }
        catch
        {
            return raw;
        }
    }
}

/// <summary>
/// GET /api/tags 回應 DTO。
/// </summary>
public sealed class OllamaTagsResponse
{
    [JsonPropertyName("models")]
    public List<OllamaModelInfo> Models { get; set; } = [];
}

/// <summary>
/// 單一模型資訊 DTO。
/// </summary>
public sealed class OllamaModelInfo
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("modified_at")]
    public string? ModifiedAt { get; set; }

    [JsonPropertyName("size")]
    public long Size { get; set; }

    [JsonPropertyName("digest")]
    public string? Digest { get; set; }

    [JsonPropertyName("details")]
    public OllamaModelDetails? Details { get; set; }
}

public sealed class OllamaModelDetails
{
    [JsonPropertyName("format")]
    public string? Format { get; set; }

    [JsonPropertyName("family")]
    public string? Family { get; set; }

    [JsonPropertyName("parameter_size")]
    public string? ParameterSize { get; set; }

    [JsonPropertyName("quantization_level")]
    public string? QuantizationLevel { get; set; }
}

/// <summary>
/// POST /api/generate 請求 DTO。
/// </summary>
public sealed class OllamaGenerateRequest
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = OllamaApiDefaults.DefaultModel;

    [JsonPropertyName("prompt")]
    public string Prompt { get; set; } = string.Empty;

    [JsonPropertyName("stream")]
    public bool Stream { get; set; } = false;
}

/// <summary>
/// POST /api/generate 回應 DTO。
/// </summary>
public sealed class OllamaGenerateResponse
{
    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("created_at")]
    public string? CreatedAt { get; set; }

    [JsonPropertyName("response")]
    public string? Response { get; set; }

    [JsonPropertyName("done")]
    public bool Done { get; set; }

    [JsonPropertyName("done_reason")]
    public string? DoneReason { get; set; }

    [JsonPropertyName("total_duration")]
    public long? TotalDuration { get; set; }

    [JsonPropertyName("eval_count")]
    public int? EvalCount { get; set; }
}

/// <summary>
/// POST /api/chat 單則訊息 DTO。
/// </summary>
public sealed class OllamaChatMessage
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = "user";

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}

/// <summary>
/// POST /api/chat 請求 DTO。
/// </summary>
public sealed class OllamaChatRequest
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = OllamaApiDefaults.DefaultModel;

    [JsonPropertyName("messages")]
    public List<OllamaChatMessage> Messages { get; set; } = [];

    [JsonPropertyName("stream")]
    public bool Stream { get; set; } = false;
}

/// <summary>
/// POST /api/chat 回應 DTO。
/// </summary>
public sealed class OllamaChatResponse
{
    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("created_at")]
    public string? CreatedAt { get; set; }

    [JsonPropertyName("message")]
    public OllamaChatMessage? Message { get; set; }

    [JsonPropertyName("done")]
    public bool Done { get; set; }

    [JsonPropertyName("done_reason")]
    public string? DoneReason { get; set; }

    [JsonPropertyName("total_duration")]
    public long? TotalDuration { get; set; }

    [JsonPropertyName("eval_count")]
    public int? EvalCount { get; set; }
}

/// <summary>
/// 通用 RESTful API 呼叫結果。
/// </summary>
public class RestApiResult
{
    public bool IsSuccess { get; init; }
    public int StatusCode { get; init; }
    public string ReasonPhrase { get; init; } = string.Empty;
    public string RequestMethod { get; init; } = string.Empty;
    public string RequestUrl { get; init; } = string.Empty;
    public string RawBody { get; init; } = string.Empty;
    public string? ErrorMessage { get; init; }
    public long ElapsedMs { get; init; }

    public string FormattedBody => OllamaApiDefaults.TryFormatJson(RawBody);
}

/// <summary>
/// 泛型強型別 RESTful API 呼叫結果。
/// </summary>
public sealed class RestApiResult<T> : RestApiResult
{
    public T? Data { get; init; }
}
