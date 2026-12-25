using System.Globalization;

namespace TrialsOverlay.Core;

public sealed record TrialStat(string TrialId, string Name, int Count, double Share);

/// <summary>How many codes are saved per trial (the Stats page): rows for trials with entries, the code trials still empty.</summary>
public sealed record CodeStats(int Total, int CodeTrials, int WithCodes, IReadOnlyList<TrialStat> Rows, IReadOnlyList<string> Missing)
{
    /// <summary>The log seed is n x 1001 with n = 0..999.</summary>
    public const int SeedsPerTrial = 1000;

    /// <summary>
    /// Counts every seeded code of <paramref name="table"/>, then the codes without a seed of <paramref name="own"/> (the whole
    /// table when null): one counts when no counted code of its trial is equal to it, compared without case.
    /// </summary>
    public static CodeStats For(AnswerTable table, AnswerTable? own = null)
    {
        var ids = TrialCatalog.Ids;
        var position = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < ids.Count; i++) position[ids[i]] = i;

        // The owner's seedless code is one code of its trial (2026-12-24: "seed girilmese bile sen kaydet"). A stranger's one is
        // not: the page shows how many of a trial's seeds have a code, and a code without a seed names none of them.
        var counted = table.Entries.Where(e => !e.IsSeedless).ToList();
        var codes = counted.Select(CodeOf).ToHashSet();
        counted.AddRange((own ?? table).Entries.Where(e => e.IsSeedless && codes.Add(CodeOf(e))));
        var rows = counted
            .GroupBy(TrialOf, StringComparer.OrdinalIgnoreCase)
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
        return new CodeStats(counted.Count, codeTrials.Length, codeTrials.Length - missing.Length, rows, missing);
    }

    static string TrialOf(AnswerEntry e) => TrialCatalog.CanonicalId(e.Trial) ?? e.Trial;

    static (string Trial, string Code) CodeOf(AnswerEntry e) => (TrialOf(e).ToUpperInvariant(), e.Code.ToUpperInvariant());

    /// <summary>The share of a trial's seeds, one decimal, in the given culture's percent format, without its invisible
    /// format characters (ar's percent carries the Arabic letter mark, drawn as a box; the text flow sets the direction).</summary>
    public static string PercentText(int count, CultureInfo culture) =>
        Locales.WithoutFormatCharacters((Math.Min(count, SeedsPerTrial) / (double)SeedsPerTrial).ToString("P1", culture));

    /// <summary>"916 / 1000": data text, invariant digits.</summary>
    public static string CountText(int count) => string.Create(CultureInfo.InvariantCulture, $"{count} / {SeedsPerTrial}");
}
