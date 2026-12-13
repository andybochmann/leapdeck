using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LeapDeck.App.Platform;

namespace LeapDeck.App.Tray;

/// <summary>The notification area icon, its menu and its notifications. Runs on the UI thread.</summary>
public sealed class TrayIcon : IDisposable
{
    private const int MaxNotificationLength = 250;
    private static readonly Icon TrackingIcon = DotIcon(Color.FromArgb(0x4C, 0xC3, 0x8A));
    private static readonly Icon PausedIcon = DotIcon(Color.FromArgb(0x9A, 0xA4, 0xB2));
    private static readonly Icon NotConnectedIcon = DotIcon(Color.FromArgb(0xE5, 0xA8, 0x4B));

    private readonly NotifyIcon _icon = new();
    private readonly ToolStripMenuItem _pause = new("Pause");
    private readonly ToolStripMenuItem _autostart = new("Start with Windows");
    private bool _paused, _connected;

    public TrayIcon(string settingsPath, string logPath)
    {
        _pause.Click += (_, _) => TogglePause();
        _autostart.Click += (_, _) => ToggleAutostart();
        var menu = new ContextMenuStrip();
        menu.Items.Add(_pause);
        menu.Items.Add("Edit settings", null, (_, _) => Open(settingsPath));
        menu.Items.Add(_autostart);
        menu.Items.Add("Open log", null, (_, _) => Open(logPath));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke());
        menu.Opening += (_, _) => _autostart.Checked = Autostart.IsEnabled();
        _icon.ContextMenuStrip = menu;
        ShowStatus();
        _icon.Visible = true;
    }

    public event Action<bool>? PausedChanged;
    public event Action? ExitRequested;

    public void SetConnected(bool connected)
    {
        _connected = connected;
        ShowStatus();
    }

    public void Notify(string text) =>
        _icon.ShowBalloonTip(0, "LeapDeck", text.Length > MaxNotificationLength ? text[..MaxNotificationLength] + "..." : text, ToolTipIcon.Warning);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
    }

    private void TogglePause()
    {
        _paused = !_paused;
        _pause.Text = _paused ? "Resume" : "Pause";
        ShowStatus();
        PausedChanged?.Invoke(_paused);
    }

    private static void ToggleAutostart() => Autostart.Set(!Autostart.IsEnabled());

    private void Open(string path)
    {
        if (Launcher.Start(path, null) is { } error)
            Notify(error);
    }

    private void ShowStatus()
    {
        (_icon.Icon, _icon.Text) = (_paused, _connected) switch
        {
            (true, _) => (PausedIcon, "LeapDeck: Paused"),
            (false, true) => (TrackingIcon, "LeapDeck: Tracking"),
            _ => (NotConnectedIcon, "LeapDeck: Not connected"),
        };
    }

    /// <summary>A filled circle. The three icons live for the whole process, so their handles are never freed.</summary>
    private static Icon DotIcon(Color color)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var fill = new SolidBrush(color);
            using var ring = new Pen(Color.FromArgb(0x15, 0x19, 0x22), 3);
            graphics.FillEllipse(fill, 3, 3, 26, 26);
            graphics.DrawEllipse(ring, 3, 3, 26, 26);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }
}
