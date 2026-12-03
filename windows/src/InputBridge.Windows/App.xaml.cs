using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace InputBridge.Windows;

public partial class App : System.Windows.Application
{
    public static AppRuntime Runtime { get; private set; } = null!;
    private Forms.NotifyIcon? _tray;
    private Forms.ToolStripMenuItem? _updateMenuItem;
    private System.Drawing.Icon? _trayIcon;
    private System.Drawing.Icon? _badgedTrayIcon;
    private TrayBatteryIcons? _batteryIcons;
    private MainWindow? _window;
    private bool _startHidden;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Any(x => string.Equals(x, "--battery-dump", StringComparison.OrdinalIgnoreCase)))
        {
            // Diagnostic: read batteries without the server, discovery or any window, then quit.
            await DumpBatteriesAsync();
            Shutdown();
            return;
        }
        _startHidden = e.Args.Any(x => string.Equals(x, "--background", StringComparison.OrdinalIgnoreCase));
        Runtime = new AppRuntime();
        await Runtime.StartAsync();

        _window = new MainWindow(Runtime);
        MainWindow = _window;
        if (!_startHidden) _window.Show();

        var menu = new Forms.ContextMenuStrip
        {
            Font = new System.Drawing.Font("Segoe UI", 9.5f),
            ShowImageMargin = false,
            Padding = new Forms.Padding(2, 4, 2, 4),
            Renderer = new Forms.ToolStripProfessionalRenderer(new TrayMenuColors()) { RoundedEdges = false }
        };
        var open = new Forms.ToolStripMenuItem("Open InputBridge", null, (_, _) => ShowMainWindow())
        {
            Font = new System.Drawing.Font("Segoe UI", 9.5f, System.Drawing.FontStyle.Bold)
        };
        menu.Items.Add(open);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Apply Windows profile", null, async (_, _) => await Runtime.ApplyProfileAsync(ProfileMode.Windows));
        menu.Items.Add("Apply Mac profile", null, async (_, _) => await Runtime.ApplyProfileAsync(ProfileMode.Mac));
        menu.Items.Add(new Forms.ToolStripSeparator());
        _updateMenuItem = new Forms.ToolStripMenuItem("Check for updates", null, async (_, _) => await OnUpdateMenuClickAsync());
        menu.Items.Add(_updateMenuItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, async (_, _) => await ExitAsync());

        _trayIcon = AppIcons.LoadTrayIcon();
        _tray = new Forms.NotifyIcon
        {
            Text = "InputBridge",
            Icon = _trayIcon,
            Visible = true,
            ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) => ShowMainWindow();
        _tray.BalloonTipClicked += (_, _) =>
        {
            ShowMainWindow();
            _window?.ShowPage(InputBridge.Windows.MainWindow.UpdatesPage);
        };

        Runtime.Updates.Changed += () => Dispatcher.BeginInvoke(RefreshUpdateMenu);
        Runtime.Updates.UpdateReady += info => Dispatcher.BeginInvoke(() => NotifyUpdateReady(info));
        Runtime.Updates.InstallerLaunched += () => Dispatcher.BeginInvoke(async () => await ExitAsync());
        RefreshUpdateMenu();

        StartBatteryIcons(menu);
    }

    private void StartBatteryIcons(Forms.ContextMenuStrip menu)
    {
        try
        {
            _batteryIcons = new TrayBatteryIcons(Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "InputBridge.exe"));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Battery tray icons are unavailable: {ex.Message}");
            return;
        }
        _batteryIcons.ContextMenuRequested += point => menu.Show(point);
        _batteryIcons.OpenRequested += () =>
        {
            ShowMainWindow();
            _window?.ShowPage(InputBridge.Windows.MainWindow.BatteryPage);
        };
        Runtime.Battery.Changed += OnBatteryChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        RefreshBatteryIcons();
    }

    // BatteryService raises Changed on any thread; the tray icons belong to the UI thread.
    private void OnBatteryChanged() => Dispatcher.BeginInvoke(RefreshBatteryIcons);
    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e) => Dispatcher.BeginInvoke(RefreshBatteryIcons);
    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(RefreshBatteryIcons);

    private void RefreshBatteryIcons()
    {
        try
        {
            _batteryIcons?.Update(Runtime.Battery.Visible, TrayBatteryIcons.IsTaskbarDark());
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Battery tray update failed: {ex.Message}");
        }
    }

    private void StopBatteryIcons()
    {
        if (_batteryIcons is null) return;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        Runtime.Battery.Changed -= OnBatteryChanged;
        try { _batteryIcons.Dispose(); }
        catch (Exception ex) { Debug.WriteLine($"Removing battery tray icons failed: {ex.Message}"); }
        _batteryIcons = null;
    }

    /// <summary>Writes the Logitech readings (receivers and headsets) after 5 s to %TEMP%\InputBridge-battery.json (and a log beside it).</summary>
    private static async Task DumpBatteriesAsync()
    {
        var settings = new SettingsStore().Load();
        var pattern = string.IsNullOrWhiteSpace(settings.KeyboardNamePattern) ? "G915|G913" : settings.KeyboardNamePattern;
        var log = new System.Collections.Concurrent.ConcurrentQueue<string>();
        void Log(string message) => log.Enqueue($"{DateTimeOffset.Now:HH:mm:ss.fff} {message}");
        await using var receivers = new LogitechBatterySource(() => new Regex(pattern, RegexOptions.IgnoreCase), Log);
        await using var headsets = new LogitechHeadsetBatterySource(Log);
        await receivers.StartAsync(CancellationToken.None);
        await headsets.StartAsync(CancellationToken.None);
        await Task.Delay(TimeSpan.FromSeconds(5));
        var readings = receivers.Current.Concat(headsets.Current).ToList();

        var json = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };
        var temp = Path.GetTempPath();
        await File.WriteAllTextAsync(Path.Combine(temp, "InputBridge-battery.json"), JsonSerializer.Serialize(readings, json));
        await File.WriteAllLinesAsync(Path.Combine(temp, "InputBridge-battery.log"), log);
    }

    private async Task OnUpdateMenuClickAsync()
    {
        if (Runtime.Updates.State == UpdateState.ReadyToInstall)
        {
            Runtime.Updates.TryInstall();
            return;
        }
        await Runtime.Updates.CheckAsync(userInitiated: true);
        if (Runtime.Updates.State != UpdateState.ReadyToInstall)
        {
            _tray?.ShowBalloonTip(4000, "InputBridge", Runtime.Updates.StatusText, Forms.ToolTipIcon.Info);
        }
    }

    private void RefreshUpdateMenu()
    {
        if (_updateMenuItem is null || _tray is null || _trayIcon is null) return;
        var updates = Runtime.Updates;
        var ready = updates.State == UpdateState.ReadyToInstall;
        if (ready)
        {
            _badgedTrayIcon ??= AppIcons.CreateBadgedIcon(_trayIcon);
            _tray.Icon = _badgedTrayIcon;
            _tray.Text = $"InputBridge — update {updates.Latest?.Version} available";
            _updateMenuItem.Font = new System.Drawing.Font(_updateMenuItem.Font, System.Drawing.FontStyle.Bold);
            _updateMenuItem.ForeColor = System.Drawing.Color.FromArgb(234, 88, 12);
        }
        else
        {
            _tray.Icon = _trayIcon;
            _tray.Text = "InputBridge";
            _updateMenuItem.Font = new System.Drawing.Font(_updateMenuItem.Font, System.Drawing.FontStyle.Regular);
            _updateMenuItem.ForeColor = System.Drawing.SystemColors.ControlText;
        }
        _updateMenuItem.Text = updates.State switch
        {
            UpdateState.ReadyToInstall => $"●  Install update {updates.Latest?.Version} and restart",
            UpdateState.Checking => "Checking for updates…",
            UpdateState.Downloading => "Downloading update…",
            UpdateState.Installing => "Installing update…",
            _ => "Check for updates"
        };
        _updateMenuItem.Enabled = updates.State is not (UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing);
    }

    private void NotifyUpdateReady(UpdateInfo info)
    {
        if (Runtime.Settings.AutoInstallUpdates) return;
        _tray?.ShowBalloonTip(
            10000,
            $"InputBridge {info.Version} is available",
            "Click to review and install. InputBridge restarts after the update.",
            Forms.ToolTipIcon.Info);
    }

    private void ShowMainWindow()
    {
        if (_window is null) return;
        _window.Show();
        _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private async Task ExitAsync()
    {
        if (_tray is not null) _tray.Visible = false;
        StopBatteryIcons();
        await Runtime.StopAsync();
        Shutdown();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_tray is not null) _tray.Visible = false;
        StopBatteryIcons();
        if (Runtime is not null) await Runtime.StopAsync();
        base.OnExit(e);
    }

    private sealed class TrayMenuColors : Forms.ProfessionalColorTable
    {
        private static readonly System.Drawing.Color Hover = System.Drawing.Color.FromArgb(232, 240, 254);
        private static readonly System.Drawing.Color Line = System.Drawing.Color.FromArgb(226, 230, 236);
        public override System.Drawing.Color MenuItemSelected => Hover;
        public override System.Drawing.Color MenuItemSelectedGradientBegin => Hover;
        public override System.Drawing.Color MenuItemSelectedGradientEnd => Hover;
        public override System.Drawing.Color MenuItemBorder => Hover;
        public override System.Drawing.Color MenuBorder => Line;
        public override System.Drawing.Color SeparatorDark => Line;
        public override System.Drawing.Color SeparatorLight => System.Drawing.Color.White;
        public override System.Drawing.Color ToolStripDropDownBackground => System.Drawing.Color.White;
        public override System.Drawing.Color ImageMarginGradientBegin => System.Drawing.Color.White;
        public override System.Drawing.Color ImageMarginGradientMiddle => System.Drawing.Color.White;
        public override System.Drawing.Color ImageMarginGradientEnd => System.Drawing.Color.White;
    }
}
