using System.Collections.Immutable;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>İlerleme's made-up player for the --preview window and the render harnesses.</summary>
public static class PreviewProgress
{
    public static ProgressState State { get; } = new()
    {
        Prestige = 17, Level = 89, Xp = 2545, Tokens = 305, EventTokens = 397, LastGain = 2575, HistoryRead = true, RecentRead = true,
        // The run is the lobby's last trial (PreviewData.Last), so the level panel shows there what it gave.
        LevelAt = new DateTime(2026, 12, 6, 13, 0, 0), LastRun = new DateTime(2026, 12, 6, 13, 50, 0),
        Runs = ImmutableList.Create(
            Runs("RES_MT01", "Insane", false, 21, 1500, 821, 243, 0, 0.8),
            Runs("CHJ_MT03", "Insane", true, 1, 1500, 1000, 640, 1500, 6.8),
            Runs("FPB_MT02", "Hard", true, 1, 750, 900, 995, 1500, 9.3),
            Runs("SRR_MT03", "Insane", true, 1, 1500, 750, 890, 1500, 12),
            Runs("SM_Trial", "Hard", true, 1, 1500, 450, 1840, 1500, 31.5),
            Runs("DT_Trial", "Hard", false, 2, 1500, 975, 1085, 500, 14.4)),
    };

    /// <summary>A first start: the averages are there, the level is not.</summary>
    public static ProgressState First { get; } = State with { Prestige = 0, Level = 0, Xp = 0, Tokens = 0, EventTokens = 0, LastGain = 0, LevelAt = null };

    static TrialRuns Runs(string trial, string difficulty, bool escalation, int count, int completion, int grade, int performance, int bonus, double minutes) =>
        new(trial, difficulty, escalation, count, (long)completion * count, (long)grade * count, (long)performance * count, (long)bonus * count, count, minutes * count);
}
