using System.Collections.Immutable;
using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>
/// The running trial as the log tells it. <see cref="Seed"/> is null when the log has none (the game stops writing
/// it, Red Barrels 2026-12-07); <see cref="RunStart"/> is the time of the line that started the run (null when that
/// line had none).
/// </summary>
public sealed record TrialState(bool Active, string? TrialId, string? Difficulty, string? Seed,
    DateTime? StartedAt, DateTime? EndedAt, ImmutableList<string> Modifiers,
    int? Players = null, bool HoldsVariators = false, DateTime? RunStart = null)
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

            case VariatorEvent hv when !Active && HoldsVariators:
                return Modifiers.Contains(hv.Name, StringComparer.Ordinal) ? this : this with { Modifiers = Modifiers.Add(hv.Name) };
        }

        if (!Active) return this;

        switch (e)
        {
            case PhaseChangedEvent { Time: { } t, Phase: "StageStarted" }:
                return this with { StartedAt = t, EndedAt = null };

            case PhaseChangedEvent { Time: { } t } when StartedAt != null && EndedAt == null:
                return this with { EndedAt = t };

            case VariatorEvent v when !Modifiers.Contains(v.Name, StringComparer.Ordinal):
                return this with { Modifiers = Modifiers.Add(v.Name) };

            default:
                return this;
        }
    }

    TrialState Started(string trialId, string? difficulty, string? seed, int? players, DateTime? at) =>
        new(true, trialId, difficulty, seed, null, null, HoldsVariators ? Modifiers : ImmutableList<string>.Empty, players, RunStart: at);
}
