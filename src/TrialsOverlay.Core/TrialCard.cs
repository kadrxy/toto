using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>What the trial view shows.</summary>
public sealed record TrialCard(string Title, string? MapName, string? Photo, DifficultyBadge? Difficulty,
    string Region, string? Ping, string? Elapsed)
{
    /// <summary>The ping as a number (null without one); <see cref="Ping"/> is the same value as text.</summary>
    public int? PingMs { get; init; }

    /// <summary>False for a run that joined in progress (<see cref="TrialState.NoClock"/>): it shows no time at all.</summary>
    public bool HasTime => Elapsed is not null;

    /// <summary>The time to show, or null when the run has no clock (the same as <see cref="Elapsed"/>).</summary>
    public string? TimeText => Elapsed;

    public static TrialCard From(TrialState state, NetworkInfo network, DateTime now)
    {
        var id = state.TrialId!;
        // Log timestamps are local time of unspecified kind; plain subtraction ignores Kind on purpose.
        var elapsed = state.StartedAt is { } start ? (state.EndedAt ?? now) - start : TimeSpan.Zero;
        return new TrialCard(
            TrialCatalog.TrialName(id),
            MapNames.Line(id, state.EscalationStage),
            ArtNames.Photo(id),
            DifficultyBadge.For(state.Difficulty),
            network.RegionId is { } region ? RegionNames.Display(region) : WindowText.Unknown,
            network.PingMs is { } ping ? string.Create(CultureInfo.InvariantCulture, $"{ping} ms") : null,
            state.NoClock ? null : OverlayText.FormatElapsed(elapsed))
        {
            PingMs = network.PingMs,
        };
    }
}
