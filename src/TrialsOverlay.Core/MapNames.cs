namespace TrialsOverlay.Core;

/// <summary>
/// Map names by the map code, the first two characters of a trial id (the English names as on outlasttrialsstats.com).
/// A locale file's root <c>maps</c> group names them in its language (only tr-TR so far, the game's own names).
/// </summary>
public static class MapNames
{
    static readonly (string Code, string English)[] Maps =
    {
        ("FP", "FUN PARK"),
        ("CH", "COURTHOUSE"),
        ("PS", "POLICE STATION"),
        ("OR", "ORPHANAGE"),
        ("MH", "DOCKS"),
        ("SR", "SUBURB"),
        ("TF", "TOY FACTORY"),
        ("DT", "DOWN TOWN"),
        ("SM", "SHOPPING MALL"),
        ("RE", "RESORT"),
        ("PF", "PRISON FARM"),
        ("TS", "TELEVISION STUDIO"),
        ("AE", "ESCAPE"),
    };

    /// <summary>The map codes, in the order above.</summary>
    public static IReadOnlyList<string> Codes { get; } = Maps.Select(m => m.Code).ToArray();

    /// <summary>The map's name in the active language, else its English name; null for an unknown code.</summary>
    public static string? For(string trialId)
    {
        if (trialId.Length < 2) return null;
        var code = trialId[..2].ToUpperInvariant();
        foreach (var (known, english) in Maps)
            if (known == code) return Strings.Current.Map(code) ?? english;
        return null;
    }
}
