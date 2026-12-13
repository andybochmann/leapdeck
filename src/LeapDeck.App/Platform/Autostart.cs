using Microsoft.Win32;

namespace LeapDeck.App.Platform;

/// <summary>A per-user Run entry that starts the running exe at sign-in.</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "LeapDeck";

    /// <summary>True only when the entry starts this exe, so a stale entry from a moved copy reads as off.</summary>
    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return string.Equals(key?.GetValue(ValueName) as string, Command(), StringComparison.OrdinalIgnoreCase);
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(ValueName, Command());
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    private static string Command() => $"\"{Environment.ProcessPath}\"";
}
