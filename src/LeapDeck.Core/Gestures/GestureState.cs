using LeapDeck.Core.Hands;

namespace LeapDeck.Core.Gestures;

public abstract record GestureState
{
    private GestureState() { }

    /// <param name="FistLatched">The fist that closed the overlay must relax before it can scroll.</param>
    public sealed record Idle(TimeSpan? StillSince, TimeSpan CooldownUntil, bool FistLatched) : GestureState;

    public sealed record Scrolling(float LastYMm, TimeSpan CooldownUntil) : GestureState;

    /// <param name="Origin">Palm position where the overlay opened; it maps to the panel centre.</param>
    public sealed record Open(Vec3 Origin, PanelPoint Pointer, TimeSpan? LostSince, TimeSpan? PinchSince)
        : GestureState;

    public sealed record Pinching(Vec3 Origin, PanelPoint Pointer, TimeSpan? LostSince) : GestureState;
}
