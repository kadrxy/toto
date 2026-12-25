using System.Collections.Immutable;
using System.Globalization;

namespace TrialsOverlay.Core.Tests;

// The last island minors: the scene the island may trust, the width-aware trim, and two pins from the first reviews.
[Collection("Language")]
public class IslandHardeningTests
{
    static readonly DateTime T0 = new(2026, 12, 19, 20, 0, 0);
    static readonly NetworkInfo Net = new("eu-central-1", 56);

    // Until the log is found and read to its end the game counts as closed (no key, no pill over another Unreal game).
    [Theory]
    [InlineData(false, true, GameScene.Lobby, GameScene.Closed)]
    [InlineData(true, false, GameScene.Lobby, GameScene.Closed)]
    [InlineData(false, false, GameScene.Starting, GameScene.Closed)]
    [InlineData(true, true, GameScene.Lobby, GameScene.Lobby)]
    [InlineData(true, true, GameScene.Closed, GameScene.Closed)]
    [InlineData(true, true, GameScene.Starting, GameScene.Starting)]
    public void ForIsland_ClosedUntilTheLogIsRead(bool found, bool caughtUp, GameScene scene, GameScene expected) =>
        Assert.Equal(expected, scene.ForIsland(found, caughtUp));

    // A fake measure: ten units per UTF-16 unit, so a cut by units would split a surrogate pair.
    static double Units(string s) => s.Length * 10.0;

    [Fact] public void Tail_ShortTextIsKept() => Assert.Equal(new TailFit("abc", false), TextFit.Tail("abc", 100, Units));

    [Fact] public void Tail_LongTextKeepsItsEndWithinTheBudget()
    {
        var (shown, trimmed) = TextFit.Tail("0123456789ABCDEF", 80, Units);
        Assert.True(trimmed);
        Assert.StartsWith("…", shown);
        Assert.EndsWith("DEF", shown);
        Assert.True(Units(shown) <= 80);
        Assert.Equal(8, shown.Length);
    }

    [Theory]
    [InlineData(55)] [InlineData(60)] [InlineData(95)] [InlineData(130)] [InlineData(205)]
    public void Tail_NeverSplitsASurrogatePair(int budget)
    {
        var text = string.Concat(Enumerable.Repeat("字😀", 14));
        var (shown, _) = TextFit.Tail(text, budget, Units);
        Assert.True(Units(shown) <= budget);
        for (var i = 0; i < shown.Length; i++)
            Assert.False(char.IsLowSurrogate(shown[i]) ? i == 0 || !char.IsHighSurrogate(shown[i - 1]) : char.IsHighSurrogate(shown[i]) && (i + 1 >= shown.Length || !char.IsLowSurrogate(shown[i + 1])));
        Assert.EndsWith(shown[1..], text, StringComparison.Ordinal);
    }

    [Fact] public void Tail_NothingFitsKeepsTheLastElement() => Assert.Equal("…😀", TextFit.Tail("字😀", 1, Units).Text);

    // Re-review minor: an empty text with a negative budget threw (no element to keep); it stays empty, untrimmed.
    [Fact] public void Tail_EmptyTextNeverThrows() => Assert.Equal(new TailFit("", false), TextFit.Tail("", -1, Units));

    // Task 1 review minor 1: the area's top counts.
    [Fact] public void Fit_Place_UsesANonZeroAreaTop() =>
        Assert.Equal(214.0, HudFit.Place(new ScreenRect(0, 300, 1920, 1080), 1.5, HudPlace.IslandDefault, 400, 54).Top);

    static TrialState Run(string trial, string runKey = "RES_MT01") =>
        new(true, trial, "Hard", null, T0.AddMinutes(-2), null, ImmutableList<string>.Empty, RunStart: T0.AddMinutes(-3));

    static readonly AnswerTable Murder = AnswerTable.Empty
        .Put(new AnswerEntry("RES_MT01", "371371", "625", null, new DateTimeOffset(2026, 12, 19, 19, 0, 0, TimeSpan.Zero)));

    // Task 1 review minor 2: a snapshot counts only for the same run key (never a null one) and the same trial, whatever its case.
    [Fact] public void Counts_NullRunKeyNeverMatches()
    {
        var s = Run("RES_MT01") with { RunStart = null, StartedAt = null };
        Assert.Null(s.RunKey);
        var snap = new CodeSnapshot(null, "RES_MT01", null, true, "6_5", null, CodeCandidates.ForNotepad("RES_MT01", "6_5", Murder));
        var m = IslandView.For(new IslandInput(s, Net, null, T0, snap, Murder))!;
        Assert.Equal(IslandKind.Compact, m.Kind);
    }

    [Fact] public void Counts_TrialIdCaseDoesNotMatter()
    {
        var s = Run("RES_MT01");
        var snap = new CodeSnapshot(s.RunKey, "res_mt01", null, true, "6_5", null, CodeCandidates.ForNotepad("RES_MT01", "6_5", Murder));
        Assert.Equal(IslandKind.Found, IslandView.For(new IslandInput(s, Net, null, T0, snap, Murder))!.Kind);
    }

    // Task 3 review M2: a language switch recomputes the model at once, not on the next tick.
    [Fact] public void IslandHost_ApplyLanguageRedrawsAtOnce()
    {
        var text = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "IslandHost.cs"));
        var i = text.IndexOf("public void ApplyLanguage()", StringComparison.Ordinal);
        Assert.True(i >= 0);
        var body = text.Substring(i, text.IndexOf("\n    }", i, StringComparison.Ordinal) - i);
        Assert.Contains("redraw.Draw();", body, StringComparison.Ordinal);
    }

    // The host asks one place (IslandPresence) for what is in front and what a press means; it keeps no foreground default.
    [Fact] public void IslandHost_DecidesThroughThePresence()
    {
        var text = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "IslandHost.cs"));
        Assert.Contains("presence.Update(", text, StringComparison.Ordinal);
        Assert.Contains("presence.Press(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("gameInFront = true", text, StringComparison.Ordinal);
        var presence = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "IslandPresence.cs"));
        Assert.DoesNotContain("gameInFront = true", presence, StringComparison.Ordinal);
        Assert.Contains("OverlayVisibility.ShouldShow(", presence, StringComparison.Ordinal);
        var app = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "App.xaml.cs"));
        Assert.Contains("monitor.Scene.ForIsland(monitor.LogFound, monitor.CaughtUp)", app, StringComparison.Ordinal);
    }
}
