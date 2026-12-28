using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fx3uMonitor.Gemini;

/// <summary>
/// Google Gemini RESTful API 預設值與 JSON 序列化設定。
/// </summary>
public static class GeminiDefaults
{
    public const string DefaultBaseUrl = "https://generativelanguage.googleapis.com";
    public const string ApiKeyEnvVarName = "GEMINI_API_KEY";
    public const string DefaultModel = "gemini-3.8-flash";

    public const string ModelsEndpoint = "/v1beta/models";

    /// <summary>
    /// 依序從環境變數 GEMINI_API_KEY 與上層目錄的 .env 檔案讀取 Gemini API Key。
    /// </summary>
    public static string LoadApiKey(string? startDirectory = null)
    {
        string? envValue = Environment.GetEnvironmentVariable(ApiKeyEnvVarName);
        if (!string.IsNullOrWhiteSpace(envValue))
        {
            return envValue.Trim();
        }

        string[] searchRoots = string.IsNullOrWhiteSpace(startDirectory)
            ? [Directory.GetCurrentDirectory(), AppContext.BaseDirectory]
            : [startDirectory];

        foreach (string root in searchRoots)
        {
            DirectoryInfo? dir = new DirectoryInfo(root);
            for (int i = 0; i < 8 && dir is not null; i++)
            {
                string envPath = Path.Combine(dir.FullName, ".env");
                if (File.Exists(envPath))
                {
                    string? parsed = ReadEnvFileValue(envPath, ApiKeyEnvVarName);
                    if (!string.IsNullOrWhiteSpace(parsed))
                    {
                        return parsed;
                    }
                }
                dir = dir.Parent;
            }
        }

        return string.Empty;
    }

    public static string? ReadEnvFileValue(string filePath, string key)
    {
        if (!File.Exists(filePath) || string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        foreach (string rawLine in File.ReadAllLines(filePath))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
            {
                line = line["export ".Length..].TrimStart();
            }

            int eqIdx = line.IndexOf('=');
            if (eqIdx <= 0)
            {
                continue;
            }

            string k = line[..eqIdx].Trim();
            if (!string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string val = line[(eqIdx + 1)..].Trim();
            if (val.Length >= 2 &&
                ((val.StartsWith('"') && val.EndsWith('"')) ||
                 (val.StartsWith('\'') && val.EndsWith('\''))))
            {
                val = val[1..^1];
            }

            return val;
        }

        return null;
    }

    public static string NormalizeModelName(string? model)
    {
        string value = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim();
        if (value.StartsWith("models/", StringComparison.OrdinalIgnoreCase))
        {
            value = value["models/".Length..];
        }
        return value;
    }

    public static string BuildGenerateContentEndpoint(string? model) =>
        $"/v1beta/models/{NormalizeModelName(model)}:generateContent";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static GeminiGenerateRequest CreateSampleGenerateRequest(string prompt = "一句話介紹新北市五股區的在地風貌。") => new()
    {
        Contents =
        [
            new GeminiContent
            {
                Role = "user",
                Parts = [new GeminiPart { Text = prompt }]
            }
        ]
    };

    public static string ToPrettyJson<T>(T value) =>
        JsonSerializer.Serialize(value, JsonOptions);
}

/// <summary>
/// GET /v1beta/models 回應 DTO。
/// </summary>
public sealed class GeminiModelsResponse
{
    [JsonPropertyName("models")]
    public List<GeminiModelInfo> Models { get; set; } = [];
}

/// <summary>
/// 單一 Gemini 模型資訊 DTO。
/// </summary>
public sealed class GeminiModelInfo
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("inputTokenLimit")]
    public int? InputTokenLimit { get; set; }

    [JsonPropertyName("outputTokenLimit")]
    public int? OutputTokenLimit { get; set; }

    [JsonPropertyName("supportedGenerationMethods")]
    public List<string>? SupportedGenerationMethods { get; set; }

    public string ShortName => GeminiDefaults.NormalizeModelName(Name);
}

/// <summary>
/// POST /v1beta/models/{model}:generateContent 請求 DTO。
/// </summary>
public sealed class GeminiGenerateRequest
{
    [JsonPropertyName("contents")]
    public List<GeminiContent> Contents { get; set; } = [];
}

public sealed class GeminiContent
{
    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("parts")]
    public List<GeminiPart> Parts { get; set; } = [];
}

public sealed class GeminiPart
{
    [JsonPropertyName("text")]
    public string? Text { get; set; }
}

/// <summary>
/// POST /v1beta/models/{model}:generateContent 回應 DTO。
/// </summary>
public sealed class GeminiGenerateResponse
{
    [JsonPropertyName("candidates")]
    public List<GeminiCandidate>? Candidates { get; set; }

    [JsonPropertyName("modelVersion")]
    public string? ModelVersion { get; set; }

    public string ExtractText()
    {
        var parts = Candidates?
            .FirstOrDefault()?
            .Content?
            .Parts?
            .Where(p => !string.IsNullOrWhiteSpace(p.Text))
            .Select(p => p.Text!);

        return parts is null ? string.Empty : string.Join(Environment.NewLine, parts);
    }
}

public sealed class GeminiCandidate
{
    [JsonPropertyName("content")]
    public GeminiContent? Content { get; set; }

    [JsonPropertyName("finishReason")]
    public string? FinishReason { get; set; }
}
