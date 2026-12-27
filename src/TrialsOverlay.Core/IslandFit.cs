namespace TrialsOverlay.Core;

/// <summary>
/// How wide the island may grow, the game's area and an overlay window's size (spec 2026-12-18-dynamic-island-design.md); where an
/// overlay window sits is <see cref="HudFit.Place(ScreenRect, double, HudPlace, double, double)"/>'s alone.
/// </summary>
public static class IslandFit
{
    /// <summary>The widest the pill grows, in DIPs.</summary>
    public const double WidthLimit = 960;

    /// <summary>Half the area's width (DIPs), up to <see cref="WidthLimit"/>: the pill never covers the screen.</summary>
    public static double MaxWidth(double areaWidthDip) => Math.Min(areaWidthDip / 2, WidthLimit);

    /// <summary>
    /// The widest the pill's own layout may be at island size <paramref name="size"/> (a factor): <see cref="MaxWidth"/> divided by it, so
    /// the scaled pill never passes <see cref="MaxWidth"/>; a size that is not finite or not positive gives <see cref="MaxWidth"/>.
    /// </summary>
    public static double Cap(double areaWidthDip, double size) =>
        MaxWidth(areaWidthDip) / (double.IsFinite(size) && size > 0 ? size : 1);

    /// <summary>
    /// The game's rectangle clipped to its monitor (device pixels); the whole monitor when the game's rectangle is unknown or
    /// does not meet the monitor.
    /// </summary>
    public static ScreenRect Area(ScreenRect? gamePx, ScreenRect monitorPx)
    {
        if (gamePx is not { } game) return monitorPx;
        var clipped = new ScreenRect(Math.Max(game.Left, monitorPx.Left), Math.Max(game.Top, monitorPx.Top),
            Math.Min(game.Right, monitorPx.Right), Math.Min(game.Bottom, monitorPx.Bottom));
        return clipped.Width > 0 && clipped.Height > 0 ? clipped : monitorPx;
    }

    /// <summary>
    /// The window's width or height (DIPs) for a pill extent of <paramref name="extentDip"/>: whole device pixels with at least two to spare.
    /// The window lays the pill out in exactly its client size; in a window of exactly the extent the title's column gets its width rounded
    /// down to a device pixel and the title ends in an ellipsis with room to spare (RenderPreview <c>ISLAND-CHECK window-control</c> shows it),
    /// and at 150 % one pixel to spare still left most Compact, Lobby and folded titles a pixel short (task 5, the pill laid out in its window).
    /// </summary>
    public static double WindowSize(double extentDip, double scale)
    {
        if (!(scale > 0)) scale = 1;
        return (Math.Ceiling(extentDip * scale - 1e-9) + 2) / scale;
    }
}
