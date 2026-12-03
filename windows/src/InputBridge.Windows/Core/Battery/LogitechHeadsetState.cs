namespace InputBridge.Windows;

/// <summary>
/// The battery of one receiver-attached headset as its reports describe it. A reading exists only while the headset
/// answers: it goes when the headset says it was switched off, when a battery request fails, or when a request goes
/// unanswered for <see cref="ReplyTimeout"/> (the receiver stays plugged in while the headset is off or out of range).
/// </summary>
internal sealed class LogitechHeadsetState(string deviceId, string name)
{
    public static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(3);

    private (int Percent, bool Charging, DateTimeOffset At)? _battery;
    private DateTimeOffset? _pendingSince;

    public BatteryReading? Reading => _battery is { } battery
        ? new BatteryReading(deviceId, name, DeviceKind.Headset,
            [new BatteryComponent(ComponentRole.Main, battery.Percent, battery.Charging)], battery.At)
        : null;

    /// <summary>Takes in one parsed report; true when the reading changed.</summary>
    public bool Apply(HeadsetReport report, DateTimeOffset now)
    {
        switch (report.Kind)
        {
            case HeadsetReportKind.Battery:
                _pendingSince = null;
                var changed = _battery is not { } old || old.Percent != report.Percent || old.Charging != report.Charging;
                _battery = (report.Percent, report.Charging, now);
                return changed;
            case HeadsetReportKind.BatteryError:
            case HeadsetReportKind.PoweredOff:
                _pendingSince = null;
                return Clear();
            default:
                return false;
        }
    }

    public void RequestSent(DateTimeOffset now) => _pendingSince ??= now;

    /// <summary>Drops the reading when a request has gone unanswered too long; true when it did.</summary>
    public bool Expire(DateTimeOffset now)
    {
        if (_pendingSince is not { } since || now - since < ReplyTimeout) return false;
        _pendingSince = null;
        return Clear();
    }

    /// <summary>Forgets the reading (e.g. the receiver was unplugged); true when there was one.</summary>
    public bool Clear()
    {
        if (_battery is null) return false;
        _battery = null;
        return true;
    }
}
