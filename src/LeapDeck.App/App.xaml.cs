using System.IO;
using System.Windows;
using System.Windows.Threading;
using LeapDeck.App.Overlay;
using LeapDeck.App.Platform;
using LeapDeck.App.Tracking;
using LeapDeck.App.Tray;
using LeapDeck.Core.Hands;

namespace LeapDeck.App;

public partial class App : Application
{
    private const string MutexName = @"Local\LeapDeck";
    private static readonly string LogPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LeapDeck", "leapdeck.log");
    private static readonly string SettingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LeapDeck", "settings.json");

    private Mutex? _instance;
    private AppLog? _log;
    private SettingsStore? _settings;
    private TrayIcon? _tray;
    private MasterVolume? _volume;
    private AppController? _controller;
    private LeapConnection? _connection;
    private int _framePending;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        if (args.Contains("--probe"))
        {
            ConsoleModes.AttachConsole();
            await ConsoleModes.ProbeAsync(OptionValue(args, "--sdk-path"));
        }
        else if (args.Contains("--check-platform"))
        {
            ConsoleModes.AttachConsole();
            await ConsoleModes.CheckPlatformAsync(int.TryParse(OptionValue(args, "--activate"), out var n) ? n : null);
        }
        else if (args.Contains("--demo"))
        {
            ConsoleModes.AttachConsole();
            await DemoMode.RunAsync(OptionValue(args, "--screenshot"));
        }
        else if (await StartTrayAppAsync())
            return;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _connection?.Dispose();
        _controller?.Dispose();
        _tray?.Dispose();
        _settings?.Dispose();
        _volume?.Dispose();
        _log?.Write("exit");
        _log?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Returns false when another copy is already running or startup failed.</summary>
    private async Task<bool> StartTrayAppAsync()
    {
        _instance = new Mutex(true, MutexName, out var firstInstance);
        if (!firstInstance)
            return false;
        _log = new AppLog(LogPath);
        LogUnhandledExceptions(_log);
        _log.Write("start");
        try
        {
            _settings = new SettingsStore(SettingsPath);
            _tray = new TrayIcon(_settings.FilePath, LogPath);
            _tray.ExitRequested += Shutdown;
            await StartTrackingAsync(_log, _settings, _tray);
            return true;
        }
        catch (Exception ex)
        {
            _log.Write($"startup failed: {ex}");
            MessageBox.Show($"LeapDeck could not start and will close. {ex.Message}", "LeapDeck", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private async Task StartTrackingAsync(AppLog log, SettingsStore settings, TrayIcon tray)
    {
        _volume = new MasterVolume();
        _controller = new AppController(settings.Current, _volume, await MediaSession.CreateAsync());
        Wire(log, settings, tray, _controller);
        if (settings.StartupError is { } error)
            ReportInvalidSettings(error);
        _connection = new LeapConnection(settings.Current.LeapSdkPath);
        _connection.StatusChanged += status => Dispatcher.BeginInvoke(() => OnTrackingStatus(status));
        _connection.FrameReceived += OnFrame;
        _connection.Start();
    }

    private void Wire(AppLog log, SettingsStore settings, TrayIcon tray, AppController controller)
    {
        controller.Logged += log.Write;
        controller.ActionFailed += message =>
        {
            log.Write($"error: {message}");
            tray.Notify(message);
        };
        settings.Changed += updated =>
        {
            log.Write("settings reloaded");
            controller.ApplySettings(updated);
        };
        settings.Invalid += ReportInvalidSettings;
        tray.PausedChanged += paused =>
        {
            log.Write(paused ? "paused" : "resumed");
            controller.Paused = paused;
        };
    }

    private void ReportInvalidSettings(string error)
    {
        _log?.Write($"settings invalid: {error}");
        _tray?.Notify($"Settings not applied, keeping the last good ones. {error}");
    }

    private void OnTrackingStatus(TrackingStatus status)
    {
        _log?.Write($"tracking: {status}");
        _tray?.SetConnected(status == TrackingStatus.Connected);
        if (status == TrackingStatus.NotConnected)
            _controller?.OnTrackingLost();
    }

    /// <summary>Polling thread. Drops a frame while the previous one still waits for the UI thread.</summary>
    private void OnFrame(IReadOnlyList<HandFrame> hands)
    {
        if (Interlocked.Exchange(ref _framePending, 1) == 1)
            return;
        Dispatcher.BeginInvoke(() =>
        {
            Volatile.Write(ref _framePending, 0);
            _controller?.OnHands(hands);
        });
    }

    private void LogUnhandledExceptions(AppLog log)
    {
        DispatcherUnhandledException += (_, e) =>
        {
            log.Write($"unhandled: {e.Exception}");
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => log.Write($"unhandled: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            log.Write($"unobserved: {e.Exception}");
            e.SetObserved();
        };
    }

    private static string? OptionValue(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
