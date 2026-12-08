using System.Text;
using System.Windows;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

internal static class GameWindowProbe
{
    /// <summary>Class name of the foreground window; bounds in physical pixels only when it is the game window.</summary>
    public static (string? ClassName, Rect? BoundsPx) Foreground()
    {
        var hwnd = Native.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return (null, null);

        var buffer = new StringBuilder(256);
        if (Native.GetClassNameW(hwnd, buffer, buffer.Capacity) <= 0) return (null, null);
        var className = buffer.ToString();

        if (className != OverlayVisibility.GameWindowClass || !Native.GetWindowRect(hwnd, out var r))
            return (className, null);
        return (className, new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top));
    }
}
