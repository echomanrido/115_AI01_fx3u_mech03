namespace Fx3uMonitor.Plc;

/// <summary>
/// 三菱 PLC FX3U 通訊客戶端抽象介面（供實體 SerialPort 與模擬器共用）。
/// </summary>
public interface IFx3uPlcClient : IDisposable
{
    /// <summary>
    /// 目前是否處於連線狀態。
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// 連線目標描述（例如 COM3 或 Simulator）。
    /// </summary>
    string ConnectionInfo { get; }

    /// <summary>
    /// 通訊封包與狀態事件（TX/RX Hex 紀錄）。
    /// </summary>
    event Action<string>? RawLogEmitted;

    /// <summary>
    /// 開啟連線。
    /// </summary>
    void Connect(string portName);

    /// <summary>
    /// 關閉連線。
    /// </summary>
    void Disconnect();

    /// <summary>
    /// 讀取 X0~X7 與 X10~X17 狀態（共 16 點）。
    /// </summary>
    Task<bool[]> ReadX0ToX17Async(CancellationToken cancellationToken = default);

    /// <summary>
    /// 讀取 Y0~Y7 與 Y10~Y17 狀態（共 16 點）。
    /// </summary>
    Task<bool[]> ReadY0ToY17Async(CancellationToken cancellationToken = default);

    /// <summary>
    /// 強制設定指定 Y 接點為 ON 或 OFF。
    /// </summary>
    /// <param name="pointIndex">0~7 對應 Y0~Y7，8~15 對應 Y10~Y17。</param>
    /// <param name="turnOn">true 為 ON，false 為 OFF。</param>
    Task<bool> ForceYAsync(int pointIndex, bool turnOn, CancellationToken cancellationToken = default);
}
