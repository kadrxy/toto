using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The one way a window state lays the shell out, shared by <see cref="MainWindow"/> and the render harness: maximized, the
/// frame's design width and height (the work area over the frame's scale, so the scaled shell meets the area's four edges) with
/// the chrome (the rail, the title bar and the bars) drawn at its <see cref="MaximizedFrame.ChromeFactor"/>, layout rounding off
/// and the restore glyph; restored, the 1184 x 720 design with the chrome at its own size, layout rounding on and the maximize
/// glyph. Where the shell sits in the window (the scaler's margin and alignment) and the caption height stay the window's.
/// </summary>
public static class ShellFit
{
    /// <summary>Lays <paramref name="shell"/> out for <paramref name="frame"/> (<see cref="ShellFrame.Maximized"/>).</summary>
    public static void Maximize(ShellView shell, MaximizedFrame frame)
    {
        shell.ShowMaximized(true);
        shell.Width = frame.DesignWidth;
        shell.Height = frame.DesignHeight;
        shell.UseChrome(frame.ChromeFactor, true);
    }

    /// <summary>Puts <paramref name="shell"/> back to the design size, the chrome at its own size.</summary>
    public static void Restore(ShellView shell)
    {
        shell.ShowMaximized(false);
        shell.Width = ShellFrame.DesignWidth;
        shell.Height = ShellFrame.DesignHeight;
        shell.UseChrome(1, false);
    }
}
