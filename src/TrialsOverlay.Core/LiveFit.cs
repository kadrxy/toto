namespace TrialsOverlay.Core;

/// <summary>
/// How much the live page's layout (the design's fixed size) is scaled to fit the room left under the bars (final review
/// M3, review S2d-r2 I1): uniformly and only down. A room that holds it (within half a pixel), or one with no usable size
/// (infinite, not a number, zero or less), gives exactly 1, so a layout that fits is drawn untouched.
/// </summary>
public static class LiveFit
{
    const double Slack = 0.5;

    public static double Scale(double roomWidth, double roomHeight, double width, double height)
    {
        var scale = Math.Min(Ratio(roomWidth, width), Ratio(roomHeight, height));
        return scale >= 1 ? 1 : scale;
    }

    // One side's ratio: 1 when the room holds it or has no usable size.
    static double Ratio(double room, double size)
    {
        if (!double.IsFinite(room) || room <= 0 || !double.IsFinite(size) || size <= 0 || room >= size - Slack) return 1;
        return room / size;
    }
}
