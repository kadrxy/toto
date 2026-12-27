using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>The elapsed-time text of the trial card and the island.</summary>
public static class OverlayText
{
    /// <summary>What the window's time field shows for a run with no clock (<see cref="TrialCard.HasTime"/> false): not a time.</summary>
    public const string NoTime = "--";

    public static string FormatElapsed(TimeSpan elapsed)
    {
        // The game rounds its trial time to the nearest second (the owner's run: 110.96 s is 1:51), midpoint away from zero.
        long total = elapsed < TimeSpan.Zero ? 0 : (long)Math.Round(elapsed.TotalSeconds, MidpointRounding.AwayFromZero);
        long hours = total / 3600, minutes = total / 60 % 60, seconds = total % 60;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{seconds:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes}:{seconds:00}");
    }
}
