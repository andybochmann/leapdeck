using LeapDeck.Core.Gestures;
using LeapDeck.Core.Overlay;

namespace LeapDeck.Core.Tests;

public class PanelLayoutTests
{
    private const double Tolerance = 1e-9;

    private static PanelPoint CentreOf(PanelRect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    private static IEnumerable<(PanelRect Rect, PanelTarget Target)> Targets(PanelLayout layout) =>
        layout.MediaButtons.Select(b => (b.Value, (PanelTarget)new PanelTarget.Media(b.Key)))
            .Append((layout.VolumeHitArea, new PanelTarget.Volume()))
            .Concat(layout.Tiles.Select((r, i) => (r, (PanelTarget)new PanelTarget.Tile(i))))
            .Concat(layout.Windows.Select((r, i) => (r, (PanelTarget)new PanelTarget.Window(i))));

    private static bool Overlap(PanelRect a, PanelRect b) =>
        a.X < b.X + b.Width - Tolerance && b.X < a.X + a.Width - Tolerance
        && a.Y < b.Y + b.Height - Tolerance && b.Y < a.Y + a.Height - Tolerance;

    [Fact]
    public void Layout_HandlesZeroToEightItems()
    {
        for (var tiles = 0; tiles <= 8; tiles++)
        for (var windows = 0; windows <= 8; windows++)
        {
            var layout = PanelLayout.Create(tiles, windows);
            Assert.Equal(tiles, layout.Tiles.Count);
            Assert.Equal(windows, layout.Windows.Count);
        }
    }

    [Fact]
    public void Layout_ClampsAboveMaximum()
    {
        var layout = PanelLayout.Create(12, 20);
        Assert.Equal(8, layout.Tiles.Count);
        Assert.Equal(8, layout.Windows.Count);
    }

    [Fact]
    public void Rects_DoNotOverlap_AndStayInside()
    {
        var layout = PanelLayout.Create(8, 8);
        var rects = Targets(layout).Select(t => t.Rect).Append(layout.MediaInfo).ToList();
        foreach (var r in rects.Append(layout.VolumeTrack))
        {
            Assert.InRange(r.X, 0, 1);
            Assert.InRange(r.Y, 0, 1);
            Assert.InRange(r.X + r.Width, 0, 1 + Tolerance);
            Assert.InRange(r.Y + r.Height, 0, 1 + Tolerance);
        }
        for (var i = 0; i < rects.Count; i++)
        for (var j = i + 1; j < rects.Count; j++)
            Assert.False(Overlap(rects[i], rects[j]), $"{rects[i]} overlaps {rects[j]}");
        Assert.True(layout.VolumeHitArea.Contains(CentreOf(layout.VolumeTrack)));
        Assert.True(layout.VolumeHitArea.Height > layout.VolumeTrack.Height);
    }

    [Fact]
    public void Centre_IsInTilesBand()
    {
        var layout = PanelLayout.Create(8, 8);
        Assert.IsType<PanelTarget.Tile>(layout.HitTest(new PanelPoint(0.5, 0.5)));
    }

    [Fact]
    public void HitTest_FindsEachTarget()
    {
        var layout = PanelLayout.Create(8, 8);
        foreach (var (rect, target) in Targets(layout))
            Assert.Equal(target, layout.HitTest(CentreOf(rect)));
    }

    [Fact]
    public void HitTest_GapIsNone()
    {
        var layout = PanelLayout.Create(8, 8);
        var belowTiles = layout.Tiles[^1].Y + layout.Tiles[^1].Height;
        var gap = new PanelPoint(0.5, (belowTiles + layout.Windows[0].Y) / 2);
        Assert.Equal(new PanelTarget.None(), layout.HitTest(gap));
        Assert.Equal(new PanelTarget.None(), layout.HitTest(CentreOf(layout.MediaInfo)));
        Assert.Equal(new PanelTarget.None(), PanelLayout.Create(1, 0).HitTest(CentreOf(layout.Tiles[7])));
    }

    [Fact]
    public void VolumeLevel_IsClampedAndLinear()
    {
        var layout = PanelLayout.Create(8, 8);
        var track = layout.VolumeTrack;
        var y = CentreOf(track).Y;
        Assert.Equal(0, layout.VolumeLevel(new PanelPoint(0, y)));
        Assert.Equal(1, layout.VolumeLevel(new PanelPoint(1, y)));
        Assert.Equal(0.5, layout.VolumeLevel(CentreOf(track)), 0.01);
    }
}
