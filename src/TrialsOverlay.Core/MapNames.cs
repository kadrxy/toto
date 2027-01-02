namespace TrialsOverlay.Core;

/// <summary>
/// Map names by the map code, the first two characters of a trial id (the English names as on outlasttrialsstats.com), plus the
/// levels the log names in place of a trial id (<see cref="Levels"/>). A locale file's root <c>maps</c> group names them in its
/// language (only tr-TR so far, the game's own names and the owner's).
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
        ("BL", "BUNKER LABORATORY"),
        ("HAVANA", "MANSION"),
    };

    // Levels the log names in place of a trial id, by the level's name (any case; any difficulty suffix after an underscore): their
    // map code and their English title. release2_havana_hard is the Malikane map and its run is titled Malikane too (the owner,
    // 2026-12-24, in a run the log named release2_havana_hard: the name had been put on release2_congo by mistake on 2026-12-23, so
    // release2_congo has no map name until the owner names it). release2_saigon_hard is Malikane too (the
    // owner, 2026-12-28), and so is release2_morphogenic_hard: the log gives both the stage MansionEscape2 (2026-12-28). A level code is longer than two letters, so a trial id's prefix never matches it.
    static readonly (string Level, string Code, string Title)[] Levels =
    {
        ("release2_havana", "HAVANA", "Mansion"),
        ("release2_saigon", "HAVANA", "Mansion"),
        ("release2_morphogenic", "HAVANA", "Mansion"),
    };

    const string Rebirth = "Rebirth";

    /// <summary>The map codes, in the order above.</summary>
    public static IReadOnlyList<string> Codes { get; } = Maps.Select(m => m.Code).ToArray();

    /// <summary>The known level names (<see cref="Levels"/>): a locale file's <c>trials</c> group may title them.</summary>
    public static IReadOnlyList<string> LevelNames { get; } = Levels.Select(l => l.Level).ToArray();

    /// <summary>
    /// The title of a run the log names by a known level (<see cref="Levels"/>, such as <c>release2_havana_hard</c>): the level's
    /// name in the active language's <c>trials</c> group, else its English title, and what it is: a Rebirth (Malikâne · Rebirth, the word
    /// in every language; a Rebirth on a level without a name is just Rebirth). A Hunt run (<see cref="HuntCode"/>) is titled by its
    /// map and the mode, in the game menu's order (Polis Karakolu · Av). Null for any other id.
    /// </summary>
    public static string? LevelTitle(string id)
    {
        foreach (var (level, _, title) in Levels)
            if (IsLevel(id, level)) return (Strings.Current.Trial(level) ?? title) + " · " + Rebirth;
        if (XpRules.IsRebirthTrial(id)) return Rebirth;
        return HuntCode(id) is { } code ? HuntTitle(code) : null;
    }

    /// <summary>
    /// The map code of a Hunt run's id, which names a map and no trial: two or three letters, then <c>_Hunt</c> at the end, in any case
    /// (<c>PSB_hunt</c>, <c>SMC_Hunt</c>, <c>PSB_QuarantineLight_Hunt</c>). Null for any other id and for an unknown map code.
    /// </summary>
    public static string? HuntCode(string id)
    {
        var bar = id.IndexOf('_');
        if (bar is < 2 or > 3 || !id.EndsWith("_Hunt", StringComparison.OrdinalIgnoreCase)) return null;
        for (var i = 0; i < bar; i++)
            if (!char.IsAsciiLetter(id[i])) return null;
        var code = id[..2].ToUpperInvariant();
        return Maps.Any(m => m.Code == code) ? code : null;
    }

    // The map names are held in upper case; a title is written like the trial names.
    static string HuntTitle(string code)
    {
        var table = Strings.Current;
        var (name, culture) = table.Map(code) is { } local
            ? (local, table.Culture)
            : (Maps.First(m => m.Code == code).English, System.Globalization.CultureInfo.InvariantCulture);
        return culture.TextInfo.ToTitleCase(name.ToLower(culture)) + " · " + (table.Variator("Hunt") ?? "Hunt");
    }

    /// <summary>The line under a trial's title: the map's name (<see cref="For"/>), after the stage in an Escalation run ("Stage 21 · COURTHOUSE").</summary>
    public static string? Line(string trialId, int? stage)
    {
        var map = For(trialId);
        if (stage is not { } n) return map;
        return map is null ? WindowText.EscalationStage(n) : WindowText.EscalationStage(n) + " · " + map;
    }

    /// <summary>
    /// The map's name in the active language, else its English name. For a known level name (<see cref="Levels"/>, such as
    /// <c>release2_havana_hard</c>), an id the catalog knows (any case) or an id shaped like a trial (<see cref="IsTrialShaped"/>);
    /// null for any other id and for an unknown map code. (Null for a Hunt run too: its title already names the map.)
    /// </summary>
    public static string? For(string trialId)
    {
        var code = LevelCode(trialId);
        if (code is null)
        {
            if (TrialCatalog.CanonicalId(trialId) is null && !IsTrialShaped(trialId)) return null;
            code = trialId[..2].ToUpperInvariant();
        }
        foreach (var (known, english) in Maps)
            if (known == code) return Strings.Current.Map(code) ?? english;
        return null;
    }

    // The map code of a known level name: the name itself or the name, an underscore and a suffix (the difficulty).
    static string? LevelCode(string id)
    {
        foreach (var (level, code, _) in Levels)
            if (IsLevel(id, level)) return code;
        return null;
    }

    static bool IsLevel(string id, string level) =>
        id.StartsWith(level, StringComparison.OrdinalIgnoreCase) && (id.Length == level.Length || id[level.Length] == '_');

    // XX_Trial, XX_MTnn, XXX_MTnn (and XXX_Trial): two or three upper-case ASCII letters, an underscore, then "Trial" or "MT" and two
    // digits, as every trial id the game logs.
    static bool IsTrialShaped(string id)
    {
        var bar = id.IndexOf('_');
        if (bar is < 2 or > 3) return false;
        for (var i = 0; i < bar; i++)
            if (id[i] is < 'A' or > 'Z') return false;
        var rest = id[(bar + 1)..];
        return rest == "Trial" || (rest.Length == 4 && rest.StartsWith("MT", StringComparison.Ordinal) && char.IsAsciiDigit(rest[2]) && char.IsAsciiDigit(rest[3]));
    }
}
