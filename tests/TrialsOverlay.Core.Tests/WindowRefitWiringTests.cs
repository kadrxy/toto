using System.Text.RegularExpressions;

namespace TrialsOverlay.Core.Tests;

/// <summary>The window's refit wiring in <c>MainWindow.xaml.cs</c>, read as text (the App assembly is not referenced by the tests).</summary>
public sealed class WindowRefitWiringTests
{
    static string Compact(string text) => Regex.Replace(text, @"\s+", "");

    // Final fix wave, Important 1: the normal window takes the size its UI scale gives on the monitor it is on before it is first shown, when
    // the user lets go of a drag, after a DPI change and after a restore, never during a drag; it takes its place and size in the order
    // ShellFrame.MovesFirst gives. ShellFrame.Refit decides (UiScaleTests); this pins where the window asks it.
    [Theory]
    [InlineData("const int WM_ENTERSIZEMOVE = 0x0231;")]
    [InlineData("const int WM_EXITSIZEMOVE = 0x0232;")]
    [InlineData("?.AddHook(OnMessage); Refit(); };")]
    [InlineData("QueueFrame(); QueueRefit(); };")]
    [InlineData("else if (msg == WM_ENTERSIZEMOVE) moving = true;")]
    [InlineData("else if (msg == WM_EXITSIZEMOVE) { moving = false; QueueRefit(); }")]
    [InlineData("if (resizePending) ResizeNormal(); else QueueRefit();")]
    [InlineData("if (moving || WindowState == WindowState.Minimized) return;")]
    [InlineData("if (ShellFrame.Refit(Bounds, work, scale, WindowState == WindowState.Maximized) is { } placed) Place(placed, work);")]
    [InlineData("Place(ShellFrame.NormalWindow(Bounds, work, UiScales.Factor(scale, work.Height)), work);")]
    [InlineData("if (ShellFrame.MovesFirst(Bounds, target, work))")]
    // Final fix wave FW-m2: a move with neither a drag nor a DPI change (Win+Shift+Arrow on monitors of one DPI, a display change that
    // moves the window) refits too, once it has moved; the refit's own move (Place) queues none, so a refit never queues itself again; a
    // hidden window (closed to the background) is not refitted until it shows again.
    [InlineData("LocationChanged += (_, _) => { QueueFrame(); if (!placing) QueueRefit(); };")]
    [InlineData("IsVisibleChanged += (_, _) => { if (IsVisible) QueueRefit(); };")]
    [InlineData("refitPending = false; if (IsVisible) Refit();")]
    [InlineData("placing = true; try {")]
    [InlineData("finally { placing = false; }")]
    public void MainWindow_RefitsOnTheMonitorItIsOn(string code)
    {
        var window = Compact(File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "MainWindow.xaml.cs")));
        Assert.Contains(Compact(code), window, StringComparison.Ordinal);
    }

    // Live feedback 2026-12-24: the maximized frame follows the UI scale choice itself (Otomatik or a percent, ShellFrame.Maximized
    // decides; PlayerAndFrameTests), the shell is laid out at the frame's design width and height with layout rounding off while
    // maximized, and a Ctrl+Plus or Ctrl+Minus under Otomatik steps by what the maximized window draws: the chrome's scale, the page's
    // and the fit of the work area (UiScales.Next, rulings L26 and L32; UiScaleTests). This pins where the window and the app pass them.
    [Theory]
    [InlineData("MainWindow.xaml.cs", "var frame = ShellFrame.Maximized(area.Inset, area.Width, area.Height, scale);")]
    [InlineData("MainWindow.xaml.cs", "MaximizedScales = new MaximizedScales(frame.ChromeScale, frame.Scale, ShellFrame.Fit(area.Width, area.Height));")]
    [InlineData("MainWindow.xaml.cs", "MaximizedScales = null;")]
    [InlineData("App.xaml.cs", "UiScales.Next(_settings.Scale, window.WorkHeightDip, shortcut, window.MaximizedScales)")]
    [InlineData("ShellFit.cs", "shell.Width = frame.DesignWidth; shell.Height = frame.DesignHeight; shell.UseChrome(frame.ChromeFactor, true);")]
    [InlineData("ShellFit.cs", "shell.Width = ShellFrame.DesignWidth; shell.Height = ShellFrame.DesignHeight; shell.UseChrome(1, false);")]
    public void Window_MaximizedFrame_FollowsTheScaleChoice(string file, string code)
    {
        var text = Compact(File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", file)));
        Assert.Contains(Compact(code), text, StringComparison.Ordinal);
    }
}
