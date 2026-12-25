using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>What the trial view shows. <see cref="Seed"/> and <see cref="SeedShort"/> are null without a seed in the log.</summary>
public sealed record TrialCard(string Title, string? MapName, string? Photo, DifficultyBadge? Difficulty,
    string? Seed, string? SeedShort, string Region, string? Ping, string? Elapsed)
{
    /// <summary>
    /// True when the seed row stands for the piece candidates of a seedless run (spec 2026-12-18-piece-candidates):
    /// <see cref="Seed"/> is <c>???</c> and <see cref="SeedShort"/> is the count in the UI language
    /// (<see cref="WindowText.Candidates"/>), language text that flows as the language does. False for a real seed label.
    /// </summary>
    public bool SeedShortIsText { get; init; }

    /// <summary>The ping as a number (null without one); <see cref="Ping"/> is the same value as text.</summary>
    public int? PingMs { get; init; }

    /// <summary>False for a run that joined in progress (<see cref="TrialState.NoClock"/>): it shows no time at all.</summary>
    public bool HasTime => Elapsed is not null;

    /// <summary>The time to show, or null when the run has no clock (the same as <see cref="Elapsed"/>).</summary>
    public string? TimeText => Elapsed;

    /// <summary>True when the seed row shows the REF field instead of its seed (the host fills it, <see cref="TakesRef"/>).</summary>
    public bool RefEditable { get; init; }

    /// <summary>
    /// A run that may be given a REF number: active, no seed in the log, a run key (R15), a trial with a code entry
    /// (<see cref="PuzzleCatalog.HasEntry"/>: never a trial without a built design, which shows the panel without a seed) and not an
    /// escalation run (the game never shows those a REF; its log marks them with the variator <c>Escalation</c>).
    /// </summary>
    public static bool TakesRef(TrialState state) =>
        state is { Active: true, Seed: null, TrialId: { } id } && state.RunKey is not null
        && PuzzleCatalog.HasEntry(id)
        && !state.Modifiers.Contains("Escalation", StringComparer.Ordinal);

    /// <summary>
    /// The card of a seedless run's code trial: its seed row stands for the candidates (spec 2026-12-18-seedless-codes, R1). One
    /// candidate with one seed shows that seed; one with several, <c>???</c> and its compact label; two or more, <c>???</c> and
    /// the count; none, none fitting or a seedless-only one, <c>???</c> and <see cref="WindowText.NoSeed"/>. A card with a seed,
    /// and a trial that shows the no-code panel, stay as they are.
    /// </summary>
    public TrialCard ForSeedless(string trialId, CandidateSet? candidates)
    {
        if (Seed is not null || !PuzzleCatalog.HasEntry(trialId)) return this;
        if (candidates?.Single is { } single)
        {
            if (single.Seeds.Count == 1) return this with { Seed = single.Seeds[0], SeedShort = SeedNumber.ShortLabel(single.Seeds[0]), SeedShortIsText = false };
            if (single.HasSeed) return this with { Seed = "???", SeedShort = single.CompactLabel, SeedShortIsText = false };
        }
        else if (candidates is { Count: >= 2 })
        {
            return this with { Seed = "???", SeedShort = WindowText.Candidates(candidates.Count), SeedShortIsText = true };
        }
        return this with { Seed = "???", SeedShort = WindowText.NoSeed, SeedShortIsText = true };
    }

    public static TrialCard From(TrialState state, NetworkInfo network, DateTime now)
    {
        var id = state.TrialId!;
        var seed = state.Seed;
        // Log timestamps are local time of unspecified kind; plain subtraction ignores Kind on purpose.
        var elapsed = state.StartedAt is { } start ? (state.EndedAt ?? now) - start : TimeSpan.Zero;
        return new TrialCard(
            TrialCatalog.TrialName(id),
            MapNames.For(id),
            ArtNames.Photo(id),
            DifficultyBadge.For(state.Difficulty),
            seed,
            SeedNumber.ShortLabel(seed),
            network.RegionId is { } region ? RegionNames.Display(region) : WindowText.Unknown,
            network.PingMs is { } ping ? string.Create(CultureInfo.InvariantCulture, $"{ping} ms") : null,
            state.NoClock ? null : OverlayText.FormatElapsed(elapsed))
        {
            PingMs = network.PingMs,
        };
    }
}
