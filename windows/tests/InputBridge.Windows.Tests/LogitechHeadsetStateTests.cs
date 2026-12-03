using Xunit;

namespace InputBridge.Windows.Tests;

public class LogitechHeadsetStateTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private static LogitechHeadsetState NewState() => new("logitech-headset:0af7", "PRO X 2 LIGHTSPEED");

    private static HeadsetReport Battery(int percent, bool charging = false) => new(HeadsetReportKind.Battery, percent, charging);

    [Fact]
    public void NoReadingUntilTheHeadsetAnswers()
    {
        Assert.Null(NewState().Reading);
    }

    [Fact]
    public void BatteryReply_GivesAHeadsetReading()
    {
        var state = NewState();

        Assert.True(state.Apply(Battery(34), T0));

        var reading = state.Reading!;
        Assert.Equal("logitech-headset:0af7", reading.DeviceId);
        Assert.Equal("PRO X 2 LIGHTSPEED", reading.Name);
        Assert.Equal(DeviceKind.Headset, reading.Kind);
        Assert.Equal([new BatteryComponent(ComponentRole.Main, 34, false)], reading.Components);
        Assert.Equal(T0, reading.ReadAt);
    }

    [Fact]
    public void SameReplyAgain_IsNoChange()
    {
        var state = NewState();
        state.Apply(Battery(34), T0);

        Assert.False(state.Apply(Battery(34), T0.AddMinutes(1)));
        Assert.True(state.Apply(Battery(34, charging: true), T0.AddMinutes(2)));
    }

    [Fact]
    public void PoweredOff_RemovesTheReading()
    {
        var state = NewState();
        state.Apply(Battery(34), T0);

        Assert.True(state.Apply(new HeadsetReport(HeadsetReportKind.PoweredOff, 0, false), T0.AddSeconds(5)));
        Assert.Null(state.Reading);
    }

    [Fact]
    public void BatteryError_RemovesTheReading()
    {
        var state = NewState();
        state.Apply(Battery(34), T0);

        Assert.True(state.Apply(new HeadsetReport(HeadsetReportKind.BatteryError, 0, false), T0.AddSeconds(5)));
        Assert.Null(state.Reading);
    }

    [Fact]
    public void UnansweredRequest_RemovesTheReadingAfterTheTimeout()
    {
        var state = NewState();
        state.Apply(Battery(34), T0);
        state.RequestSent(T0.AddMinutes(1));

        Assert.False(state.Expire(T0.AddMinutes(1) + LogitechHeadsetState.ReplyTimeout - TimeSpan.FromMilliseconds(1)));
        Assert.NotNull(state.Reading);
        Assert.True(state.Expire(T0.AddMinutes(1) + LogitechHeadsetState.ReplyTimeout));
        Assert.Null(state.Reading);
    }

    [Fact]
    public void AnsweredRequest_DoesNotExpire()
    {
        var state = NewState();
        state.RequestSent(T0);
        state.Apply(Battery(34), T0.AddMilliseconds(40));

        Assert.False(state.Expire(T0.AddMinutes(1)));
        Assert.NotNull(state.Reading);
    }

    [Fact]
    public void Clear_ForgetsTheReading()
    {
        var state = NewState();
        state.Apply(Battery(34), T0);

        Assert.True(state.Clear());
        Assert.Null(state.Reading);
        Assert.False(state.Clear());
    }
}
