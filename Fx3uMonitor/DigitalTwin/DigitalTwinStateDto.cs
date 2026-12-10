using System.Text.Json;
using System.Text.Json.Serialization;
using Fx3uMonitor.Plc;

namespace Fx3uMonitor.DigitalTwin;

/// <summary>
/// 3D 數位孿生前後端共用的即時狀態傳輸物件 (DTO)。
/// 欄位名稱固定為 camelCase，與 Web3D 前端 (Three.js) 協定完全一致。
/// </summary>
public sealed class DigitalTwinStateDto
{
    public static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        WriteIndented = false
    };

    [JsonPropertyName("timestamp")]
    public string Timestamp { get; set; } = DateTimeOffset.Now.ToString("O");

    [JsonPropertyName("connected")]
    public bool Connected { get; set; }

    [JsonPropertyName("connectionInfo")]
    public string ConnectionInfo { get; set; } = "尚未連線";

    [JsonPropertyName("autoControlEnabled")]
    public bool AutoControlEnabled { get; set; }

    [JsonPropertyName("x")]
    public bool[] X { get; set; } = new bool[Fx3uProtocol.PointCount];

    [JsonPropertyName("y")]
    public bool[] Y { get; set; } = new bool[Fx3uProtocol.PointCount];

    [JsonPropertyName("sfcStepCode")]
    public string SfcStepCode { get; set; } = "IDLE";

    [JsonPropertyName("stateName")]
    public string StateName { get; set; } = "尚未連線";

    [JsonPropertyName("statusMessage")]
    public string StatusMessage { get; set; } = "等待 PLC 連線...";

    [JsonPropertyName("workSubMode")]
    public string WorkSubMode { get; set; } = "單一循環";

    [JsonPropertyName("completedCycles")]
    public int CompletedCycles { get; set; }

    [JsonPropertyName("targetCycles")]
    public int TargetCycles { get; set; } = 1;

    [JsonPropertyName("directionPulseK")]
    public int DirectionPulseK { get; set; }

    [JsonPropertyName("pickDirectionPlus90")]
    public bool? PickDirectionPlus90 { get; set; }

    [JsonPropertyName("isAtOrigin")]
    public bool IsAtOrigin { get; set; }

    /// <summary>
    /// 建立預設初始狀態（確保 X/Y 陣列長度固定為 16）。
    /// </summary>
    public static DigitalTwinStateDto CreateDefault() => new()
    {
        Timestamp = DateTimeOffset.Now.ToString("O"),
        Connected = false,
        ConnectionInfo = "尚未連線",
        AutoControlEnabled = false,
        X = new bool[Fx3uProtocol.PointCount],
        Y = new bool[Fx3uProtocol.PointCount],
        SfcStepCode = "IDLE",
        StateName = "尚未連線",
        StatusMessage = "尚未連線至 PLC，可於 3D 介面切換「單純模擬模式」體驗。",
        WorkSubMode = "單一循環",
        CompletedCycles = 0,
        TargetCycles = 1,
        DirectionPulseK = 0,
        PickDirectionPlus90 = null,
        IsAtOrigin = false
    };

    /// <summary>
    /// 複製並正規化 X/Y 陣列，確保長度必為 16。
    /// </summary>
    public static bool[] NormalizePointArray(bool[]? source)
    {
        var result = new bool[Fx3uProtocol.PointCount];
        if (source is not null && source.Length > 0)
        {
            int copyLen = Math.Min(source.Length, result.Length);
            Array.Copy(source, result, copyLen);
        }
        return result;
    }

    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);
}
