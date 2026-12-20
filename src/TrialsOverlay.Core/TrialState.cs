using System.Collections.Immutable;
using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>
/// The running trial as the log tells it. <see cref="Seed"/> is null when the log has none (the game stops writing
/// it, Red Barrels 2026-12-07); <see cref="RunStart"/> is the time of the line that started the run (null when that
/// line had none). <see cref="StartedAt"/> is where the game's trial clock starts: the StageStarted phase from StageReady (the
/// player left the start capsule); <see cref="EndedAt"/> is the first phase after StageEnding (the player entered the exit
/// capsule). A run that joined in progress has no start in the log: <see cref="NoClock"/>, and it never shows a time.
/// <see cref="Joining"/> is held on the pre-run state (like <see cref="HoldsVariators"/>) once the server's <c>to StageStarted</c> note was seen:
/// the run that starts next joined in progress and gets <see cref="NoClock"/> at once (its stage info), not only at its StageStarted line.
/// <see cref="Result"/> is the local player's end-of-trial grade and score, once the game wrote its scoring block.
/// <see cref="Outcome"/> is how the trial ended: set with <see cref="EndedAt"/> from that phase (StageSuccess, StageFail, else None) and cleared with it.
/// </summary>
public sealed record TrialState(bool Active, string? TrialId, string? Difficulty, string? Seed,
    DateTime? StartedAt, DateTime? EndedAt, ImmutableList<string> Modifiers,
    int? Players = null, bool HoldsVariators = false, DateTime? RunStart = null, bool NoClock = false, bool Ending = false, TrialResult? Result = null, bool Joining = false, TrialOutcome Outcome = TrialOutcome.None)
{
    public const string MirrorWorld = "MirrorWorld";

    /// <summary>
    /// What identifies the run: <c>TRIALID|seed</c> with a seed (the trial and seed pair the saved codes use), else
    /// <c>TRIALID|run:yyyyMMddTHHmmssfff</c> from <see cref="RunStart"/>. Null when inactive, or with neither a seed
    /// nor a run start.
    /// </summary>
    public string? RunKey
    {
        get
        {
            if (!Active || TrialId is null) return null;
            var trial = TrialId.ToUpperInvariant();
            if (Seed is { } seed) return trial + "|" + seed;
            if (RunStart is { } start) return trial + "|run:" + start.ToString("yyyyMMdd'T'HHmmssfff", CultureInfo.InvariantCulture);
            return null;
        }
    }

    public static TrialState Inactive { get; } = new(false, null, null, null, null, null, ImmutableList<string>.Empty);

    /// <summary>The same run with the local player's result (the monitor sets it; <see cref="Apply"/> stays pure).</summary>
    public TrialState WithResult(TrialResult? result) => Equals(Result, result) ? this : this with { Result = result };

    public bool Mirrored => Modifiers.Contains(MirrorWorld, StringComparer.Ordinal);

    public TrialState Apply(LogEvent e)
    {
        switch (e)
        {
            // Every run writes one stage info line, then one stage ready line. The stage info always starts a new run
            // (without a seed it is what tells two runs of the same trial apart).
            case StageInfoEvent i:
                return Started(i.TrialId, i.Difficulty, i.Seed, i.Players, i.Time);

            // The active trial's stage ready keeps the run: a seed it carries replaces the run's, a missing one never
            // removes it. Any other stage ready starts a run at its own time.
            case StageReadyEvent r:
                if (Active && r.TrialId == TrialId)
                {
                    var seed = r.Seed ?? Seed;
                    var players = r.Players ?? Players;
                    return seed == Seed && players == Players ? this : this with { Seed = seed, Players = players };
                }
                return Started(r.TrialId, null, r.Seed, r.Players, r.Time);

            // The game logs the run's variators right after the trial map loads, before the stage info:
            // hold them until the run starts.
            case MapLoadEvent { Kind: MapKind.Trial }:
                return Inactive with { HoldsVariators = true };

            case MapLoadEvent or GameExitEvent:
                return Inactive;

            // The server's note that the stage is already running ("to StageStarted", not Hunt's "to StageReset"): this client joins in progress.
            case ServerPhaseNoteEvent { Phase: "StageStarted" } when !Active && HoldsVariators:
                return Joining ? this : this with { Joining = true };

            case VariatorEvent hv when !Active && HoldsVariators:
                return Modifiers.Contains(hv.Name, StringComparer.Ordinal) ? this : this with { Modifiers = Modifiers.Add(hv.Name) };
        }

        if (!Active) return this;

        switch (e)
        {
            // The game's trial clock (the owner's rule, 2026-12-19): it starts when the player leaves the start capsule, the
            // StageStarted phase from StageReady (StageReady is the countdown inside the capsule and starts nothing), and ends after
            // the player entered the exit capsule: the first phase after StageEnding. Hunt: each round's StageStarted restarts it from
            // zero and each round ends at its own phase after StageEnding. StageStarted from any other phase is a run joined in progress
            // (the start is not in the log): it has no clock and shows no time.
            case PhaseChangedEvent { Time: { } t, Phase: "StageStarted", From: null or "StageReady" }:
                return this with { StartedAt = t, EndedAt = null, NoClock = false, Ending = false, Outcome = TrialOutcome.None };

            // A line without a timestamp decides nothing: only the join markers say "joined".
            case PhaseChangedEvent { Time: null, Phase: "StageStarted", From: null or "StageReady" }:
                return this;

            case PhaseChangedEvent { Phase: "StageStarted", From: not null }:
                return this with { StartedAt = null, EndedAt = null, NoClock = true, Ending = false, Outcome = TrialOutcome.None };

            case PhaseChangedEvent { Phase: "StageEnding" } when !Ending && EndedAt == null && (StartedAt != null || NoClock):
                return this with { Ending = true };

            case PhaseChangedEvent { Time: { } t } end when Ending && EndedAt == null:
                return this with { EndedAt = t, Ending = false, Outcome = OutcomeOf(end.Phase) };

            case VariatorEvent v when !Modifiers.Contains(v.Name, StringComparer.Ordinal):
                return this with { Modifiers = Modifiers.Add(v.Name) };

            default:
                return this;
        }
    }

    static TrialOutcome OutcomeOf(string phase) => phase switch
    {
        "StageSuccess" => TrialOutcome.Success,
        "StageFail" => TrialOutcome.Fail,
        _ => TrialOutcome.None,
    };

    TrialState Started(string trialId, string? difficulty, string? seed, int? players, DateTime? at) =>
        new(true, trialId, difficulty, seed, null, null, HoldsVariators ? Modifiers : ImmutableList<string>.Empty, players, RunStart: at, NoClock: HoldsVariators && Joining);
}
