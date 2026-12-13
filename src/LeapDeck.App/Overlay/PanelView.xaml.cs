using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using LeapDeck.App.Platform;
using LeapDeck.Core.Overlay;

namespace LeapDeck.App.Overlay;

/// <summary>What the panel shows while it is open.</summary>
public sealed record PanelContent(PanelLayout Layout, IReadOnlyList<string> TileLabels,
                                  IReadOnlyList<WindowInfo> Windows, NowPlaying? Playing, double Volume);

/// <summary>Draws every element from the <see cref="PanelLayout"/> rects, so drawing and hit-testing agree.</summary>
public partial class PanelView : UserControl
{
    public const double PanelWidth = 900, PanelHeight = 460;

    private const double CellInset = 4, PointerSize = 30;
    private static readonly Color AccentColor = Color.FromRgb(0x6E, 0xA8, 0xFE);
    private static readonly Color HoverColor = Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF);
    private static readonly Color CellColor = Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF);
    private static readonly Brush CellBrush = Frozen(CellColor);
    private static readonly Brush HoverBrush = Frozen(HoverColor);
    private static readonly Brush AccentBrush = Frozen(AccentColor);
    private static readonly Brush SecondaryText = Frozen(Color.FromRgb(0x9A, 0xA4, 0xB2));
    private static readonly Dictionary<MediaCommand, string> MediaGlyphs = new()
    {
        [MediaCommand.Previous] = "⏮", [MediaCommand.PlayPause] = "⏯", [MediaCommand.Next] = "⏭",
    };

    private readonly Dictionary<PanelTarget, Border> _targets = [];
    private readonly Ellipse _pointer = new()
    {
        Width = PointerSize, Height = PointerSize, StrokeThickness = 2.5,
        Stroke = Brushes.White, Fill = Frozen(Color.FromArgb(0x40, 0x6E, 0xA8, 0xFE)),
    };
    private TextBlock _title = new(), _artist = new(), _volumeLabel = new();
    private Border _volumeFill = new();
    private PanelLayout _layout = PanelLayout.Create(0, 0);
    private PanelTarget _hover = new PanelTarget.None();

    public PanelView() => InitializeComponent();

    public void Load(PanelContent content)
    {
        Surface.Children.Clear();
        _targets.Clear();
        _layout = content.Layout;
        _hover = new PanelTarget.None();
        AddMedia(content.Playing);
        AddVolume(content.Volume);
        AddTiles(content.TileLabels);
        AddWindows(content.Windows);
        Surface.Children.Add(_pointer);
    }

    public void ShowState(OverlayState state)
    {
        Canvas.SetLeft(_pointer, state.Pointer.X * PanelWidth - PointerSize / 2);
        Canvas.SetTop(_pointer, state.Pointer.Y * PanelHeight - PointerSize / 2);
        if (state.Hover == _hover)
            return;
        SetHighlight(_hover, false);
        SetHighlight(state.Hover, true);
        _hover = state.Hover;
    }

    public void SetNowPlaying(NowPlaying? playing)
    {
        _title.Text = playing?.Title ?? "Nothing playing";
        _artist.Text = playing?.Artist ?? "";
    }

    public void SetVolume(double level)
    {
        var clamped = Math.Clamp(level, 0, 1);
        _volumeFill.Width = clamped * _layout.VolumeTrack.Width * PanelWidth;
        _volumeLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Volume  {clamped * 100:F0}%");
    }

    /// <summary>A brief accent flash on a pressed tile.</summary>
    public void Flash(int tileIndex)
    {
        if (!_targets.TryGetValue(new PanelTarget.Tile(tileIndex), out var cell))
            return;
        var end = _hover == new PanelTarget.Tile(tileIndex) ? HoverColor : CellColor;
        var brush = new SolidColorBrush(AccentColor);
        cell.Background = brush;
        brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(AccentColor, end, TimeSpan.FromMilliseconds(350)));
    }

    private void SetHighlight(PanelTarget target, bool on)
    {
        if (!_targets.TryGetValue(target, out var cell))
            return;
        cell.Background = on ? HoverBrush : CellBrush;
        cell.BorderBrush = on ? AccentBrush : Brushes.Transparent;
    }

    private void AddMedia(NowPlaying? playing)
    {
        _title = new TextBlock { FontSize = 16, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        _artist = new TextBlock { Foreground = SecondaryText, TextTrimming = TextTrimming.CharacterEllipsis };
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) };
        info.Children.Add(_title);
        info.Children.Add(_artist);
        Place(new Border { Child = info }, _layout.MediaInfo, 0);
        SetNowPlaying(playing);
        foreach (var (command, rect) in _layout.MediaButtons)
            AddTarget(new PanelTarget.Media(command), rect, 0, Centred(MediaGlyphs[command], 22));
    }

    private void AddVolume(double level)
    {
        var track = _layout.VolumeTrack;
        _volumeLabel = new TextBlock { FontSize = 13, Foreground = SecondaryText };
        _volumeFill = new Border { Background = AccentBrush, CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Left };
        Place(_volumeLabel, track with { Y = track.Y - 0.05, Height = 0.05 }, 0);
        var bar = AddTarget(new PanelTarget.Volume(), track, 0, _volumeFill);
        bar.CornerRadius = new CornerRadius(7);
        bar.Background = CellBrush;
        SetVolume(level);
    }

    private void AddTiles(IReadOnlyList<string> labels)
    {
        for (var i = 0; i < _layout.Tiles.Count; i++)
        {
            var label = Centred(labels[i], 15);
            label.FontWeight = FontWeights.SemiBold;
            AddTarget(new PanelTarget.Tile(i), _layout.Tiles[i], CellInset, label);
        }
    }

    private void AddWindows(IReadOnlyList<WindowInfo> windows)
    {
        for (var i = 0; i < _layout.Windows.Count; i++)
            AddTarget(new PanelTarget.Window(i), _layout.Windows[i], CellInset, WindowEntry(windows[i]));
    }

    private static StackPanel WindowEntry(WindowInfo window)
    {
        var entry = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
        entry.Children.Add(WindowIcon(window));
        entry.Children.Add(new TextBlock
        {
            Text = window.Title, FontSize = 12, Margin = new Thickness(0, 6, 0, 0), MaxHeight = 34,
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
        });
        return entry;
    }

    /// <summary>The window's icon, or its first letter on a rounded square when it has none.</summary>
    private static FrameworkElement WindowIcon(WindowInfo window)
    {
        if (window.Icon is { } icon)
            return new Image { Source = icon, Width = 32, Height = 32 };
        var letter = window.Title.Length > 0 ? window.Title[..1].ToUpperInvariant() : "?";
        return new Border
        {
            Width = 32, Height = 32, CornerRadius = new CornerRadius(8), Background = Frozen(Color.FromArgb(0x55, 0x6E, 0xA8, 0xFE)),
            Child = Centred(letter, 16),
        };
    }

    private Border AddTarget(PanelTarget target, PanelRect rect, double inset, UIElement child)
    {
        var cell = new Border
        {
            Background = CellBrush, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(12), Child = child,
        };
        Place(cell, rect, inset);
        _targets[target] = cell;
        return cell;
    }

    private void Place(FrameworkElement element, PanelRect rect, double inset)
    {
        Canvas.SetLeft(element, rect.X * PanelWidth + inset);
        Canvas.SetTop(element, rect.Y * PanelHeight + inset);
        element.Width = Math.Max(0, rect.Width * PanelWidth - 2 * inset);
        element.Height = Math.Max(0, rect.Height * PanelHeight - 2 * inset);
        Surface.Children.Add(element);
    }

    private static TextBlock Centred(string text, double size) => new()
    {
        Text = text, FontSize = size, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(8, 0, 8, 0),
    };

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
