using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>Builds the text lines shown on the overlay for a trial state (<c>Overlay.</c> keys; trial and difficulty names stay English).</summary>
public static class OverlayText
{
    public static IReadOnlyList<OverlayLine> Lines(TrialState state, NetworkInfo network, DateTime now)
    {
        if (!state.Active) return Array.Empty<OverlayLine>();

        // No seed in the log: no seed line.
        var lines = new List<OverlayLine>();
        if (state.Seed is { } seed) lines.Add(new(OverlayLineKind.Seed, Strings.Current.Format("Overlay.Seed", ("seed", seed))));

        var title = TrialCatalog.TrialName(state.TrialId!);
        var difficulty = TrialCatalog.DifficultyName(state.Difficulty);
        lines.Add(new(OverlayLineKind.Title, difficulty is null ? title : title + " · " + difficulty));

        // Log timestamps are local time of unspecified kind; plain subtraction ignores Kind on purpose.
        var elapsed = state.StartedAt is { } start ? (state.EndedAt ?? now) - start : TimeSpan.Zero;
        lines.Add(new(OverlayLineKind.Time, Strings.Current.Format("Overlay.Time", ("time", FormatElapsed(elapsed)))));

        if (RegionText(network) is { } regionText)
            lines.Add(new(OverlayLineKind.Region, regionText));

        foreach (var modifier in state.Modifiers)
            if (!ModifierNames.IsHidden(modifier))
                lines.Add(new(OverlayLineKind.Modifier, ModifierNames.Text(modifier)));

        return lines;
    }

    /// <summary>"Bölge: name" plus the ping when known; null when the region is unknown.</summary>
    public static string? RegionText(NetworkInfo network)
    {
        if (network.RegionId is not { } region) return null;
        var text = Strings.Current.Format("Overlay.Region", ("region", RegionNames.Display(region)));
        if (network.PingMs is { } ping)
            text += string.Create(CultureInfo.InvariantCulture, $" · {ping} ms");
        return text;
    }

    public static string FormatElapsed(TimeSpan elapsed)
    {
        long total = elapsed < TimeSpan.Zero ? 0 : (long)elapsed.TotalSeconds;
        long hours = total / 3600, minutes = total / 60 % 60, seconds = total % 60;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{seconds:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes}:{seconds:00}");
    }
}
