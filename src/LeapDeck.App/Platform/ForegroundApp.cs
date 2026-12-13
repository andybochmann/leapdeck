using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace LeapDeck.App.Platform;

/// <summary>ProcessName is the file name, such as "chrome.exe"; null when the process cannot be opened.</summary>
public sealed record ForegroundInfo(nint Handle, string? ProcessName);

public static class ForegroundApp
{
    private const uint QueryLimitedInformation = 0x1000;

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, StringBuilder path, ref int size);

    public static ForegroundInfo Current()
    {
        var hwnd = GetForegroundWindow();
        GetWindowThreadProcessId(hwnd, out var processId);
        return new ForegroundInfo(hwnd, processId == 0 ? null : ProcessFileName(processId));
    }

    private static string? ProcessFileName(uint processId)
    {
        using var process = OpenProcess(QueryLimitedInformation, false, processId);
        if (process.IsInvalid)
            return null;
        var path = new StringBuilder(1024);
        var size = path.Capacity;
        return QueryFullProcessImageNameW(process, 0, path, ref size) ? Path.GetFileName(path.ToString()) : null;
    }
}
