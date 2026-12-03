using System.Text.RegularExpressions;

namespace InputBridge.Windows;

/// <summary>
/// Batteries of Logitech headsets that come with their own receiver and do not speak HID++ to it (see
/// <see cref="LogitechHeadsetProtocol"/>). Each receiver's 0xFFA0 collection is opened once; the headset is asked every
/// <see cref="PollInterval"/>, and any battery reply seen in between (G HUB asks too) updates the reading at once.
/// </summary>
public sealed partial class LogitechHeadsetBatterySource : IBatterySource
{
    private const ushort LogitechVendorId = 0x046D;
    public static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

    private readonly Action<string>? _log;
    private readonly object _lock = new();
    private readonly Dictionary<string, Headset> _headsets = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _cancel = new();
    private CancellationTokenRegistration _stopRegistration;
    private Task? _loop;

    public LogitechHeadsetBatterySource(Action<string>? log = null) => _log = log;

    public string Name => "Logitech headsets";

    public event Action? Changed;

    public IReadOnlyList<BatteryReading> Current
    {
        get
        {
            lock (_lock) return _headsets.Values.Select(h => h.State.Reading).OfType<BatteryReading>().ToList();
        }
    }

    public Task StartAsync(CancellationToken token)
    {
        _stopRegistration = token.Register(_cancel.Cancel);
        _loop = Task.Run(() => RunAsync(_cancel.Token));
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _cancel.Cancel();
        await _stopRegistration.DisposeAsync();
        if (_loop is not null) await _loop;
        lock (_lock)
        {
            foreach (var headset in _headsets.Values) headset.Channel.Dispose();
            _headsets.Clear();
        }
        _cancel.Dispose();
    }

    /// <summary>The USB product id in a HID device path (<c>…vid_046d&amp;pid_0af7&amp;mi_03…</c>).</summary>
    internal static ushort? ProductId(string path)
    {
        var match = ProductIdPattern().Match(path);
        return match.Success ? Convert.ToUInt16(match.Groups[1].Value, 16) : null;
    }

    [GeneratedRegex("pid_([0-9a-f]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex ProductIdPattern();

    private async Task RunAsync(CancellationToken token)
    {
        try
        {
            await TickAsync(token);
            using var timer = new PeriodicTimer(PollInterval);
            while (await timer.WaitForNextTickAsync(token)) await TickAsync(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
    }

    private async Task TickAsync(CancellationToken token)
    {
        try
        {
            OpenNewReceivers(token);
            List<Headset> headsets;
            lock (_lock) headsets = [.. _headsets.Values];
            await Task.WhenAll(headsets.Select(headset => AskAsync(headset, token)));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
        {
            Log($"headset battery tick failed: {ex.Message}");
        }
    }

    private void OpenNewReceivers(CancellationToken token)
    {
        foreach (var path in HidNative.EnumerateHidPaths())
        {
            if (!path.Contains("vid_046d", StringComparison.OrdinalIgnoreCase)) continue;
            if (ProductId(path) is not { } productId || LogitechHeadsetProtocol.ModelName(productId) is not { } model) continue;
            lock (_lock) { if (_headsets.ContainsKey(path)) continue; }
            if (!IsBatteryCollection(path)) continue;

            var channel = HidppChannel.TryOpen(path, LogitechHeadsetProtocol.SoftwareId);
            if (channel is null)
            {
                Log($"headset receiver could not be opened: {path}");
                continue;
            }
            var headset = new Headset(path, channel, new LogitechHeadsetState($"logitech-headset:{productId:x4}", model));
            channel.ReportReceived += report => OnReport(headset, report);
            lock (_lock) _headsets[path] = headset;
            Log($"headset receiver opened: {model} {path}");
            _ = channel.Completion.ContinueWith(_ => OnClosed(headset), TaskScheduler.Default);
        }
    }

    private static bool IsBatteryCollection(string path)
    {
        using var handle = HidNative.Open(path, 0);
        return !handle.IsInvalid
            && HidNative.TryGetInfo(handle, out var vendor, out var page, out _)
            && vendor == LogitechVendorId && page == LogitechHeadsetProtocol.UsagePage;
    }

    private async Task AskAsync(Headset headset, CancellationToken token)
    {
        lock (_lock) headset.State.RequestSent(DateTimeOffset.Now);
        try
        {
            await headset.Channel.SendRawAsync(LogitechHeadsetProtocol.BatteryRequest(), token);
        }
        catch (System.IO.IOException ex)
        {
            Log($"headset battery request failed: {ex.Message}");
        }
        await Task.Delay(LogitechHeadsetState.ReplyTimeout, token);
        bool changed;
        lock (_lock) changed = headset.State.Expire(DateTimeOffset.Now);
        if (changed)
        {
            Log("headset did not answer; hiding it");
            RaiseChanged();
        }
    }

    private void OnReport(Headset headset, byte[] report)
    {
        var parsed = LogitechHeadsetProtocol.Parse(report);
        if (parsed.Kind == HeadsetReportKind.None) return;
        bool changed;
        lock (_lock) changed = headset.State.Apply(parsed, DateTimeOffset.Now);
        if (!changed) return;
        Log($"headset {parsed.Kind}: {parsed.Percent}%{(parsed.Charging ? " charging" : "")}");
        RaiseChanged();
    }

    private void OnClosed(Headset headset)
    {
        bool changed;
        lock (_lock)
        {
            if (!_headsets.TryGetValue(headset.Path, out var current) || !ReferenceEquals(current, headset)) return;
            _headsets.Remove(headset.Path);
            changed = headset.State.Clear();
        }
        headset.Channel.Dispose();
        Log($"headset receiver closed: {headset.Path}");
        if (changed) RaiseChanged();
    }

    private void RaiseChanged()
    {
        try { Changed?.Invoke(); }
        catch (Exception ex) { Log($"headset battery listener failed: {ex.Message}"); }
    }

    private void Log(string message)
    {
        _log?.Invoke(message);
        System.Diagnostics.Debug.WriteLine($"Battery: {message}");
    }

    private sealed record Headset(string Path, HidppChannel Channel, LogitechHeadsetState State);
}
