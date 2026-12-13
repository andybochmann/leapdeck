using LeapDeck.Core.Overlay;
using LeapDeck.Core.Settings;
using Windows.Media.Control;
using SessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace LeapDeck.App.Platform;

public sealed record NowPlaying(string Title, string Artist);

/// <summary>The system's current media session. <see cref="Changed"/> is raised on a Windows Runtime thread.</summary>
public sealed class MediaSession
{
    private readonly SessionManager _manager;
    private GlobalSystemMediaTransportControlsSession? _session;

    private MediaSession(SessionManager manager) => _manager = manager;

    /// <summary>Null when no media session has a title.</summary>
    public NowPlaying? Current { get; private set; }

    public event Action? Changed;

    public static async Task<MediaSession> CreateAsync()
    {
        var media = new MediaSession(await SessionManager.RequestAsync());
        media._manager.CurrentSessionChanged += (_, _) => _ = media.FollowCurrentSessionAsync();
        await media.FollowCurrentSessionAsync();
        return media;
    }

    /// <summary>Falls back to the media key when there is no session.</summary>
    public async Task SendAsync(MediaCommand command)
    {
        if (_session is not { } session)
        {
            KeySender.Send(new KeyChord([MediaKey(command)]));
            return;
        }
        await (command switch
        {
            MediaCommand.Previous => session.TrySkipPreviousAsync(),
            MediaCommand.Next => session.TrySkipNextAsync(),
            _ => session.TryTogglePlayPauseAsync(),
        });
    }

    private async Task FollowCurrentSessionAsync()
    {
        if (_session is { } old)
            old.MediaPropertiesChanged -= OnPropertiesChanged;
        _session = _manager.GetCurrentSession();
        if (_session is { } current)
            current.MediaPropertiesChanged += OnPropertiesChanged;
        await RefreshAsync();
    }

    private void OnPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args) =>
        _ = RefreshAsync();

    private async Task RefreshAsync()
    {
        Current = await ReadAsync(_session);
        Changed?.Invoke();
    }

    private static async Task<NowPlaying?> ReadAsync(GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
            return null;
        var properties = await session.TryGetMediaPropertiesAsync();
        return string.IsNullOrWhiteSpace(properties?.Title) ? null : new NowPlaying(properties.Title, properties.Artist ?? "");
    }

    private static ushort MediaKey(MediaCommand command) => command switch
    {
        MediaCommand.Previous => 0xB1,
        MediaCommand.Next => 0xB0,
        _ => 0xB3,
    };
}
