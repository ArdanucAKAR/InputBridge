using Xunit;

namespace InputBridge.Windows.Tests;

public class LogitechHeadsetProtocolTests
{
    private static byte[] Report(string hex)
    {
        var report = new byte[LogitechHeadsetProtocol.ReportLength];
        Convert.FromHexString(hex).CopyTo(report, 0);
        return report;
    }

    [Fact]
    public void BatteryRequest_AsksFeatureFourThroughTheReceiver()
    {
        var request = LogitechHeadsetProtocol.BatteryRequest();

        Assert.Equal(64, request.Length);
        Assert.Equal(Convert.FromHexString("510800031C000300040C"), request[..10]);
        Assert.All(request[10..], b => Assert.Equal(0, b));
    }

    [Fact]
    public void Parse_BatteryReply()
    {
        // Captured from a PRO X 2 LIGHTSPEED (046d:0af7) answering our request.
        var report = LogitechHeadsetProtocol.Parse(Report("510B000310000600040C222200"));

        Assert.Equal(HeadsetReportKind.Battery, report.Kind);
        Assert.Equal(34, report.Percent);
        Assert.False(report.Charging);
    }

    [Fact]
    public void Parse_BatteryReplyToAnotherApp()
    {
        // G HUB asks with software id E; its answers are just as current.
        var report = LogitechHeadsetProtocol.Parse(Report("510B000310000600040E232300"));

        Assert.Equal(HeadsetReportKind.Battery, report.Kind);
        Assert.Equal(35, report.Percent);
    }

    [Fact]
    public void Parse_ChargingState()
    {
        var report = LogitechHeadsetProtocol.Parse(Report("510B000310000600040C505002"));

        Assert.Equal(HeadsetReportKind.Battery, report.Kind);
        Assert.Equal(80, report.Percent);
        Assert.True(report.Charging);
    }

    [Theory]
    [InlineData("510B000310000600040C656500")]  // 101 %
    [InlineData("510B000310000600030C222200")]  // another feature
    [InlineData("510B000210000600040C222200")]  // not forwarded from the headset
    [InlineData("520B000310000600040C222200")]  // another report
    [InlineData("510300031C")]                  // the receiver's acknowledgement
    [InlineData("510600001B011039")]            // a receiver message
    public void Parse_IgnoresOtherFrames(string hex)
    {
        Assert.Equal(HeadsetReportKind.None, LogitechHeadsetProtocol.Parse(Report(hex)).Kind);
    }

    [Fact]
    public void Parse_IgnoresShortReports()
    {
        Assert.Equal(HeadsetReportKind.None, LogitechHeadsetProtocol.Parse(Convert.FromHexString("510B000310000600040C22")).Kind);
    }

    [Fact]
    public void Parse_ErrorToTheBatteryRequest()
    {
        // Feature index FF carries an error: the feature and function asked, then the code.
        var report = LogitechHeadsetProtocol.Parse(Report("510A000310000500FF040C0B"));

        Assert.Equal(HeadsetReportKind.BatteryError, report.Kind);
    }

    [Fact]
    public void Parse_ErrorToAnotherRequest_IsIgnored()
    {
        // Captured: G HUB asking feature 2.
        Assert.Equal(HeadsetReportKind.None, LogitechHeadsetProtocol.Parse(Report("510A000310000500FF020E0B")).Kind);
    }

    [Fact]
    public void Parse_PowerFrameWithZeroState_MeansSwitchedOff()
    {
        Assert.Equal(HeadsetReportKind.PoweredOff, LogitechHeadsetProtocol.Parse(Report("51050003100000")).Kind);
        Assert.Equal(HeadsetReportKind.None, LogitechHeadsetProtocol.Parse(Report("51050003100001")).Kind);
    }

    [Theory]
    [InlineData(@"\\?\hid#vid_046d&pid_0af7&mi_03&col03#b&386b468&0&0002#{4d1e55b2-f16f-11cf-88cb-001111000030}", (ushort)0x0AF7)]
    [InlineData(@"\\?\HID#VID_046D&PID_C545&MI_02&COL02#e&5b9f0ec&0&0001#{4d1e55b2-f16f-11cf-88cb-001111000030}", (ushort)0xC545)]
    public void ProductId_ComesFromTheDevicePath(string path, ushort expected)
    {
        Assert.Equal(expected, LogitechHeadsetBatterySource.ProductId(path));
    }

    [Fact]
    public void ProductId_MissingFromAPath_IsNull()
    {
        Assert.Null(LogitechHeadsetBatterySource.ProductId(@"\\?\hid#something#{guid}"));
    }

    [Fact]
    public void Model_KnowsOnlyTheProX2()
    {
        Assert.Equal("PRO X 2 LIGHTSPEED", LogitechHeadsetProtocol.ModelName(0x0AF7));
        Assert.Null(LogitechHeadsetProtocol.ModelName(0x0AF8));
    }
}
