using System.IO;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LeapDeck.App.Platform;

public static class Launcher
{
    private const uint AnyProcess = uint.MaxValue;

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(uint processId);

    /// <summary>Opens a program, file or URL through the shell. Returns null on success, else the error text.
    /// The empty input lets this background process set the foreground, so it can pass that right on to
    /// whichever process the shell hands the target to, and the opened window comes to the front.</summary>
    public static string? Start(string target, string? arguments)
    {
        KeySender.SendEmptyInput();
        AllowSetForegroundWindow(AnyProcess);
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(target, arguments ?? "") { UseShellExecute = true });
            return null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            return $"Could not start \"{target}\": {ex.Message}";
        }
    }
}
