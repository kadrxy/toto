using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

// The harness is not per-monitor DPI aware, and it opens no window, so WPF never learns the awareness the app's manifest gives it. In such a
// process WPF gives an element added to a tree its parent's DPI (Visual.AddVisualChild) only when it knows the process is per-monitor aware;
// otherwise an element created after VisualTreeHelper.SetRootDpi reads the first DPI the process registered (whichever the run set first:
// 1.5 in an --island run, 2.5 in a --panel run), whatever its root says.
// A check that claims a screen's DPI wraps its work in DpiScope.PerMonitor() and, after laying out, asks Stray whether every element really
// sits at that DPI.

/// <summary>Tells WPF the process is per-monitor DPI aware for the length of a scope.</summary>
static class DpiScope
{
    /// <summary>Marks the process per-monitor aware (HwndTarget.ProcessDpiAwareness); disposing puts the old value back. Throws when WPF no longer has the member or ignores it.</summary>
    public static IDisposable PerMonitor()
    {
        const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
        var awareness = typeof(HwndTarget).GetProperty("ProcessDpiAwareness", Static)
            ?? throw new InvalidOperationException("HwndTarget.ProcessDpiAwareness is gone: the harness cannot lay anything out at a screen's DPI");
        var aware = typeof(HwndTarget).GetProperty("IsProcessPerMonitorDpiAware", Static)
            ?? throw new InvalidOperationException("HwndTarget.IsProcessPerMonitorDpiAware is gone");
        var before = awareness.GetValue(null);
        var type = Nullable.GetUnderlyingType(awareness.PropertyType) ?? awareness.PropertyType;
        awareness.SetValue(null, Enum.Parse(type, "PROCESS_PER_MONITOR_DPI_AWARE"));
        if (aware.GetValue(null) is not true)
        {
            awareness.SetValue(null, before);
            throw new InvalidOperationException("WPF does not take the process as per-monitor aware");
        }
        return new Restore(() => awareness.SetValue(null, before));
    }

    /// <summary>The first element under <paramref name="root"/> (root included, visual tree) whose DPI is not <paramref name="scale"/>, or null.</summary>
    public static DependencyObject? Stray(DependencyObject root, double scale)
    {
        if (root is Visual visual && Math.Abs(VisualTreeHelper.GetDpi(visual).DpiScaleX - scale) > 1e-9) return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (Stray(VisualTreeHelper.GetChild(root, i), scale) is { } found) return found;
        return null;
    }

    sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
