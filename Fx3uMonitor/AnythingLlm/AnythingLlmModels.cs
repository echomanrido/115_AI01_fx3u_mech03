using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fx3uMonitor.AnythingLlm;

/// <summary>
/// AnythingLLM RESTful API 預設值與 JSON 序列化設定。
/// </summary>
public static class AnythingLlmDefaults
{
    public const string DefaultBaseUrl = "http://127.0.0.1:3001";
    public const string DefaultApiKey = "D2AX6YJ-2ANM63Y-GQ0997X-ATEWXP6";
    public const string DefaultWorkspace = "ai_test";

    public const string AuthEndpoint = "/api/v1/auth";
    public const string WorkspacesEndpoint = "/api/v1/workspaces";

    public static string BuildChatEndpoint(string? workspaceSlug)
    {
        string slug = string.IsNullOrWhiteSpace(workspaceSlug)
            ? DefaultWorkspace
            : workspaceSlug.Trim();
        return $"/api/v1/workspace/{Uri.EscapeDataString(slug)}/chat";
    }

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static AnythingLlmChatRequest CreateSampleChatRequest() => new()
    {
        Message = "What is AI?",
        Mode = "chat"
    };

    public static string ToPrettyJson<T>(T value) =>
        JsonSerializer.Serialize(value, JsonOptions);
}

/// <summary>
/// GET /api/v1/auth 回應 DTO。
/// </summary>
public sealed class AnythingLlmAuthResponse
{
    [JsonPropertyName("authenticated")]
    public bool Authenticated { get; set; }

    [JsonPropertyName("scopes")]
    public List<string>? Scopes { get; set; }

    [JsonPropertyName("workspaces")]
    public List<string>? Workspaces { get; set; }
}

/// <summary>
/// GET /api/v1/workspaces 回應 DTO。
/// </summary>
public sealed class AnythingLlmWorkspacesResponse
{
    [JsonPropertyName("workspaces")]
    public List<AnythingLlmWorkspaceInfo> Workspaces { get; set; } = [];
}

/// <summary>
/// 單一 Workspace 資訊 DTO。
/// </summary>
public sealed class AnythingLlmWorkspaceInfo
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("slug")]
    public string Slug { get; set; } = string.Empty;

    [JsonPropertyName("vectorTag")]
    public string? VectorTag { get; set; }

    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; set; }

    [JsonPropertyName("lastUpdatedAt")]
    public string? LastUpdatedAt { get; set; }
}

/// <summary>
/// POST /api/v1/workspace/{slug}/chat 請求 DTO。
/// </summary>
public sealed class AnythingLlmChatRequest
{
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("mode")]
    public string Mode { get; set; } = "chat";
}

/// <summary>
/// POST /api/v1/workspace/{slug}/chat 回應 DTO。
/// </summary>
public sealed class AnythingLlmChatResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("close")]
    public bool Close { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }

    [JsonPropertyName("chatId")]
    public long? ChatId { get; set; }

    [JsonPropertyName("textResponse")]
    public string? TextResponse { get; set; }
}
