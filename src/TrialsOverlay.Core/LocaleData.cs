namespace TrialsOverlay.Core;

/// <summary>
/// One parsed locale file: its <c>meta</c> (the language's own name, the translators), the app strings, the game terms and
/// the trial names. Values that are not translated yet (<c>null</c> in the file) are left out of the dictionaries.
/// </summary>
public sealed record LocaleData(
    string LanguageName,
    IReadOnlyList<string> Translators,
    IReadOnlyDictionary<string, string> App,
    IReadOnlyDictionary<string, string> Difficulties,
    IReadOnlyDictionary<string, string> Variators)
{
    /// <summary>The game's program names by lower-case id (<c>programchain</c>); empty when absent.</summary>
    public IReadOnlyDictionary<string, string> Programs { get; init; } = new Dictionary<string, string>();

    /// <summary>The root <c>trials</c> group: a trial id (the catalog's spelling) to its name in this language; empty when absent.</summary>
    public IReadOnlyDictionary<string, string> Trials { get; init; } = new Dictionary<string, string>();

    /// <summary>The root <c>maps</c> group: a map code (<see cref="MapNames.Codes"/>) to its name in this language, upper case; empty when absent.</summary>
    public IReadOnlyDictionary<string, string> Maps { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// The root <c>variators</c> group: a modifier id to its term in this language, for terms the game's export lacks (the import
    /// rewrites only <c>game</c>, so this group survives it); <see cref="Variators"/> wins over it. Empty when absent.
    /// </summary>
    public IReadOnlyDictionary<string, string> ExtraVariators { get; init; } = new Dictionary<string, string>();
}
