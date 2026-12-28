using System.Globalization;
using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>
/// The UI strings of one language. An app string comes from the selected locale file, then the English file, then the
/// compiled English; a value that is blank or has a different placeholder set than the compiled one counts as missing.
/// Immutable: built once, then read from any thread.
/// </summary>
public sealed class StringTable
{
    // Declared before EnglishOnly: static fields initialise in order and building a table reads this.
    static readonly Regex Placeholder = new(@"\{([a-zA-Z][a-zA-Z0-9]*)\}", RegexOptions.CultureInvariant);

    public static StringTable EnglishOnly { get; } = Build(Locales.English, null, null);

    readonly Dictionary<string, string> _strings;
    readonly LocaleData? _selected;
    readonly LocaleData? _english;

    StringTable(string language, LocaleData? selected, LocaleData? english, IReadOnlyDictionary<string, string> compiled)
    {
        Language = language;
        // A missing or broken file means compiled English: never upper-cased with another language's rules, never right to left.
        Culture = CultureInfo.ReadOnly(Locales.Culture(selected is null ? Locales.English : language));
        RightToLeft = selected is not null && Locales.IsRightToLeft(language);
        _selected = selected;
        _english = english;
        _strings = new Dictionary<string, string>(compiled.Count, StringComparer.Ordinal);
        foreach (var (key, fallback) in compiled)
        {
            var wanted = Placeholders(fallback);
            _strings[key] = Usable(selected?.App, key, wanted) ?? Usable(english?.App, key, wanted) ?? fallback;
        }
    }

    /// <summary><paramref name="compiled"/> defaults to <see cref="EnglishText.All"/>.</summary>
    public static StringTable Build(string language, LocaleData? selected, LocaleData? english,
        IReadOnlyDictionary<string, string>? compiled = null) =>
        new(language, selected, english, compiled ?? EnglishText.All);

    /// <summary>The requested language id.</summary>
    public string Language { get; }

    /// <summary>The culture for dates and upper-casing (read-only, user overrides ignored).</summary>
    public CultureInfo Culture { get; }

    public bool RightToLeft { get; }

    /// <summary>The string for <paramref name="key"/>; a key the compiled English does not have gives <c>""</c>.</summary>
    public string Get(string key) => _strings.TryGetValue(key, out var text) ? text : "";

    /// <summary><see cref="Get"/> with each <c>{Name}</c> replaced in one pass; numbers use the invariant culture.</summary>
    public string Format(string key, params (string Name, object Value)[] values) =>
        Placeholder.Replace(Get(key), m =>
        {
            foreach (var (name, value) in values)
                if (name == m.Groups[1].Value) return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            return m.Value;
        });

    /// <summary>The difficulty's game term from the selected file, then the English file, else null.</summary>
    public string? Difficulty(string? logId) => logId is null ? null : Term(_selected?.Difficulties, _english?.Difficulties, logId);

    /// <summary>The program's game term (<c>programchain</c>: Escalation) from the selected file, then the English file, else <c>""</c>.</summary>
    public string Program(string id) => Term(_selected?.Programs, _english?.Programs, id) ?? "";

    /// <summary>
    /// The modifier's term: the selected file's <c>game.variators</c>, then its root <c>variators</c>, then the English file's
    /// <c>game.variators</c>, then its root <c>variators</c>; a blank value counts as missing; else null.
    /// </summary>
    public string? Variator(string id) =>
        Term(_selected?.Variators, _selected?.ExtraVariators, id) ?? Term(_english?.Variators, _english?.ExtraVariators, id);

    /// <summary>The trial's name from the selected file, then the English file, else null (the catalog's English name then).</summary>
    public string? Trial(string id) => Term(_selected?.Trials, _english?.Trials, id);

    /// <summary>The map's name from the selected file, then the English file, else null (<see cref="MapNames"/>' English name then).</summary>
    public string? Map(string code) => Term(_selected?.Maps, _english?.Maps, code);

    static string? Term(IReadOnlyDictionary<string, string>? selected, IReadOnlyDictionary<string, string>? english, string id) =>
        NonBlank(selected, id) ?? NonBlank(english, id);

    static string? NonBlank(IReadOnlyDictionary<string, string>? values, string key) =>
        values is not null && values.TryGetValue(key, out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;

    static string? Usable(IReadOnlyDictionary<string, string>? values, string key, HashSet<string> wanted) =>
        NonBlank(values, key) is { } text && Placeholders(text).SetEquals(wanted) ? text : null;

    static HashSet<string> Placeholders(string text) =>
        Placeholder.Matches(text).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
}
