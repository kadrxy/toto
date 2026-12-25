namespace TrialsOverlay.Core;

/// <summary>
/// The size of Düzen's miniature of the game screen (Ayarlar > Düzen; the live feedback of 2026-12-24, ruling L18). In a page area of the
/// design size (<see cref="ShellFrame.PageWidth"/> x <see cref="ShellFrame.PageHeight"/>, the normal window) the miniature's box is
/// <see cref="BoxWidth"/> x <see cref="BoxHeight"/>: the 1000 px column less the 24 px gap and the 356 px controls column, and the height
/// the page has always given it. A larger page area (a maximized window draws its shell at the chosen percent and gets more design px)
/// grows the box by exactly what it has beyond the design size, in width and in height each; the box is never below 620 x 428. The
/// miniature is the game area's aspect fitted into the box, so the side and bottom margins stay what they are in the normal window.
/// </summary>
public static class MiniatureFit
{
    /// <summary>The miniature's box in a page area of the design size, in design px.</summary>
    public const double BoxWidth = 620, BoxHeight = 428;

    /// <summary>
    /// The box for a page area of <paramref name="pageWidth"/> x <paramref name="pageHeight"/> design px: 620 x 428 grown by what each side
    /// has beyond 1120 x 684, never smaller. A side that is not a usable size (NaN, infinite, empty or negative) adds nothing.
    /// </summary>
    public static (double Width, double Height) Box(double pageWidth, double pageHeight) =>
        (BoxWidth + Beyond(pageWidth, ShellFrame.PageWidth), BoxHeight + Beyond(pageHeight, ShellFrame.PageHeight));

    /// <summary>
    /// The miniature's scale (its width over the game area's width in DIPs): the area's aspect fitted into <see cref="Box"/> for the page
    /// area. In a page area of the design size or smaller it is today's min(620 / w, 428 / h) exactly. An area that is not a usable size is
    /// taken as 1920 x 1080, the page's own stand-in.
    /// </summary>
    public static double Scale(double pageWidth, double pageHeight, double areaWidth, double areaHeight)
    {
        if (!Usable(areaWidth) || !Usable(areaHeight)) (areaWidth, areaHeight) = (1920, 1080);
        var (width, height) = Box(pageWidth, pageHeight);
        return Math.Min(width / areaWidth, height / areaHeight);
    }

    static double Beyond(double side, double design) => Usable(side) ? Math.Max(0, side - design) : 0;

    static bool Usable(double value) => double.IsFinite(value) && value > 0;
}
