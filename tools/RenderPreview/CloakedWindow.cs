using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

/// <summary>
/// Real windows the owner never sees, for a check or a reading that needs one: cloaked by the DWM before they are first shown (a cloak
/// that fails throws, and nothing is shown).
/// </summary>
static class CloakedWindow
{
    /// <summary>A borderless window for <see cref="Show"/>: a tool window, click-through and never activated, cloaked.</summary>
    public static Window Create(Brush background)
    {
        var window = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0, Background = background,
        };
        var handle = new WindowInteropHelper(window).EnsureHandle();
        Cloak(handle);
        // WS_EX_TOOLWINDOW, WS_EX_NOACTIVATE, WS_EX_TRANSPARENT.
        SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x80 | 0x08000000 | 0x20);
        return window;
    }

    /// <summary>Shows <paramref name="window"/> (of <see cref="Create"/>), still cloaked, without the activation.</summary>
    public static void Show(Window window)
    {
        window.Show();
        NeedCloaked(new WindowInteropHelper(window).Handle);
    }

    /// <summary>DWMWA_CLOAK: the DWM draws nothing of the window, whatever it is told later.</summary>
    public static void Cloak(IntPtr window)
    {
        var on = 1;
        var result = DwmSetWindowAttribute(window, 13, ref on, sizeof(int));
        if (result != 0) throw new InvalidOperationException($"A window could not be cloaked (0x{result:X8}); nothing is shown.");
    }

    /// <summary>Throws unless the DWM says the shown <paramref name="window"/> is cloaked (DWMWA_CLOAKED).</summary>
    public static void NeedCloaked(IntPtr window)
    {
        if (DwmGetWindowAttribute(window, 14, out var cloaked, sizeof(int)) != 0 || cloaked == 0)
            throw new InvalidOperationException("A window of the harness is not cloaked after it was shown.");
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window, int index, int value);
}
