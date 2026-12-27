using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>Turns internal modifier ids into the upper-case labels shown on the trial card and under the modifier panel's icons.</summary>
public static class ModifierNames
{
    static readonly HashSet<string> HiddenIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Escalation", "ExtractEscapePlan", "None", "HudImmersion_Escalation", "Invasion_Global", "RebirthVariator", "RebirthMysteryVariator",
    };

    // The WE_Bundle_ ids group other modifiers; the plain Bundle_ ids are modifiers the game's menu shows (ARTAN TEHDİT II).
    const string HiddenPrefix = "WE_Bundle_";

    static readonly string[] Roman = { "II", "III", "IV", "V" };

    // Split points: lower->upper, letter->digit, and the end of an acronym (NPCTraps -> NPC Traps).
    static readonly Regex SplitPoints = new(
        "(?<=[a-z])(?=[A-Z])|(?<=[A-Za-z])(?=[0-9])|(?<=[A-Z])(?=[A-Z][a-z])",
        RegexOptions.CultureInvariant);

    static readonly Regex Spaces = new(" {2,}", RegexOptions.CultureInvariant);

    public static bool IsHidden(string id) =>
        HiddenIds.Contains(id) || id.StartsWith(HiddenPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The modifier's term in the active language, upper-cased with its culture: its own term; else, for an id ending in one digit
    /// from 2 to 5 whose base (the id without that digit) has a term, that term and the level in Roman numerals
    /// (<c>LimitedItems2</c>: SINIRLI EŞYA II); else <see cref="Display"/>.
    /// </summary>
    public static string Text(string id)
    {
        var table = Strings.Current;
        if (table.Variator(id) is { } term) return term.ToUpper(table.Culture);
        var n = id.Length;
        if (n >= 2 && id[n - 1] is >= '2' and <= '5' && !char.IsAsciiDigit(id[n - 2]) && table.Variator(id[..(n - 1)]) is { } baseTerm)
            return (baseTerm + " " + Roman[id[n - 1] - '2']).ToUpper(table.Culture);
        return Display(id);
    }

    /// <summary>The id itself in words, upper-cased (for modifiers the locale files do not name).</summary>
    public static string Display(string id)
    {
        var text = SplitPoints.Replace(id.Replace('_', ' '), " ");
        return Spaces.Replace(text, " ").Trim().ToUpperInvariant();
    }
}
