namespace LeapDeck.Core.Gestures;

/// <summary>0..1 on each axis. X grows to the right, Y grows downward.</summary>
public readonly record struct PanelPoint(double X, double Y);

public abstract record GestureEvent
{
    private GestureEvent() { }

    public sealed record Opened(PanelPoint Pointer) : GestureEvent;
    public sealed record PointerMoved(PanelPoint Pointer) : GestureEvent;
    public sealed record PinchStarted(PanelPoint Pointer) : GestureEvent;
    public sealed record PinchEnded : GestureEvent;
    public sealed record Closed : GestureEvent;

    /// <summary>Positive when the fist moved up.</summary>
    public sealed record Scrolled(double DeltaMm) : GestureEvent;
}
