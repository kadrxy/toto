namespace TrialsOverlay.Core;

/// <summary>Which edge or centre of a frame an element hangs from, along one axis.</summary>
public enum HudAnchor
{
    Start,
    Center,
    End,
}

/// <summary>
/// Where a HUD element (the island, the modifier panel, the level panel) sits in the game's area, as fractions of it: the anchor is the third of the
/// axis the value falls in (below 1/3 the element's start edge, above 2/3 its end edge, else its centre) and the value is that
/// anchor's position over the area's size.
/// </summary>
public sealed record HudPlace(double X, double Y)
{
    public static HudPlace IslandDefault { get; } = new(0.5, 0);
    public static HudPlace PanelDefault { get; } = new(0, 1);

    /// <summary>The level panel: at the right edge, over the rig and the name the game shows in the corner.</summary>
    public static HudPlace LevelDefault { get; } = new(1, 0.85);

    /// <summary>The goal counter off the level panel: at the right edge, over that panel's default place.</summary>
    public static HudPlace GoalDefault { get; } = new(1, 0.7);

    public HudAnchor Horizontal => AnchorOf(X);
    public HudAnchor Vertical => AnchorOf(Y);

    /// <summary>Both values finite and in [0, 1].</summary>
    public bool IsValid => double.IsFinite(X) && double.IsFinite(Y) && X >= 0 && X <= 1 && Y >= 0 && Y <= 1;

    internal static HudAnchor AnchorOf(double v) => v < 1.0 / 3 ? HudAnchor.Start : v > 2.0 / 3 ? HudAnchor.End : HudAnchor.Center;
}

/// <summary>Turns a <see cref="HudPlace"/> into a position and back.</summary>
public static class HudFit
{
    /// <summary>The gap kept between an element and the area's edges, in DIPs.</summary>
    public const double Edge = 14;

    /// <summary>
    /// The element's left and top in DIPs (pixels divided by <paramref name="scale"/>) for a game area in device pixels, kept
    /// <see cref="Edge"/> inside it; an element larger than the inset area sits at the inset's start.
    /// </summary>
    public static (double Left, double Top) Place(ScreenRect areaPx, double scale, HudPlace place, double widthDip, double heightDip)
    {
        if (!(scale > 0)) scale = 1;
        return Fit(areaPx.Left, areaPx.Top, areaPx.Right, areaPx.Bottom, scale, place, widthDip, heightDip, Edge);
    }

    /// <summary>The same in DIPs for an area given as a frame (left, top, width, height) and its own inset.</summary>
    public static (double Left, double Top) Place(double areaLeft, double areaTop, double areaWidth, double areaHeight, HudPlace place,
        double width, double height, double edge) =>
        Fit(areaLeft, areaTop, areaLeft + areaWidth, areaTop + areaHeight, 1, place, width, height, edge);

    /// <summary>
    /// The inverse of <see cref="Place(double, double, double, double, HudPlace, double, double, double)"/> for a rectangle in a frame
    /// at the origin: the anchor by the thirds of the rectangle's centre, the value from that anchor's edge or centre over the frame
    /// size, clamped to [0, 1].
    /// </summary>
    public static HudPlace PlaceOf(double left, double top, double width, double height, double frameWidth, double frameHeight) =>
        new(Along(left, width, frameWidth), Along(top, height, frameHeight));

    static double Along(double start, double size, double frame)
    {
        if (!(frame > 0)) return 0;
        var anchor = HudPlace.AnchorOf((start + size / 2) / frame);
        var at = anchor switch { HudAnchor.Start => start, HudAnchor.End => start + size, _ => start + size / 2 };
        return Math.Clamp(at / frame, 0, 1);
    }

    static (double, double) Fit(double l, double t, double r, double b, double scale, HudPlace place, double w, double h, double edge) =>
        (Axis(l, r, scale, place.X, w, edge), Axis(t, b, scale, place.Y, h, edge));

    static double Axis(double start, double end, double scale, double v, double size, double edge)
    {
        var at = (start + v * (end - start)) / scale;
        var pos = HudPlace.AnchorOf(v) switch { HudAnchor.Start => at, HudAnchor.End => at - size, _ => at - size / 2 };
        var min = start / scale + edge;
        var max = end / scale - edge - size;
        return max < min ? min : Math.Clamp(pos, min, max);
    }
}

/// <summary>Magnetic alignment for a dragged HUD element inside its frame (the layout editor).</summary>
public static class HudSnap
{
    /// <summary>How close (DIPs) a centre or an edge must come to a guide to snap to it.</summary>
    public const double Threshold = 8;

    /// <summary>
    /// A centre within <see cref="Threshold"/> of the frame's centre line snaps to it and raises that guide; otherwise an edge within
    /// <see cref="Threshold"/> of the inset edge snaps to it; then the result is clamped inside the inset frame; a guide is raised only if the clamped result is still the snapped centre. The vertical guide
    /// is the frame's vertical centre line (horizontal snap), the horizontal guide its horizontal one.
    /// </summary>
    public static (double Left, double Top, bool VerticalGuide, bool HorizontalGuide) Snap(double left, double top, double width, double height,
        double frameWidth, double frameHeight, double edge)
    {
        var (l, v) = Axis(left, width, frameWidth, edge);
        var (t, h) = Axis(top, height, frameHeight, edge);
        return (l, t, v, h);
    }

    static (double, bool) Axis(double pos, double size, double frame, double edge)
    {
        var guide = false;
        if (Math.Abs(pos + size / 2 - frame / 2) <= Threshold) { pos = frame / 2 - size / 2; guide = true; }
        else if (Math.Abs(pos - edge) <= Threshold) pos = edge;
        else if (Math.Abs(pos + size - (frame - edge)) <= Threshold) pos = frame - edge - size;
        var max = frame - edge - size;
        var placed = max < edge ? edge : Math.Clamp(pos, edge, max);
        // The guide is true only if the clamp left the element on the snapped centre.
        return (placed, guide && placed == frame / 2 - size / 2);
    }
}
