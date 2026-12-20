namespace TrialsOverlay.Core;

/// <summary>Where the island sits and how wide it may grow (spec 2026-12-18-dynamic-island-design.md).</summary>
public static class IslandFit
{
    /// <summary>The gap between the top of the game's area and the pill, in DIPs.</summary>
    public const double Top = 14;

    /// <summary>The widest the pill grows, in DIPs.</summary>
    public const double WidthLimit = 960;

    /// <summary>Half the area's width (DIPs), up to <see cref="WidthLimit"/>: the pill never covers the screen.</summary>
    public static double MaxWidth(double areaWidthDip) => Math.Min(areaWidthDip / 2, WidthLimit);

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
    /// The window's width or height (DIPs) for a pill extent of <paramref name="extentDip"/>: whole device pixels with at least one to spare.
    /// The window lays the pill out in exactly its client size; in a window of exactly the extent the title's column gets its width rounded
    /// down to a device pixel and the title ends in an ellipsis with room to spare (RenderPreview <c>ISLAND-CHECK window-control</c> shows it).
    /// </summary>
    public static double WindowSize(double extentDip, double scale)
    {
        if (!(scale > 0)) scale = 1;
        return (Math.Ceiling(extentDip * scale - 1e-9) + 1) / scale;
    }

    /// <summary>The pill's left and top in DIPs (pixels divided by <paramref name="scale"/>): centred on the area, <see cref="Top"/> below its top.</summary>
    public static (double Left, double Top) Place(ScreenRect areaPx, double scale, double widthDip)
    {
        if (!(scale > 0)) scale = 1;
        return ((areaPx.Left + areaPx.Right) / 2 / scale - widthDip / 2, areaPx.Top / scale + Top);
    }
}
