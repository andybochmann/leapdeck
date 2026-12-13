using System.Diagnostics;
using LeapDeck.App.Overlay;
using LeapDeck.App.Platform;
using LeapDeck.Core.Gestures;
using LeapDeck.Core.Hands;
using LeapDeck.Core.Overlay;
using LeapDeck.Core.Settings;

namespace LeapDeck.App;

/// <summary>Hand frames -> gesture machine -> overlay reducer -> Windows adapters. Every member runs on the UI thread.</summary>
public sealed class AppController : IDisposable
{
    private readonly MasterVolume _volume;
    private readonly MediaSession _media;
    private readonly OverlayWindow _window = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private AppSettings _settings;
    private GestureState _gesture = GestureMachine.Initial;
    private OverlayState _overlay = OverlayState.Closed;
    private PanelLayout _layout = PanelLayout.Create(0, 0);
    private IReadOnlyList<TileDefinition> _tiles = [];
    private IReadOnlyList<WindowInfo> _windows = [];
    private double _scrollCarry;
    private bool _paused;

    public AppController(AppSettings settings, MasterVolume volume, MediaSession media)
    {
        _settings = settings;
        _volume = volume;
        _media = media;
        _media.Changed += OnMediaChanged;
    }

    /// <summary>One line per opened, closed, pinch, tile and window.</summary>
    public event Action<string>? Logged;
    /// <summary>User-facing error text, for a tray notification.</summary>
    public event Action<string>? ActionFailed;

    /// <summary>Setting true closes the overlay and resets the machine.</summary>
    public bool Paused
    {
        get => _paused;
        set
        {
            _paused = value;
            if (value)
                Reset(GestureMachine.Initial);
        }
    }

    /// <summary>No more frames will arrive, so the lost-hand timer cannot close the overlay. Close it now.</summary>
    public void OnTrackingLost() => Reset(GestureMachine.Initial);

    public void OnHands(IReadOnlyList<HandFrame> hands)
    {
        if (_paused)
            return;
        var step = GestureMachine.Step(_gesture, hands, _clock.Elapsed, _settings.Gestures);
        _gesture = step.State;
        foreach (var gestureEvent in step.Events)
            Handle(gestureEvent);
    }

    public void ApplySettings(AppSettings settings) => _settings = settings;

    public void Dispose()
    {
        _media.Changed -= OnMediaChanged;
        _window.Close();
    }

    private void Handle(GestureEvent gestureEvent)
    {
        switch (gestureEvent)
        {
            case GestureEvent.Scrolled scrolled:
                Scroll(scrolled.DeltaMm);
                return;
            case GestureEvent.Opened:
                if (!TryOpen())
                    return;
                break;
            case GestureEvent.PinchStarted:
                Logged?.Invoke("pinch");
                break;
        }
        Interact(gestureEvent);
        if (gestureEvent is not GestureEvent.Closed)
            return;
        _window.Hide();
        Logged?.Invoke("closed");
    }

    /// <summary>On failure the machine closes with its reopen cooldown, so a failing open is not retried every frame.</summary>
    private bool TryOpen()
    {
        try
        {
            Open();
            return true;
        }
        catch (Exception ex)
        {
            Logged?.Invoke($"open failed: {ex}");
            Reset(GestureMachine.Close(_gesture, _clock.Elapsed, _settings.Gestures).State);
            ActionFailed?.Invoke("Could not open the panel. See the log for details.");
            return false;
        }
    }

    private void Reset(GestureState gesture)
    {
        _gesture = gesture;
        _overlay = OverlayState.Closed;
        _scrollCarry = 0;
        _window.Hide();
    }

    private void Open()
    {
        var foreground = ForegroundApp.Current();
        _tiles = _settings.TilesFor(foreground.ProcessName);
        _windows = WindowCatalog.List(foreground.Handle, PanelLayout.MaxWindows);
        _layout = PanelLayout.Create(_tiles.Count, _windows.Count);
        _window.View.Load(new PanelContent(_layout, [.. _tiles.Select(t => t.Label)], _windows, _media.Current, _volume.Get()));
        _window.ShowAtBottomCentre();
        Logged?.Invoke($"opened over {foreground.ProcessName ?? "an unknown app"}");
    }

    private void Interact(GestureEvent gestureEvent)
    {
        var step = OverlayInteraction.Apply(_overlay, gestureEvent, _layout);
        _overlay = step.State;
        _window.View.ShowState(_overlay);
        foreach (var command in step.Commands)
            Run(command);
    }

    private void Run(OverlayCommand command)
    {
        switch (command)
        {
            case OverlayCommand.PressTile press:
                PressTile(press.Index);
                break;
            case OverlayCommand.SetVolume set:
                _volume.Set(set.Level);
                _window.View.SetVolume(set.Level);
                break;
            case OverlayCommand.SendMedia send:
                SendMedia(send.Command);
                break;
            case OverlayCommand.ActivateWindow activate:
                ActivateWindow(activate.Index);
                break;
        }
    }

    private void PressTile(int index)
    {
        var tile = _tiles[index];
        Logged?.Invoke($"tile {tile.Label}");
        _window.View.Flash(index);
        if (tile.Action is TileAction.Keys keys)
        {
            KeySender.Send(keys.Chord);
            return;
        }
        if (tile.Action is TileAction.Launch launch && Launcher.Start(launch.Target, launch.Arguments) is { } error)
            ActionFailed?.Invoke(error);
    }

    private async void SendMedia(MediaCommand command)
    {
        Logged?.Invoke($"media {command}");
        try
        {
            await _media.SendAsync(command);
        }
        catch (Exception ex)
        {
            Logged?.Invoke($"media {command} failed: {ex.Message}");
        }
    }

    private void ActivateWindow(int index)
    {
        var activated = WindowCatalog.Activate(_windows[index].Handle);
        Logged?.Invoke($"window {index} activated: {activated}");
        var step = GestureMachine.Close(_gesture, _clock.Elapsed, _settings.Gestures);
        _gesture = step.State;
        foreach (var gestureEvent in step.Events)
            Handle(gestureEvent);
    }

    /// <summary>Fist up scrolls the page down, like dragging it. The fraction of a wheel unit carries over.</summary>
    private void Scroll(double deltaMm)
    {
        _scrollCarry -= deltaMm * _settings.Gestures.ScrollGain;
        var whole = (int)_scrollCarry;
        _scrollCarry -= whole;
        if (whole != 0)
            KeySender.Scroll(whole);
    }

    private void OnMediaChanged() => _window.Dispatcher.BeginInvoke(() =>
    {
        if (_window.IsVisible)
            _window.View.SetNowPlaying(_media.Current);
    });
}
