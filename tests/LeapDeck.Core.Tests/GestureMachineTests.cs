using LeapDeck.Core.Gestures;
using LeapDeck.Core.Hands;

namespace LeapDeck.Core.Tests;

public class GestureMachineTests
{
    private static readonly TimeSpan FrameTime = TimeSpan.FromMilliseconds(20);

    private static HandFrame Hand(float x = 0, float y = 220, float z = 0, float speed = 0,
                                  float grab = 0, float pinch = 0, float normalY = -1) =>
        new(new Vec3(x, y, z), speed, normalY, grab, pinch, Handedness.Right);

    private static HandFrame[] One(HandFrame hand) => [hand];

    private static IEnumerable<IReadOnlyList<HandFrame>> For(double seconds, HandFrame hand) =>
        Enumerable.Repeat<IReadOnlyList<HandFrame>>(One(hand), (int)Math.Round(seconds / 0.02));

    private static IEnumerable<IReadOnlyList<HandFrame>> NoHandsFor(double seconds) =>
        Enumerable.Repeat<IReadOnlyList<HandFrame>>([], (int)Math.Round(seconds / 0.02));

    private sealed class Driver(GestureSettings? settings = null)
    {
        private readonly GestureSettings _settings = settings ?? new GestureSettings();
        public GestureState State { get; private set; } = GestureMachine.Initial;
        public TimeSpan Now { get; private set; }

        public List<GestureEvent> Feed(IEnumerable<IReadOnlyList<HandFrame>> frames)
        {
            var events = new List<GestureEvent>();
            foreach (var hands in frames)
            {
                var step = GestureMachine.Step(State, hands, Now, _settings);
                State = step.State;
                events.AddRange(step.Events);
                Now += FrameTime;
            }
            return events;
        }

        public List<GestureEvent> Close()
        {
            var step = GestureMachine.Close(State, Now, _settings);
            State = step.State;
            return [.. step.Events];
        }

        public void OpenOverlay()
        {
            var events = Feed(For(0.8, Hand()));
            Assert.Contains(events, e => e is GestureEvent.Opened);
        }
    }

    private static List<string> Names(IEnumerable<GestureEvent> events) =>
        [.. events.Select(e => e.GetType().Name)];

    [Fact]
    public void MovingHand_DoesNotOpen()
    {
        var events = new Driver().Feed(For(1.0, Hand(speed: 400)));
        Assert.DoesNotContain("Opened", Names(events));
    }

    [Fact]
    public void StillOpenPalm_OpensAfterHold()
    {
        var driver = new Driver();
        Assert.DoesNotContain("Opened", Names(driver.Feed(For(0.4, Hand()))));
        var events = driver.Feed(For(0.4, Hand()));
        var opened = Assert.Single(events.OfType<GestureEvent.Opened>());
        Assert.Equal(new PanelPoint(0.5, 0.5), opened.Pointer);
    }

    [Fact]
    public void PalmFacingUp_DoesNotOpen()
    {
        var events = new Driver().Feed(For(1.0, Hand(normalY: 1)));
        Assert.DoesNotContain("Opened", Names(events));
    }

    [Fact]
    public void PalmDownThreshold_IsASetting()
    {
        var tilted = Hand(normalY: -0.5f);
        Assert.DoesNotContain("Opened", Names(new Driver().Feed(For(1.0, tilted))));
        var relaxed = new Driver(new GestureSettings { PalmDownMaxNormalY = -0.4 });
        Assert.Contains("Opened", Names(relaxed.Feed(For(1.0, tilted))));
    }

    [Fact]
    public void Pinch_SelectsAfterConfirm()
    {
        var driver = new Driver();
        driver.OpenOverlay();
        var events = driver.Feed(For(0.2, Hand(pinch: 1, grab: 0.2f)));
        Assert.Single(events.OfType<GestureEvent.PinchStarted>());
    }

    [Fact]
    public void PinchRelease_EndsPinch()
    {
        var driver = new Driver();
        driver.OpenOverlay();
        driver.Feed(For(0.2, Hand(pinch: 1, grab: 0.2f)));
        var events = driver.Feed(For(0.06, Hand()));
        Assert.Single(events.OfType<GestureEvent.PinchEnded>());
    }

    [Fact]
    public void Fist_ClosesAndNeverSelects()
    {
        var driver = new Driver();
        driver.OpenOverlay();
        var events = driver.Feed(For(0.2, Hand(pinch: 1, grab: 1)));
        Assert.Equal(["Closed"], Names(events));
    }

    [Fact]
    public void FistDuringPinch_Closes()
    {
        var driver = new Driver();
        driver.OpenOverlay();
        driver.Feed(For(0.2, Hand(pinch: 1, grab: 0.2f)));
        var events = driver.Feed(For(0.06, Hand(pinch: 1, grab: 1)));
        Assert.Equal(["Closed"], Names(events));
    }

    private static IEnumerable<IReadOnlyList<HandFrame>> MovingFist() =>
        Enumerable.Range(0, 10).Select(i => (IReadOnlyList<HandFrame>)One(Hand(y: 220 + i, grab: 1)));

    [Fact]
    public void ClosingFist_MustRelaxBeforeScroll()
    {
        var driver = new Driver();
        driver.OpenOverlay();
        driver.Feed(For(0.1, Hand(grab: 1)));
        var events = driver.Feed(MovingFist());
        Assert.DoesNotContain("Scrolled", Names(events));
    }

    [Fact]
    public void RelaxedThenFist_Scrolls()
    {
        var driver = new Driver();
        driver.OpenOverlay();
        driver.Feed(For(0.1, Hand(grab: 1)));
        driver.Feed(For(0.02, Hand()));
        var events = driver.Feed(MovingFist());
        Assert.Equal(9, events.OfType<GestureEvent.Scrolled>().Sum(e => e.DeltaMm), 6);
    }

    [Fact]
    public void ScrollDisabled_EmitsNothing()
    {
        var driver = new Driver(new GestureSettings { ScrollEnabled = false });
        var events = driver.Feed(MovingFist());
        Assert.Empty(events);
    }

    [Fact]
    public void LostHand_ClosesAfterTimeout()
    {
        var driver = new Driver();
        driver.OpenOverlay();
        Assert.DoesNotContain("Closed", Names(driver.Feed(NoHandsFor(0.3))));
        Assert.Contains("Closed", Names(driver.Feed(NoHandsFor(0.5))));
    }

    [Fact]
    public void Reopen_BlockedDuringCooldown()
    {
        var driver = new Driver();
        driver.OpenOverlay();
        Assert.Equal(["Closed"], Names(driver.Close()));
        Assert.DoesNotContain("Opened", Names(driver.Feed(For(1.4, Hand()))));
        Assert.Contains("Opened", Names(driver.Feed(For(1.0, Hand()))));
    }

    [Fact]
    public void HandOutsideZone_IsIgnored()
    {
        var frames = Enumerable.Range(0, 100)
            .Select(i => (IReadOnlyList<HandFrame>)One(Hand(x: 350, y: 365 + i % 10, z: 370, speed: 50, grab: 1)));
        Assert.Empty(new Driver().Feed(frames));
    }

    [Fact]
    public void PicksFirstHandInsideZone()
    {
        IReadOnlyList<HandFrame> hands = [Hand(x: 350, y: 365, z: 370, grab: 1), Hand()];
        var events = new Driver().Feed(Enumerable.Repeat(hands, 40));
        Assert.Contains("Opened", Names(events));
    }

    [Fact]
    public void Pointer_MapsReachToEdges()
    {
        var driver = new Driver();
        driver.OpenOverlay();
        var right = driver.Feed(For(1.0, Hand(x: 60))).OfType<GestureEvent.PointerMoved>().Last();
        Assert.True(right.Pointer.X > 0.99, $"X was {right.Pointer.X}");
        var up = driver.Feed(For(1.0, Hand(x: 60, y: 260))).OfType<GestureEvent.PointerMoved>().Last();
        Assert.True(up.Pointer.Y < 0.01, $"Y was {up.Pointer.Y}");
    }

    [Fact]
    public void CloseCommand_ClosesOpenOverlay()
    {
        var driver = new Driver();
        Assert.Empty(driver.Close());
        driver.OpenOverlay();
        Assert.Equal(["Closed"], Names(driver.Close()));
    }
}
