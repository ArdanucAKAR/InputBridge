namespace InputBridge.Windows;

public enum HeadsetReportKind { None, Battery, BatteryError, PoweredOff }

public readonly record struct HeadsetReport(HeadsetReportKind Kind, int Percent, bool Charging)
{
    public static readonly HeadsetReport None = new(HeadsetReportKind.None, 0, false);
}

/// <summary>
/// The vendor protocol of Logitech headsets with their own LIGHTSPEED receiver (PRO X 2 LIGHTSPEED, 046d:0af7). They do
/// not speak HID++ 1.0 on usage page 0xFF00 like the Unifying/LIGHTSPEED receivers; the receiver has a vendor collection
/// on usage page 0xFFA0 that carries 64-byte reports with id 0x51. Learnt from the frames G HUB exchanges with the
/// headset and from the Linux "logitech-headset" battery driver patch (which in turn follows HeadsetControl):
/// <code>
///  0     51      report id
///  1     len     bytes that follow
///  2..3  00 03   receiver feature 3: forwards a message to or from the headset
///  4     fs      function (high nibble, 1 = forward) and software id (low nibble)
///  5..6  n       length of the headset message (big endian)
///  7     00
///  8     index   headset feature index; 4 = battery, FF = error
///  9     fs      function and software id of the headset message
///  10..          parameters; battery: percent, percent again, state (2 = charging)
/// </code>
/// The receiver acknowledges each forward with <c>51 03 00 03 fs</c>.
/// </summary>
internal static class LogitechHeadsetProtocol
{
    public const int ReportLength = 64;
    public const ushort UsagePage = 0xFFA0;

    private const byte ReportId = 0x51;
    private const byte ForwardFeature = 0x03;
    private const byte BatteryFeature = 0x04;
    private const byte ErrorFeature = 0xFF;
    private const byte ChargingState = 0x02;

    /// <summary>Software id of InputBridge's requests (G HUB uses E), so replies to them can be told apart.</summary>
    public const byte SoftwareId = 0x0C;

    /// <summary>The headsets this protocol is known to work with, by USB product id.</summary>
    public static string? ModelName(ushort productId) => productId switch
    {
        0x0AF7 => "PRO X 2 LIGHTSPEED",
        _ => null,
    };

    /// <summary>Asks the headset for its battery: forward (1) to the headset feature 4, function 0.</summary>
    public static byte[] BatteryRequest()
    {
        var report = new byte[ReportLength];
        byte[] frame = [ReportId, 0x08, 0x00, ForwardFeature, 0x10 | SoftwareId, 0x00, 0x03, 0x00, BatteryFeature, SoftwareId];
        frame.CopyTo(report, 0);
        return report;
    }

    /// <summary>
    /// What an input report says about the battery. Battery replies count whoever asked (G HUB too); an error counts only
    /// when it answers a battery request.
    /// </summary>
    public static HeadsetReport Parse(ReadOnlySpan<byte> report)
    {
        if (report.Length < 7 || report[0] != ReportId) return HeadsetReport.None;

        // The Linux driver's "power" frame: the headset reports state 0 once it has been switched off.
        if (report[1] == 0x05) return report[6] == 0 ? new(HeadsetReportKind.PoweredOff, 0, false) : HeadsetReport.None;

        if (report.Length < 13 || report[2] != 0x00 || report[3] != ForwardFeature || report[4] >> 4 != 1) return HeadsetReport.None;

        if (report[1] == 0x0B && report[8] == BatteryFeature && report[9] >> 4 == 0)
        {
            var percent = report[10];
            return percent <= 100 ? new(HeadsetReportKind.Battery, percent, report[12] == ChargingState) : HeadsetReport.None;
        }

        if (report[8] == ErrorFeature && report[9] == BatteryFeature) return new(HeadsetReportKind.BatteryError, 0, false);

        return HeadsetReport.None;
    }
}
