using LeapDeck.Core.Gestures;
using LeapDeck.Core.Overlay;

namespace LeapDeck.Core.Tests;

public class OverlayInteractionTests
{
    private static readonly PanelLayout Layout = PanelLayout.Create(8, 8);

    private static PanelPoint CentreOf(PanelRect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    private static readonly PanelPoint Gap = new(0.5, (Layout.Tiles[^1].Y + Layout.Tiles[^1].Height + Layout.Windows[0].Y) / 2);

    private static OverlayStep Apply(OverlayState state, GestureEvent e) => OverlayInteraction.Apply(state, e, Layout);

    private static OverlayStep PinchAt(PanelPoint p) =>
        Apply(Apply(OverlayState.Closed, new GestureEvent.Opened(p)).State, new GestureEvent.PinchStarted(p));

    [Fact]
    public void PointerMoved_UpdatesHover()
    {
        var tile = CentreOf(Layout.Tiles[2]);
        var step = Apply(OverlayState.Closed, new GestureEvent.PointerMoved(tile));
        Assert.Equal(tile, step.State.Pointer);
        Assert.Equal(new PanelTarget.Tile(2), step.State.Hover);
        Assert.Empty(step.Commands);
    }

    [Fact]
    public void PinchOnTile_EmitsPressTile()
    {
        var step = PinchAt(CentreOf(Layout.Tiles[5]));
        Assert.Equal([new OverlayCommand.PressTile(5)], step.Commands);
    }

    [Fact]
    public void PinchOnMediaButton_EmitsSendMedia()
    {
        var step = PinchAt(CentreOf(Layout.MediaButtons[MediaCommand.Next]));
        Assert.Equal([new OverlayCommand.SendMedia(MediaCommand.Next)], step.Commands);
    }

    [Fact]
    public void PinchOnWindow_EmitsActivateWindow()
    {
        var step = PinchAt(CentreOf(Layout.Windows[3]));
        Assert.Equal([new OverlayCommand.ActivateWindow(3)], step.Commands);
    }

    [Fact]
    public void PinchOnVolume_DragsAndSetsVolume()
    {
        var track = Layout.VolumeTrack;
        var y = CentreOf(track).Y;
        var pinched = PinchAt(CentreOf(track));
        Assert.Equal([new OverlayCommand.SetVolume(0.5)], pinched.Commands.Select(Round));
        Assert.True(pinched.State.DraggingVolume);

        var moved = Apply(pinched.State, new GestureEvent.PointerMoved(new PanelPoint(track.X + track.Width * 0.75, y)));
        Assert.Equal([new OverlayCommand.SetVolume(0.75)], moved.Commands.Select(Round));

        var released = Apply(moved.State, new GestureEvent.PinchEnded());
        Assert.False(released.State.DraggingVolume);
        Assert.Empty(released.Commands);

        var after = Apply(released.State, new GestureEvent.PointerMoved(new PanelPoint(track.X, y)));
        Assert.Empty(after.Commands);
    }

    [Fact]
    public void DragContinues_WhenPointerLeavesVolumeBand()
    {
        var dragging = PinchAt(CentreOf(Layout.VolumeTrack)).State;
        var step = Apply(dragging, new GestureEvent.PointerMoved(CentreOf(Layout.Tiles[0])));
        var command = Assert.Single(step.Commands);
        Assert.IsType<OverlayCommand.SetVolume>(command);
    }

    [Fact]
    public void PinchOnGap_EmitsNothing()
    {
        var step = PinchAt(Gap);
        Assert.Empty(step.Commands);
        Assert.False(step.State.DraggingVolume);
    }

    [Fact]
    public void Closed_ResetsState()
    {
        var dragging = PinchAt(CentreOf(Layout.VolumeTrack)).State;
        var step = Apply(dragging, new GestureEvent.Closed());
        Assert.Equal(OverlayState.Closed, step.State);
        Assert.Empty(step.Commands);
    }

    private static OverlayCommand Round(OverlayCommand command) =>
        command is OverlayCommand.SetVolume v ? new OverlayCommand.SetVolume(Math.Round(v.Level, 6)) : command;
}
