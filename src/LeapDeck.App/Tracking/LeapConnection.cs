using System.IO;
using LeapDeck.Core.Hands;
using static LeapDeck.App.Tracking.LeapNative;

namespace LeapDeck.App.Tracking;

public enum TrackingStatus { NotConnected, Connected }

public sealed class LeapConnection : IDisposable
{
    private const uint PollTimeoutMs = 250;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(3);

    private readonly string _dllPath;
    private readonly CancellationTokenSource _stop = new();
    private Thread? _thread;
    private TrackingStatus? _status;

    public LeapConnection(string? sdkPathOverride) => _dllPath = DllPath(sdkPathOverride);

    /// <summary>Raised on the polling thread for every tracking frame, including frames with no hands.</summary>
    public event Action<IReadOnlyList<HandFrame>>? FrameReceived;
    public event Action<TrackingStatus>? StatusChanged;

    public void Start()
    {
        if (_thread is not null)
            return;
        _thread = new Thread(Run) { IsBackground = true, Name = "LeapC polling" };
        _thread.Start();
    }

    public void Dispose()
    {
        if (_stop.IsCancellationRequested)
            return;
        _stop.Cancel();
        _thread?.Join();
        _stop.Dispose();
    }

    private void Run()
    {
        Report(TrackingStatus.NotConnected);
        while (!_stop.IsCancellationRequested)
        {
            TryRunSession();
            if (_stop.IsCancellationRequested)
                return;
            Report(TrackingStatus.NotConnected);
            _stop.Token.WaitHandle.WaitOne(RetryDelay);
        }
    }

    private void TryRunSession()
    {
        if (!File.Exists(_dllPath))
            return;
        UseDll(_dllPath);
        try
        {
            RunSession();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
        }
    }

    private void RunSession()
    {
        if (LeapCreateConnection(0, out var connection) != Success)
            return;
        try
        {
            if (LeapOpenConnection(connection) == Success)
                Poll(connection);
        }
        finally
        {
            LeapCloseConnection(connection);
            LeapDestroyConnection(connection);
        }
    }

    private void Poll(nint connection)
    {
        while (!_stop.IsCancellationRequested)
        {
            var result = LeapPollConnection(connection, PollTimeoutMs, out var message);
            if (result == TimedOut)
                continue;
            if (result != Success || !Handle(connection, message))
                return;
        }
    }

    private bool Handle(nint connection, in ConnectionMessage message)
    {
        switch (message.Type)
        {
            case ConnectionEvent:
                LeapSetPolicyFlags(connection, BackgroundFramesPolicy, 0);
                Report(TrackingStatus.Connected);
                return true;
            case DeviceEvent:
                Report(TrackingStatus.Connected);
                return true;
            case DeviceLostEvent:
                Report(TrackingStatus.NotConnected);
                return true;
            case ConnectionLostEvent:
                return false;
            case TrackingEvent:
                FrameReceived?.Invoke(ReadHands(message.Event));
                return true;
            default:
                return true;
        }
    }

    private void Report(TrackingStatus status)
    {
        if (_status == status)
            return;
        _status = status;
        StatusChanged?.Invoke(status);
    }
}
