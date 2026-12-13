using System.IO;
using System.Windows.Threading;
using LeapDeck.Core.Settings;

namespace LeapDeck.App;

/// <summary>Loads the settings file, writes the default when it is missing, and reloads it on change.
/// An invalid file keeps the last good settings. Create it on the UI thread; its events are raised there.</summary>
public sealed class SettingsStore : IDisposable
{
    private const string UnreadableError = "The settings file could not be read.";
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(300);

    private readonly FileSystemWatcher _watcher;
    private readonly DispatcherTimer _reload;
    private bool _retried;

    public SettingsStore(string filePath)
    {
        FilePath = filePath;
        var folder = Path.GetDirectoryName(filePath)!;
        Directory.CreateDirectory(folder);
        if (!File.Exists(filePath))
            File.WriteAllText(filePath, DefaultSettings.Json);
        var result = Read() ?? new SettingsResult.Invalid(UnreadableError);
        Current = result is SettingsResult.Ok ok ? ok.Settings : BuiltInDefaults();
        StartupError = (result as SettingsResult.Invalid)?.Error;
        _reload = new DispatcherTimer(Debounce, DispatcherPriority.Normal, OnReload, Dispatcher.CurrentDispatcher);
        _reload.Stop();
        _watcher = new FileSystemWatcher(folder, Path.GetFileName(filePath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
        };
        _watcher.Changed += OnFileEvent;
        _watcher.Created += OnFileEvent;
        _watcher.Renamed += OnFileEvent;
        _watcher.EnableRaisingEvents = true;
    }

    public AppSettings Current { get; private set; }
    /// <summary>Why the file could not be used at start; <see cref="Current"/> then holds the built-in defaults.</summary>
    public string? StartupError { get; }
    public string FilePath { get; }

    /// <summary>Raised on the UI thread.</summary>
    public event Action<AppSettings>? Changed;
    /// <summary>Error text, raised on the UI thread.</summary>
    public event Action<string>? Invalid;

    public void Dispose()
    {
        _watcher.Dispose();
        _reload.Stop();
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e) => _reload.Dispatcher.BeginInvoke(() =>
    {
        _reload.Stop();
        _reload.Start();
    });

    /// <summary>Debounced. A file that cannot be read, for example while an editor holds it, gets one retry.</summary>
    private void OnReload(object? sender, EventArgs e)
    {
        _reload.Stop();
        var result = Read();
        if (result is null && !_retried)
        {
            _retried = true;
            _reload.Start();
            return;
        }
        _retried = false;
        if (result is SettingsResult.Ok ok)
        {
            Current = ok.Settings;
            Changed?.Invoke(ok.Settings);
            return;
        }
        Invalid?.Invoke((result as SettingsResult.Invalid)?.Error ?? UnreadableError);
    }

    /// <summary>Null when the file cannot be read.</summary>
    private SettingsResult? Read()
    {
        try
        {
            return SettingsParser.Parse(File.ReadAllText(FilePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static AppSettings BuiltInDefaults() =>
        ((SettingsResult.Ok)SettingsParser.Parse(DefaultSettings.Json)).Settings;
}
