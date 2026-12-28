using System.Net;
using System.Net.Sockets;
using System.Text;
using Fx3uMonitor.Epson;

namespace Fx3uMonitor.Tests;

public class EpsonRcClientTests
{
    [Theory]
    [InlineData("DONE:YELLOW_LEFT", true, "plastic", "left", "YELLOW_LEFT")]
    [InlineData("DONE:YELLOW_RIGHT", true, "plastic", "right", "YELLOW_RIGHT")]
    [InlineData("DONE:SILVER_LEFT", true, "metal", "left", "SILVER_LEFT")]
    [InlineData("DONE:SILVER_RIGHT", true, "metal", "right", "SILVER_RIGHT")]
    [InlineData("DONE:HOME", false, "", "", "HOME")]
    [InlineData("STATE:0:YELLOW_LEFT", false, "", "", "")]
    public void TryParseFedWorkpiece_ParsesExpectedMaterialAndNotch(
        string line,
        bool expectedOk,
        string expectedMaterial,
        string expectedNotch,
        string expectedToken)
    {
        bool ok = EpsonRcClient.TryParseFedWorkpiece(line, out string mat, out string notch, out string token);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedMaterial, mat);
        Assert.Equal(expectedNotch, notch);
        Assert.Equal(expectedToken, token);
    }

    [Fact]
    public async Task ConnectAndSendCommand_ReceivesDoneAndRaisesWorkpieceFed()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        Task serverTask = Task.Run(async () =>
        {
            using TcpClient serverConn = await listener.AcceptTcpClientAsync();
            using NetworkStream ns = serverConn.GetStream();
            using var reader = new StreamReader(ns, Encoding.ASCII);
            using var writer = new StreamWriter(ns, Encoding.ASCII) { AutoFlush = true };

            string? cmd = await reader.ReadLineAsync();
            if (cmd == "YELLOW_LEFT")
            {
                await writer.WriteLineAsync("DONE:YELLOW_LEFT");
            }
        });

        try
        {
            using var client = new EpsonRcClient();
            var fedTcs = new TaskCompletionSource<(string Mat, string Notch, string Token)>(TaskCreationOptions.RunContinuationsAsynchronously);
            client.WorkpieceFed += (mat, notch, token) => fedTcs.TrySetResult((mat, notch, token));

            await client.ConnectAsync("127.0.0.1", port);
            Assert.True(client.IsConnected);

            await client.SendCommandAsync("YELLOW_LEFT");

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var result = await fedTcs.Task.WaitAsync(cts.Token);
            Assert.Equal("plastic", result.Mat);
            Assert.Equal("left", result.Notch);
            Assert.Equal("YELLOW_LEFT", result.Token);

            await serverTask.WaitAsync(cts.Token);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Theory]
    [InlineData("VIS_STATE:ON", true, true)]
    [InlineData("VIS_STATE:OFF", true, false)]
    [InlineData("DONE:VIS_ON", true, true)]
    [InlineData("DONE:VIS_OFF", true, false)]
    [InlineData("DONE:HOME", false, false)]
    public void TryParseTopVisionState_ParsesExpectedFlag(string line, bool expectedOk, bool expectedEnabled)
    {
        bool ok = EpsonRcClient.TryParseTopVisionState(line, out bool enabled);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedEnabled, enabled);
    }

    [Fact]
    public void TryParseVisionResult_ParsesFullTelemetryPacket()
    {
        const string line = "VIS_RESULT:TOP_ON|YELLOW_LEFT|4.20,-3.10,3.50|-5.40,2.80,-2.10|5.80,3.40,4.10|0.02,-0.01,0.02,0.03|PASS";
        bool ok = EpsonRcClient.TryParseVisionResult(line, out EpsonVisionResult res);

        Assert.True(ok);
        Assert.Equal("TOP_ON", res.Mode);
        Assert.Equal("YELLOW_LEFT", res.Workpiece);
        Assert.Equal(4.20, res.InDx, 2);
        Assert.Equal(-3.10, res.InDy, 2);
        Assert.Equal(3.50, res.InDu, 2);
        Assert.Equal(-5.40, res.PickDx, 2);
        Assert.Equal(5.80, res.FixDx, 2);
        Assert.Equal(0.02, res.ErrDist, 2);
        Assert.Equal(0.03, res.ErrDu, 2);
        Assert.Equal("PASS", res.Judgment);
    }
}
