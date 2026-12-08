using System.Windows.Interop;

namespace TrialsOverlay.App;

/// <summary>Registers Ctrl+Shift+H with RegisterHotKey and reports presses through a callback.</summary>
internal sealed class HotkeyManager : IDisposable
{
    const int HotkeyId = 1;
    const uint MOD_CONTROL = 0x2;
    const uint MOD_SHIFT = 0x4;
    const uint MOD_NOREPEAT = 0x4000;
    const uint VK_H = 0x48;
    const int WM_HOTKEY = 0x0312;

    readonly IntPtr _hwnd;
    readonly Action _onPressed;
    readonly HwndSource? _source;
    bool _disposed;

    public bool Registered { get; }

    public HotkeyManager(IntPtr hwnd, Action onPressed)
    {
        _hwnd = hwnd;
        _onPressed = onPressed;
        Registered = Native.RegisterHotKey(hwnd, HotkeyId, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, VK_H);
        if (!Registered) return;
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            _onPressed();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _source?.RemoveHook(WndProc);
        if (Registered) Native.UnregisterHotKey(_hwnd, HotkeyId);
    }
}
