using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using LeapDeck.App.Platform;
using LeapDeck.App.Tracking;
using LeapDeck.Core.Hands;

namespace LeapDeck.App;

/// <summary>Diagnostic modes that print to a console: --probe and --check-platform.</summary>
internal static class ConsoleModes
{
    private const int ParentProcess = -1;
    private static readonly TimeSpan ProbeDuration = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan HandLineInterval = TimeSpan.FromSeconds(0.5);

    [DllImport("kernel32.dll")] private static extern bool AttachConsole(int processId);
    [DllImport("kernel32.dll")] private static extern bool AllocConsole();

    public static void AttachConsole()
    {
        if (!AttachConsole(ParentProcess))
            AllocConsole();
    }

    public static async Task ProbeAsync(string? sdkPath)
    {
        var clock = Stopwatch.StartNew();
        var frames = 0;
        TimeSpan? first = null, last = null, lastHandLine = null;
        using var connection = new LeapConnection(sdkPath);
        connection.StatusChanged += status => Console.WriteLine($"status: {status}");
        connection.FrameReceived += hands =>
        {
            var now = clock.Elapsed;
            frames++;
            first ??= now;
            last = now;
            if (hands.Count == 0 || now - lastHandLine < HandLineInterval)
                return;
            lastHandLine = now;
            Console.WriteLine(HandLine(hands[0]));
        };
        connection.Start();
        await Task.Delay(ProbeDuration);
        connection.Dispose();
        var seconds = (last - first)?.TotalSeconds ?? 0;
        Console.WriteLine(Invariant($"frames: {frames}, frames per second: {(seconds > 0 ? (frames - 1) / seconds : 0):F1}"));
    }

    public static async Task CheckPlatformAsync(int? activateIndex)
    {
        using (var volume = new MasterVolume())
            Console.WriteLine(Invariant($"volume: {volume.Get():F2}"));
        var media = await MediaSession.CreateAsync();
        Console.WriteLine($"now playing: {(media.Current is { } playing ? $"{playing.Title} - {playing.Artist}" : "nothing")}");
        var foreground = ForegroundApp.Current();
        Console.WriteLine($"foreground: {foreground.ProcessName ?? "(unknown)"}");
        var windows = WindowCatalog.List(foreground.Handle, 8);
        Console.WriteLine("windows:");
        foreach (var (window, index) in windows.Select((w, i) => (w, i)))
            Console.WriteLine($"  {index} {window.Title}{(window.Icon is null ? " (no icon)" : "")}");
        Console.WriteLine($"autostart: {Autostart.IsEnabled()}");
        if (activateIndex is not { } n)
            return;
        Console.WriteLine(n < windows.Count ? $"activated: {WindowCatalog.Activate(windows[n].Handle)}" : $"no window {n}");
    }

    private static string HandLine(HandFrame hand) =>
        Invariant($"x {hand.Palm.X,7:F1} y {hand.Palm.Y,7:F1} z {hand.Palm.Z,7:F1} grab {hand.Grab:F2} pinch {hand.Pinch:F2} normalY {hand.PalmNormalY,5:F2} speed {hand.SpeedMmPerSecond,6:F0}");

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
