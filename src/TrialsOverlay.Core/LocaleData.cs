namespace TrialsOverlay.Core;

/// <summary>
/// One parsed locale file: its <c>meta</c> (the language's own name, the translators), the app strings and the game terms.
/// Values that are not translated yet (<c>null</c> in the file) are left out of the dictionaries.
/// </summary>
public sealed record LocaleData(
    string LanguageName,
    IReadOnlyList<string> Translators,
    IReadOnlyDictionary<string, string> App,
    IReadOnlyDictionary<string, string> Difficulties,
    IReadOnlyDictionary<string, string> Variators);
