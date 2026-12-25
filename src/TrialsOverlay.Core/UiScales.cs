using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>A key that changes the UI scale: one step larger or smaller, or back to Otomatik.</summary>
public enum ScaleShortcut
{
    Larger,
    Smaller,
    Reset,
}

/// <summary>
/// What a maximized window draws (device-independent pixels per design pixel): the chrome at <paramref name="Chrome"/>
/// (<see cref="MaximizedFrame.ChromeScale"/>), the page at <paramref name="Page"/> (<see cref="MaximizedFrame.Scale"/>), and
/// <paramref name="Fit"/>, the largest scale the whole shell fits its work area at (<see cref="ShellFrame.Fit"/>).
/// </summary>
public readonly record struct MaximizedScales(double Chrome, double Page, double Fit);

/// <summary>The UI scale's rules: what each choice means for a work area, the shortcut steps and the label of a choice.</summary>
public static class UiScales
{
    /// <summary>The fixed choices, 50 to 150 percent in order (Otomatik is not among them).</summary>
    public static IReadOnlyList<UiScale> Percents { get; } =
        [UiScale.Percent50, UiScale.Percent75, UiScale.Percent100, UiScale.Percent125, UiScale.Percent150];

    /// <summary>The factor of a fixed choice (Otomatik gives 1; its factor depends on the screen, see <see cref="Factor"/>).</summary>
    public static double PercentOf(UiScale scale) => scale switch
    {
        UiScale.Percent50 => 0.5,
        UiScale.Percent75 => 0.75,
        UiScale.Percent100 => 1,
        UiScale.Percent125 => 1.25,
        UiScale.Percent150 => 1.5,
        _ => 1,
    };

    /// <summary>
    /// What Otomatik picks: the largest of 1.5 and 1.25 whose design height of 720 takes at most 72 % of the work area's
    /// height (device-independent pixels), else 1. An area that is not a usable size gives 1.
    /// </summary>
    public static double AutoStep(double workHeightDip)
    {
        foreach (var step in new[] { 1.5, 1.25 })
            if (720 * step <= 0.72 * workHeightDip) return step;
        return 1.0;
    }

    /// <summary>The factor of a choice on a work area of <paramref name="workHeightDip"/>: Otomatik's step, else the percent.</summary>
    public static double Factor(UiScale scale, double workHeightDip) =>
        scale == UiScale.Auto ? AutoStep(workHeightDip) : PercentOf(scale);

    /// <summary>
    /// The choice a shortcut gives: Reset is Otomatik, also when it already is (the window then takes Otomatik's size for the
    /// monitor it is on now); Larger and Smaller move one place in <see cref="Percents"/> from the current factor, null past
    /// either end (the key does nothing there). A fixed percent steps from its percent, maximized or not. Under Otomatik in a
    /// maximized window (<paramref name="maximized"/>, null for a normal window) the chrome is drawn at c and the page at p
    /// (c &lt;= fit &lt;= p) while a percent f would draw both at m = min(f, fit), so the step goes by what is drawn: Larger
    /// (ruling L32) gives the smallest percent at or above the fit, the whole shell at the fit (the chrome grows, the page stays
    /// within a hair), only when the fit is above c; Smaller (ruling L26) the largest percent whose m is at most c and below p;
    /// null when none is (compared within 1e-6). On the owner's display (c 1, p 1.28, fit 1.27): Larger 150 %, Smaller 100 %.
    /// Scales that are not usable numbers are ignored (the step starts from the factor, as in a normal window).
    /// </summary>
    public static UiScale? Next(UiScale current, double workHeightDip, ScaleShortcut shortcut, MaximizedScales? maximized = null)
    {
        if (shortcut == ScaleShortcut.Reset) return UiScale.Auto;
        var larger = shortcut == ScaleShortcut.Larger;
        if (current == UiScale.Auto && maximized is { } drawn && Usable(drawn)) return ByWhatIsDrawn(drawn, larger);
        var factor = Factor(current, workHeightDip);
        foreach (var choice in larger ? Percents : Percents.Reverse())
        {
            var percent = PercentOf(choice);
            if (larger ? percent > factor + 1e-9 : percent < factor - 1e-9) return choice;
        }
        return null;
    }

    // Two drawn scales this close are the same scale (a percent's m against the chrome's or the page's scale).
    const double SameScale = 1e-6;

    static bool Usable(MaximizedScales drawn) =>
        double.IsFinite(drawn.Chrome) && drawn.Chrome > 0 && double.IsFinite(drawn.Page) && drawn.Page > 0 && double.IsFinite(drawn.Fit) && drawn.Fit > 0;

    // Maximized under Otomatik. Larger: no percent draws above the fit and the page is never below it, so the largest picture a percent
    // gives is the whole shell at the fit; the first percent upwards that reaches it, when that grows the chrome (so Larger never
    // shrinks the page). Smaller: the first percent downwards whose m is at most the chrome and below the page (so it never enlarges
    // the chrome and always shrinks the page).
    static UiScale? ByWhatIsDrawn(MaximizedScales drawn, bool larger)
    {
        if (larger)
        {
            if (drawn.Fit <= drawn.Chrome + SameScale) return null;
            foreach (var choice in Percents)
                if (PercentOf(choice) >= drawn.Fit - SameScale) return choice;
            return null;
        }
        foreach (var choice in Percents.Reverse())
        {
            var m = Math.Min(PercentOf(choice), drawn.Fit);
            if (m <= drawn.Chrome + SameScale && m < drawn.Page - SameScale) return choice;
        }
        return null;
    }

    /// <summary>The text of a choice in <paramref name="language"/>: Otomatik's word, else the percent as the language writes it.</summary>
    public static string Label(UiScale scale, string language) => scale == UiScale.Auto
        ? WindowText.ScaleAuto
        : Locales.WithoutFormatCharacters(PercentOf(scale).ToString("P0", Locales.Culture(language)));
}
