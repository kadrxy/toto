using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>
/// The local player's result of a finished trial from the game's own scoring block: the display grade (<c>A-</c>, <c>B+</c>, ...)
/// the sum of the player's item scores and the XP the trial gave (null when that is not known for sure). In memory only.
/// </summary>
public sealed partial record TrialResult(string Grade, int Score, MatchXp? Xp = null)
{
    /// <summary>The result of a grade id (<c>AMinus</c>) and a score.</summary>
    public static TrialResult From(string gradeId, int score, MatchXp? xp = null) => new(DisplayGrade(gradeId), score, xp);

    /// <summary><c>APlus</c> as <c>A+</c>, <c>BMinus</c> as <c>B-</c>, a plain letter as itself; an id this does not know, as it is.</summary>
    public static string DisplayGrade(string gradeId)
    {
        var m = GradeRegex().Match(gradeId);
        if (!m.Success) return gradeId;
        return m.Groups["l"].Value + m.Groups["m"].Value switch { "Plus" => "+", "Minus" => "-", _ => "" };
    }

    [GeneratedRegex(@"^(?<l>[A-F])(?<m>Plus|Minus)?$")]
    private static partial Regex GradeRegex();
}

/// <summary>
/// Collects one scoring block (pure): a start line opens it, each player line starts that player's total, each item and round line adds to
/// the last player's. <see cref="For"/> gives a player's result so far and <see cref="Summary"/> everyone's; a Hunt player's items of both
/// rounds add up.
/// </summary>
public sealed class ScoringTally
{
    sealed class Entry(ScoringPlayerEvent line)
    {
        public readonly ScoringPlayerEvent Line = line;
        public int Score;
        public int Xp;
        public bool Completed;
        public readonly List<SummaryRound> Rounds = [];
        public readonly SortedSet<RigId> Rigs = [];
    }

    readonly Dictionary<string, Entry> players = new(StringComparer.Ordinal);
    Entry? current;
    string mode = "";
    string program = "";
    // The secondary objectives completed in the block; any player's line tells it for the team.
    readonly HashSet<string> secondary = new(StringComparer.Ordinal);

    /// <summary>The trial the open block is for, null while no block is open.</summary>
    public string? TrialId { get; private set; }

    public void Start(ScoringStartEvent e)
    {
        players.Clear();
        current = null;
        TrialId = e.TrialId;
        mode = e.Mode;
        program = e.ProgramId;
        secondary.Clear();
    }

    public void Clear()
    {
        players.Clear();
        current = null;
        TrialId = null;
    }

    /// <summary>Takes a scoring event; false for any other event or while no block is open.</summary>
    public bool Add(LogEvent e)
    {
        if (TrialId is null) return false;
        switch (e)
        {
            case ScoringPlayerEvent p:
                players[p.ProfileId] = current = new Entry(p);
                return true;
            case ScoringItemEvent i when current is not null:
                current.Score += i.Score;
                current.Xp += i.Xp;
                if (i.Key == "CompletedStageAlive") current.Completed = true;
                if (i.Key == "ShutAllChemicalValves" || i.Key.StartsWith("CompletedSecondaryObjective_", StringComparison.Ordinal)) secondary.Add(i.Key);
                if (Rigs.Of(i.Key) is { } rig) current.Rigs.Add(rig);
                return true;
            case ScoringRoundEvent r when current is not null:
                current.Rounds.Add(new SummaryRound(r.Round, r.Role, TrialResult.DisplayGrade(r.GradeId)));
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// The result of the player with this (lower-case) profile id so far, null when the block has no such player. Its XP needs the run's
    /// difficulty and, in Escalation, its stage; only a completed trial of one team has it.
    /// </summary>
    public TrialResult? For(string? profileId, string? difficulty = null, int? stage = null) =>
        profileId is not null && players.TryGetValue(profileId, out var p) ? TrialResult.From(p.Line.GradeId, p.Score, XpOf(p, difficulty, stage)) : null;

    /// <summary>The player with this (lower-case) profile id completed the trial of the block, as far as it was read.</summary>
    public bool Completed(string? profileId) => profileId is not null && players.TryGetValue(profileId, out var p) && p.Completed;

    MatchXp? XpOf(Entry p, string? difficulty, int? stage) =>
        TrialId is { } trial && mode == "Standard" && p.Completed && secondary.Count <= 1 && players.Values.All(other => other.Line.Team == p.Line.Team)
            ? XpRules.For(program, trial, difficulty, p.Line.GradeId, p.Xp, secondary.Count == 1, stage) : null;

    /// <summary>Everyone of the block so far, without profile ids; null while it has no player with a name to show.</summary>
    public MatchSummary? Summary(string? localProfileId)
    {
        if (TrialId is null) return null;
        var list = players.Values.Where(p => p.Line.Name.Length > 0)
            .Select(p => new SummaryPlayer(p.Line.Name, p.Line.Team, TrialResult.DisplayGrade(p.Line.GradeId), p.Score,
                p.Rounds.ToArray(), p.Rigs.ToArray(), p.Line.ProfileId == localProfileId))
            .ToArray();
        return list.Length == 0 ? null : new MatchSummary(TrialId, mode, list);
    }
}
