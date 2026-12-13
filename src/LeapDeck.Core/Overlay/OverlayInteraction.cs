using LeapDeck.Core.Gestures;

namespace LeapDeck.Core.Overlay;

public abstract record OverlayCommand
{
    private OverlayCommand() { }

    public sealed record PressTile(int Index) : OverlayCommand;
    public sealed record SetVolume(double Level) : OverlayCommand;
    public sealed record SendMedia(MediaCommand Command) : OverlayCommand;
    public sealed record ActivateWindow(int Index) : OverlayCommand;
}

public sealed record OverlayState(PanelPoint Pointer, PanelTarget Hover, bool DraggingVolume)
{
    public static OverlayState Closed { get; } = new(new PanelPoint(0.5, 0.5), new PanelTarget.None(), false);
}

public readonly record struct OverlayStep(OverlayState State, IReadOnlyList<OverlayCommand> Commands);

public static class OverlayInteraction
{
    private static readonly IReadOnlyList<OverlayCommand> NoCommands = [];

    public static OverlayStep Apply(OverlayState state, GestureEvent gestureEvent, PanelLayout layout) =>
        gestureEvent switch
        {
            GestureEvent.Opened e => MovePointer(state, e.Pointer, layout),
            GestureEvent.PointerMoved e => MovePointer(state, e.Pointer, layout),
            GestureEvent.PinchStarted e => StartPinch(state, e.Pointer, layout),
            GestureEvent.PinchEnded => new(state with { DraggingVolume = false }, NoCommands),
            GestureEvent.Closed => new(OverlayState.Closed, NoCommands),
            _ => new(state, NoCommands),
        };

    private static OverlayStep MovePointer(OverlayState state, PanelPoint pointer, PanelLayout layout)
    {
        var next = state with { Pointer = pointer, Hover = layout.HitTest(pointer) };
        return state.DraggingVolume
            ? new(next, [new OverlayCommand.SetVolume(layout.VolumeLevel(pointer))])
            : new(next, NoCommands);
    }

    private static OverlayStep StartPinch(OverlayState state, PanelPoint pointer, PanelLayout layout)
    {
        var target = layout.HitTest(pointer);
        var next = state with { Pointer = pointer, Hover = target };
        return target switch
        {
            PanelTarget.Tile t => new(next, [new OverlayCommand.PressTile(t.Index)]),
            PanelTarget.Media m => new(next, [new OverlayCommand.SendMedia(m.Command)]),
            PanelTarget.Window w => new(next, [new OverlayCommand.ActivateWindow(w.Index)]),
            PanelTarget.Volume => new(next with { DraggingVolume = true },
                                      [new OverlayCommand.SetVolume(layout.VolumeLevel(pointer))]),
            _ => new(next, NoCommands),
        };
    }
}
