namespace TrialsOverlay.Core;

/// <summary>Shrinks the modifier panel so it fits the game's area (spec 2026-12-23-ui-redesign-design.md, section 11).</summary>
public static class PanelFit
{
    /// <summary>
    /// DIPs kept beyond the <see cref="HudFit.Edge"/> inset: the window is the extent in whole pixels plus two (up to 3 DIP at 100 %) and
    /// must sit inside the inset.
    /// </summary>
    public const double Slack = 4;

    /// <summary>The smallest scale, so a degenerate area never gives a zero or negative one.</summary>
    public const double Least = 0.05;

    /// <summary>
    /// The panel's scale: the chosen one, or less when the panel at 100 % (<paramref name="extentAt100"/>, DIPs) would not fit the area
    /// (DIPs) kept <see cref="HudFit.Edge"/> inside it. A chosen scale that is not finite or not positive gives 1; an extent or an area
    /// that is not finite or not positive gives the chosen scale.
    /// </summary>
    public static double Scale((double Width, double Height) extentAt100, (double Width, double Height) areaDip, double chosen)
    {
        if (!double.IsFinite(chosen) || chosen <= 0) return 1;
        if (!Usable(extentAt100.Width) || !Usable(extentAt100.Height) || !Usable(areaDip.Width) || !Usable(areaDip.Height)) return chosen;
        var margin = 2 * HudFit.Edge + Slack;
        var fit = Math.Min((areaDip.Width - margin) / extentAt100.Width, (areaDip.Height - margin) / extentAt100.Height);
        return Math.Max(Least, Math.Min(chosen, fit));
    }

    static bool Usable(double value) => double.IsFinite(value) && value > 0;
}
