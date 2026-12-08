using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>What the trial view shows. <see cref="Seed"/> and <see cref="SeedShort"/> are null without a seed in the log.</summary>
public sealed record TrialCard(string Title, string? MapName, string? Photo, DifficultyBadge? Difficulty,
    string? Seed, string? SeedShort, string Region, string? Ping, string Elapsed)
{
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
            SeedNumber.Short(seed) is { } n ? string.Create(CultureInfo.InvariantCulture, $"#{n}") : null,
            network.RegionId is { } region ? RegionNames.Display(region) : WindowText.Unknown,
            network.PingMs is { } ping ? string.Create(CultureInfo.InvariantCulture, $"{ping} ms") : null,
            OverlayText.FormatElapsed(elapsed));
    }
}
