namespace TrialsOverlay.Core.Tests;

public class TrialStateTests
{
    static DateTime T(int m, int s) => new(2026, 12, 4, 13, m, s);
    static StageInfoEvent Info(string trial = "SMC_MT01", string seed = "396396", string diff = "Easy") => new(T(7, 45), "programCHAIN", trial, diff, seed);

    [Fact] public void FullTrial_TracksSeedTimeAndModifiers()
    {
        var s = TrialState.Inactive.Apply(Info())
            .Apply(new PhaseChangedEvent(T(10, 10), "StageReady"))
            .Apply(new PhaseChangedEvent(T(10, 17), "StageStarted"))
            .Apply(new VariatorEvent(T(10, 17), "Escalation"))
            .Apply(new VariatorEvent(T(10, 17), "TrappedDoors"))
            .Apply(new PhaseChangedEvent(T(18, 13), "StageEnding"))
            .Apply(new PhaseChangedEvent(T(18, 26), "StageSuccess"));
        Assert.True(s.Active);
        Assert.Equal(("SMC_MT01", "Easy", "396396"), (s.TrialId, s.Difficulty, s.Seed));
        // The clock starts when the player leaves the start capsule (StageStarted) and ends at the first phase after StageEnding.
        Assert.Equal(T(10, 17), s.StartedAt);
        Assert.Equal(T(18, 26), s.EndedAt);
        Assert.Equal(new[] { "Escalation", "TrappedDoors" }, s.Modifiers);
    }
    [Fact] public void PhaseBeforeReady_DoesNotStartOrEnd() { var s = TrialState.Inactive.Apply(Info()).Apply(new PhaseChangedEvent(T(10, 9), "WaitingForClientsPopulate")); Assert.Null(s.StartedAt); Assert.Null(s.EndedAt); }
    [Fact] public void Variator_Duplicate_Ignored() { var s = TrialState.Inactive.Apply(Info()).Apply(new VariatorEvent(T(1, 0), "ExitRush")).Apply(new VariatorEvent(T(1, 0), "ExitRush")); Assert.Single(s.Modifiers); }
    [Fact] public void StageReady_SameTrial_UpdatesSeedOnly() { var s = TrialState.Inactive.Apply(Info()).Apply(new StageReadyEvent(T(10, 10), "SMC_MT01", "400400")); Assert.Equal(("400400", "Easy"), (s.Seed, s.Difficulty)); }
    [Fact] public void StageReady_WhenInactive_StartsTrialWithoutDifficulty() { var s = TrialState.Inactive.Apply(new StageReadyEvent(T(10, 10), "SMC_MT01", "396396")); Assert.True(s.Active); Assert.Equal(("SMC_MT01", "396396"), (s.TrialId, s.Seed)); Assert.Null(s.Difficulty); }
    [Fact] public void StageReady_DifferentTrial_StartsNewTrial() { var s = TrialState.Inactive.Apply(Info()).Apply(new VariatorEvent(T(1, 0), "ExitRush")).Apply(new StageReadyEvent(T(20, 0), "TFW_MT02", "376376")); Assert.Equal("TFW_MT02", s.TrialId); Assert.Null(s.Difficulty); Assert.Empty(s.Modifiers); }
    [Fact] public void EscalationChain_NewInfoResetsTimerAndModifiers()
    {
        var s = TrialState.Inactive.Apply(Info()).Apply(new PhaseChangedEvent(T(10, 17), "StageStarted")).Apply(new VariatorEvent(T(10, 17), "ExitRush"))
            .Apply(new PhaseChangedEvent(T(18, 13), "StageEnding")).Apply(new MapLoadEvent(T(18, 42), MapKind.Trial)).Apply(Info("TFW_MT02", "376376"));
        Assert.Equal(("TFW_MT02", "376376"), (s.TrialId, s.Seed)); Assert.Null(s.StartedAt); Assert.Null(s.EndedAt); Assert.Empty(s.Modifiers);
    }
    [Theory][InlineData(MapKind.MainMenu)][InlineData(MapKind.Lobby)][InlineData(MapKind.Trial)]
    public void MapLoad_AnyKind_Resets(MapKind kind) { var s = TrialState.Inactive.Apply(Info()).Apply(new MapLoadEvent(T(20, 0), kind)); Assert.False(s.Active); Assert.Empty(s.Modifiers); Assert.Equal(kind == MapKind.Trial, s.HoldsVariators); }
    [Fact] public void GameExit_Resets() => Assert.Same(TrialState.Inactive, TrialState.Inactive.Apply(Info()).Apply(new GameExitEvent(T(20, 0))));
    [Fact] public void EventsWhileInactive_Ignored()
    {
        Assert.Same(TrialState.Inactive, TrialState.Inactive.Apply(new PhaseChangedEvent(T(1, 0), "StageStarted")));
        Assert.Same(TrialState.Inactive, TrialState.Inactive.Apply(new VariatorEvent(T(1, 0), "ExitRush")));
    }
    [Fact] public void StageStarted_WithoutTimestamp_Ignored() => Assert.Null(TrialState.Inactive.Apply(Info()).Apply(new PhaseChangedEvent(null, "StageStarted")).StartedAt);
    [Fact] public void StageStartedAgain_ClearsEnd()
    {
        var s = TrialState.Inactive.Apply(Info()).Apply(new PhaseChangedEvent(T(10, 0), "StageStarted")).Apply(new PhaseChangedEvent(T(11, 0), "StageEnding")).Apply(new PhaseChangedEvent(T(12, 0), "StageStarted"));
        Assert.Equal(T(12, 0), s.StartedAt); Assert.Null(s.EndedAt);
    }
    [Fact] public void IrrelevantEvent_ReturnsSameInstance() { var s = TrialState.Inactive.Apply(Info()); Assert.Same(s, s.Apply(new PhaseChangedEvent(T(9, 0), "Populating"))); }
    [Fact] public void StageReady_WithoutTimestamp_WhenInactive_StartsTrialWithNullStartedAt()
    {
        var s = TrialState.Inactive.Apply(new StageReadyEvent(null, "SMC_MT01", "396396"));
        Assert.True(s.Active); Assert.Null(s.StartedAt);
    }
    [Fact] public void OtherPhase_WithoutTimestamp_AfterStageStarted_LeavesEndNull()
    {
        var s = TrialState.Inactive.Apply(Info()).Apply(new PhaseChangedEvent(T(10, 0), "StageStarted")).Apply(new PhaseChangedEvent(null, "StageEnding"));
        Assert.Null(s.EndedAt);
    }

    static StageInfoEvent InfoP(int? players, string trial = "DTS_MT03", string seed = "995995") => new(T(7, 45), "programReborn", trial, "Normal", seed, players);
    static MapLoadEvent TrialLoad => new(T(7, 40), MapKind.Trial);
    static VariatorEvent Var(string n) => new(T(7, 41), n);

    [Fact] public void Players_FromStageInfo_UpdatedByStageReadyForSameTrial()
    {
        var s = TrialState.Inactive.Apply(InfoP(4));
        Assert.Equal(4, s.Players);
        s = s.Apply(new StageReadyEvent(T(8, 0), "DTS_MT03", "995995", 2));
        Assert.Equal(2, s.Players);
        s = s.Apply(new StageReadyEvent(T(8, 1), "DTS_MT03", "995995", null));
        Assert.Equal(2, s.Players);
    }
    [Fact] public void Mirrored_WhenMirrorWorldVariator()
    {
        var s = TrialState.Inactive.Apply(InfoP(1));
        Assert.False(s.Mirrored);
        Assert.True(s.Apply(Var(TrialState.MirrorWorld)).Mirrored);
    }
    [Fact] public void Held_TrialMapLoadThenVariatorsThenStageInfo_BecomeModifiers()
    {
        var s = TrialState.Inactive.Apply(TrialLoad).Apply(Var("RebirthVariator")).Apply(Var("MirrorWorld")).Apply(InfoP(4));
        Assert.True(s.Active);
        Assert.Equal(new[] { "RebirthVariator", "MirrorWorld" }, s.Modifiers);
        Assert.True(s.Mirrored);
        Assert.False(s.HoldsVariators);
    }
    [Fact] public void Held_StageReadyStartsRun_CarriesThem()
    {
        var s = TrialState.Inactive.Apply(TrialLoad).Apply(Var("MirrorWorld")).Apply(new StageReadyEvent(T(8, 0), "DTS_MT03", "995995", 3));
        Assert.True(s.Active);
        Assert.Equal(new[] { "MirrorWorld" }, s.Modifiers);
        Assert.Equal(3, s.Players);
    }
    [Fact] public void Held_DroppedByLobbyLoad()
    {
        var s = TrialState.Inactive.Apply(TrialLoad).Apply(Var("MirrorWorld")).Apply(new MapLoadEvent(T(7, 42), MapKind.Lobby)).Apply(InfoP(4));
        Assert.Empty(s.Modifiers);
    }
    [Fact] public void Held_DroppedByMainMenuLoadAndGameExit()
    {
        var a = TrialState.Inactive.Apply(TrialLoad).Apply(Var("MirrorWorld")).Apply(new MapLoadEvent(T(7, 42), MapKind.MainMenu)).Apply(InfoP(4));
        var b = TrialState.Inactive.Apply(TrialLoad).Apply(Var("MirrorWorld")).Apply(new GameExitEvent(T(7, 42))).Apply(InfoP(4));
        Assert.Empty(a.Modifiers);
        Assert.Empty(b.Modifiers);
    }
    [Fact] public void Held_SecondTrialMapLoad_StartsFresh()
    {
        var s = TrialState.Inactive.Apply(TrialLoad).Apply(Var("A")).Apply(TrialLoad).Apply(Var("B")).Apply(InfoP(4));
        Assert.Equal(new[] { "B" }, s.Modifiers);
    }
    [Fact] public void VariatorWhileInactive_WithoutTrialMapLoad_Ignored()
    {
        Assert.Same(TrialState.Inactive, TrialState.Inactive.Apply(Var("MirrorWorld")));
        var s = TrialState.Inactive.Apply(new MapLoadEvent(T(7, 40), MapKind.Lobby)).Apply(Var("MirrorWorld")).Apply(InfoP(4));
        Assert.Empty(s.Modifiers);
    }
    [Fact] public void Held_DuplicateVariator_Ignored()
    {
        var s = TrialState.Inactive.Apply(TrialLoad).Apply(Var("X")).Apply(Var("X")).Apply(InfoP(1));
        Assert.Single(s.Modifiers);
    }
    [Fact] public void Chain_VariatorsAfterStageReady_Unchanged()
    {
        var s = TrialState.Inactive.Apply(new StageReadyEvent(T(8, 0), "DTS_MT03", "995995", 4)).Apply(Var("MirrorWorld")).Apply(Var("ExitRush"));
        Assert.Equal(new[] { "MirrorWorld", "ExitRush" }, s.Modifiers);
    }
    // The seedless log: a run is its trial and the time of the line that started it.
    static LogEvent Line(string line) => LogParser.Parse(line)!;

    [Fact] public void Seedless_StageInfoThenStageReady_OneRun()
    {
        var info = TrialState.Inactive.Apply(Line(LogParserTests.SeedlessInfoLine));
        Assert.True(info.Active);
        Assert.Null(info.Seed);
        Assert.Equal(new DateTime(2026, 12, 7, 9, 39, 11, 347), info.RunStart);
        Assert.Equal("RES_MT01|run:20261207T093911347", info.RunKey);
        var ready = info.Apply(Line(LogParserTests.SeedlessReadyLine));
        Assert.Same(info, ready);
    }
    [Fact] public void Seedless_SameTrialTwice_TwoRuns()
    {
        var first = TrialState.Inactive.Apply(Line(LogParserTests.SeedlessInfoLine)).Apply(Line(LogParserTests.SeedlessReadyLine))
            .Apply(new PhaseChangedEvent(T(41, 0), "StageStarted"));
        var second = first.Apply(Line(LogParserTests.SeedlessInfoLine.Replace("09.39.11:347", "10.02.05:010", StringComparison.Ordinal)));
        Assert.Equal("RES_MT01", second.TrialId);
        Assert.Null(second.StartedAt);
        Assert.Equal("RES_MT01|run:20261207T100205010", second.RunKey);
        Assert.NotEqual(first.RunKey, second.RunKey);
    }
    [Fact] public void Seedless_StageReadyAlone_StartsRun()
    {
        var s = TrialState.Inactive.Apply(Line(LogParserTests.SeedlessReadyLine));
        Assert.True(s.Active);
        Assert.Equal(("RES_MT01", (string?)null, (string?)null, (int?)1), (s.TrialId, s.Difficulty, s.Seed, s.Players));
        Assert.Equal(new DateTime(2026, 12, 7, 9, 40, 28, 329), s.RunStart);
        Assert.Equal("RES_MT01|run:20261207T094028329", s.RunKey);
    }
    [Fact] public void RunKey_WithSeed_IsTrialAndSeed()
    {
        var s = TrialState.Inactive.Apply(Info());
        Assert.Equal(T(7, 45), s.RunStart);
        Assert.Equal("SMC_MT01|396396", s.RunKey);
        Assert.Equal("RES_MT01|978978", TrialState.Inactive.Apply(new StageInfoEvent(null, "p", "res_mt01", "Easy", "978978")).RunKey);
    }
    [Fact] public void RunKey_InactiveOrUntimedSeedless_Null()
    {
        Assert.Null(TrialState.Inactive.RunKey);
        Assert.Null(TrialState.Inactive.Apply(Info()).Apply(new GameExitEvent(T(20, 0))).RunKey);
        Assert.Null(TrialState.Inactive.Apply(new StageInfoEvent(null, "p", "RES_MT01", "Easy", null)).RunKey);
    }
    [Fact] public void Seedless_StageReady_KeepsAKnownSeed()
    {
        var s = TrialState.Inactive.Apply(Info()).Apply(new StageReadyEvent(T(8, 0), "SMC_MT01", null, 3));
        Assert.Equal(("396396", (int?)3, (DateTime?)T(7, 45)), (s.Seed, s.Players, s.RunStart));
    }

    [Fact] public void Chain_NextTrialStartsWithEmptyModifiers()
    {
        var s = TrialState.Inactive.Apply(InfoP(4)).Apply(Var("X")).Apply(new StageReadyEvent(T(20, 0), "DTS_MT02", "13013", 2));
        Assert.Empty(s.Modifiers);
        Assert.Equal(2, s.Players);
        Assert.Equal("DTS_MT02", s.TrialId);
    }

    // The owner's run of 2026-12-19 (OPP.log). The clock rules themselves are in TrialClockTests.
    static TrialState Owner(params string[] lines) => lines.Select(l => LogParser.Parse(l)!).Aggregate(TrialState.Inactive, (state, e) => state.Apply(e));
    const string OwnerInfo = "[2026.12.19-15.36.47:334][100]RB:  GameStageInfo changed. Program ID: programCHAIN, Trial ID: CHJ_MT02, Program difficulty: Hard, Stage: CourthouseJudicial, Mission: CHJ_MT02, Seed: 0, EffectiveNumberOfPlayers: 1\r\n";
    const string OwnerReadyPhase = "[2026.12.19-15.38.12:748][100]RB:  GamePhase changed to StageReady from WaitingForClientsPopulate.\r\n";
    const string OwnerStarted = "[2026.12.19-15.38.20:083][100]RB:  GamePhase changed to StageStarted from StageReady.\r\n";
    const string OwnerEnding = "[2026.12.19-15.40.03:709][100]RB:  GamePhase changed to StageEnding from StageStarted.\r\n";
    const string OwnerSuccess = "[2026.12.19-15.40.12:518][100]RB:  GamePhase changed to StageSuccess from StageEnding.\r\n";

    [Fact] public void Clock_LeftBeforeStageStarted_NeverStarted()
    {
        var s = Owner(OwnerInfo, "[2026.12.19-15.37.00:000][100]RB:  GamePhase changed to WaitingForClientsPopulate from None.\r\n");
        Assert.Null(s.StartedAt);
        Assert.Null(s.EndedAt);
        var left = s.Apply(new MapLoadEvent(new DateTime(2026, 12, 19, 15, 37, 30), MapKind.Lobby));
        Assert.False(left.Active);
        Assert.Null(left.StartedAt);
    }

    // The last trial's end mirrors the state's: the clock the strip shows is the same one.
    [Fact] public void Clock_LastTrialStripUsesTheSameClock()
    {
        var before = Owner(OwnerInfo, OwnerReadyPhase, OwnerStarted, OwnerEnding, OwnerSuccess);
        var last = LastTrialRules.Capture(null, before, new MapLoadEvent(new DateTime(2026, 12, 19, 15, 40, 40), MapKind.Lobby), NetworkInfo.Unknown)!;
        Assert.Equal(before.StartedAt, last.State.StartedAt);
        Assert.Equal(before.EndedAt, last.State.EndedAt);
    }

    // ---- the trial's outcome: set where the end phase sets EndedAt ----

    static TrialState Started() => TrialState.Inactive.Apply(Info()).Apply(new PhaseChangedEvent(T(10, 17), "StageStarted", "StageReady")).Apply(new PhaseChangedEvent(T(18, 13), "StageEnding"));

    [Fact] public void Outcome_StageSuccess_IsSuccess()
    {
        var s = Started().Apply(new PhaseChangedEvent(T(18, 26), "StageSuccess"));
        Assert.Equal((T(18, 26), TrialOutcome.Success), (s.EndedAt, s.Outcome));
    }

    [Fact] public void Outcome_StageFail_IsFail()
    {
        var s = Started().Apply(new PhaseChangedEvent(T(18, 26), "StageFail"));
        Assert.Equal((T(18, 26), TrialOutcome.Fail), (s.EndedAt, s.Outcome));
    }

    [Fact] public void Outcome_OtherEndPhase_IsNone()
    {
        var s = Started().Apply(new PhaseChangedEvent(T(18, 26), "ReturnToLobby"));
        Assert.Equal((T(18, 26), TrialOutcome.None), (s.EndedAt, s.Outcome));
    }

    [Fact] public void Outcome_BeforeTheEnd_IsNone() => Assert.Equal(TrialOutcome.None, Started().Outcome);

    [Fact] public void Outcome_NewRun_StartsNone()
    {
        var ended = Started().Apply(new PhaseChangedEvent(T(18, 26), "StageSuccess"));
        Assert.Equal(TrialOutcome.None, ended.Apply(Info("TFW_MT02", "376376")).Outcome);
        Assert.Equal(TrialOutcome.None, ended.Apply(new StageReadyEvent(T(20, 0), "TFW_MT02", "376376")).Outcome);
    }

    [Fact] public void Outcome_HuntRoundRestart_ClearsIt()
    {
        var round1 = Started().Apply(new PhaseChangedEvent(T(18, 26), "StageSuccess"));
        Assert.Equal(TrialOutcome.Success, round1.Outcome);
        var round2 = round1.Apply(new PhaseChangedEvent(T(20, 0), "StageStarted", "StageReady"));
        Assert.Equal((TrialOutcome.None, (DateTime?)null), (round2.Outcome, round2.EndedAt));
        var joined = round1.Apply(new PhaseChangedEvent(T(20, 0), "StageStarted", "Populating"));
        Assert.Equal(TrialOutcome.None, joined.Outcome);
    }
}
