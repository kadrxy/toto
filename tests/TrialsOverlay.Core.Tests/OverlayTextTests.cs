using System.Collections.Immutable;

namespace TrialsOverlay.Core.Tests;

public class OverlayTextTests
{
    static DateTime T(int m, int s) => new(2026, 12, 4, 13, m, s);

    static TrialState Running(DateTime? end = null, string trial = "SMC_MT01", string? diff = "Easy") =>
        new(true, trial, diff, "396396", T(10, 17), end, ImmutableList.Create("Escalation", "BurningBarrelSecondaryObjective", "TrappedDoors"));

    static string[] Texts(IReadOnlyList<OverlayLine> lines) => lines.Select(l => l.Text).ToArray();

    [Fact] public void Lines_Inactive_Empty() => Assert.Empty(OverlayText.Lines(TrialState.Inactive, NetworkInfo.Unknown, T(0, 0)));

    [Fact] public void Lines_RunningTrial() => Assert.Equal(new[] {
        "Seed: 396396", "Investigate the Minotaur · Introductory", "Süre: 7:56", "BURNING BARREL SECONDARY OBJECTIVE", "FAZLADAN KAPI TUZAĞI" },
        Texts(OverlayText.Lines(Running(), NetworkInfo.Unknown, T(18, 13))));

    [Fact] public void Lines_EndedTrial_FreezesTime() => Assert.Equal("Süre: 1:05", OverlayText.Lines(Running(end: T(11, 22)), NetworkInfo.Unknown, T(30, 0))[2].Text);

    [Fact] public void Lines_NotStarted_ZeroTime() => Assert.Equal("Süre: 0:00", OverlayText.Lines(Running() with { StartedAt = null }, NetworkInfo.Unknown, T(30, 0))[2].Text);

    [Fact] public void Lines_UnknownTrialAndDifficulty() => Assert.Equal("release2_saigon_hard", OverlayText.Lines(Running(trial: "release2_saigon_hard", diff: "Undefined"), NetworkInfo.Unknown, T(11, 0))[1].Text);

    [Fact] public void Lines_ClockBehindLog_ClampsToZero() => Assert.Equal("Süre: 0:00", OverlayText.Lines(Running(), NetworkInfo.Unknown, T(9, 0))[2].Text);

    [Fact] public void Lines_WithRegionAndPing() => Assert.Equal(new[] {
        "Seed: 396396", "Investigate the Minotaur · Introductory", "Süre: 7:56", "Bölge: Asya (Singapur) · 62 ms",
        "BURNING BARREL SECONDARY OBJECTIVE", "FAZLADAN KAPI TUZAĞI" },
        Texts(OverlayText.Lines(Running(), new NetworkInfo("ap-southeast-1", 62), T(18, 13))));
    [Fact] public void Lines_Kinds() => Assert.Equal(
        new[] { OverlayLineKind.Seed, OverlayLineKind.Title, OverlayLineKind.Time, OverlayLineKind.Region, OverlayLineKind.Modifier, OverlayLineKind.Modifier },
        OverlayText.Lines(Running(), new NetworkInfo("ap-southeast-1", 62), T(18, 13)).Select(l => l.Kind).ToArray());
    [Fact] public void Lines_RegionWithoutPing() => Assert.Equal("Bölge: Avrupa (Orta)", OverlayText.Lines(Running(), new NetworkInfo("eu-central-1", null), T(18, 13))[3].Text);
    [Fact] public void Lines_UnknownNetwork_NoRegionLine() => Assert.DoesNotContain(OverlayText.Lines(Running(), NetworkInfo.Unknown, T(18, 13)), l => l.Kind == OverlayLineKind.Region);
    [Fact] public void Seedless_Overlay_NoSeedLine()
    {
        var lines = OverlayText.Lines(Running() with { Seed = null }, new NetworkInfo("ap-southeast-1", 62), T(18, 13));
        Assert.Equal(new[] { "Investigate the Minotaur · Introductory", "Süre: 7:56", "Bölge: Asya (Singapur) · 62 ms",
            "BURNING BARREL SECONDARY OBJECTIVE", "FAZLADAN KAPI TUZAĞI" }, Texts(lines));
        Assert.DoesNotContain(lines, l => l.Kind == OverlayLineKind.Seed);
    }
    [Fact] public void Lines_InactiveWithNetwork_Empty() => Assert.Empty(OverlayText.Lines(TrialState.Inactive, new NetworkInfo("ap-southeast-1", 62), T(0, 0)));

    [Theory][InlineData(0, "0:00")][InlineData(65.9, "1:05")][InlineData(3599, "59:59")][InlineData(3600, "1:00:00")][InlineData(3725, "1:02:05")][InlineData(-5, "0:00")]
    public void FormatElapsed_Formats(double seconds, string text) => Assert.Equal(text, OverlayText.FormatElapsed(TimeSpan.FromSeconds(seconds)));
}
