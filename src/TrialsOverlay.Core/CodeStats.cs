using System.Globalization;

namespace TrialsOverlay.Core;

public sealed record TrialStat(string TrialId, string Name, int Count, double Share);

/// <summary>How many codes are saved per trial (the Stats page): rows for trials with entries, the code trials still empty.</summary>
public sealed record CodeStats(int Total, int CodeTrials, int WithCodes, IReadOnlyList<TrialStat> Rows, IReadOnlyList<string> Missing)
{
    /// <summary>The log seed is n x 1001 with n = 0..999.</summary>
    public const int SeedsPerTrial = 1000;

    public static CodeStats For(AnswerTable table)
    {
        var ids = TrialCatalog.Ids;
        var position = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < ids.Count; i++) position[ids[i]] = i;

        // Coverage counts seeds: a seedless code has none, so it is not counted.
        var seeded = table.Entries.Where(e => !e.IsSeedless).ToArray();
        var rows = seeded
            .GroupBy(e => TrialCatalog.CanonicalId(e.Trial) ?? e.Trial, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var id = g.Key;
                var count = g.Count();
                return new TrialStat(id, TrialCatalog.TrialName(id), count, Math.Min(count, SeedsPerTrial) / (double)SeedsPerTrial);
            })
            .OrderByDescending(r => r.Count)
            .ThenBy(r => position.TryGetValue(r.TrialId, out var p) ? p : int.MaxValue)
            .ThenBy(r => r.TrialId, StringComparer.Ordinal)
            .ToArray();

        var codeTrials = ids.Where(id => !PuzzleCatalog.ShowsPanel(PuzzleCatalog.For(id))).ToArray();
        var have = new HashSet<string>(rows.Select(r => r.TrialId), StringComparer.OrdinalIgnoreCase);
        var missing = codeTrials.Where(id => !have.Contains(id)).ToArray();
        return new CodeStats(seeded.Length, codeTrials.Length, codeTrials.Length - missing.Length, rows, missing);
    }

    /// <summary>The share of a trial's seeds, one decimal, in the given culture's percent format, without its invisible
    /// format characters (ar's percent carries the Arabic letter mark, drawn as a box; the text flow sets the direction).</summary>
    public static string PercentText(int count, CultureInfo culture) =>
        Locales.WithoutFormatCharacters((Math.Min(count, SeedsPerTrial) / (double)SeedsPerTrial).ToString("P1", culture));

    /// <summary>"916 / 1000": data text, invariant digits.</summary>
    public static string CountText(int count) => string.Create(CultureInfo.InvariantCulture, $"{count} / {SeedsPerTrial}");
}
