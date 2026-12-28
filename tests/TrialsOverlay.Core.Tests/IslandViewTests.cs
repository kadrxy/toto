using System.Collections.Immutable;

namespace TrialsOverlay.Core.Tests;

// The dynamic island's pure model: which state it shows and its texts, its start card, and where the pill sits on the game's screen.
[Collection("Language")]
public class IslandViewTests
{
    static readonly DateTime T0 = new(2026, 12, 19, 20, 0, 0);
    static readonly NetworkInfo Net = new("eu-central-1", 56);

    // A run whose clock started 2 minutes before T0.
    static TrialState Run(string trial = "RES_MT01") =>
        new(true, trial, "Hard", T0.AddMinutes(-2), null, ImmutableList<string>.Empty, RunStart: T0.AddMinutes(-3));

    static TrialState WithMods(TrialState s, params string[] mods) => s with { Modifiers = ImmutableList.CreateRange(mods) };

    static IslandModel? For(TrialState s, LastTrial? last = null, bool info = false, bool start = false) =>
        IslandView.For(new IslandInput(s, Net, last, T0) { Info = info, ShowsStart = start });

    static LastTrial Ended(TrialResult? result = null, TrialOutcome outcome = TrialOutcome.None) =>
        new(WithMods(Run() with { EndedAt = T0.AddMinutes(-1), Result = result, Outcome = outcome }, "TrappedDoors"), Net);

    [Fact] public void Compact_TitleAndRunningTime()
    {
        var m = For(Run())!;
        Assert.Equal((IslandKind.Compact, TrialCatalog.TrialName("RES_MT01"), "2:00", true), (m.Kind, m.Title, m.Time, m.Live));
        Assert.Null(m.Heading);
    }

    [Fact] public void Compact_AnEndedRunStandsStill()
    {
        var m = For(Run() with { EndedAt = T0.AddSeconds(-30) })!;
        Assert.Equal((IslandKind.Compact, "1:30", false), (m.Kind, m.Time, m.Live));
    }

    // The game writes its QoS pings once, at launch: a ping on the island would never move. The window keeps its ping (TrialCard.Ping).
    [Fact] public void IslandModel_HasNoPing()
    {
        Assert.DoesNotContain(typeof(IslandModel).GetProperties(), p => p.Name == "Ping");
        Assert.NotNull(typeof(TrialCard).GetProperty("Ping"));
    }

    [Fact] public void Start_ShowsTheCardFactsAndNoTime()
    {
        var m = For(Run(), start: true)!;
        var card = TrialCard.From(Run(), Net, T0);
        Assert.Equal((IslandKind.Start, card.Photo, card.MapName, card.Difficulty), (m.Kind, m.Photo, m.MapName, m.Difficulty));
        Assert.Null(m.Time);
    }

    [Fact] public void Lobby_ShowsTheLastTrial()
    {
        var m = For(TrialState.Inactive, Ended())!;
        Assert.Equal((IslandKind.Lobby, TrialCatalog.TrialName("RES_MT01"), WindowText.LastTrialLabel, "1:00", false), (m.Kind, m.Title, m.Heading, m.Time, m.Live));
    }

    [Fact] public void NothingToShow_IsNull() => Assert.Null(For(TrialState.Inactive));

    [Theory, InlineData(null, false), InlineData(IslandKind.Compact, true), InlineData(IslandKind.Start, false), InlineData(IslandKind.Lobby, true)]
    public void InfoKey_HasAVisibleRowOnlyWhereTheIslandDrawsOne(IslandKind? drawn, bool expected) =>
        Assert.Equal(expected, IslandKeys.InfoRowVisible(drawn));

    // ---- the start card: a pure function of the state, the whole phase before the clock starts ----

    [Fact] public void StartCard_ShowsFromTheKnownRunUntilTheClockStarts()
    {
        var known = Run() with { StartedAt = null };
        Assert.True(IslandTimers.ShowsStart(known));
        Assert.False(IslandTimers.ShowsStart(known with { StartedAt = T0 }));
        Assert.False(IslandTimers.ShowsStart(known with { StartedAt = T0, EndedAt = T0.AddSeconds(30) }));
    }

    [Fact] public void StartCard_NoRunNoCard()
    {
        Assert.False(IslandTimers.ShowsStart(TrialState.Inactive));
        Assert.False(IslandTimers.ShowsStart(Run() with { StartedAt = null, TrialId = null }));
    }

    [Fact] public void StartCard_ShowsFromStageInfoToStageStarted()
    {
        static TrialState Apply(TrialState s, string line) => s.Apply(LogParser.Parse(line)!);
        const string Info = "RB:  GameStageInfo changed. Program ID: programCHAIN, Trial ID: CHJ_MT02, Program difficulty: Hard, Stage: CourthouseJudicial, Mission: CHJ_MT02, EffectiveNumberOfPlayers: 1\r\n";
        var s = TrialState.Inactive;
        s = Apply(s, "[2026.12.19-15.36.47:334][100]" + Info);
        Assert.True(IslandTimers.ShowsStart(s));
        s = Apply(s, "[2026.12.19-15.37.30:000][100]RB:  GamePhase changed to WaitingForClientsPopulate from None.\r\n");
        Assert.True(IslandTimers.ShowsStart(s));
        // StageReady is the countdown inside the start capsule: the clock has not started, the card stays.
        s = Apply(s, "[2026.12.19-15.38.12:748][100]RB:  GamePhase changed to StageReady from WaitingForClientsPopulate.\r\n");
        Assert.True(IslandTimers.ShowsStart(s));
        s = Apply(s, "[2026.12.19-15.38.20:083][100]RB:  GamePhase changed to StageStarted from StageReady.\r\n");
        Assert.False(IslandTimers.ShowsStart(s));
        // A run left before StageStarted clears the card.
        var left = Apply(TrialState.Inactive, "[2026.12.19-16.00.00:000][100]" + Info);
        Assert.True(IslandTimers.ShowsStart(left));
        Assert.False(IslandTimers.ShowsStart(left.Apply(new MapLoadEvent(new DateTime(2026, 12, 19, 16, 1, 0), MapKind.Lobby))));
    }

    // The host reads the start card only through the pure rule; there is no start timer.
    [Fact] public void IslandHost_ReadsTheStartCardOnlyThroughTheStateRule()
    {
        var text = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "IslandHost.cs"));
        Assert.Contains("IslandTimers.ShowsStart(state)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("timers.Tick(", text, StringComparison.Ordinal);
        Assert.DoesNotContain(".Observe(", text, StringComparison.Ordinal);
    }

    // ---- size and place ----

    [Theory, InlineData(1706.67, 853.335), InlineData(2560, 960), InlineData(1280, 640)]
    public void Fit_MaxWidth_HalfTheAreaUpTo960(double area, double cap) => Assert.Equal(cap, IslandFit.MaxWidth(area), 2);

    [Fact] public void Fit_Area_TheGameRectClippedToItsMonitor()
    {
        var monitor = new ScreenRect(0, 0, 2560, 1440);
        Assert.Equal(new ScreenRect(0, 0, 1920, 1080), IslandFit.Area(new ScreenRect(0, 0, 1920, 1080), monitor));
        Assert.Equal(monitor, IslandFit.Area(new ScreenRect(-8, -8, 2568, 1448), monitor));
        Assert.Equal(monitor, IslandFit.Area(null, monitor));
        Assert.Equal(monitor, IslandFit.Area(new ScreenRect(3000, 0, 4000, 900), monitor));
    }

    [Fact] public void Fit_Place_TopCentreInDips()
    {
        var (left, top) = HudFit.Place(new ScreenRect(0, 0, 2560, 1440), 1.5, HudPlace.IslandDefault, 400, 54);
        Assert.Equal((653.33, 14.0), (Math.Round(left, 2), top));
        Assert.Equal((3320.0, 14.0), HudFit.Place(new ScreenRect(2560, 0, 4480, 1080), 1.0, HudPlace.IslandDefault, 400, 54));
    }

    // HudFit.Place is the one placement of both overlay windows; IslandFit keeps only the cap, the area and the window size.
    [Fact] public void Fit_HasNoPlacementOfItsOwn()
    {
        Assert.Null(typeof(IslandFit).GetMethod("Place"));
        Assert.Null(typeof(IslandFit).GetField("Top"));
    }

    [Theory]
    [InlineData(0, "0:00")] [InlineData(65.9, "1:06")] [InlineData(65.4, "1:05")] [InlineData(0.5, "0:01")] [InlineData(59.5, "1:00")]
    [InlineData(59.49, "0:59")] [InlineData(3599.6, "1:00:00")] [InlineData(3599, "59:59")]
    public void FormatElapsed_Formats(double seconds, string text) => Assert.Equal(text, OverlayText.FormatElapsed(TimeSpan.FromSeconds(seconds)));

    // ---- the info row ----

    [Fact] public void Info_Off_NoRow() => Assert.Null(For(Run())!.Info);

    [Fact] public void Info_Compact_MapAndDifficulty() =>
        Assert.Equal(new IslandInfo(MapNames.For("RES_MT01"), DifficultyBadge.For("Hard")), For(Run(), info: true)!.Info);

    [Fact] public void Info_ModifiersDoNotChangeTheIsland() =>
        Assert.Equal(For(Run(), info: true), For(WithMods(Run(), "ExitRush", "TrappedDoors"), info: true));

    // The start card already draws the map and the difficulty.
    [Fact] public void Info_Start_HasNoRow() => Assert.Null(For(Run(), info: true, start: true)!.Info);

    [Fact] public void Info_LobbyUsesTheLastTrial() =>
        Assert.Equal(new IslandInfo(MapNames.For("RES_MT01"), DifficultyBadge.For("Hard")), For(TrialState.Inactive, Ended(), info: true)!.Info);

    [Fact] public void Info_NothingToShow_NoRow() =>
        Assert.Null(For(Run() with { Difficulty = "Undefined", TrialId = "UNKNOWN_MT99" }, info: true)!.Info);

    [Fact] public void Info_ComparesByValue()
    {
        var a = new IslandInfo("MAP", DifficultyBadge.For("Hard"), new TrialResult("A-", 5));
        Assert.Equal(a, new IslandInfo("MAP", DifficultyBadge.For("Hard"), new TrialResult("A-", 5)));
        Assert.NotEqual(a, a with { Difficulty = DifficultyBadge.For("Easy") });
        Assert.NotEqual(a, a with { MapName = "OTHER" });
        Assert.NotEqual(a, a with { Result = new TrialResult("A-", 6) });
        Assert.NotEqual(a, a with { Result = null });
    }

    // ---- the result and the outcome ----

    [Fact] public void Result_IsInTheRowOfTheEndedRunAndOfTheLobby()
    {
        var result = new TrialResult("B+", -250);
        Assert.Equal(result, For(Run() with { EndedAt = T0.AddSeconds(-5), Result = result }, info: true)!.Info!.Result);
        Assert.Equal(result, For(TrialState.Inactive, Ended(result), info: true)!.Info!.Result);
        Assert.Null(For(Run(), info: true)!.Info!.Result);
    }

    // The level shows beside the result of the very trial that reached it, never beside another one's or before the result.
    [Fact] public void Level_OnlyBesideTheTrialThatReachedIt()
    {
        var run = T0.AddMinutes(-3);
        int? Level(TrialState s, LastTrial? last, DateTime at) => IslandView.For(new IslandInput(s, Net, last, T0) { Info = true, LevelUp = (at, 91) })!.Info!.NewLevel;
        var ended = Run() with { EndedAt = T0.AddSeconds(-5), Result = new TrialResult("A-", 10150) };
        Assert.Equal(91, Level(ended, null, run));
        Assert.Equal(91, Level(TrialState.Inactive, new LastTrial(ended, Net), run));
        Assert.Null(Level(ended, null, run.AddMinutes(-20)));
        Assert.Null(Level(Run(), null, run));
    }

    [Fact] public void Result_AloneIsStillARow()
    {
        var s = Run() with { Difficulty = "Undefined", TrialId = "UNKNOWN_MT99", EndedAt = T0.AddSeconds(-5), Result = new TrialResult("S", 0) };
        Assert.Equal(new IslandInfo(null, null, new TrialResult("S", 0)), For(s, info: true)!.Info);
    }

    [Theory, InlineData(10150, "10150"), InlineData(0, "0"), InlineData(-1250, "-1250")]
    public void Result_ScoreText_InvariantAMinusStaysAMinus(int score, string text) => Assert.Equal(text, IslandInfo.ScoreText(score));

    [Theory, InlineData(TrialOutcome.Success), InlineData(TrialOutcome.Fail)]
    public void Outcome_OnTheEndedRunAndOnTheLobby(TrialOutcome outcome)
    {
        Assert.Equal(outcome, For(Run() with { EndedAt = T0.AddSeconds(-5), Outcome = outcome })!.Outcome);
        Assert.Equal(outcome, For(TrialState.Inactive, Ended(outcome: outcome))!.Outcome);
        Assert.Equal(TrialOutcome.None, For(Run())!.Outcome);
    }

    [Fact] public void Models_CompareByValue()
    {
        Assert.Equal(For(Run(), info: true), For(Run(), info: true));
        Assert.NotEqual(For(Run(), info: true), For(Run()));
        var a = new IslandModel(IslandKind.Compact, "T") { Outcome = TrialOutcome.Success };
        Assert.NotEqual(a, a with { Outcome = TrialOutcome.Fail });
    }
}
