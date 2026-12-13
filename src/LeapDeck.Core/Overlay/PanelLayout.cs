using LeapDeck.Core.Gestures;

namespace LeapDeck.Core.Overlay;

/// <summary>In panel units, 0..1 on each axis. Contains the left and top edges, not the right and bottom.</summary>
public readonly record struct PanelRect(double X, double Y, double Width, double Height)
{
    public bool Contains(PanelPoint p) => p.X >= X && p.X < X + Width && p.Y >= Y && p.Y < Y + Height;
}

public enum MediaCommand { Previous, PlayPause, Next }

public abstract record PanelTarget
{
    private PanelTarget() { }

    public sealed record None : PanelTarget;
    public sealed record Tile(int Index) : PanelTarget;
    public sealed record Volume : PanelTarget;
    public sealed record Media(MediaCommand Command) : PanelTarget;
    public sealed record Window(int Index) : PanelTarget;
}

/// <summary>
/// Three bands: media and volume on top, a 4 by 2 tile grid, one row of windows.
/// Tile and window cells touch so the panel centre always falls on a tile; the view draws them inset.
/// </summary>
public sealed record PanelLayout
{
    public const int MaxTiles = 8, MaxWindows = 8;

    private const double Margin = 0.02;
    private const double ContentWidth = 1 - 2 * Margin;
    private const int TileColumns = 4;
    private const double TilesTop = 0.32, TileHeight = 0.20, TileRowGap = 0.02;
    private const double WindowsTop = 0.78, WindowHeight = 0.20;
    private const double MediaTop = 0.02, MediaHeight = 0.14, MediaButtonWidth = 0.11, MediaButtonGap = 0.015;

    private static readonly MediaCommand[] MediaOrder = [MediaCommand.Previous, MediaCommand.PlayPause, MediaCommand.Next];

    public PanelRect MediaInfo { get; } = new(Margin, MediaTop, 0.56, MediaHeight);
    public IReadOnlyDictionary<MediaCommand, PanelRect> MediaButtons { get; } = CreateMediaButtons();
    /// <summary>The visible bar.</summary>
    public PanelRect VolumeTrack { get; } = new(Margin, 0.215, ContentWidth, 0.03);
    /// <summary>Taller than the bar, so it is easier to grab.</summary>
    public PanelRect VolumeHitArea { get; } = new(Margin, 0.18, ContentWidth, 0.10);
    public IReadOnlyList<PanelRect> Tiles { get; }
    public IReadOnlyList<PanelRect> Windows { get; }

    private PanelLayout(IReadOnlyList<PanelRect> tiles, IReadOnlyList<PanelRect> windows)
    {
        Tiles = tiles;
        Windows = windows;
    }

    public static PanelLayout Create(int tileCount, int windowCount) =>
        new(CreateTiles(Math.Clamp(tileCount, 0, MaxTiles)), CreateWindows(Math.Clamp(windowCount, 0, MaxWindows)));

    public PanelTarget HitTest(PanelPoint p)
    {
        foreach (var (command, rect) in MediaButtons)
            if (rect.Contains(p))
                return new PanelTarget.Media(command);
        if (VolumeHitArea.Contains(p))
            return new PanelTarget.Volume();
        var tile = IndexOf(Tiles, p);
        if (tile >= 0)
            return new PanelTarget.Tile(tile);
        var window = IndexOf(Windows, p);
        return window >= 0 ? new PanelTarget.Window(window) : new PanelTarget.None();
    }

    /// <summary>0..1 along <see cref="VolumeTrack"/>, clamped.</summary>
    public double VolumeLevel(PanelPoint p) => Math.Clamp((p.X - VolumeTrack.X) / VolumeTrack.Width, 0, 1);

    private static int IndexOf(IReadOnlyList<PanelRect> rects, PanelPoint p)
    {
        for (var i = 0; i < rects.Count; i++)
            if (rects[i].Contains(p))
                return i;
        return -1;
    }

    private static Dictionary<MediaCommand, PanelRect> CreateMediaButtons()
    {
        var right = 1 - Margin;
        var first = right - MediaOrder.Length * MediaButtonWidth - (MediaOrder.Length - 1) * MediaButtonGap;
        return MediaOrder
            .Select((command, i) => (command, rect: new PanelRect(first + i * (MediaButtonWidth + MediaButtonGap), MediaTop, MediaButtonWidth, MediaHeight)))
            .ToDictionary(b => b.command, b => b.rect);
    }

    private static PanelRect[] CreateTiles(int count)
    {
        const double width = ContentWidth / TileColumns;
        return [.. Enumerable.Range(0, count).Select(i => new PanelRect(
            Margin + i % TileColumns * width,
            TilesTop + i / TileColumns * (TileHeight + TileRowGap),
            width,
            TileHeight))];
    }

    private static PanelRect[] CreateWindows(int count)
    {
        const double width = ContentWidth / MaxWindows;
        return [.. Enumerable.Range(0, count).Select(i => new PanelRect(Margin + i * width, WindowsTop, width, WindowHeight))];
    }
}
