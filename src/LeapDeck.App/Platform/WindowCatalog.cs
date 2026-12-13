using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LeapDeck.App.Platform;

public sealed record WindowInfo(nint Handle, string Title, ImageSource? Icon);

public static class WindowCatalog
{
    private const int ExStyle = -20;
    private const long ToolWindow = 0x80;
    private const uint Owner = 4;
    private const int Cloaked = 14;
    private const int Restore = 9;
    private const uint GetIconMessage = 0x7F;
    private const int BigIcon = 1;
    private const int SmallIcon2 = 2;
    private const int ClassIcon = -14;
    private const uint AbortIfHung = 0x0002;
    private const uint IconTimeoutMs = 100;

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint hwnd, int index);
    [DllImport("user32.dll")] private static extern nint GetClassLongPtrW(nint hwnd, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLengthW(nint hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(nint hwnd, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hwnd, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern nint SendMessageTimeoutW(nint hwnd, uint msg, nint wParam, nint lParam, uint flags, uint timeoutMs, out nint result);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);

    /// <summary>Top-level app windows in Z order (most recently used first), without this process's windows.</summary>
    public static IReadOnlyList<WindowInfo> List(nint exclude, int max)
    {
        var handles = new List<nint>();
        EnumWindows((hwnd, _) =>
        {
            if (hwnd != exclude && IsSwitchable(hwnd))
                handles.Add(hwnd);
            return handles.Count < max;
        }, 0);
        return [.. handles.Select(h => new WindowInfo(h, Title(h), Icon(h)))];
    }

    /// <summary>Brings the window to the front. Returns whether it became the foreground window.</summary>
    public static bool Activate(nint handle)
    {
        if (IsIconic(handle))
            ShowWindow(handle, Restore);
        KeySender.SendEmptyInput();
        SetForegroundWindow(handle);
        return GetForegroundWindow() == handle;
    }

    private static bool IsSwitchable(nint hwnd) =>
        IsWindowVisible(hwnd)
        && GetWindow(hwnd, Owner) == 0
        && (GetWindowLongPtrW(hwnd, ExStyle) & ToolWindow) == 0
        && !IsCloaked(hwnd)
        && GetWindowTextLengthW(hwnd) > 0
        && !IsOwnProcess(hwnd);

    private static bool IsCloaked(nint hwnd) =>
        DwmGetWindowAttribute(hwnd, Cloaked, out var cloaked, sizeof(int)) == 0 && cloaked != 0;

    private static bool IsOwnProcess(nint hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var processId);
        return processId == Environment.ProcessId;
    }

    private static string Title(nint hwnd)
    {
        var text = new StringBuilder(GetWindowTextLengthW(hwnd) + 1);
        GetWindowTextW(hwnd, text, text.Capacity);
        return text.ToString();
    }

    private static ImageSource? Icon(nint hwnd)
    {
        var icon = IconFromMessage(hwnd, BigIcon) is not 0 and var big ? big
                 : IconFromMessage(hwnd, SmallIcon2) is not 0 and var small ? small
                 : GetClassLongPtrW(hwnd, ClassIcon);
        if (icon == 0)
            return null;
        var image = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        image.Freeze();
        return image;
    }

    private static nint IconFromMessage(nint hwnd, int kind) =>
        SendMessageTimeoutW(hwnd, GetIconMessage, kind, 0, AbortIfHung, IconTimeoutMs, out var icon) == 0 ? 0 : icon;
}
