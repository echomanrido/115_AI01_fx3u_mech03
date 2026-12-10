using Fx3uMonitor.Plc;

namespace Fx3uMonitor.Tests;

public class Fx3uProtocolTests
{
    [Fact]
    public void ReadCommands_ShouldMatchSpecificationExactly()
    {
        Assert.Equal("02 30 30 30 41 30 30 32 03 36 36", Fx3uProtocol.ToHexString(Fx3uProtocol.ReadY0ToY17Command));
        Assert.Equal("02 30 30 30 38 30 30 32 03 35 44", Fx3uProtocol.ToHexString(Fx3uProtocol.ReadX0ToX17Command));
    }

    [Theory]
    [InlineData(0, true, "02 37 30 30 30 35 03 46 46")]   // Y0 ON
    [InlineData(0, false, "02 38 30 30 30 35 03 30 30")]  // Y0 OFF
    [InlineData(1, true, "02 37 30 31 30 35 03 30 30")]   // Y1 ON
    [InlineData(1, false, "02 38 30 31 30 35 03 30 31")]  // Y1 OFF
    [InlineData(2, true, "02 37 30 32 30 35 03 30 31")]   // Y2 ON
    [InlineData(2, false, "02 38 30 32 30 35 03 30 32")]  // Y2 OFF
    [InlineData(3, true, "02 37 30 33 30 35 03 30 32")]   // Y3 ON
    [InlineData(3, false, "02 38 30 33 30 35 03 30 33")]  // Y3 OFF
    [InlineData(4, true, "02 37 30 34 30 35 03 30 33")]   // Y4 ON
    [InlineData(4, false, "02 38 30 34 30 35 03 30 34")]  // Y4 OFF
    [InlineData(5, true, "02 37 30 35 30 35 03 30 34")]   // Y5 ON
    [InlineData(5, false, "02 38 30 35 30 35 03 30 35")]  // Y5 OFF
    [InlineData(6, true, "02 37 30 36 30 35 03 30 35")]   // Y6 ON
    [InlineData(6, false, "02 38 30 36 30 35 03 30 36")]  // Y6 OFF
    [InlineData(7, true, "02 37 30 37 30 35 03 30 36")]   // Y7 ON
    [InlineData(7, false, "02 38 30 37 30 35 03 30 37")]  // Y7 OFF
    [InlineData(8, true, "02 37 30 38 30 35 03 30 37")]   // Y10 ON
    [InlineData(8, false, "02 38 30 38 30 35 03 30 38")]  // Y10 OFF
    [InlineData(9, true, "02 37 30 39 30 35 03 30 38")]   // Y11 ON
    [InlineData(9, false, "02 38 30 39 30 35 03 30 39")]  // Y11 OFF
    [InlineData(10, true, "02 37 30 41 30 35 03 31 30")]  // Y12 ON
    [InlineData(10, false, "02 38 30 41 30 35 03 31 31")] // Y12 OFF
    [InlineData(11, true, "02 37 30 42 30 35 03 31 31")]  // Y13 ON
    [InlineData(11, false, "02 38 30 42 30 35 03 31 32")] // Y13 OFF
    [InlineData(12, true, "02 37 30 43 30 35 03 31 32")]  // Y14 ON
    [InlineData(12, false, "02 38 30 43 30 35 03 31 33")] // Y14 OFF
    [InlineData(13, true, "02 37 30 44 30 35 03 31 33")]  // Y15 ON
    [InlineData(13, false, "02 38 30 44 30 35 03 31 34")] // Y15 OFF
    [InlineData(14, true, "02 37 30 45 30 35 03 31 34")]  // Y16 ON
    [InlineData(14, false, "02 38 30 45 30 35 03 31 35")] // Y16 OFF
    [InlineData(15, true, "02 37 30 46 30 35 03 31 35")]  // Y17 ON
    [InlineData(15, false, "02 38 30 46 30 35 03 31 36")] // Y17 OFF
    public void BuildForceYCommand_All32Commands_ShouldMatchSpecification(int pointIndex, bool turnOn, string expectedHex)
    {
        byte[] actual = Fx3uProtocol.BuildForceYCommand(pointIndex, turnOn);
        Assert.Equal(expectedHex, Fx3uProtocol.ToHexString(actual));
    }

    [Fact]
    public void Parse16PointsResponse_Example5584_ShouldDecodeCorrectBits()
    {
        // ASCII "5584" 搭配正確 Checksum: 0x35 + 0x35 + 0x38 + 0x34 + 0x03 = 0xD9 ("D9" = 44 39)
        byte[] response = [0x02, 0x35, 0x35, 0x38, 0x34, 0x03, 0x44, 0x39];

        bool[] states = Fx3uProtocol.Parse16PointsResponse(response, validateChecksum: true);

        // 預期 ON 的點位: 0 (Y0), 2 (Y2), 4 (Y4), 6 (Y6), 10 (Y12), 15 (Y17)
        int[] expectedOnIndices = [0, 2, 4, 6, 10, 15];
        for (int i = 0; i < 16; i++)
        {
            Assert.Equal(expectedOnIndices.Contains(i), states[i]);
        }
    }

    [Fact]
    public void Parse16PointsResponse_InvalidChecksum_ShouldThrowFormatException()
    {
        byte[] invalidChecksumResponse = [0x02, 0x35, 0x35, 0x38, 0x34, 0x03, 0x43, 0x33];

        Assert.Throws<FormatException>(() =>
            Fx3uProtocol.Parse16PointsResponse(invalidChecksumResponse, validateChecksum: true));
    }

    [Fact]
    public void Parse16PointsResponse_InvalidFraming_ShouldThrowFormatException()
    {
        byte[] badStx = [0x00, 0x30, 0x30, 0x30, 0x30, 0x03, 0x43, 0x33];
        byte[] shortFrame = [0x02, 0x30, 0x30, 0x03];

        Assert.Throws<FormatException>(() => Fx3uProtocol.Parse16PointsResponse(badStx));
        Assert.Throws<FormatException>(() => Fx3uProtocol.Parse16PointsResponse(shortFrame));
    }

    [Fact]
    public void BuildAndParseRoundTrip_ShouldPreserveAll16States()
    {
        bool[] original =
        [
            true, false, true, true,     // 0~3
            false, true, false, true,    // 4~7
            true, true, false, false,    // 10~13
            false, false, true, true     // 14~17
        ];

        byte[] frame = Fx3uProtocol.Build16PointsResponse(original);
        bool[] parsed = Fx3uProtocol.Parse16PointsResponse(frame, validateChecksum: true);

        Assert.Equal(original, parsed);
    }

    [Fact]
    public void GetPointName_ShouldUseOctalAddressing()
    {
        Assert.Equal("Y0", Fx3uProtocol.GetPointName('Y', 0));
        Assert.Equal("Y7", Fx3uProtocol.GetPointName('Y', 7));
        Assert.Equal("Y10", Fx3uProtocol.GetPointName('Y', 8));
        Assert.Equal("Y17", Fx3uProtocol.GetPointName('Y', 15));
        Assert.Equal("X12", Fx3uProtocol.GetPointName('X', 10));
    }

    [Fact]
    public async Task SimulatorClient_ForceYAndToggleX_ShouldReflectInReads()
    {
        using var sim = new Fx3uSimulatorClient();
        sim.Connect("SIM");
        Assert.True(sim.IsConnected);

        // 強制 Y0 ON、Y12 ON、Y17 ON
        Assert.True(await sim.ForceYAsync(0, true));
        Assert.True(await sim.ForceYAsync(10, true));
        Assert.True(await sim.ForceYAsync(15, true));

        bool[] yStates = await sim.ReadY0ToY17Async();
        Assert.True(yStates[0]);
        Assert.True(yStates[10]);
        Assert.True(yStates[15]);
        Assert.False(yStates[1]);

        // 反相強制 Y12 OFF
        Assert.True(await sim.ForceYAsync(10, false));
        yStates = await sim.ReadY0ToY17Async();
        Assert.False(yStates[10]);

        // 切換模擬 X4 與 X17
        sim.ToggleSimulatedX(4);
        sim.ToggleSimulatedX(15);
        bool[] xStates = await sim.ReadX0ToX17Async();
        Assert.True(xStates[4]);
        Assert.True(xStates[15]);
        Assert.False(xStates[0]);

        sim.Disconnect();
        Assert.False(sim.IsConnected);
    }
}
