namespace TrialsOverlay.Core;

/// <summary>
/// The five UI fonts of Ayarlar > Genel > Yazı tipi: the row order, each face's family name and fallback (every family ends with
/// <c>Segoe UI, Microsoft YaHei UI</c> for the scripts the face lacks), whether it ships in <c>assets/fonts</c>, and its width-match
/// factor: the size factor that draws a face wider than Inter no wider than Inter at the same font size (1 for the others).
/// </summary>
public static class FontChoices
{
    /// <summary>The row order: Inter, Segoe UI, Oswald, Courier Prime, Special Elite.</summary>
    public static IReadOnlyList<FontChoice> All { get; } =
        [FontChoice.Inter, FontChoice.SegoeUi, FontChoice.Oswald, FontChoice.CourierPrime, FontChoice.SpecialElite];

    /// <summary>The face's family name (also the name its card shows).</summary>
    public static string Family(FontChoice choice) => choice switch
    {
        FontChoice.SegoeUi => "Segoe UI",
        FontChoice.Oswald => "Oswald",
        FontChoice.CourierPrime => "Courier Prime",
        FontChoice.SpecialElite => "Special Elite",
        _ => "Inter",
    };

    /// <summary>The families after the face, for the characters it lacks.</summary>
    public static string Fallback(FontChoice choice) => choice switch
    {
        FontChoice.CourierPrime => "Consolas, Segoe UI, Microsoft YaHei UI",
        FontChoice.SegoeUi => "Microsoft YaHei UI",
        _ => "Segoe UI, Microsoft YaHei UI",
    };

    /// <summary>Whether the face ships in <c>assets/fonts</c> (Segoe UI comes with Windows).</summary>
    public static bool Bundled(FontChoice choice) => choice != FontChoice.SegoeUi;

    /// <summary>
    /// The width-match factor: the largest two-decimal factor at which the face's Latin text is no wider than Inter's, measured by the
    /// render harness's FONT-WIDTH check on fixed Turkish, German, Russian and digit lines (1 for faces no wider than Inter).
    /// </summary>
    public static double Scale(FontChoice choice) => choice switch
    {
        FontChoice.CourierPrime => 0.75,
        FontChoice.SpecialElite => 0.85,
        _ => 1,
    };
}
