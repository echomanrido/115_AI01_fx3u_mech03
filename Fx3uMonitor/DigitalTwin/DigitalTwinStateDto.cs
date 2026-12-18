using System.Text.Json;
using System.Text.Json.Serialization;
using Fx3uMonitor.Automation;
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

    [JsonPropertyName("visionEnabled")]
    public bool VisionEnabled { get; set; }

    [JsonPropertyName("visionLabel")]
    public string VisionLabel { get; set; } = "NULL";

    [JsonPropertyName("visionConfidence")]
    public double VisionConfidence { get; set; }

    [JsonPropertyName("visionFeedSeq")]
    public int VisionFeedSeq { get; set; }

    [JsonPropertyName("visionFeedMaterial")]
    public string? VisionFeedMaterial { get; set; }

    [JsonPropertyName("visionFeedNotchSide")]
    public string? VisionFeedNotchSide { get; set; }

    [JsonPropertyName("isSimulator")]
    public bool IsSimulator { get; set; }

    [JsonPropertyName("softEmsActive")]
    public bool SoftEmsActive { get; set; }

    [JsonPropertyName("mainMode")]
    public string MainMode { get; set; } = "homing";

    [JsonPropertyName("autoTriggerSeq")]
    public int AutoTriggerSeq { get; set; }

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
        IsAtOrigin = false,
        VisionEnabled = false,
        VisionLabel = "NULL",
        VisionConfidence = 0,
        VisionFeedSeq = 0,
        VisionFeedMaterial = null,
        VisionFeedNotchSide = null,
        IsSimulator = false,
        SoftEmsActive = false,
        MainMode = "homing",
        AutoTriggerSeq = 0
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

    /// <summary>
    /// 正規化 Teachable Machine 視覺分類標籤（Yellow / Silver / NULL）。
    /// </summary>
    public static string NormalizeVisionLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return "NULL";
        }

        string trimmed = label.Trim();
        if (trimmed.Equals("Yellow", StringComparison.OrdinalIgnoreCase))
        {
            return "Yellow";
        }
        if (trimmed.Equals("Silver", StringComparison.OrdinalIgnoreCase))
        {
            return "Silver";
        }
        return "NULL";
    }

    /// <summary>
    /// 依據視覺辨識結果覆寫三色警示燈輸出：
    /// Yellow -> 亮黃燈 (Y16)；Silver -> 亮紅燈 (Y15)；NULL -> 不亮燈。
    /// </summary>
    public static void ApplyVisionLampOverride(bool[] yStates, string? label)
    {
        ArgumentNullException.ThrowIfNull(yStates);
        if (yStates.Length < Fx3uProtocol.PointCount)
        {
            throw new ArgumentException($"Y 狀態陣列長度至少須為 {Fx3uProtocol.PointCount}。", nameof(yStates));
        }

        string normalized = NormalizeVisionLabel(label);
        yStates[Mech03IoMap.Y15_RedLamp_RL] = normalized == "Silver";
        yStates[Mech03IoMap.Y16_YellowLamp_YL] = normalized == "Yellow";
        yStates[Mech03IoMap.Y17_GreenLamp_GL] = false;
    }
}

/// <summary>
/// 前端 Teachable Machine 視覺辨識傳送至後端之指令 DTO。
/// </summary>
public sealed class VisionCommandDto
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("label")]
    public string Label { get; set; } = "NULL";

    [JsonPropertyName("confidence")]
    public double Confidence { get; set; }

    [JsonPropertyName("addWorkpiece")]
    public bool AddWorkpiece { get; set; }

    [JsonPropertyName("material")]
    public string? Material { get; set; }

    [JsonPropertyName("notchSide")]
    public string? NotchSide { get; set; }
}

/// <summary>
/// Web 遠端監控介面傳送至後端之控制指令 DTO（連線、啟動、模式切換、強制 Y、模擬 X）。
/// </summary>
public sealed class RemoteControlCommandDto
{
    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("mode")]
    public string? Mode { get; set; }

    [JsonPropertyName("portName")]
    public string? PortName { get; set; }

    [JsonPropertyName("mainMode")]
    public string? MainMode { get; set; }

    [JsonPropertyName("subMode")]
    public string? SubMode { get; set; }

    [JsonPropertyName("pointIndex")]
    public int? PointIndex { get; set; }

    [JsonPropertyName("value")]
    public bool? Value { get; set; }
}

/// <summary>
/// Web 遠端監控控制指令之執行結果 DTO。
/// </summary>
public sealed class RemoteControlResultDto
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    public static RemoteControlResultDto Success(string message = "OK") => new() { Ok = true, Message = message };

    public static RemoteControlResultDto Fail(string message) => new() { Ok = false, Message = message };
}
