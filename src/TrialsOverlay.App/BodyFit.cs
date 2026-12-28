using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Draws an overlay element's body at its size, or smaller where it would not fit the game's area (<see cref="PanelFit.Scale"/>): the
/// modifier panel's and the level panel's one way to do it. <c>host</c> is the element the window holds, <c>body</c> its drawn part.
/// </summary>
internal static class BodyFit
{
    /// <summary>
    /// Fits a <paramref name="body"/> measured unrounded (<see cref="Round"/> off, <see cref="MeasureAfter"/>) into <paramref name="room"/>
    /// (the area in DIPs; null: no fit) at <paramref name="factor"/>. Gives its unrounded size at 100 % and the scale it is drawn at.
    /// </summary>
    public static (Size Natural, double Scale) Fit(Control host, FrameworkElement body, Size? room, double factor)
    {
        var natural = body.DesiredSize;
        var scale = room is { } area ? PanelFit.Scale((natural.Width, natural.Height), (area.Width, area.Height), factor) : factor;
        if (scale == 1)
        {
            // Drawn at 100 %: whole device pixels. A rounding change only inherits, nothing measures again by itself: every element does.
            Round(host, true);
            MeasureAfter(host, Below(body).Prepend(body));
            // Ruling (hardening B, HUD task 3 minor 1): rounded, the body can outgrow the size the fit read (a 1 DIP rim takes 2 device
            // pixels at 150 %, about 2/3 DIP more a plate; five 76 DIP cells in a row, 522.5 device pixels at 125 %, take 524). Where the
            // rounded body no longer fits its room it is drawn at 100 % unrounded: its unrounded size is what the fit read, so it fits, and
            // the scale stays what PanelFit gives. Not scaled down instead: a scale would shrink the whole panel for a device pixel or two.
            if (room is { } fitRoom && PanelFit.Scale((body.DesiredSize.Width, body.DesiredSize.Height), (fitRoom.Width, fitRoom.Height), 1) < 1)
            {
                Round(host, false);
                MeasureAfter(host, Below(body).Prepend(body));
            }
        }
        else
        {
            // Ruling (the island's, plan 2026-12-23-hud-sizing task 2, measured on the panel in task 3): no rounding under the scale. A
            // length rounded in the body's own DIPs lands off the device pixels once scaled, and the body's desired size, which the
            // window is sized and aligned by, is rounded after the transform while the body is drawn unrounded: an anchored edge up to
            // half a device pixel off the inset. The body lays itself out in its own DIPs; the window sees the drawn size.
            body.LayoutTransform = new ScaleTransform(scale, scale).Frozen();
            MeasureAfter(host, new UIElement[] { body });
        }
        return (natural, scale);
    }

    /// <summary>Layout rounding for the host and all it holds (the property inherits) and device-pixel snapping, together.</summary>
    public static void Round(UIElement host, bool on)
    {
        host.SetValue(FrameworkElement.UseLayoutRoundingProperty, on);
        host.SnapsToDevicePixels = on;
    }

    /// <summary>
    /// Measures the host with no limit after <paramref name="changed"/> changed. A clean element measured at the size it was last measured
    /// at keeps its old size without asking its children, so every element from a changed one up to the host is marked first (the host too:
    /// before its first layout the body is not yet its visual child). The host itself is measured, not the body alone: the body only joins
    /// the visual tree, and takes its window's DPI, when the host's template is built, and layout rounding makes the size depend on the DPI.
    /// </summary>
    public static void MeasureAfter(UIElement host, IEnumerable<UIElement> changed)
    {
        foreach (var element in changed)
            for (DependencyObject? at = element; at is not null && at != host; at = VisualTreeHelper.GetParent(at))
                (at as UIElement)?.InvalidateMeasure();
        host.InvalidateMeasure();
        host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    }

    // The UI elements under <root> in its visual tree.
    static IEnumerable<UIElement> Below(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is UIElement element) yield return element;
            foreach (var inner in Below(child)) yield return inner;
        }
    }
}
