using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>Turns internal modifier ids into the upper-case labels shown on the trial card.</summary>
public static class ModifierNames
{
    static readonly HashSet<string> HiddenIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Escalation", "ExtractEscapePlan", "None", "HudImmersion_Escalation", "Invasion_Global", "RebirthVariator", "RebirthMysteryVariator",
    };

    const string HiddenPrefix = "WE_Bundle_";
    const string BundlePrefix = "Bundle_";

    // Split points: lower->upper, letter->digit, and the end of an acronym (NPCTraps -> NPC Traps).
    static readonly Regex SplitPoints = new(
        "(?<=[a-z])(?=[A-Z])|(?<=[A-Za-z])(?=[0-9])|(?<=[A-Z])(?=[A-Z][a-z])",
        RegexOptions.CultureInvariant);

    static readonly Regex Spaces = new(" {2,}", RegexOptions.CultureInvariant);

    public static bool IsHidden(string id) =>
        HiddenIds.Contains(id) || id.StartsWith(HiddenPrefix, StringComparison.OrdinalIgnoreCase)
        || id.StartsWith(BundlePrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>The modifier's game term in the active language, upper-cased with its culture; else <see cref="Display"/>.</summary>
    public static string Text(string id)
    {
        var table = Strings.Current;
        return table.Variator(id)?.ToUpper(table.Culture) ?? Display(id);
    }

    /// <summary>The id itself in words, upper-cased (for modifiers the locale files do not name).</summary>
    public static string Display(string id)
    {
        var text = SplitPoints.Replace(id.Replace('_', ' '), " ");
        return Spaces.Replace(text, " ").Trim().ToUpperInvariant();
    }
}
