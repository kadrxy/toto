namespace TrialsOverlay.Core;

/// <summary>The named places of the code trials. The names stay English in every language (owner, 2026-12-08).</summary>
public static class PlaceNames
{
    static readonly (string Key, string English)[] Table =
    {
        ("ShippingYard", "Shipping Yard"),
        ("ChemCo", "Chem Co"),
        ("TrainDepot", "Train Depot"),
    };

    static readonly IReadOnlyList<string> AllKeys = Array.ConvertAll(Table, t => t.Key);

    /// <summary>Every place key, in the order a trial lists them.</summary>
    public static IReadOnlyList<string> Keys => AllKeys;

    /// <summary>The English name of a place key, or null for an unknown key.</summary>
    public static string? English(string key)
    {
        foreach (var (k, english) in Table)
            if (string.Equals(k, key, StringComparison.Ordinal)) return english;
        return null;
    }

    /// <summary>The place keys a trial uses; ids compare without case. Only <c>MHS_MT01</c> has places so far.</summary>
    public static IReadOnlyList<string> ForTrial(string trialId) =>
        string.Equals(trialId, "MHS_MT01", StringComparison.OrdinalIgnoreCase) ? AllKeys : Array.Empty<string>();
}
