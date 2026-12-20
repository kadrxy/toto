using System.Collections.Immutable;

namespace TrialsOverlay.Core.Tests;

// The trial clock (the owner's rule, 2026-12-19): it starts when the player leaves the start capsule (the StageStarted phase
// from StageReady) and ends at the first phase after StageEnding (the player entered the exit capsule). Lines are real OPP.log
// lines (anonymized) of the owner's runs of 2026-12-19.
[Collection("Language")]
public class TrialClockTests
{
    static TrialState Run(params string[] lines) =>
        lines.Select(l => LogParser.Parse(l + "\r\n")).Where(e => e is not null).Aggregate(TrialState.Inactive, (state, e) => state.Apply(e!));

    static DateTime At(int h, int m, int s, int ms) => new(2026, 12, 19, h, m, s, ms);

    // ---- sample 1: CHJ_MT02, one player, success ----
    const string ChjInfo = "[2026.12.19-21.41.43:998][867]RB:  GameStageInfo changed. Program ID: programCoreCH, Trial ID: CHJ_MT02, Program difficulty: Insane, Stage: CourthouseJudicial, Mission: CHJ_MT02, Seed: 0, EffectiveNumberOfPlayers: 1";
    const string ChjPopulate = "[2026.12.19-21.42.50:810][117]RB:  GamePhase changed to WaitingForClientsPopulate from Populating.";
    const string ChjReadyPhase = "[2026.12.19-21.43.02:756][550]RB:  GamePhase changed to StageReady from WaitingForClientsPopulate.";
    const string ChjReady = "[2026.12.19-21.43.02:756][550]RB:  StageReady. Trial ID: CHJ_MT02, Stage: CourthouseJudicial, Mission: CHJ_MT02, Seed: 0, ENbPlayer: 1";
    const string ChjStarted = "[2026.12.19-21.43.10:172][437]RB:  GamePhase changed to StageStarted from StageReady.";
    const string ChjEnding = "[2026.12.19-21.47.37:056][777]RB:  GamePhase changed to StageEnding from StageStarted.";
    const string ChjSuccess = "[2026.12.19-21.47.46:473][901]RB:  GamePhase changed to StageSuccess from StageEnding.";
    const string ChjLobbyPhase = "[2026.12.19-21.48.12:496][ 18]RB:  GamePhase changed to ReturnToLobby from StageSuccess.";
    const string ChjLobbyMap = "[2026.12.19-21.48.35:775][432]LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Lobby/Lobby_Persistent";

    [Fact] public void Parser_PhaseLineCarriesItsFromPhase()
    {
        var e = Assert.IsType<PhaseChangedEvent>(LogParser.Parse(ChjStarted + "\r\n"));
        Assert.Equal(("StageStarted", "StageReady"), (e.Phase, e.From));
        Assert.Equal("None", Assert.IsType<PhaseChangedEvent>(LogParser.Parse("[2026.12.19-19.47.56:490][388]RB:  GamePhase changed to WaitingForClientsPopulate from None.\r\n")).From);
    }

    // The server's note is not a phase change of this client (it was read as StageStarted).
    [Theory]
    [InlineData("[2026.12.19-19.47.56:490][388]RB:  Server GamePhase changed to StageStarted but forcing populating state.")]
    [InlineData("[2026.12.19-19.32.17:169][500]RB:  Server GamePhase changed to StageReset but forcing populating state.")]
    public void Parser_ServerNoteIsNoPhaseChange(string line) => Assert.IsType<ServerPhaseNoteEvent>(LogParser.Parse(line + "\r\n"));

    [Fact] public void Clock_StageReadyPhaseNoLongerStartsIt()
    {
        var s = Run(ChjInfo, ChjPopulate, ChjReadyPhase, ChjReady);
        Assert.Null(s.StartedAt);
        Assert.True(IslandTimers.ShowsStart(s));
        Assert.False(s.NoClock);
    }

    [Fact] public void Clock_StartsAtStageStartedFromStageReady()
    {
        var s = Run(ChjInfo, ChjPopulate, ChjReadyPhase, ChjReady, ChjStarted);
        Assert.Equal(At(21, 43, 10, 172), s.StartedAt);
        Assert.Null(s.EndedAt);
        Assert.False(IslandTimers.ShowsStart(s));
    }

    [Fact] public void Clock_StageEndingDoesNotStopIt()
    {
        var s = Run(ChjInfo, ChjReadyPhase, ChjReady, ChjStarted, ChjEnding);
        Assert.Equal(At(21, 43, 10, 172), s.StartedAt);
        Assert.Null(s.EndedAt);
    }

    [Fact] public void Clock_StopsAtTheFirstPhaseAfterStageEnding_FourThirtySix()
    {
        var s = Run(ChjInfo, ChjReadyPhase, ChjReady, ChjStarted, ChjEnding, ChjSuccess, ChjLobbyPhase);
        Assert.Equal(At(21, 47, 46, 473), s.EndedAt);
        Assert.Equal("4:36", OverlayText.FormatElapsed(s.EndedAt!.Value - s.StartedAt!.Value));
    }

    [Theory]
    [InlineData("StageFail"), InlineData("RoundCompleting"), InlineData("ReturnToLobby"), InlineData("PostGameExitTimeout")]
    public void Clock_AnyPhaseAfterStageEndingStopsIt(string phase)
    {
        var s = Run(ChjInfo, ChjReadyPhase, ChjStarted, ChjEnding, "[2026.12.19-21.47.50:000][901]RB:  GamePhase changed to " + phase + " from StageEnding.");
        Assert.Equal(At(21, 47, 50, 0), s.EndedAt);
    }

    [Fact] public void Clock_PhaseWithoutStageEndingDoesNotStopIt()
    {
        var s = Run(ChjInfo, ChjReadyPhase, ChjStarted, "[2026.12.19-21.45.00:000][1]RB:  GamePhase changed to Something from StageStarted.");
        Assert.Null(s.EndedAt);
    }

    [Fact] public void Clock_LaterPhasesDoNotMoveTheEnd()
    {
        var s = Run(ChjInfo, ChjReadyPhase, ChjStarted, ChjEnding, ChjSuccess);
        Assert.Same(s, s.Apply(LogParser.Parse(ChjLobbyPhase + "\r\n")!));
    }

    // ---- a run that ends without an end phase keeps the old end: the moment the log left it ----
    [Fact] public void Clock_NoEndPhase_MapLoadEndsItAsBefore()
    {
        var before = Run(ChjInfo, ChjReadyPhase, ChjStarted);
        var lobby = LogParser.Parse(ChjLobbyMap + "\r\n")!;
        var last = LastTrialRules.Capture(null, before, lobby, NetworkInfo.Unknown)!;
        Assert.Equal(At(21, 48, 35, 775), last.State.EndedAt);
        Assert.Equal(before.StartedAt, last.State.StartedAt);
    }

    [Fact] public void Clock_StageEndingButNoLaterPhase_MapLoadEndsIt()
    {
        var before = Run(ChjInfo, ChjReadyPhase, ChjStarted, ChjEnding);
        Assert.Null(before.EndedAt);
        var last = LastTrialRules.Capture(null, before, LogParser.Parse(ChjLobbyMap + "\r\n")!, NetworkInfo.Unknown)!;
        Assert.Equal(At(21, 48, 35, 775), last.State.EndedAt);
    }

    [Fact] public void Clock_EndedRunIsCapturedWithItsOwnEnd()
    {
        var before = Run(ChjInfo, ChjReadyPhase, ChjStarted, ChjEnding, ChjSuccess);
        var last = LastTrialRules.Capture(null, before, LogParser.Parse(ChjLobbyMap + "\r\n")!, NetworkInfo.Unknown)!;
        Assert.Equal(At(21, 47, 46, 473), last.State.EndedAt);
    }

    [Fact] public void Clock_LogRotation_CutOffRunEndsWhereTheLogLeftIt()
    {
        var running = Run(ChjInfo, ChjReadyPhase, ChjStarted);
        var cut = LastTrialRules.CaptureAtRotation(null, running, NetworkInfo.Unknown)!;
        Assert.Equal(running.StartedAt, cut.State.EndedAt);   // the exit's time is unknown: the old rule, the run's start
        var ending = Run(ChjInfo, ChjReadyPhase, ChjStarted, ChjEnding, ChjSuccess);
        Assert.Equal(At(21, 47, 46, 473), LastTrialRules.CaptureAtRotation(null, ending, NetworkInfo.Unknown)!.State.EndedAt);
    }

    // ---- sample 2: SMC_Hunt, two rounds ----
    const string HuntInfo = "[2026.12.19-19.19.10:350][892]RB:  GameStageInfo changed. Program ID: programHunt, Trial ID: SMC_Hunt, Program difficulty: Normal, Stage: ShoppingMallCarrefour, Mission: SMC_Hunt, Seed: 0, EffectiveNumberOfPlayers: 8";
    const string HuntReady1 = "[2026.12.19-19.20.16:187][248]RB:  GamePhase changed to StageReady from WaitingForClientsPopulate.";
    const string HuntStarted1 = "[2026.12.19-19.20.23:185][  5]RB:  GamePhase changed to StageStarted from StageReady.";
    const string HuntEnding1 = "[2026.12.19-19.31.07:204][821]RB:  GamePhase changed to StageEnding from StageStarted.";
    const string HuntRoundCompleting1 = "[2026.12.19-19.32.11:490][853]RB:  GamePhase changed to RoundCompleting from StageEnding.";
    const string HuntServerNote = "[2026.12.19-19.32.17:169][500]RB:  Server GamePhase changed to StageReset but forcing populating state.";
    const string HuntPopulate2 = "[2026.12.19-19.32.17:169][500]RB:  GamePhase changed to WaitingForClientsPopulate from RoundCompleting.";
    const string HuntReady2 = "[2026.12.19-19.32.39:842][989]RB:  GamePhase changed to StageReady from Populating.";
    const string HuntStarted2 = "[2026.12.19-19.32.46:929][795]RB:  GamePhase changed to StageStarted from StageReady.";
    const string HuntEnding2 = "[2026.12.19-19.43.30:764][209]RB:  GamePhase changed to StageEnding from StageStarted.";
    const string HuntRoundCompleting2 = "[2026.12.19-19.44.06:124][914]RB:  GamePhase changed to RoundCompleting from StageEnding.";
    const string HuntSuccess = "[2026.12.19-19.44.12:119][619]RB:  GamePhase changed to StageSuccess from RoundCompleting.";

    // Ruling: each round's StageStarted restarts the clock from zero; each round ends at the phase after its StageEnding.
    [Fact] public void Hunt_RoundOneEndsAtRoundCompleting()
    {
        var s = Run(HuntInfo, HuntReady1, HuntStarted1, HuntEnding1, HuntRoundCompleting1);
        Assert.Equal(At(19, 20, 23, 185), s.StartedAt);
        Assert.Equal(At(19, 32, 11, 490), s.EndedAt);
    }

    [Fact] public void Hunt_RoundTwoRestartsTheClockFromZero()
    {
        var between = Run(HuntInfo, HuntReady1, HuntStarted1, HuntEnding1, HuntRoundCompleting1, HuntServerNote, HuntPopulate2, HuntReady2);
        Assert.Equal(At(19, 32, 11, 490), between.EndedAt);   // still round one's end while round two is in its capsule
        var two = between.Apply(LogParser.Parse(HuntStarted2 + "\r\n")!);
        Assert.Equal(At(19, 32, 46, 929), two.StartedAt);
        Assert.Null(two.EndedAt);
        Assert.False(two.NoClock);
        var end = Run(HuntInfo, HuntReady1, HuntStarted1, HuntEnding1, HuntRoundCompleting1, HuntServerNote, HuntPopulate2, HuntReady2, HuntStarted2,
            HuntEnding2, HuntRoundCompleting2, HuntSuccess);
        Assert.Equal(At(19, 44, 6, 124), end.EndedAt);
        Assert.Equal("11:19", OverlayText.FormatElapsed(end.EndedAt!.Value - end.StartedAt!.Value));
    }

    // ---- sample 3: SMC_MT02 joined in progress (an invasion): no StageReady phase, no start in the log ----
    const string JoinMap = "[2026.12.19-19.47.55:274][350]LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Global/OPP_Persistent";
    const string JoinVariator = "[2026.12.19-19.47.56:490][388]RB:  Variator Active: invasion_global";
    const string JoinNote = "[2026.12.19-19.47.56:490][388]RB:  Server GamePhase changed to StageStarted but forcing populating state.";
    const string JoinPopulate = "[2026.12.19-19.47.56:490][388]RB:  GamePhase changed to WaitingForClientsPopulate from None.";
    const string JoinInfo = "[2026.12.19-19.47.56:491][388]RB:  GameStageInfo changed. Program ID: programCoreSM, Trial ID: SMC_MT02, Program difficulty: Normal, Stage: ShoppingMallCarrefour, Mission: SMC_MT02, Seed: 0, EffectiveNumberOfPlayers: 1";
    const string JoinStarted = "[2026.12.19-19.48.14:800][627]RB:  GamePhase changed to StageStarted from WaitingForClientsPopulate.";
    const string JoinReady = "[2026.12.19-19.48.14:800][627]RB:  StageReady. Trial ID: SMC_MT02, Stage: ShoppingMallCarrefour, Mission: SMC_MT02, Seed: 0, ENbPlayer: 1";
    const string JoinLobbyMap = "[2026.12.19-19.51.24:925][459]LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Lobby/Lobby_Persistent";

    [Fact] public void Joined_HasNoClockAndNoStartCard()
    {
        var s = Run(JoinMap, JoinVariator, JoinNote, JoinPopulate, JoinInfo, JoinNote, JoinStarted, JoinReady);
        Assert.True(s.Active);
        Assert.True(s.NoClock);
        Assert.Null(s.StartedAt);
        Assert.False(IslandTimers.ShowsStart(s));
        Assert.Equal("SMC_MT02", s.TrialId);
    }

    // The join is marked before the stage info: the server's "to StageStarted" note. From the stage info on there is no Start card and no time.
    [Fact] public void Joined_FromTheStageInfoOn_NoStartCardAndNoTime()
    {
        var s = Run(JoinMap, JoinVariator, JoinNote, JoinPopulate, JoinInfo);
        Assert.True(s.NoClock);
        Assert.False(IslandTimers.ShowsStart(s));
        Assert.Null(TrialCard.From(s, NetworkInfo.Unknown, At(19, 48, 0, 0)).TimeText);
        Assert.Null(TrialCard.From(s, NetworkInfo.Unknown, At(19, 48, 0, 0)).Elapsed);
        Assert.Equal("SMC_MT02|run:20261219T194756491", s.RunKey);
    }

    [Fact] public void Joined_ServerNoteIsItsOwnEvent_AndOnlyStageStartedCounts()
    {
        Assert.Equal("StageStarted", Assert.IsType<ServerPhaseNoteEvent>(LogParser.Parse(JoinNote + "\r\n")).Phase);
        Assert.Equal("StageReset", Assert.IsType<ServerPhaseNoteEvent>(LogParser.Parse(HuntServerNote + "\r\n")).Phase);
        // A normal run: Hunt's "to StageReset" note (inside a run) and a note never leave a normal run without a clock.
        var normal = Run(JoinMap, "[2026.12.19-19.47.56:000][1]RB:  Server GamePhase changed to StageReset but forcing populating state.", JoinPopulate, JoinInfo);
        Assert.False(normal.NoClock);
        Assert.True(IslandTimers.ShowsStart(normal));
    }

    [Fact] public void NormalRun_WithoutNotes_StillHasItsStartCard()
    {
        var s = Run("[2026.12.19-21.41.43:000][1]LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Global/OPP_Persistent", ChjInfo);
        Assert.False(s.NoClock);
        Assert.True(IslandTimers.ShowsStart(s));
    }

    [Fact] public void StageStartedFromReady_WithoutATimestamp_DoesNotMarkJoined()
    {
        var s = Run(ChjInfo, ChjReadyPhase).Apply(new PhaseChangedEvent(null, "StageStarted", "StageReady"));
        Assert.False(s.NoClock);
        Assert.Null(s.StartedAt);
    }

    [Fact] public void LastTrial_FrozenFromTheEndingWait_IsNotEnding()
    {
        var before = Run(ChjInfo, ChjReadyPhase, ChjStarted, ChjEnding);
        Assert.True(before.Ending);
        Assert.False(LastTrialRules.Capture(null, before, LogParser.Parse(ChjLobbyMap + "\r\n")!, NetworkInfo.Unknown)!.State.Ending);
    }

    [Fact] public void Joined_RunKeyIsUnchanged()
    {
        var joined = Run(JoinMap, JoinVariator, JoinPopulate, JoinInfo, JoinStarted);
        var asBefore = Run(JoinMap, JoinVariator, JoinPopulate, JoinInfo);
        Assert.Equal(asBefore.RunKey, joined.RunKey);
        Assert.Equal("SMC_MT02|run:20261219T194756491", joined.RunKey);
    }

    [Fact] public void Joined_ShowsNoTime_WindowCardAndIsland()
    {
        var s = Run(JoinMap, JoinVariator, JoinPopulate, JoinInfo, JoinStarted, JoinReady);
        var now = At(19, 49, 0, 0);
        var card = TrialCard.From(s, NetworkInfo.Unknown, now);
        Assert.False(card.HasTime);
        Assert.Null(card.TimeText);
        Assert.Null(card.Elapsed);
        var m = IslandView.For(new IslandInput(s, NetworkInfo.Unknown, null, now, null, AnswerTable.Empty) { ShowsStart = IslandTimers.ShowsStart(s) })!;
        Assert.Equal(IslandKind.Compact, m.Kind);
        Assert.Null(m.Time);
        Assert.False(m.Live);
    }

    [Fact] public void Joined_LastTrialShowsNoTimeEither()
    {
        var s = Run(JoinMap, JoinVariator, JoinPopulate, JoinInfo, JoinStarted, JoinReady);
        var last = LastTrialRules.Capture(null, s, LogParser.Parse(JoinLobbyMap + "\r\n")!, NetworkInfo.Unknown)!;
        Assert.True(last.State.NoClock);
        Assert.False(TrialCard.From(last.State, NetworkInfo.Unknown, At(19, 52, 0, 0)).HasTime);
        var m = IslandView.For(new IslandInput(TrialState.Inactive, NetworkInfo.Unknown, last, At(19, 52, 0, 0), null, AnswerTable.Empty))!;
        Assert.Equal(IslandKind.Lobby, m.Kind);
        Assert.Null(m.Time);
    }

    [Fact] public void Joined_EndScreenStillEnds_ForTheRefOfASeedlessRun()
    {
        var s = Run(JoinMap, JoinVariator, JoinPopulate, JoinInfo, JoinStarted, JoinReady,
            "[2026.12.19-19.50.20:000][1]RB:  GamePhase changed to StageEnding from StageStarted.",
            "[2026.12.19-19.50.22:700][1]RB:  GamePhase changed to StageSuccess from StageEnding.");
        Assert.Equal(At(19, 50, 22, 700), s.EndedAt);
        Assert.Null(s.StartedAt);
    }

    [Fact] public void Normal_RunHasTime()
    {
        var s = Run(ChjInfo, ChjReadyPhase, ChjStarted, ChjEnding, ChjSuccess);
        var card = TrialCard.From(s, NetworkInfo.Unknown, At(21, 50, 0, 0));
        Assert.True(card.HasTime);
        Assert.Equal("4:36", card.TimeText);
    }

    [Fact] public void Joined_ThenARoundWithItsOwnStart_GetsAClock()
    {
        var s = Run(JoinMap, JoinVariator, JoinPopulate, JoinInfo, JoinStarted).Apply(new PhaseChangedEvent(At(19, 55, 0, 0), "StageStarted", "StageReady"));
        Assert.False(s.NoClock);
        Assert.Equal(At(19, 55, 0, 0), s.StartedAt);
    }
}
