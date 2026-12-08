namespace TrialsOverlay.Core;

/// <summary>One line of the translators card: the language's native name and its translators joined by ", ".</summary>
public sealed record TranslatorRow(string Language, string Names);

/// <summary>One group of the translators section: the languages (native names, picker order) that share the same translators.</summary>
public sealed record TranslatorGroup(IReadOnlyList<string> Languages, string Names);

/// <summary>The rows of the translators card, built from the locale files.</summary>
public static class TranslatorList
{
    /// <summary>One row per language in picker order; a missing file or an empty translators list gives no row.</summary>
    public static IReadOnlyList<TranslatorRow> Rows(Func<string, LocaleData?> load)
    {
        var rows = new List<TranslatorRow>();
        foreach (var id in Locales.All)
        {
            var translators = load(id)?.Translators;
            if (translators is null || translators.Count == 0) continue;
            rows.Add(new TranslatorRow(Locales.NativeName(id), string.Join(", ", translators)));
        }
        return rows;
    }

    /// <summary>The rows grouped by their translators, in the order each group first appears (its languages in row order).</summary>
    public static IReadOnlyList<TranslatorGroup> Groups(IReadOnlyList<TranslatorRow> rows)
    {
        var groups = new List<(List<string> Languages, string Names)>();
        foreach (var row in rows)
        {
            var index = groups.FindIndex(g => g.Names == row.Names);
            if (index < 0) groups.Add((new List<string> { row.Language }, row.Names));
            else groups[index].Languages.Add(row.Language);
        }
        return groups.Select(g => new TranslatorGroup(g.Languages, g.Names)).ToList();
    }
}
