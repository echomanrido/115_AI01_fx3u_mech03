using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Fx3uMonitor.Automation;
using Fx3uMonitor.DigitalTwin;

namespace Fx3uMonitor.Tests;

public class DigitalTwinServerTests
{
    private static int GetFreeTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string LocateWeb3DDirectory()
    {
        string baseCandidate = Path.Combine(AppContext.BaseDirectory, "Web3D");
        if (Directory.Exists(baseCandidate))
        {
            return baseCandidate;
        }

        DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            string projectCandidate = Path.Combine(dir.FullName, "Fx3uMonitor", "Web3D");
            if (Directory.Exists(projectCandidate))
            {
                return projectCandidate;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("無法找到 Fx3uMonitor/Web3D 目錄。");
    }

    private static async Task<string> ReceiveTextMessageAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[8192];
        using var ms = new MemoryStream();
        while (true)
        {
            WebSocketReceiveResult result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new InvalidOperationException("WebSocket 在收到完整訊息前已關閉。");
            }
            ms.Write(buffer, 0, result.Count);
            if (result.EndOfMessage)
            {
                break;
            }
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    [Fact]
    public void Constructor_InvalidPort_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DigitalTwinServer(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DigitalTwinServer(70000));
    }

    [Fact]
    public void StartAndStop_TogglesIsRunningSafely()
    {
        int port = GetFreeTcpPort();
        using var server = new DigitalTwinServer(port, LocateWeb3DDirectory());

        Assert.False(server.IsRunning);
        Assert.Equal($"http://localhost:{port}/", server.BaseUrl);

        server.Start();
        Assert.True(server.IsRunning);

        // 重複 Start 應為冪等無副作用
        server.Start();
        Assert.True(server.IsRunning);

        server.Stop();
        Assert.False(server.IsRunning);
    }

    [Fact]
    public async Task ApiState_ReturnsValidCamelCaseJsonWithCorsAnd16PointArrays()
    {
        int port = GetFreeTcpPort();
        using var server = new DigitalTwinServer(port, LocateWeb3DDirectory());
        server.Start();

        using var http = new HttpClient { BaseAddress = new Uri(server.BaseUrl) };

        // 1. 驗證預設狀態 JSON 欄位與 CORS 標頭
        using HttpResponseMessage defaultResp = await http.GetAsync("/api/state");
        Assert.Equal(HttpStatusCode.OK, defaultResp.StatusCode);
        Assert.Equal("application/json", defaultResp.Content.Headers.ContentType?.MediaType);
        Assert.True(defaultResp.Headers.TryGetValues("Access-Control-Allow-Origin", out var corsValues));
        Assert.Contains("*", corsValues);

        string defaultJson = await defaultResp.Content.ReadAsStringAsync();
        using (JsonDocument doc = JsonDocument.Parse(defaultJson))
        {
            JsonElement root = doc.RootElement;
            string[] expectedProps =
            [
                "timestamp", "connected", "connectionInfo", "autoControlEnabled",
                "x", "y", "sfcStepCode", "stateName", "statusMessage",
                "workSubMode", "completedCycles", "targetCycles",
                "directionPulseK", "pickDirectionPlus90", "isAtOrigin"
            ];

            foreach (string prop in expectedProps)
            {
                Assert.True(root.TryGetProperty(prop, out _), $"缺少預期欄位：{prop}");
            }

            Assert.Equal(16, root.GetProperty("x").GetArrayLength());
            Assert.Equal(16, root.GetProperty("y").GetArrayLength());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("pickDirectionPlus90").ValueKind);
        }

        // 2. 驗證 BroadcastState 更新後 /api/state 即時反映（且短陣列自動補齊至 16）
        var updated = new DigitalTwinStateDto
        {
            Timestamp = "2026-12-10T15:00:00+08:00",
            Connected = true,
            ConnectionInfo = "COM3 (9600,7,E,1)",
            AutoControlEnabled = true,
            X = [true, false, true],
            Y = [false, true],
            SfcStepCode = "4'",
            StateName = "步序 4' 迴轉缸 +90°",
            StatusMessage = "旋轉至 +90° 中",
            WorkSubMode = "連續循環 (4件)",
            CompletedCycles = 2,
            TargetCycles = 4,
            DirectionPulseK = 1,
            PickDirectionPlus90 = true,
            IsAtOrigin = false
        };
        server.BroadcastState(updated);

        string updatedJson = await http.GetStringAsync("/api/state");
        using JsonDocument doc2 = JsonDocument.Parse(updatedJson);
        JsonElement r2 = doc2.RootElement;

        Assert.True(r2.GetProperty("connected").GetBoolean());
        Assert.Equal("COM3 (9600,7,E,1)", r2.GetProperty("connectionInfo").GetString());
        Assert.True(r2.GetProperty("autoControlEnabled").GetBoolean());
        Assert.Equal("4'", r2.GetProperty("sfcStepCode").GetString());
        Assert.Equal(2, r2.GetProperty("completedCycles").GetInt32());
        Assert.Equal(4, r2.GetProperty("targetCycles").GetInt32());
        Assert.Equal(1, r2.GetProperty("directionPulseK").GetInt32());
        Assert.True(r2.GetProperty("pickDirectionPlus90").GetBoolean());
        Assert.Equal(16, r2.GetProperty("x").GetArrayLength());
        Assert.True(r2.GetProperty("x")[0].GetBoolean());
        Assert.True(r2.GetProperty("x")[2].GetBoolean());
        Assert.Equal(16, r2.GetProperty("y").GetArrayLength());
        Assert.True(r2.GetProperty("y")[1].GetBoolean());
    }

    [Fact]
    public async Task StaticFiles_ServesWeb3DAssetsWithExpectedContentTypes()
    {
        int port = GetFreeTcpPort();
        using var server = new DigitalTwinServer(port, LocateWeb3DDirectory());
        server.Start();

        using var http = new HttpClient { BaseAddress = new Uri(server.BaseUrl) };

        (string path, string expectedMediaType)[] assets =
        [
            ("/", "text/html"),
            ("/index.html", "text/html"),
            ("/style.css", "text/css"),
            ("/app.js", "application/javascript"),
            ("/mech03_scene.js", "application/javascript")
        ];

        foreach ((string path, string expectedMediaType) in assets)
        {
            using HttpResponseMessage resp = await http.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal(expectedMediaType, resp.Content.Headers.ContentType?.MediaType);
            string body = await resp.Content.ReadAsStringAsync();
            Assert.False(string.IsNullOrWhiteSpace(body), $"靜態資源 {path} 內容不應為空");
        }

        // 不存在的檔案應回傳 404
        using HttpResponseMessage notFoundResp = await http.GetAsync("/non_existent_file.js");
        Assert.Equal(HttpStatusCode.NotFound, notFoundResp.StatusCode);
    }

    [Fact]
    public async Task WebSocket_ReceivesInitialStateAndBroadcastUpdates()
    {
        int port = GetFreeTcpPort();
        using var server = new DigitalTwinServer(port, LocateWeb3DDirectory());
        server.Start();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var ws1 = new ClientWebSocket();
        using var ws2 = new ClientWebSocket();

        var wsUri = new Uri($"ws://localhost:{port}/ws");
        await ws1.ConnectAsync(wsUri, cts.Token);
        await ws2.ConnectAsync(wsUri, cts.Token);

        // 1. 連線成功應立刻收到初始狀態 JSON
        string initMsg1 = await ReceiveTextMessageAsync(ws1, cts.Token);
        string initMsg2 = await ReceiveTextMessageAsync(ws2, cts.Token);

        using (JsonDocument doc1 = JsonDocument.Parse(initMsg1))
        {
            Assert.Equal("IDLE", doc1.RootElement.GetProperty("sfcStepCode").GetString());
            Assert.Equal(16, doc1.RootElement.GetProperty("x").GetArrayLength());
            Assert.Equal(16, doc1.RootElement.GetProperty("y").GetArrayLength());
        }
        Assert.False(string.IsNullOrWhiteSpace(initMsg2));
        Assert.Equal(2, server.ConnectedWebSocketCount);

        // 2. 伺服器廣播新狀態，兩個客戶端皆應即時收到
        var state = DigitalTwinStateDto.CreateDefault();
        state.Connected = true;
        state.SfcStepCode = "6";
        state.StateName = "步序 6 真空吸盤吸 C+";
        state.Y[5] = true;
        state.X[5] = true;
        state.PickDirectionPlus90 = false;
        server.BroadcastState(state);

        string broadcast1 = await ReceiveTextMessageAsync(ws1, cts.Token);
        string broadcast2 = await ReceiveTextMessageAsync(ws2, cts.Token);

        foreach (string msg in new[] { broadcast1, broadcast2 })
        {
            using JsonDocument doc = JsonDocument.Parse(msg);
            JsonElement root = doc.RootElement;
            Assert.True(root.GetProperty("connected").GetBoolean());
            Assert.Equal("6", root.GetProperty("sfcStepCode").GetString());
            Assert.True(root.GetProperty("y")[5].GetBoolean());
            Assert.True(root.GetProperty("x")[5].GetBoolean());
            Assert.False(root.GetProperty("pickDirectionPlus90").GetBoolean());
        }

        // 3. 關閉一個客戶端，伺服器應自動清理連線
        await ws1.CloseAsync(WebSocketCloseStatus.NormalClosure, "test done", cts.Token);

        // 等待伺服器端 ReceiveAsync 收到 Close 並清理
        for (int i = 0; i < 20 && server.ConnectedWebSocketCount > 1; i++)
        {
            await Task.Delay(50, cts.Token);
        }
        Assert.Equal(1, server.ConnectedWebSocketCount);

        await ws2.CloseAsync(WebSocketCloseStatus.NormalClosure, "test done", cts.Token);
    }

    [Theory]
    [InlineData("Yellow", false, true, false)]
    [InlineData("Silver", true, false, false)]
    [InlineData("NULL", false, false, false)]
    [InlineData("unknown", false, false, false)]
    public void ApplyVisionLampOverride_MapsLabelsToExpectedLamps(
        string label,
        bool expectedRed,
        bool expectedYellow,
        bool expectedGreen)
    {
        bool[] y = new bool[16];
        y[Mech03IoMap.Y15_RedLamp_RL] = true;
        y[Mech03IoMap.Y16_YellowLamp_YL] = true;
        y[Mech03IoMap.Y17_GreenLamp_GL] = true;

        DigitalTwinStateDto.ApplyVisionLampOverride(y, label);

        Assert.Equal(expectedRed, y[Mech03IoMap.Y15_RedLamp_RL]);
        Assert.Equal(expectedYellow, y[Mech03IoMap.Y16_YellowLamp_YL]);
        Assert.Equal(expectedGreen, y[Mech03IoMap.Y17_GreenLamp_GL]);
    }

    [Fact]
    public async Task ApiVision_PostValidCommand_RaisesNormalizedVisionCommandReceived()
    {
        int port = GetFreeTcpPort();
        using var server = new DigitalTwinServer(port, LocateWeb3DDirectory());
        VisionCommandDto? received = null;
        server.VisionCommandReceived += cmd => received = cmd;
        server.Start();

        using var http = new HttpClient { BaseAddress = new Uri(server.BaseUrl) };
        var payload = new StringContent(
            """{"enabled":true,"label":"yellow","confidence":0.95,"addWorkpiece":true,"material":"plastic","notchSide":"left"}""",
            Encoding.UTF8,
            "application/json");

        using HttpResponseMessage resp = await http.PostAsync("/api/vision", payload);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        Assert.NotNull(received);
        Assert.True(received!.Enabled);
        Assert.Equal("Yellow", received.Label);
        Assert.True(received.AddWorkpiece);
        Assert.Equal("plastic", received.Material);
        Assert.Equal("left", received.NotchSide);
    }
}
