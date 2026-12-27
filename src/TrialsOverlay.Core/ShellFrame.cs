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
/// Where a maximized window draws its shell (device-independent pixels from the window's top-left). The shell is
/// <see cref="DesignWidth"/> x <see cref="DesignHeight"/> design px scaled by <see cref="Scale"/>, inside the inset: it fills
/// the work area in both directions (a usable area), so its page area is at least 1120 x 684 design px and may be larger in
/// both. The chrome (the rail, the title bar, the update and consent bars) is drawn at <see cref="ChromeFactor"/> of its
/// design size inside the shell, so on screen it is <see cref="ChromeScale"/>: the whole shell's scale at a fixed percent
/// (factor 1), Otomatik's step where the page is fitted to the area (below 1).
/// </summary>
public readonly record struct MaximizedFrame(Edges Inset, double DesignWidth, double DesignHeight, double Scale, double ChromeFactor)
{
    /// <summary>The title bar's top: right at the visible top of the window.</summary>
    public double ShellTop => Inset.Top;
    /// <summary>Device-independent pixels per design pixel of the chrome.</summary>
    public double ChromeScale => Scale * ChromeFactor;
    /// <summary>The rail's design width: its 64 px drawn at <see cref="ChromeFactor"/>; the page area is the rest of <see cref="DesignWidth"/>.</summary>
    public double RailWidth => ShellFrame.RailWidth * ChromeFactor;
    /// <summary>The page area's design width: the shell's less the rail's.</summary>
    public double PageAreaWidth => DesignWidth - RailWidth;
    /// <summary>The page row's design height: the shell's less the title row drawn at <see cref="ChromeFactor"/>.</summary>
    public double PageAreaHeight => DesignHeight - ShellFrame.TitleRow(ChromeFactor);
    public double ShellWidth => DesignWidth * Scale;
    public double ShellHeight => DesignHeight * Scale;
    /// <summary>The caption (drag and double-click) area, from the window's top down to the title bar's bottom edge.</summary>
    public double CaptionHeight => ShellTop + ShellFrame.CaptionHeight * ChromeScale;
    /// <summary>The page area's left edge, the rail's right edge.</summary>
    public double PageLeft => Inset.Left + ShellFrame.RailWidth * ChromeScale;
    /// <summary>The page row's top edge (the title row's bottom).</summary>
    public double PageTop => ShellTop + ShellFrame.TitleRow(ChromeFactor) * Scale;
    /// <summary>The page row's bottom edge, the shell's bottom.</summary>
    public double PageBottom => ShellTop + ShellHeight;
}

/// <summary>A normal window's scale and where it sits (the rectangle's size is the design size times the scale).</summary>
public readonly record struct NormalPlacement(double Scale, ScreenRect Rect);

/// <summary>The page art's box in design px (<see cref="ShellFrame.ArtBoxFor"/>): the art fills it, centred on the page area, its top 36 design px above the page row (<see cref="ShellFrame.ArtTop"/>).</summary>
public readonly record struct ArtBox(double Width, double Height);

/// <summary>
/// The window's design size and its maximized geometry (spec E, with the rail of the 2026-12-23 redesign). The shell is
/// designed at 1184 x 720: a 64 px rail down its left side and the 1120 px page area right of it, a 36 px title row (the
/// 40 px title bar drawn over the page's top) and a 684 px page row. Normal, it is scaled as a whole. Maximized, the
/// window fills the work area and the shell fills it in both directions (its design size is the area over its scale): at a
/// fixed percent the whole shell is drawn at that percent, capped where the 1184 x 720 shell would no longer fit, so
/// maximizing adds room and does not zoom (the owner, 2026-12-24); at Otomatik the chrome (the rail and the title bar) stays at
/// Otomatik's step of its design size and the page is fitted to the area right of it and under it. The content is inset by
/// how far the maximized window reaches past the work area (its frame, which Windows hides off screen).
/// </summary>
public static class ShellFrame
{
    /// <summary>The rail down the shell's left side at design size.</summary>
    public const double RailWidth = 64;
    /// <summary>The page area right of the rail at design size; every page lays out at this design width.</summary>
    public const double PageWidth = 1120;
    /// <summary>The whole shell at design size: the rail and the page area.</summary>
    public const double DesignWidth = RailWidth + PageWidth;
    public const double DesignHeight = 720;
    /// <summary>The title bar's drag area at design size.</summary>
    public const double CaptionHeight = 40;
    /// <summary>The title row above the page at design size (the 40 px bar overlaps the page's top 4 px).</summary>
    public const double TitleHeight = 36;
    /// <summary>The page row under the title row; every page lays out at this design height.</summary>
    public const double PageHeight = DesignHeight - TitleHeight;

    /// <summary>
    /// The normal window's scale: the design size fitted into the work area, never above the UI scale's <paramref name="factor"/>.
    /// An area that is not a usable size (NaN, infinite, empty or negative) gives the factor, at most 1.
    /// </summary>
    public static double NormalScale(double workWidth, double workHeight, double factor)
    {
        if (!double.IsFinite(workWidth) || !double.IsFinite(workHeight) || workWidth <= 0 || workHeight <= 0) return Math.Min(1, factor);
        return Math.Min(factor, Math.Min(workWidth / DesignWidth, workHeight / DesignHeight));
    }

    /// <summary>
    /// The normal window for a UI scale: its scale (<see cref="NormalScale"/>) and the rectangle of that size around the centre of
    /// <paramref name="current"/>, moved into <paramref name="work"/> (<see cref="Recentred"/>). The one rule for the start, a pick or
    /// shortcut while normal, and the restore after a pick made while maximized.
    /// </summary>
    public static NormalPlacement NormalWindow(ScreenRect current, ScreenRect work, double factor)
    {
        var scale = NormalScale(work.Width, work.Height, factor);
        return new NormalPlacement(scale, Recentred(current, DesignWidth * scale, DesignHeight * scale, work));
    }

    /// <summary>
    /// The normal window refitted to the monitor it is on now (<paramref name="work"/>, its work area): <see cref="NormalWindow"/>
    /// at the UI scale's factor for that area (Otomatik's step there, or the percent fitted into it), or null when the window
    /// keeps its size and place: it is maximized, the area is not a usable size, or it already has that size (within a
    /// device-independent pixel, as a DPI change rounds it). A window of the right size stays where it is, also partly off the
    /// area; one that must change size keeps its centre and moves the least distance into the area.
    /// </summary>
    public static NormalPlacement? Refit(ScreenRect current, ScreenRect work, UiScale scale, bool maximized)
    {
        if (maximized || !double.IsFinite(work.Width) || !double.IsFinite(work.Height) || work.Width <= 0 || work.Height <= 0) return null;
        var placed = NormalWindow(current, work, UiScales.Factor(scale, work.Height));
        var same = Math.Abs(current.Width - placed.Rect.Width) < 1 && Math.Abs(current.Height - placed.Rect.Height) < 1;
        return same ? null : placed;
    }

    /// <summary>
    /// Whether a window going from <paramref name="current"/> to <paramref name="target"/> (inside <paramref name="work"/>) takes
    /// its place before its size. It sets them one at a time, and each step must keep most of it on the monitor of
    /// <paramref name="work"/>, or it takes another monitor's DPI half way: a window that shrinks inside the area takes its size
    /// first (it shrinks within its old rectangle); one that grows, or shrinks while it reaches past the area, moves first (to
    /// the new top-left, from where the larger of the two sizes lies mostly in the area).
    /// </summary>
    public static bool MovesFirst(ScreenRect current, ScreenRect target, ScreenRect work)
    {
        var inside = current.Left >= work.Left && current.Top >= work.Top && current.Right <= work.Right && current.Bottom <= work.Bottom;
        return !(target.Width < current.Width && inside);
    }

    /// <summary>
    /// The rectangle a normal window of <paramref name="width"/> x <paramref name="height"/> takes after a scale change:
    /// the same centre as <paramref name="window"/>, then moved into <paramref name="work"/>; larger than the area, it sits at
    /// the area's top-left.
    /// </summary>
    public static ScreenRect Recentred(ScreenRect window, double width, double height, ScreenRect work)
    {
        var left = (window.Left + window.Right) / 2 - width / 2;
        var top = (window.Top + window.Bottom) / 2 - height / 2;
        left = width > work.Width ? work.Left : Math.Clamp(left, work.Left, work.Right - width);
        top = height > work.Height ? work.Top : Math.Clamp(top, work.Top, work.Bottom - height);
        return new ScreenRect(left, top, left + width, top + height);
    }

    /// <summary>The largest scale at which the whole 1184 x 720 shell fits into the area.</summary>
    public static double Fit(double areaWidth, double areaHeight) =>
        Math.Min(areaWidth / DesignWidth, areaHeight / DesignHeight);

    /// <summary>The title row's design height with the chrome drawn at <paramref name="chrome"/> of its size.</summary>
    public static double TitleRow(double chrome) => TitleHeight * chrome;

    /// <summary>
    /// Where the page art starts in the shell with the chrome at <paramref name="chrome"/>: 36 design px above the page row,
    /// as at design size, so it lines up with the live design's own copy of it (which starts there too). Its box is
    /// <see cref="ArtBoxFor"/>: 720 high at the normal window's page area, so it ends 684 design px below the page row's top
    /// (the shell's bottom at 1184 x 720); taller in a wider page area. A taller shell goes on below it in the page colour.
    /// </summary>
    public static double ArtTop(double chrome) => TitleRow(chrome) - TitleHeight;

    /// <summary>
    /// The page art's box (design px) in a page area <paramref name="pageWidth"/> design px wide, for art of
    /// <paramref name="pixelWidth"/> x <paramref name="pixelHeight"/> pixels (the live feedback of 2026-12-24, ruling L21: the art
    /// reaches both sides of the page area in every window). Up to the width the art has at 720 high (1280 for the 1920 x 1080
    /// art) it is that box, 720 high: the art drawn as at 1120, centred and cut at its sides by the page area. Wider, it is the
    /// page area's width at the art's aspect, so it grows down with it. Never narrower than the page area. A page area narrower
    /// than 1120, or of no usable width, counts as 1120; art of no usable size (none decoded) gives the page area's width at
    /// 720 high, the box the art had before.
    /// </summary>
    public static ArtBox ArtBoxFor(double pageWidth, int pixelWidth, int pixelHeight)
    {
        var width = double.IsFinite(pageWidth) ? Math.Max(PageWidth, pageWidth) : PageWidth;
        if (pixelWidth <= 0 || pixelHeight <= 0) return new ArtBox(width, DesignHeight);
        var natural = DesignHeight * pixelWidth / pixelHeight;
        return width <= natural ? new ArtBox(natural, DesignHeight) : new ArtBox(width, width * pixelHeight / pixelWidth);
    }

    /// <summary>
    /// The maximized layout for a work area of <paramref name="areaWidth"/> x <paramref name="areaHeight"/> inside
    /// <paramref name="inset"/> at the UI scale <paramref name="scale"/>. A fixed percent f draws the whole shell (chrome and
    /// pages) at s = min(f, <see cref="Fit"/>), the chrome at its own size inside it (factor 1). Otomatik (step a,
    /// <see cref="UiScales.AutoStep"/>) draws the chrome at a and fits the page right of it and under it: page scale
    /// p = min((w - 64 a) / 1120, (h - 36 a) / 684), chrome factor a / p; an area too small for the page at a scales the
    /// whole shell as one at the fit. Either way the shell fills the area: its design size is the area over its scale. An
    /// area that is not a usable size (NaN, infinite, empty or negative) gives the 1184 x 720 design at scale 1 and chrome
    /// factor 1 (never a NaN or negative scale, so never such a caption height).
    /// </summary>
    public static MaximizedFrame Maximized(Edges inset, double areaWidth, double areaHeight, UiScale scale)
    {
        if (!double.IsFinite(areaWidth) || !double.IsFinite(areaHeight) || areaWidth <= 0 || areaHeight <= 0)
            return new MaximizedFrame(inset, DesignWidth, DesignHeight, 1, 1);
        var fit = Fit(areaWidth, areaHeight);
        MaximizedFrame Filling(double drawn, double chrome) => new(inset, areaWidth / drawn, areaHeight / drawn, drawn, chrome);
        if (scale != UiScale.Auto) return Filling(Math.Min(UiScales.PercentOf(scale), fit), 1);
        var step = UiScales.AutoStep(areaHeight);
        var page = Math.Min((areaWidth - RailWidth * step) / PageWidth, (areaHeight - TitleHeight * step) / PageHeight);
        return page >= step ? Filling(page, step / page) : Filling(fit, 1);
    }

    /// <summary>How far <paramref name="window"/> reaches past <paramref name="work"/> on each side, never negative.</summary>
    public static Edges Overhang(ScreenRect window, ScreenRect work) => new(
        Math.Max(0, work.Left - window.Left),
        Math.Max(0, work.Top - window.Top),
        Math.Max(0, window.Right - work.Right),
        Math.Max(0, window.Bottom - work.Bottom));
}
