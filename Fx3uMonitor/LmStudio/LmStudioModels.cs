using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fx3uMonitor.LmStudio;

/// <summary>
/// LM Studio RESTful API 預設值與 JSON 序列化設定。
/// </summary>
public static class LmStudioDefaults
{
    public const string DefaultBaseUrl = "http://127.0.0.1:1234";
    public const string DefaultModel = "google/gemma-4-e4b";

    public const string ModelsEndpoint = "/api/v1/models";
    public const string ChatEndpoint = "/api/v1/chat";
    public const string ChatCompletionsEndpoint = "/v1/chat/completions";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static LmStudioChatRequest CreateSampleChatRequest(string model = DefaultModel) => new()
    {
        Model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim(),
        Input = "一句話介紹新北市五股區的在地風貌。",
        ContextLength = 8192,
        Temperature = 0.7
    };

    public static LmStudioChatCompletionsRequest CreateSampleChatCompletionsRequest(string model = DefaultModel) => new()
    {
        Model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim(),
        Messages =
        [
            new LmStudioChatMessage
            {
                Role = "system",
                Content = "你是一個運行於 LM Studio 本機推論引擎的專業繁體中文助理。"
            },
            new LmStudioChatMessage
            {
                Role = "user",
                Content = "一句話介紹新北市五股區的在地風貌。"
            }
        ],
        Temperature = 0.7,
        Stream = false
    };

    public static string ToPrettyJson<T>(T value) =>
        JsonSerializer.Serialize(value, JsonOptions);
}

/// <summary>
/// GET /api/v1/models 回應 DTO。
/// </summary>
public sealed class LmStudioModelsResponse
{
    [JsonPropertyName("models")]
    public List<LmStudioModelInfo> Models { get; set; } = [];
}

/// <summary>
/// 單一 LM Studio 模型資訊 DTO。
/// </summary>
public sealed class LmStudioModelInfo
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("display_name")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("publisher")]
    public string? Publisher { get; set; }

    [JsonPropertyName("size_bytes")]
    public long SizeBytes { get; set; }

    [JsonPropertyName("params_string")]
    public string? ParamsString { get; set; }

    [JsonPropertyName("max_context_length")]
    public int? MaxContextLength { get; set; }

    [JsonPropertyName("format")]
    public string? Format { get; set; }
}

/// <summary>
/// POST /api/v1/chat 請求 DTO（LM Studio 原生 REST API）。
/// </summary>
public sealed class LmStudioChatRequest
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = LmStudioDefaults.DefaultModel;

    [JsonPropertyName("input")]
    public string Input { get; set; } = string.Empty;

    [JsonPropertyName("context_length")]
    public int ContextLength { get; set; } = 8192;

    [JsonPropertyName("temperature")]
    public double Temperature { get; set; } = 0.7;
}

/// <summary>
/// POST /api/v1/chat 回應 DTO。
/// </summary>
public sealed class LmStudioChatResponse
{
    [JsonPropertyName("model_instance_id")]
    public string? ModelInstanceId { get; set; }

    [JsonPropertyName("output")]
    public List<LmStudioChatOutputItem>? Output { get; set; }

    [JsonPropertyName("response_id")]
    public string? ResponseId { get; set; }

    public string ExtractMessageText()
    {
        if (Output is null || Output.Count == 0)
        {
            return string.Empty;
        }

        var messageParts = Output
            .Where(o => string.Equals(o.Type, "message", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(o.Content))
            .Select(o => o.Content!)
            .ToList();

        if (messageParts.Count > 0)
        {
            return string.Join(Environment.NewLine, messageParts);
        }

        return string.Join(
            Environment.NewLine,
            Output.Where(o => !string.IsNullOrWhiteSpace(o.Content)).Select(o => o.Content!));
    }
}

public sealed class LmStudioChatOutputItem
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("content")]
    public string? Content { get; set; }
}

/// <summary>
/// POST /v1/chat/completions 單則訊息 DTO（OpenAI 相容格式）。
/// </summary>
public sealed class LmStudioChatMessage
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = "user";

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}

/// <summary>
/// POST /v1/chat/completions 請求 DTO（OpenAI 相容格式）。
/// </summary>
public sealed class LmStudioChatCompletionsRequest
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = LmStudioDefaults.DefaultModel;

    [JsonPropertyName("messages")]
    public List<LmStudioChatMessage> Messages { get; set; } = [];

    [JsonPropertyName("temperature")]
    public double Temperature { get; set; } = 0.7;

    [JsonPropertyName("stream")]
    public bool Stream { get; set; } = false;
}

/// <summary>
/// POST /v1/chat/completions 回應 DTO（OpenAI 相容格式）。
/// </summary>
public sealed class LmStudioChatCompletionsResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("object")]
    public string? Object { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("choices")]
    public List<LmStudioChatChoice>? Choices { get; set; }

    public string ExtractAssistantText() =>
        Choices?.FirstOrDefault()?.Message?.Content ?? string.Empty;
}

public sealed class LmStudioChatChoice
{
    [JsonPropertyName("index")]
    public int Index { get; set; }

    [JsonPropertyName("message")]
    public LmStudioChatMessage? Message { get; set; }

    [JsonPropertyName("finish_reason")]
    public string? FinishReason { get; set; }
}
