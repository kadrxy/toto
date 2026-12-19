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
/// by <see cref="Scale"/> (the page's scale) and top-aligned inside the inset: a work area narrower than the design (5:4,
/// portrait) leaves its spare height below the page, never above the title bar, so the caption area lines up with the
/// visible title bar. The chrome (title bar, update and consent bars) is drawn at <see cref="ChromeFactor"/> of its design
/// size inside the shell, so on screen it is <see cref="ChromeScale"/> = min(1, <see cref="Scale"/>): never larger than at
/// design size, never larger than the page.
/// </summary>
public readonly record struct MaximizedFrame(Edges Inset, double DesignWidth, double Scale, double ChromeFactor)
{
    /// <summary>The title bar's top: right at the visible top of the window.</summary>
    public double ShellTop => Inset.Top;
    /// <summary>Device-independent pixels per design pixel of the chrome.</summary>
    public double ChromeScale => Scale * ChromeFactor;
    /// <summary>The shell's design height: the 684 page row under the title row drawn at <see cref="ChromeFactor"/>.</summary>
    public double DesignHeight => ShellFrame.PageHeight + ShellFrame.TitleRow(ChromeFactor);
    public double ShellWidth => DesignWidth * Scale;
    public double ShellHeight => DesignHeight * Scale;
    /// <summary>The caption (drag and double-click) area, from the window's top down to the title bar's bottom edge.</summary>
    public double CaptionHeight => ShellTop + ShellFrame.CaptionHeight * ChromeScale;
    /// <summary>The page row's top edge (the title row's bottom).</summary>
    public double PageTop => ShellTop + ShellFrame.TitleRow(ChromeFactor) * Scale;
    /// <summary>The page row's bottom edge, the shell's bottom.</summary>
    public double PageBottom => PageTop + ShellFrame.PageHeight * Scale;
}

/// <summary>
/// The window's design size and its maximized geometry (spec E). The shell is designed at 1120 x 720: a 36 px title row
/// (the 40 px title bar drawn over the page's top) and a 684 px page row. Normal, it is scaled as a whole. Maximized, the
/// window fills the work area and the chrome stays at its design size: the page row keeps its 684 design height and a
/// design width of 1120 or the area's aspect, and scales to fill the area under a title bar of 40 device-independent
/// pixels (a narrower area fills the width and leaves the spare height below the page). An area too small for the page at
/// scale 1 scales the whole 720 shell as one, as at design size. The content is inset by how far the maximized window
/// reaches past the work area (its frame, which Windows hides off screen).
/// </summary>
public static class ShellFrame
{
    public const double DesignWidth = 1120;
    public const double DesignHeight = 720;
    /// <summary>The title bar's drag area at design size.</summary>
    public const double CaptionHeight = 40;
    /// <summary>The title row above the page at design size (the 40 px bar overlaps the page's top 4 px).</summary>
    public const double TitleHeight = 36;
    /// <summary>The page row under the title row; every page lays out at this design height.</summary>
    public const double PageHeight = DesignHeight - TitleHeight;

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

    /// <summary>The title row's design height with the chrome drawn at <paramref name="chrome"/> of its size.</summary>
    public static double TitleRow(double chrome) => TitleHeight * chrome;

    /// <summary>
    /// Where the page art (720 high) starts in the shell with the chrome at <paramref name="chrome"/>: 36 design px above
    /// the page row, as at design size, so it lines up with the live design's own copy of it and ends at the shell's bottom.
    /// </summary>
    public static double ArtTop(double chrome) => TitleRow(chrome) - TitleHeight;

    /// <summary>The maximized layout for a work area of <paramref name="areaWidth"/> x <paramref name="areaHeight"/> inside <paramref name="inset"/>.</summary>
    public static MaximizedFrame Maximized(Edges inset, double areaWidth, double areaHeight)
    {
        // The page's scale under a title row at design size; the chrome then draws at 1 / page of its design size. Both
        // sides must be finite: one infinite side alone still gives a finite page scale (from the other side).
        var page = Math.Min(areaWidth / DesignWidth, (areaHeight - TitleHeight) / PageHeight);
        if (double.IsFinite(areaWidth) && double.IsFinite(areaHeight) && page >= 1) return new MaximizedFrame(inset, Math.Max(DesignWidth, areaWidth / page), page, 1 / page);
        // Too small for that (or not a usable size): the whole shell scales as one, chrome and page alike.
        var width = WideWidth(areaWidth, areaHeight);
        return new MaximizedFrame(inset, width, Scale(areaWidth, areaHeight, width), 1);
    }

    /// <summary>How far <paramref name="window"/> reaches past <paramref name="work"/> on each side, never negative.</summary>
    public static Edges Overhang(ScreenRect window, ScreenRect work) => new(
        Math.Max(0, work.Left - window.Left),
        Math.Max(0, work.Top - window.Top),
        Math.Max(0, window.Right - work.Right),
        Math.Max(0, window.Bottom - work.Bottom));
}
