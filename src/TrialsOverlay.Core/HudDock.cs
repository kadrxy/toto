namespace TrialsOverlay.Core;

/// <summary>
/// The side of a piece that a part dragged over Düzen's miniature hangs on (the goal counter on the level panel, the map's line on the island).
/// Every point is in the miniature's own coordinates.
/// </summary>
public static class HudDock
{
    /// <summary>The side the point is farthest beyond, inside the piece the one whose edge is closest.</summary>
    public static HudSide Nearest(double x, double y, double left, double top, double width, double height)
    {
        var (side, most) = (HudSide.Below, y - (top + height));
        foreach (var (other, beyond) in new[] { (HudSide.Above, top - y), (HudSide.Left, left - x), (HudSide.Right, x - (left + width)) })
            if (beyond > most) (side, most) = (other, beyond);
        return side;
    }

    /// <summary><see cref="Nearest"/>, or <see cref="HudSide.Free"/> for a point farther from the piece than <paramref name="reachX"/> or <paramref name="reachY"/>.</summary>
    public static HudSide SideAt(double x, double y, double left, double top, double width, double height, double reachX, double reachY) =>
        x < left - reachX || x > left + width + reachX || y < top - reachY || y > top + height + reachY ? HudSide.Free : Nearest(x, y, left, top, width, height);
}
