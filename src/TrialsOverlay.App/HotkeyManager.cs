using System.Windows.Interop;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Registers system-wide hotkeys with RegisterHotKey on one window and reports each press by its id. No key is registered by
/// the constructor; <see cref="Dispose"/> releases every key still held and removes the hook.
/// </summary>
internal sealed class HotkeyManager : IHotkeys, IDisposable
{
    const int WM_HOTKEY = 0x0312;

    readonly IntPtr _hwnd;
    readonly Action<int> _pressed;
    readonly HwndSource? _source;
    readonly HotkeyLedger _held = new();
    bool _disposed;

    public HotkeyManager(IntPtr hwnd, Action<int> pressed)
    {
        _hwnd = hwnd;
        _pressed = pressed;
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
    }

    /// <summary>The ids registered now.</summary>
    public IReadOnlyCollection<int> Held => _held.Ids;

    public bool Register(int id, uint modifiers, uint virtualKey)
    {
        if (_disposed) return false;
        // An id maps to one key: the same key again is held; another key for a held id is refused, never reported as held.
        switch (_held.Check(id, modifiers, virtualKey))
        {
            case HotkeyClaim.Held: return true;
            case HotkeyClaim.Conflict: return false;
        }
        if (!Native.RegisterHotKey(_hwnd, id, modifiers, virtualKey)) return false;
        _held.Add(id, modifiers, virtualKey);
        return true;
    }

    public void Unregister(int id)
    {
        if (!_held.Remove(id)) return;
        Native.UnregisterHotKey(_hwnd, id);
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _held.Contains(wParam.ToInt32()))
        {
            handled = true;
            _pressed(wParam.ToInt32());
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        foreach (var id in _held.Ids.ToList()) Unregister(id);
        _disposed = true;
        _source?.RemoveHook(WndProc);
    }
}
