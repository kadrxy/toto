using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>
/// The local player's result of a finished trial from the game's own scoring block: the display grade (<c>A-</c>, <c>B+</c>, ...)
/// and the sum of the player's item scores. In memory only.
/// </summary>
public sealed partial record TrialResult(string Grade, int Score)
{
    /// <summary>The result of a grade id (<c>AMinus</c>) and a score.</summary>
    public static TrialResult From(string gradeId, int score) => new(DisplayGrade(gradeId), score);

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
/// Collects one scoring block (pure): a start line opens it, each player line starts that player's total, each item line adds to the last
/// player's. <see cref="For"/> gives a player's result so far; a round line is no event, so a Hunt player's items of both rounds add up.
/// </summary>
public sealed class ScoringTally
{
    readonly Dictionary<string, (string Grade, int Score)> players = new(StringComparer.Ordinal);
    string? current;

    /// <summary>The trial the open block is for, null while no block is open.</summary>
    public string? TrialId { get; private set; }

    public void Start(ScoringStartEvent e)
    {
        players.Clear();
        current = null;
        TrialId = e.TrialId;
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
                current = p.ProfileId;
                players[p.ProfileId] = (p.GradeId, 0);
                return true;
            case ScoringItemEvent i when current is not null:
                var (grade, score) = players[current];
                players[current] = (grade, score + i.Score);
                return true;
            default:
                return false;
        }
    }

    /// <summary>The result of the player with this (lower-case) profile id so far, null when the block has no such player.</summary>
    public TrialResult? For(string? profileId) =>
        profileId is not null && players.TryGetValue(profileId, out var p) ? TrialResult.From(p.Grade, p.Score) : null;
}
