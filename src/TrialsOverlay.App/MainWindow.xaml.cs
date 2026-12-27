using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The normal app window: resizable by scale only (never by dragging), never always-on-top, never calls Activate.
/// Maximized (the caption button or a double-click on the title bar) it fills the work area of its monitor, never the
/// taskbar, and the shell fills it in both directions (ShellFrame.Maximized): at a fixed percent the whole shell is drawn at that
/// percent (capped where the 1184 x 720 shell would no longer fit), so maximizing adds room; at Otomatik the page scales up to
/// fill the area while the rail, the title bar and the update and consent bars keep Otomatik's step. The content is inset by
/// the frame Windows hides off screen. Restore gives the scaled normal size back. Normal, it takes the size the UI scale gives on the monitor it is on: before it
/// is first shown (it opens on the mouse's monitor), after the user lets go of a drag, after any other move (to a monitor with
/// another DPI, Win+Shift+Arrow, a display change that moves it), after a restore and when it shows again (ShellFrame.Refit;
/// never during a drag or while hidden).
/// </summary>
public partial class MainWindow : Window
{
    // A double-click on the title bar arrives as a non-client message (the bar is WindowChrome caption area).
    const int WM_NCLBUTTONDBLCLK = 0x00A3;
    const int HTCAPTION = 2;
    // While the window has a handle every close arrives as this message first: the close button (Close()), Alt+F4 and the taskbar's
    // Close window. (Close() on a window that never had a handle, never shown, closes it without the message.)
    const int WM_CLOSE = 0x0010;
    // The user's drag of the window starts and ends (the move loop).
    const int WM_ENTERSIZEMOVE = 0x0231;
    const int WM_EXITSIZEMOVE = 0x0232;
    // Undocumented: on these the default window procedure paints the themed caption (its strip, title and buttons) and the frame straight
    // onto the window, over the app's own title bar, since WindowChrome makes the whole window client area. Windows sends them after a frame
    // change, a system-menu update or a title change; a maximized window that cannot be resized shows the glitch (the owner, 2026-12-24).
    // The hook swallows both, so nothing of the classic caption is ever drawn.
    const int WM_NCUAHDRAWCAPTION = 0x00AE;
    const int WM_NCUAHDRAWFRAME = 0x00AF;

    // The game cursor per DPI scale (null when the art is missing), built on first use.
    readonly Dictionary<double, CursorSet?> cursorSets = new();
    UiScale scale;
    double normalScale;
    bool gameCursor;
    double appliedScale = double.NaN;
    bool framePending;
    // A pick or shortcut while maximized: the normal window takes its new size when it is restored.
    bool resizePending;
    // The user is dragging the window: it is refitted once the drag ends, never during it.
    bool moving;
    bool refitPending;
    // The window is taking a placement (Place): its own move queues no refit.
    bool placing;

    /// <summary>A scale key was pressed (Ctrl and plus, minus or 0); the key is handled, also at the ends of the range.</summary>
    public event Action<ScaleShortcut>? ScaleShortcutPressed;

    /// <param name="shell">The shell the window shows (<see cref="ShellSetup.Build"/>); its caption buttons drive the window.</param>
    /// <param name="useGameCursor">The saved cursor choice: the game's hand (built here) or the Windows cursors (nothing built).</param>
    /// <param name="scale">The saved UI scale: it sets the normal window's size and the maximized frame.</param>
    public MainWindow(ShellView shell, bool useGameCursor, UiScale scale)
    {
        InitializeComponent();
        Shell = shell;
        Scaler.Child = shell;
        Icon = AppLogo.WindowIcon();
        this.scale = scale;
        var work = SystemParameters.WorkArea;
        var area = new ScreenRect(work.Left, work.Top, work.Right, work.Bottom);
        normalScale = ShellFrame.NormalWindow(area, area, UiScales.Factor(scale, work.Height)).Scale;
        // A fixed size (no SizeToContent): the Viewbox scales the shell, and the title-bar drag area scales with it.
        Width = ShellFrame.DesignWidth * normalScale;
        Height = ShellFrame.DesignHeight * normalScale;
        SetCaption(ShellFrame.CaptionHeight * normalScale);
        shell.MinimizeRequested += Minimize;
        shell.MaximizeRequested += ToggleMaximized;
        shell.CloseRequested += Close;
        StateChanged += (_, _) => ApplyFrame();
        // The system re-sizes a maximized window when the work area changes (taskbar moved, resolution): fit again.
        SizeChanged += (_, _) =>
        {
            if (WindowState == WindowState.Maximized) ApplyFrame();
        };
        // A maximized window moved to another monitor (Win+Shift+Arrow) may keep its size in device-independent pixels,
        // so no SizeChanged follows: fit again once it has moved. A normal window is refitted once it has moved, also by a move
        // with neither a drag nor a DPI change (Win+Shift+Arrow between monitors of one DPI, a display change that moves it; one
        // that leaves the window in place refits nothing); the refit's own move is not.
        LocationChanged += (_, _) =>
        {
            QueueFrame();
            if (!placing) QueueRefit();
        };
        // A hidden window (closed to the background) is not refitted: it is once it shows again.
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) QueueRefit();
        };
        // The hook, then the size for the monitor the window is placed on (the mouse's; the size above is the primary one's),
        // before it is first shown.
        SourceInitialized += (_, _) =>
        {
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(OnMessage);
            Refit();
        };
        // A move to a monitor with another scale rebuilds the cursor at that size and keeps the current choice. The
        // event also bubbles up from every Image in the tree: a scale already applied is skipped, so a press is not reset.
        // The event can come before the window has moved to its new rectangle, so the frame is fitted (maximized) or the
        // window refitted (normal, not during a drag) once afterwards.
        DpiChanged += (_, e) =>
        {
            if (e.NewDpi.DpiScaleX != appliedScale) ApplyGameCursor(e.NewDpi.DpiScaleX);
            QueueFrame();
            QueueRefit();
        };
        SetGameCursor(useGameCursor);
    }

    /// <summary>The shell the window shows.</summary>
    public ShellView Shell { get; private set; }

    /// <summary>
    /// Asked before the window closes while it has a handle (its close button, Alt+F4, the taskbar or <see cref="Window.Close"/>): true
    /// when the app kept the window instead (background mode hid it), so the close is dropped; null or false lets it close. The window asks
    /// on the close message itself: Window.Closing's arguments come from an assembly outside the guard's allowlist. Unlike a cancelled
    /// Closing, a dropped message is dropped even during Application.Shutdown, which closes every window until none is left: the
    /// intercept must answer false for a window that is not visible (only the app's own shutdown, taskkill or the Restart Manager close
    /// one), or that shutdown would ask forever.
    /// </summary>
    public Func<bool>? CloseIntercept { get; set; }

    /// <summary>
    /// Shows <paramref name="next"/> in place of the current shell (a theme switch, <see cref="ShellSetup.Rebuild"/>): the old shell's
    /// caption buttons let go of the window, the new one's drive it, the chrome is fitted to the window as it is now (normal or
    /// maximized) and the new shell takes the cursor set in use. The window itself stays: its place, size and state do not change. The
    /// keyboard focus, when it was in the old shell (the clicked theme card), goes to the window, so the keys keep reaching it.
    /// </summary>
    public void UseShell(ShellView next)
    {
        if (ReferenceEquals(Shell, next)) return;
        var focusInOld = Keyboard.FocusedElement is Visual focused && Shell.IsAncestorOf(focused);
        // The window remembers its focused part while another window has the keyboard; that memory would keep the old shell alive. The
        // shell is all the window holds, so whatever it remembers but itself is the old shell's, also a part no longer in its tree.
        if (FocusManager.GetFocusedElement(this) is { } remembered && !ReferenceEquals(remembered, this)) FocusManager.SetFocusedElement(this, null);
        Shell.MinimizeRequested -= Minimize;
        Shell.MaximizeRequested -= ToggleMaximized;
        Shell.CloseRequested -= Close;
        Shell = next;
        Scaler.Child = next;
        next.MinimizeRequested += Minimize;
        next.MaximizeRequested += ToggleMaximized;
        next.CloseRequested += Close;
        ApplyFrame();
        ApplyGameCursor(VisualTreeHelper.GetDpi(this).DpiScaleX);
        if (focusInOld) Keyboard.Focus(this);
    }

    /// <summary>The height of the work area of the window's monitor in device-independent pixels (the primary one before the window has a handle).</summary>
    public double WorkHeightDip => MonitorWork().Height;

    /// <summary>
    /// What the maximized window draws (the frame applied last: its chrome's and its page's scale, and the fit of its work area);
    /// null while the window is normal. A scale shortcut under Otomatik steps by it (<see cref="UiScales.Next"/>).
    /// </summary>
    public MaximizedScales? MaximizedScales { get; private set; }

    /// <summary>
    /// Takes a new UI scale. Normal, the window gets the new size (the design size at the new normal scale) around its own
    /// centre, moved into its monitor's work area; maximized, the frame is fitted again at once (the whole shell at a percent,
    /// the page fitted at Otomatik) and the normal size is applied when the window is restored.
    /// </summary>
    public void UseScale(UiScale next)
    {
        scale = next;
        if (WindowState == WindowState.Maximized)
        {
            resizePending = true;
            ApplyFrame();
            return;
        }
        ResizeNormal();
    }

    // The normal window at the current UI scale: size, place and caption height from ShellFrame.NormalWindow.
    void ResizeNormal()
    {
        resizePending = false;
        var work = MonitorWork();
        Place(ShellFrame.NormalWindow(Bounds, work, UiScales.Factor(scale, work.Height)), work);
    }

    // The normal window refitted to the monitor it is on now (ShellFrame.Refit): nothing during a drag, while minimized or
    // maximized, or when it already has the size the UI scale gives there.
    void Refit()
    {
        if (moving || WindowState == WindowState.Minimized) return;
        var work = MonitorWork();
        if (ShellFrame.Refit(Bounds, work, scale, WindowState == WindowState.Maximized) is { } placed) Place(placed, work);
    }

    // One refit after the current message is done, when the window is shown then; any number of requests before it runs give one.
    void QueueRefit()
    {
        if (refitPending) return;
        refitPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            refitPending = false;
            if (IsVisible) Refit();
        }));
    }

    // Takes a normal placement: the place and the size one at a time, in the order that keeps most of the window on its
    // monitor at every step (ShellFrame.MovesFirst), then the caption height for the new scale. Its moves queue no refit.
    void Place(NormalPlacement placed, ScreenRect work)
    {
        normalScale = placed.Scale;
        var target = placed.Rect;
        placing = true;
        try
        {
            if (ShellFrame.MovesFirst(Bounds, target, work))
            {
                Left = target.Left;
                Top = target.Top;
                Width = target.Width;
                Height = target.Height;
            }
            else
            {
                Width = target.Width;
                Height = target.Height;
                Left = target.Left;
                Top = target.Top;
            }
        }
        finally
        {
            placing = false;
        }
        SetCaption(ShellFrame.CaptionHeight * normalScale);
    }

    // The window's rectangle in device-independent pixels.
    ScreenRect Bounds => new(Left, Top, Left + Width, Top + Height);

    /// <summary>The scale shortcut a key is, or null: Control held, Alt and Windows not (Shift may be); plus larger, minus smaller, 0 Otomatik.</summary>
    public static ScaleShortcut? ShortcutOf(Key key, ModifierKeys modifiers)
    {
        if (!StepKeysDown(modifiers)) return null;
        return key switch
        {
            Key.OemPlus or Key.Add => ScaleShortcut.Larger,
            Key.OemMinus or Key.Subtract => ScaleShortcut.Smaller,
            Key.D0 or Key.NumPad0 => ScaleShortcut.Reset,
            _ => null,
        };
    }

    /// <summary>The scale step a mouse wheel turn is with <paramref name="modifiers"/> held, or null: Control held, Alt and Windows not; up is larger, down smaller.</summary>
    public static ScaleShortcut? WheelShortcutOf(int delta, ModifierKeys modifiers)
    {
        if (!StepKeysDown(modifiers) || delta == 0) return null;
        return delta > 0 ? ScaleShortcut.Larger : ScaleShortcut.Smaller;
    }

    static bool StepKeysDown(ModifierKeys modifiers) =>
        (modifiers & ModifierKeys.Control) != 0 && (modifiers & (ModifierKeys.Alt | ModifierKeys.Windows)) == 0;

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        if (WheelShortcutOf(e.Delta, Keyboard.Modifiers) is { } step)
        {
            e.Handled = true;
            ScaleShortcutPressed?.Invoke(step);
            return;
        }
        base.OnPreviewMouseWheel(e);
    }

    // A class handler: it runs before the instance handlers (LiveView's window key path), so the shortcut never reaches the page. While
    // Ayarlar > Kısayollar captures a chord every key goes there first and is handled: Ctrl with plus reaches the capture, Alt+F4 does not
    // close the window. The shell is read now: a theme switch replaces it.
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Shell.Settings.Keys.Capturing is not null)
        {
            e.Handled = Shell.Settings.Keys.TakeKey(KeysPage.RealKey(e.Key, e.SystemKey, e.ImeProcessedKey, e.DeadCharProcessedKey), Keyboard.Modifiers, e.IsRepeat);
            return;
        }
        if (ShortcutOf(e.Key, Keyboard.Modifiers) is { } shortcut)
        {
            // One press, one step: a held key's repeats are swallowed.
            e.Handled = true;
            if (!e.IsRepeat) ScaleShortcutPressed?.Invoke(shortcut);
            return;
        }
        base.OnPreviewKeyDown(e);
    }

    // While capturing, a key going up shows what is still held and goes no further (an Alt release never opens the system menu).
    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        if (Shell.Settings.Keys.Capturing is not null)
        {
            Shell.Settings.Keys.HeldChanged(Keyboard.Modifiers);
            e.Handled = true;
            return;
        }
        base.OnPreviewKeyUp(e);
    }

    // A press anywhere ends a capture (a click on a keycap then starts its capture again).
    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        Shell.Settings.Keys.Cancel();
        base.OnPreviewMouseDown(e);
    }

    // The window losing the keyboard ends a capture: its keys would go elsewhere.
    protected override void OnDeactivated(EventArgs e)
    {
        Shell.Settings.Keys.Cancel();
        base.OnDeactivated(e);
    }

    System.Windows.Shell.WindowChrome Chrome => System.Windows.Shell.WindowChrome.GetWindowChrome(this);

    // The caption (drag and double-click) height. Each new value makes WindowChrome send the window a frame change, which Windows answers by
    // repainting the non-client area: an unchanged one (every fit of a maximized window that stayed put) is not set again.
    void SetCaption(double height)
    {
        if (Chrome.CaptionHeight != height) Chrome.CaptionHeight = height;
    }

    /// <summary>Turns the game's hand cursor on or off (off: the Windows cursors).</summary>
    public void SetGameCursor(bool on)
    {
        gameCursor = on;
        ApplyGameCursor(VisualTreeHelper.GetDpi(this).DpiScaleX);
    }

    void Minimize() => SystemCommands.MinimizeWindow(this);

    void ToggleMaximized() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_NCLBUTTONDBLCLK && wParam.ToInt64() == HTCAPTION)
        {
            handled = true;
            ToggleMaximized();
        }
        else if (msg == WM_CLOSE && CloseIntercept?.Invoke() == true)
        {
            handled = true;
        }
        else if (msg == WM_ENTERSIZEMOVE) moving = true;
        else if (msg == WM_EXITSIZEMOVE)
        {
            moving = false;
            QueueRefit();
        }
        else if (msg == WM_NCUAHDRAWCAPTION || msg == WM_NCUAHDRAWFRAME) handled = true;
        return IntPtr.Zero;
    }

    // One fit of a maximized window after the current message is done (the window is at its new place by then); any
    // number of requests before it runs (DpiChanged bubbles up once per Image) give one fit.
    void QueueFrame()
    {
        if (framePending || WindowState != WindowState.Maximized) return;
        framePending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            framePending = false;
            if (WindowState == WindowState.Maximized) ApplyFrame();
        }));
    }

    // Normal: the 1184 x 720 design at the start-up scale, the chrome at its design size in it. Maximized:
    // ShellFrame.Maximized at the UI scale choice (the shell's design size for the work area, which the scaled shell fills, with
    // the chrome drawn at the frame's factor in it, inset by the overhang, top-aligned, the caption area down to the title bar's
    // bottom edge). The shell's own part of both goes through ShellFit, as the render harness does. Minimized keeps whatever it
    // had, and so does a maximized window whose work area cannot be read (the next fit tries again).
    void ApplyFrame()
    {
        if (WindowState == WindowState.Minimized) return;
        if (WindowState == WindowState.Maximized)
        {
            if (WorkArea() is not { } area) return;
            var frame = ShellFrame.Maximized(area.Inset, area.Width, area.Height, scale);
            Scaler.Margin = new Thickness(frame.Inset.Left, frame.Inset.Top, frame.Inset.Right, frame.Inset.Bottom);
            Scaler.VerticalAlignment = VerticalAlignment.Top;
            ShellFit.Maximize(Shell, frame);
            SetCaption(frame.CaptionHeight);
            MaximizedScales = new MaximizedScales(frame.ChromeScale, frame.Scale, ShellFrame.Fit(area.Width, area.Height));
            return;
        }
        MaximizedScales = null;
        Scaler.Margin = new Thickness(0);
        Scaler.VerticalAlignment = VerticalAlignment.Stretch;
        ShellFit.Restore(Shell);
        // A pick made while maximized takes its size now; else a window restored on another monitor than it was last normal on
        // (moved while maximized) takes that monitor's size.
        if (resizePending) ResizeNormal();
        else QueueRefit();
        SetCaption(ShellFrame.CaptionHeight * normalScale);
    }

    // The work area of the window's monitor in device-independent pixels, the primary one's without a window handle.
    ScreenRect MonitorWork()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            var primary = SystemParameters.WorkArea;
            return new ScreenRect(primary.Left, primary.Top, primary.Right, primary.Bottom);
        }
        var work = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        return new ScreenRect(work.Left / dpi.DpiScaleX, work.Top / dpi.DpiScaleY, work.Right / dpi.DpiScaleX, work.Bottom / dpi.DpiScaleY);
    }

    // The work area of the window's monitor (device-independent pixels) and how far the window reaches past it; null
    // without a window handle or rectangle.
    (Edges Inset, double Width, double Height)? WorkArea()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero || !Native.GetWindowRect(handle, out var rect)) return null;
        var work = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        var area = new ScreenRect(work.Left, work.Top, work.Right, work.Bottom);
        var inset = ShellFrame.Overhang(new ScreenRect(rect.Left, rect.Top, rect.Right, rect.Bottom), area);
        return (inset.Divided(dpi.DpiScaleX), area.Width / dpi.DpiScaleX, area.Height / dpi.DpiScaleY);
    }

    void ApplyGameCursor(double dpiScale)
    {
        appliedScale = dpiScale;
        if (!gameCursor)
        {
            Shell.UseCursors(null);
            return;
        }
        if (!cursorSets.TryGetValue(dpiScale, out var set))
            cursorSets[dpiScale] = set = CursorFactory.Create(dpiScale);
        Shell.UseCursors(set);
    }
}
