using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The normal app window: resizable by scale only (never by dragging), never always-on-top, never activates itself.
/// Maximized (the caption button or a double-click on the title bar) it fills the work area of its monitor, never the
/// taskbar: the page scales up to fill it while the title bar and the update and consent bars keep their design size
/// (never larger than the page), the content is inset by the frame Windows hides off screen and sits at the top (a
/// narrower area, 5:4 or portrait, leaves its spare height below the page, so the caption area stays on the title bar).
/// Restore gives the scaled normal size back.
/// </summary>
public partial class MainWindow : Window
{
    // A double-click on the title bar arrives as a non-client message (the bar is WindowChrome caption area).
    const int WM_NCLBUTTONDBLCLK = 0x00A3;
    const int HTCAPTION = 2;

    // The game cursor per DPI scale (null when the art is missing), built on first use.
    readonly Dictionary<double, CursorSet?> cursorSets = new();
    readonly double normalScale;
    bool gameCursor;
    double appliedScale = double.NaN;
    bool framePending;

    /// <param name="useGameCursor">The saved cursor choice: the game's hand (built here) or the Windows cursors (nothing built).</param>
    public MainWindow(bool useGameCursor)
    {
        InitializeComponent();
        Icon = AppLogo.WindowIcon();
        var work = SystemParameters.WorkArea;
        normalScale = ShellFrame.NormalScale(work.Width, work.Height);
        // A fixed size (no SizeToContent): the Viewbox scales the shell, and the title-bar drag area scales with it.
        Width = ShellFrame.DesignWidth * normalScale;
        Height = ShellFrame.DesignHeight * normalScale;
        Chrome.CaptionHeight = ShellFrame.CaptionHeight * normalScale;
        Shell.MinimizeRequested += () => SystemCommands.MinimizeWindow(this);
        Shell.MaximizeRequested += ToggleMaximized;
        Shell.CloseRequested += Close;
        StateChanged += (_, _) => ApplyFrame();
        // The system re-sizes a maximized window when the work area changes (taskbar moved, resolution): fit again.
        SizeChanged += (_, _) =>
        {
            if (WindowState == WindowState.Maximized) ApplyFrame();
        };
        // A maximized window moved to another monitor (Win+Shift+Arrow) may keep its size in device-independent pixels,
        // so no SizeChanged follows: fit again once it has moved.
        LocationChanged += (_, _) => QueueFrame();
        SourceInitialized += (_, _) => HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(OnMessage);
        // A move to a monitor with another scale rebuilds the cursor at that size and keeps the current choice. The
        // event also bubbles up from every Image in the tree: a scale already applied is skipped, so a press is not reset.
        // The event can come before the window has moved to its new rectangle, so the frame is fitted once afterwards.
        DpiChanged += (_, e) =>
        {
            if (e.NewDpi.DpiScaleX != appliedScale) ApplyGameCursor(e.NewDpi.DpiScaleX);
            QueueFrame();
        };
        SetGameCursor(useGameCursor);
    }

    System.Windows.Shell.WindowChrome Chrome => System.Windows.Shell.WindowChrome.GetWindowChrome(this);

    /// <summary>Turns the game's hand cursor on or off (off: the Windows cursors).</summary>
    public void SetGameCursor(bool on)
    {
        gameCursor = on;
        ApplyGameCursor(VisualTreeHelper.GetDpi(this).DpiScaleX);
    }

    void ToggleMaximized() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_NCLBUTTONDBLCLK && wParam.ToInt64() == HTCAPTION)
        {
            handled = true;
            ToggleMaximized();
        }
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

    // Normal: the 1120 x 720 design at the start-up scale, the chrome at its design size in it. Maximized:
    // ShellFrame.Maximized (the shell's design size for the work area with the chrome drawn smaller in it, inset by the
    // overhang, top-aligned, the caption area down to the title bar's bottom edge). Minimized keeps whatever it had, and so
    // does a maximized window whose work area cannot be read (the next fit tries again).
    void ApplyFrame()
    {
        if (WindowState == WindowState.Minimized) return;
        if (WindowState == WindowState.Maximized)
        {
            if (WorkArea() is not { } area) return;
            var frame = ShellFrame.Maximized(area.Inset, area.Width, area.Height);
            Shell.ShowMaximized(true);
            Scaler.Margin = new Thickness(frame.Inset.Left, frame.Inset.Top, frame.Inset.Right, frame.Inset.Bottom);
            Scaler.VerticalAlignment = VerticalAlignment.Top;
            Shell.Width = frame.DesignWidth;
            Shell.Height = frame.DesignHeight;
            Shell.UseChrome(frame.ChromeFactor);
            Chrome.CaptionHeight = frame.CaptionHeight;
            return;
        }
        Shell.ShowMaximized(false);
        Scaler.Margin = new Thickness(0);
        Scaler.VerticalAlignment = VerticalAlignment.Stretch;
        Shell.Width = ShellFrame.DesignWidth;
        Shell.Height = ShellFrame.DesignHeight;
        Shell.UseChrome(1);
        Chrome.CaptionHeight = ShellFrame.CaptionHeight * normalScale;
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
