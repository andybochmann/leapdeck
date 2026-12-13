using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LeapDeck.App.Platform;
using LeapDeck.Core.Gestures;
using LeapDeck.Core.Overlay;
using LeapDeck.Core.Settings;

namespace LeapDeck.App.Overlay;

/// <summary>--demo: shows the overlay with built-in sample data and moves the pointer along a script.
/// It never reads the desktop's windows or media and never sends a command.</summary>
internal static class DemoMode
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(16);
    private const double ScreenshotScale = 2;

    private static readonly string[] SampleWindowTitles =
        ["Editor - notes.md", "Browser - Start page", "Terminal", "Mail - Inbox", "Files - Documents"];

    public static async Task RunAsync(string? screenshotPath)
    {
        var before = ForegroundApp.Current().Handle;
        var content = SampleContent();
        var window = new OverlayWindow();
        window.View.Load(content);
        var hoverTile = Centre(content.Layout.Tiles[1]);
        window.View.ShowState(OverlayInteraction.Apply(OverlayState.Closed, new GestureEvent.Opened(hoverTile), content.Layout).State);
        window.ShowAtBottomCentre();
        if (screenshotPath is not null)
            await SaveScreenshotAsync(window.View, screenshotPath);
        await FollowPathAsync(window, content.Layout);
        window.Close();
        Console.WriteLine($"focus kept: {ForegroundApp.Current().Handle == before}");
    }

    private static PanelContent SampleContent()
    {
        var tiles = ((SettingsResult.Ok)SettingsParser.Parse(DefaultSettings.Json)).Settings.TilesFor(null);
        var windows = SampleWindowTitles.Select(title => new WindowInfo(0, title, null)).ToList();
        var layout = PanelLayout.Create(tiles.Count, windows.Count);
        return new PanelContent(layout, [.. tiles.Select(t => t.Label)], windows, new NowPlaying("Quiet Morning", "Sample Artist"), 0.42);
    }

    /// <summary>Over a tile, along the volume track, over a window, back to the centre.
    /// Halfway it hides and shows the window again, as the app does on every open.</summary>
    private static async Task FollowPathAsync(OverlayWindow window, PanelLayout layout)
    {
        PanelPoint[] path =
        [
            new(0.5, 0.5), Centre(layout.Tiles[1]), Centre(layout.VolumeTrack) with { X = 0.25 },
            Centre(layout.VolumeTrack) with { X = 0.75 }, Centre(layout.Windows[2]), new(0.5, 0.5),
        ];
        var state = OverlayState.Closed;
        var reshown = false;
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < Duration)
        {
            var progress = clock.Elapsed / Duration;
            state = OverlayInteraction.Apply(state, new GestureEvent.PointerMoved(PointOnPath(path, progress)), layout).State;
            window.View.ShowState(state);
            if (!reshown && progress > 0.5)
            {
                window.Hide();
                window.ShowAtBottomCentre();
                reshown = true;
            }
            await Task.Delay(FrameInterval);
        }
    }

    private static PanelPoint PointOnPath(PanelPoint[] path, double progress)
    {
        var position = Math.Clamp(progress, 0, 1) * (path.Length - 1);
        var index = Math.Min((int)position, path.Length - 2);
        var fraction = position - index;
        var (from, to) = (path[index], path[index + 1]);
        return new(from.X + (to.X - from.X) * fraction, from.Y + (to.Y - from.Y) * fraction);
    }

    private static PanelPoint Centre(PanelRect rect) => new(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);

    /// <summary>Renders the panel visual itself, not the screen.</summary>
    private static async Task SaveScreenshotAsync(PanelView view, string path)
    {
        await view.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        var bitmap = new RenderTargetBitmap((int)(PanelView.PanelWidth * ScreenshotScale), (int)(PanelView.PanelHeight * ScreenshotScale),
                                            96 * ScreenshotScale, 96 * ScreenshotScale, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        using var file = File.Create(fullPath);
        encoder.Save(file);
        Console.WriteLine($"screenshot: {path}");
    }
}
