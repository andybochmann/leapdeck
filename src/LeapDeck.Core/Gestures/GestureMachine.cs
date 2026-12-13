using System.Diagnostics;
using LeapDeck.Core.Hands;
using static LeapDeck.Core.Gestures.GestureEvent;
using static LeapDeck.Core.Gestures.GestureState;

namespace LeapDeck.Core.Gestures;

public readonly record struct GestureStep(GestureState State, IReadOnlyList<GestureEvent> Events);

public static class GestureMachine
{
    private const double RelaxedMaxGrab = 0.5;
    private const double OpenPalmMaxGrab = 0.3;
    private const double OpenPalmMaxPinch = 0.4;
    private const double PalmDownMaxNormalY = -0.6;
    private static readonly PanelPoint Centre = new(0.5, 0.5);
    private static readonly IReadOnlyList<GestureEvent> NoEvents = [];

    public static GestureState Initial { get; } = new Idle(null, TimeSpan.Zero, false);

    public static GestureStep Step(GestureState state, IReadOnlyList<HandFrame> hands,
                                   TimeSpan now, GestureSettings settings)
    {
        var hand = hands.FirstOrDefault(h => IsInZone(h.Palm, settings));
        return state switch
        {
            Idle idle => StepIdle(idle, hand, now, settings),
            Scrolling scrolling => StepScrolling(scrolling, hand, now, settings),
            Open open => StepOpen(open, hand, now, settings),
            Pinching pinching => StepPinching(pinching, hand, now, settings),
            _ => throw new UnreachableException(),
        };
    }

    /// <summary>App command: close the overlay if it is open. Starts the reopen cooldown.</summary>
    public static GestureStep Close(GestureState state, TimeSpan now, GestureSettings settings) =>
        state is Open or Pinching ? CloseOverlay(now, settings, byFist: false) : new(state, NoEvents);

    private static GestureStep StepIdle(Idle idle, HandFrame? hand, TimeSpan now, GestureSettings s)
    {
        if (hand is null)
            return new(idle with { StillSince = null }, NoEvents);
        var latched = idle.FistLatched && hand.Grab >= RelaxedMaxGrab;
        if (IsFist(hand, s) && !latched)
            return new(new Scrolling(hand.Palm.Y, idle.CooldownUntil), NoEvents);
        if (!IsOpenPalm(hand, s) || now < idle.CooldownUntil)
            return new(idle with { StillSince = null, FistLatched = latched }, NoEvents);
        var since = idle.StillSince ?? now;
        if (now - since < Seconds(s.HoldToOpenSeconds))
            return new(idle with { StillSince = since, FistLatched = latched }, NoEvents);
        return new(new Open(hand.Palm, Centre, null, null), [new Opened(Centre)]);
    }

    private static GestureStep StepScrolling(Scrolling scrolling, HandFrame? hand, TimeSpan now, GestureSettings s)
    {
        var idle = new Idle(null, scrolling.CooldownUntil, false);
        if (hand is null)
            return new(idle, NoEvents);
        if (!IsFist(hand, s))
            return StepIdle(idle, hand, now, s);
        var next = scrolling with { LastYMm = hand.Palm.Y };
        var moved = hand.Palm.Y - scrolling.LastYMm;
        return moved == 0 || !s.ScrollEnabled ? new(next, NoEvents) : new(next, [new Scrolled(moved)]);
    }

    private static GestureStep StepOpen(Open open, HandFrame? hand, TimeSpan now, GestureSettings s)
    {
        if (hand is null)
            return WhileHandMissing(open.LostSince, now, s, since => open with { LostSince = since });
        if (IsFist(hand, s))
            return CloseOverlay(now, s, byFist: true);
        var pointer = MovePointer(open.Pointer, open.Origin, hand, s);
        var moved = new PointerMoved(pointer);
        var tracking = open with { Pointer = pointer, LostSince = null, PinchSince = null };
        if (!WantsPinch(hand, s))
            return new(tracking, [moved]);
        var since = open.PinchSince ?? now;
        if (now - since < Seconds(s.PinchConfirmSeconds))
            return new(tracking with { PinchSince = since }, [moved]);
        return new(new Pinching(open.Origin, pointer, null), [moved, new PinchStarted(pointer)]);
    }

    private static GestureStep StepPinching(Pinching pinching, HandFrame? hand, TimeSpan now, GestureSettings s)
    {
        if (hand is null)
            return WhileHandMissing(pinching.LostSince, now, s, since => pinching with { LostSince = since });
        if (IsFist(hand, s))
            return CloseOverlay(now, s, byFist: true);
        var pointer = MovePointer(pinching.Pointer, pinching.Origin, hand, s);
        var moved = new PointerMoved(pointer);
        if (hand.Pinch >= s.PinchOff)
            return new(pinching with { Pointer = pointer, LostSince = null }, [moved]);
        return new(new Open(pinching.Origin, pointer, null, null), [moved, new PinchEnded()]);
    }

    private static GestureStep WhileHandMissing(TimeSpan? lostSince, TimeSpan now, GestureSettings s,
                                                Func<TimeSpan, GestureState> waiting)
    {
        var since = lostSince ?? now;
        return now - since > Seconds(s.HandLostSeconds)
            ? CloseOverlay(now, s, byFist: false)
            : new(waiting(since), NoEvents);
    }

    private static GestureStep CloseOverlay(TimeSpan now, GestureSettings s, bool byFist) =>
        new(new Idle(null, now + Seconds(s.ReopenCooldownSeconds), byFist), [new Closed()]);

    private static PanelPoint MovePointer(PanelPoint current, Vec3 origin, HandFrame hand, GestureSettings s)
    {
        var targetX = Clamp01(0.5 + (hand.Palm.X - origin.X) / (2 * s.ReachXMm));
        var targetY = 1 - Clamp01(0.5 + (hand.Palm.Y - origin.Y) / (2 * s.ReachYMm));
        return new(current.X + (targetX - current.X) * s.Smoothing,
                   current.Y + (targetY - current.Y) * s.Smoothing);
    }

    private static bool IsInZone(Vec3 palm, GestureSettings s) =>
        Math.Abs(palm.X) <= s.ZoneXMm && Math.Abs(palm.Z) <= s.ZoneZMm
        && palm.Y >= s.ZoneMinYMm && palm.Y <= s.ZoneMaxYMm;

    private static bool IsFist(HandFrame hand, GestureSettings s) => hand.Grab > s.GrabOn;

    private static bool WantsPinch(HandFrame hand, GestureSettings s) =>
        hand.Pinch > s.PinchOn && hand.Grab < s.PinchMaxGrab;

    private static bool IsOpenPalm(HandFrame hand, GestureSettings s) =>
        hand.Grab < OpenPalmMaxGrab && hand.Pinch < OpenPalmMaxPinch
        && hand.PalmNormalY < PalmDownMaxNormalY && hand.SpeedMmPerSecond < s.StillSpeedMmPerSecond;

    private static double Clamp01(double value) => Math.Clamp(value, 0, 1);

    private static TimeSpan Seconds(double seconds) => TimeSpan.FromSeconds(seconds);
}
