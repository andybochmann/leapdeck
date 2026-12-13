using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LeapDeck.App.Overlay;

/// <summary>A see-through, topmost window that never takes focus and lets the mouse pass through.</summary>
public partial class OverlayWindow : Window
{
    private const int ExStyleIndex = -20;
    private const nint NoActivate = 0x08000000, MouseTransparent = 0x20, ToolWindow = 0x80;
    private const double BottomOffset = 120;

    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint hwnd, int index);
    [DllImport("user32.dll")] private static extern nint SetWindowLongPtrW(nint hwnd, int index, nint value);

    public OverlayWindow() => InitializeComponent();

    /// <summary>Bottom centre of the primary monitor's work area.</summary>
    public void ShowAtBottomCentre()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Left + (area.Width - PanelView.PanelWidth) / 2;
        Top = area.Bottom - BottomOffset - PanelView.PanelHeight;
        Show();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        SetWindowLongPtrW(hwnd, ExStyleIndex, GetWindowLongPtrW(hwnd, ExStyleIndex) | NoActivate | MouseTransparent | ToolWindow);
    }
}
