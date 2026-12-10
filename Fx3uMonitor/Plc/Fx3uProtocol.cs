using System.Text;

namespace Fx3uMonitor.Plc;

/// <summary>
/// 三菱 PLC FX3U 程式口通訊協定編解碼與封包工具。
/// </summary>
public static class Fx3uProtocol
{
    public const byte Stx = 0x02;
    public const byte Etx = 0x03;
    public const byte Ack = 0x06;
    public const byte Nak = 0x15;

    public const int PointCount = 16;
    public const int ReadResponseLength = 8;

    /// <summary>
    /// 讀取 Y0~Y17 指令: 02 30 30 30 41 30 30 32 03 36 36
    /// </summary>
    public static readonly byte[] ReadY0ToY17Command =
    [
        0x02, 0x30, 0x30, 0x30, 0x41, 0x30, 0x30, 0x32, 0x03, 0x36, 0x36
    ];

    /// <summary>
    /// 讀取 X0~X17 指令: 02 30 30 30 38 30 30 32 03 35 44
    /// </summary>
    public static readonly byte[] ReadX0ToX17Command =
    [
        0x02, 0x30, 0x30, 0x30, 0x38, 0x30, 0x30, 0x32, 0x03, 0x35, 0x44
    ];

    /// <summary>
    /// 將 0~15 的點位索引轉換為三菱八進位接點名稱（例如 Y0~Y7, Y10~Y17 或 X0~X7, X10~X17）。
    /// </summary>
    public static string GetPointName(char devicePrefix, int pointIndex)
    {
        ValidatePointIndex(pointIndex);
        return pointIndex < 8
            ? $"{devicePrefix}{pointIndex}"
            : $"{devicePrefix}1{pointIndex - 8}";
    }

    /// <summary>
    /// 建構強制 Y0~Y17 接點 ON/OFF 的 FX 程式口指令封包。
    /// </summary>
    /// <param name="pointIndex">0~7 對應 Y0~Y7，8~15 對應 Y10~Y17。</param>
    /// <param name="turnOn">true 為強制 ON (CMD '7')，false 為強制 OFF (CMD '8')。</param>
    public static byte[] BuildForceYCommand(int pointIndex, bool turnOn)
    {
        ValidatePointIndex(pointIndex);

        // FX 強制位元指令格式: STX + CMD('7'/'8') + LowByteAddr(2 ASCII) + HighByteAddr("05") + ETX + SUM(2 ASCII)
        // Y0~Y17 位元位址為 0500h~050Fh，低位元組在前即 "0005" ~ "0F05"
        char cmdChar = turnOn ? '7' : '8';
        string payload = $"{cmdChar}0{pointIndex:X1}05";
        byte[] payloadBytes = Encoding.ASCII.GetBytes(payload);

        byte[] frame = new byte[9];
        frame[0] = Stx;
        Buffer.BlockCopy(payloadBytes, 0, frame, 1, 5);
        frame[6] = Etx;

        (byte sumHi, byte sumLo) = ComputeChecksumAscii(frame, 1, 6);
        frame[7] = sumHi;
        frame[8] = sumLo;

        return frame;
    }

    /// <summary>
    /// 將 16 點布林狀態組裝為標準 FX3U 讀取回應封包（8 bytes，含正確 Checksum）。
    /// </summary>
    public static byte[] Build16PointsResponse(IReadOnlyList<bool> states)
    {
        ArgumentNullException.ThrowIfNull(states);
        if (states.Count != PointCount)
        {
            throw new ArgumentException($"狀態陣列長度必須為 {PointCount}。", nameof(states));
        }

        int n0 = PackNibble(states, 4);   // 4~7
        int n1 = PackNibble(states, 0);   // 0~3
        int n2 = PackNibble(states, 12);  // 14~17
        int n3 = PackNibble(states, 8);   // 10~13

        string hexData = $"{n0:X1}{n1:X1}{n2:X1}{n3:X1}";
        byte[] dataBytes = Encoding.ASCII.GetBytes(hexData);

        byte[] frame = new byte[ReadResponseLength];
        frame[0] = Stx;
        Buffer.BlockCopy(dataBytes, 0, frame, 1, 4);
        frame[5] = Etx;

        (byte sumHi, byte sumLo) = ComputeChecksumAscii(frame, 1, 5);
        frame[6] = sumHi;
        frame[7] = sumLo;

        return frame;
    }

    /// <summary>
    /// 解析 PLC 回傳的 16 點狀態封包（X0~X17 或 Y0~Y17）。
    /// </summary>
    /// <param name="response">長度為 8 bytes 的回應封包 (STX + 4 ASCII Hex + ETX + 2 Checksum)。</param>
    /// <param name="validateChecksum">是否驗證結尾 2 bytes Checksum。</param>
    /// <returns>長度為 16 的布林陣列，索引 0~7 對應 0~7，索引 8~15 對應 10~17。</returns>
    public static bool[] Parse16PointsResponse(byte[] response, bool validateChecksum = true)
    {
        ArgumentNullException.ThrowIfNull(response);

        if (response.Length != ReadResponseLength)
        {
            throw new FormatException($"PLC 回應長度不正確，預期 {ReadResponseLength} bytes，實際 {response.Length} bytes。");
        }

        if (response[0] != Stx || response[5] != Etx)
        {
            throw new FormatException($"PLC 回應封包框線錯誤 (STX/ETX 不符): {ToHexString(response)}");
        }

        if (validateChecksum)
        {
            (byte expectedHi, byte expectedLo) = ComputeChecksumAscii(response, 1, 5);
            if (response[6] != expectedHi || response[7] != expectedLo)
            {
                string expected = Encoding.ASCII.GetString([expectedHi, expectedLo]);
                string actual = Encoding.ASCII.GetString([response[6], response[7]]);
                throw new FormatException($"PLC 回應 Checksum 驗證失敗，預期 {expected}，實際 {actual}。");
            }
        }

        int n0 = ParseHexAsciiByte(response[1]); // 點位 4~7
        int n1 = ParseHexAsciiByte(response[2]); // 點位 0~3
        int n2 = ParseHexAsciiByte(response[3]); // 點位 14~17 (index 12~15)
        int n3 = ParseHexAsciiByte(response[4]); // 點位 10~13 (index 8~11)

        bool[] states = new bool[PointCount];
        UnpackNibble(n1, states, 0);
        UnpackNibble(n0, states, 4);
        UnpackNibble(n3, states, 8);
        UnpackNibble(n2, states, 12);

        return states;
    }

    /// <summary>
    /// 計算指定區段位元組總和並回傳低位元組對應的兩碼大寫 ASCII Hex。
    /// </summary>
    public static (byte HighAscii, byte LowAscii) ComputeChecksumAscii(byte[] buffer, int offset, int count)
    {
        int sum = 0;
        for (int i = offset; i < offset + count; i++)
        {
            sum += buffer[i];
        }

        string hex = (sum & 0xFF).ToString("X2");
        return ((byte)hex[0], (byte)hex[1]);
    }

    /// <summary>
    /// 將位元組陣列格式化為空白分隔的十六進位字串，便於通訊紀錄顯示。
    /// </summary>
    public static string ToHexString(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            return string.Empty;
        }

        return string.Join(' ', data.ToArray().Select(b => b.ToString("X2")));
    }

    private static void ValidatePointIndex(int pointIndex)
    {
        if (pointIndex < 0 || pointIndex >= PointCount)
        {
            throw new ArgumentOutOfRangeException(nameof(pointIndex), pointIndex, $"點位索引必須介於 0 到 {PointCount - 1}。");
        }
    }

    private static int PackNibble(IReadOnlyList<bool> states, int startIndex)
    {
        int value = 0;
        for (int bit = 0; bit < 4; bit++)
        {
            if (states[startIndex + bit])
            {
                value |= 1 << bit;
            }
        }
        return value;
    }

    private static void UnpackNibble(int nibble, bool[] target, int startIndex)
    {
        for (int bit = 0; bit < 4; bit++)
        {
            target[startIndex + bit] = (nibble & (1 << bit)) != 0;
        }
    }

    private static int ParseHexAsciiByte(byte asciiByte)
    {
        char c = (char)asciiByte;
        return c switch
        {
            >= '0' and <= '9' => c - '0',
            >= 'A' and <= 'F' => c - 'A' + 10,
            >= 'a' and <= 'f' => c - 'a' + 10,
            _ => throw new FormatException($"無效的十六進位 ASCII 字元: 0x{asciiByte:X2}")
        };
    }
}
