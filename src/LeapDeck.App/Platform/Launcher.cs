using System.IO;
using System.ComponentModel;
using System.Diagnostics;

namespace LeapDeck.App.Platform;

public static class Launcher
{
    /// <summary>Opens a program, file or URL through the shell. Returns null on success, else the error text.</summary>
    public static string? Start(string target, string? arguments)
    {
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
