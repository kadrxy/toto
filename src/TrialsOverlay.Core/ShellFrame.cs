namespace TrialsOverlay.Core;

/// <summary>A thickness per side, in whatever unit its source used.</summary>
public readonly record struct Edges(double Left, double Top, double Right, double Bottom)
{
    /// <summary>Each side divided by <paramref name="factor"/> (device pixels to device-independent ones); a factor that is not above 0 changes nothing.</summary>
    public Edges Divided(double factor) =>
        factor > 0 ? new Edges(Left / factor, Top / factor, Right / factor, Bottom / factor) : this;
}

/// <summary>A screen rectangle by its four edges (device pixels).</summary>
public readonly record struct ScreenRect(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;
}

/// <summary>
/// Where a maximized window draws its shell (device-independent pixels from the window's top-left). The shell is scaled
/// by <see cref="Scale"/> and top-aligned inside the inset: a work area narrower than the design (5:4, portrait) leaves its
/// spare height below the page, never above the title bar, so the caption area lines up with the visible title bar.
/// </summary>
public readonly record struct MaximizedFrame(Edges Inset, double DesignWidth, double Scale)
{
    /// <summary>The title bar's top: right at the visible top of the window.</summary>
    public double ShellTop => Inset.Top;
    public double ShellWidth => DesignWidth * Scale;
    public double ShellHeight => ShellFrame.DesignHeight * Scale;
    /// <summary>The caption (drag and double-click) area, from the window's top down to the title bar's bottom edge.</summary>
    public double CaptionHeight => ShellTop + ShellFrame.CaptionHeight * Scale;
}

/// <summary>
/// The window's design size and its maximized geometry (spec E). The shell is designed at 1120 x 720 and scaled as a
/// whole. Maximized, the window fills the work area: the design height stays 720 and the design width grows to the
/// area's aspect (never below 1120; a narrower area keeps 1120, fills the width and leaves the spare height below the
/// page), and the content is inset by how far the maximized window reaches past the work area (its frame, which
/// Windows hides off screen).
/// </summary>
public static class ShellFrame
{
    public const double DesignWidth = 1120;
    public const double DesignHeight = 720;
    /// <summary>The title bar's drag area at design size.</summary>
    public const double CaptionHeight = 40;

    /// <summary>The normal window's scale: the design size fitted into the work area, never above 1.</summary>
    public static double NormalScale(double workWidth, double workHeight) =>
        Math.Min(1, Math.Min(workWidth / DesignWidth, workHeight / DesignHeight));

    /// <summary>The shell's design width for an area: 720 x its aspect, at least <see cref="DesignWidth"/> (also for an area that is not a usable size).</summary>
    public static double WideWidth(double areaWidth, double areaHeight)
    {
        if (!double.IsFinite(areaWidth) || !double.IsFinite(areaHeight) || areaWidth <= 0 || areaHeight <= 0) return DesignWidth;
        return Math.Max(DesignWidth, DesignHeight * areaWidth / areaHeight);
    }

    /// <summary>The scale that fits a shell <paramref name="designWidth"/> x 720 into the area.</summary>
    public static double Scale(double areaWidth, double areaHeight, double designWidth) =>
        Math.Min(areaWidth / designWidth, areaHeight / DesignHeight);

    /// <summary>The maximized layout for a work area of <paramref name="areaWidth"/> x <paramref name="areaHeight"/> inside <paramref name="inset"/>.</summary>
    public static MaximizedFrame Maximized(Edges inset, double areaWidth, double areaHeight)
    {
        var width = WideWidth(areaWidth, areaHeight);
        return new MaximizedFrame(inset, width, Scale(areaWidth, areaHeight, width));
    }

    /// <summary>How far <paramref name="window"/> reaches past <paramref name="work"/> on each side, never negative.</summary>
    public static Edges Overhang(ScreenRect window, ScreenRect work) => new(
        Math.Max(0, work.Left - window.Left),
        Math.Max(0, work.Top - window.Top),
        Math.Max(0, window.Right - work.Right),
        Math.Max(0, window.Bottom - work.Bottom));
}
