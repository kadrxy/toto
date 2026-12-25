namespace TrialsOverlay.Core.Tests;

public sealed class LastTrialTests : TempLogTestBase
{
    static DateTime T(int m, int s) => new(2026, 12, 4, 13, m, s);
    static readonly DateTime T0 = T(7, 45), T1 = T(10, 17), T2 = T(18, 13), T3 = T(18, 42);

    static StageInfoEvent Info(string trial = "RES_MT01", string? seed = "296296", DateTime? at = null) =>
        new(at ?? T0, "programRESORT", trial, "Easy", seed);

    // Feeds the events in TrialMonitor.Poll's order: the capture sees the state and network before the event.
    static (LastTrial? Last, TrialState State, NetworkInfo Network) Feed(params LogEvent[] events) =>
        Feed(null, TrialState.Inactive, NetworkInfo.Unknown, events);

    static (LastTrial? Last, TrialState State, NetworkInfo Network) Feed(LastTrial? last, TrialState state, NetworkInfo network,
        params LogEvent[] events)
    {
        foreach (var e in events)
        {
            last = LastTrialRules.Capture(last, state, e, network);
            state = state.Apply(e);
            network = network.Apply(e);
        }
        return (last, state, network);
    }

    [Fact] public void EndPhase_FreezesAtEndPhaseTime()
    {
        var (last, _, _) = Feed(Info(), new PhaseChangedEvent(T1, "StageStarted"), new PhaseChangedEvent(T2, "StageEnding"),
            new PhaseChangedEvent(T2.AddSeconds(9), "StageSuccess"), new MapLoadEvent(T3, MapKind.Lobby));
        Assert.NotNull(last);
        Assert.Equal(("RES_MT01", "296296"), (last!.State.TrialId, last.State.Seed));
        Assert.Equal(T1, last.State.StartedAt);
        Assert.Equal(T2.AddSeconds(9), last.State.EndedAt);   // the first phase after StageEnding, not StageEnding itself
    }

    [Theory] [InlineData("StageSuccess", TrialOutcome.Success)] [InlineData("StageFail", TrialOutcome.Fail)] [InlineData("ReturnToLobby", TrialOutcome.None)]
    public void EndPhase_KeepsTheOutcomeInTheCapturedLastTrial(string phase, TrialOutcome outcome)
    {
        var (last, _, _) = Feed(Info(), new PhaseChangedEvent(T1, "StageStarted"), new PhaseChangedEvent(T2, "StageEnding"),
            new PhaseChangedEvent(T2.AddSeconds(9), phase), new MapLoadEvent(T3, MapKind.Lobby));
        Assert.Equal(outcome, last!.State.Outcome);
    }

    [Fact] public void LeftMidRun_HasNoOutcome()
    {
        var (last, _, _) = Feed(Info(), new PhaseChangedEvent(T1, "StageStarted"), new MapLoadEvent(T3, MapKind.Lobby));
        Assert.Equal(TrialOutcome.None, last!.State.Outcome);
    }

    [Fact] public void LeftMidRun_FreezesAtLeavingEvent()
    {
        var (last, _, _) = Feed(Info(), new PhaseChangedEvent(T1, "StageStarted"), new MapLoadEvent(T3, MapKind.Lobby));
        Assert.Equal(T1, last!.State.StartedAt);
        Assert.Equal(T3, last.State.EndedAt);
    }

    [Fact] public void NeverStarted_EndsAtEventTime()
    {
        var (last, _, _) = Feed(Info(), new MapLoadEvent(T3, MapKind.Lobby));
        Assert.Null(last!.State.StartedAt);
        Assert.Equal(T3, last.State.EndedAt);
    }

    [Fact] public void NewTrial_CapturesThePreviousRun()
    {
        var (last, state, _) = Feed(Info("RES_MT01", "296296"), new PhaseChangedEvent(T1, "StageStarted"),
            Info("TSR_MT01", "215215", T3));
        Assert.Equal(("RES_MT01", "296296"), (last!.State.TrialId, last.State.Seed));
        Assert.Equal(T3, last.State.EndedAt);
        Assert.True(state.Active);
        Assert.Equal(("TSR_MT01", "215215"), (state.TrialId, state.Seed));
    }

    [Fact] public void StageReadyForAnotherTrial_CapturesThePreviousRun()
    {
        var (last, state, _) = Feed(Info("RES_MT01", "296296"), new StageReadyEvent(T3, "TSR_MT01", "215215"));
        Assert.Equal("RES_MT01", last!.State.TrialId);
        Assert.Equal("TSR_MT01", state.TrialId);
    }

    [Fact] public void GameExit_Captures()
    {
        var (last, _, _) = Feed(Info(), new GameExitEvent(T3));
        Assert.Equal(("RES_MT01", T3), (last!.State.TrialId, last.State.EndedAt));
    }

    [Fact] public void SeedUpdateInSameRun_DoesNotCapture()
    {
        var (last, state, _) = Feed(Info("RES_MT01", "296296"), new StageReadyEvent(T1, "RES_MT01", "400400"));
        Assert.Null(last);
        Assert.Equal("400400", state.Seed);
    }

    [Fact] public void OtherEventsInARun_DoNotCapture()
    {
        var (last, _, _) = Feed(Info(), new PhaseChangedEvent(T1, "StageStarted"), new VariatorEvent(T1, "ExitRush"),
            new PhaseChangedEvent(T2, "StageEnding"), new QosRegionEvent(T2, "eu-central-1"), new QosPingEvent(T2, "eu-central-1", 50));
        Assert.Null(last);
    }

    [Fact] public void NotActive_KeepsExisting()
    {
        var (existing, state, network) = Feed(Info(), new MapLoadEvent(T3, MapKind.Lobby));
        Assert.NotNull(existing);
        var (last, _, _) = Feed(existing, state, network, new MapLoadEvent(T(20, 0), MapKind.MainMenu), new GameExitEvent(T(21, 0)));
        Assert.Same(existing, last);
    }

    [Fact] public void NoEventTime_EndsAtStart()
    {
        var (last, _, _) = Feed(Info(), new PhaseChangedEvent(T1, "StageStarted"), new MapLoadEvent(null, MapKind.Lobby));
        Assert.Equal(T1, last!.State.EndedAt);
    }

    [Fact] public void NetworkIsSnapshotAtCapture()
    {
        var (last, _, network) = Feed(new QosRegionEvent(T0, "ap-southeast-1"), new QosPingEvent(T0, "ap-southeast-1", 62), Info(),
            new MapLoadEvent(T3, MapKind.Lobby), new QosPingEvent(T(19, 0), "ap-southeast-1", 80));
        Assert.Equal(new NetworkInfo("ap-southeast-1", 62), last!.Network);
        Assert.Equal(80, network.PingMs);
    }

    [Fact] public void Line_TitleSeedLabelAndSavedCode()
    {
        var (last, _, _) = Feed(Info("RES_MT01", "296296"), new MapLoadEvent(T3, MapKind.Lobby));
        var saved = AnswerTable.Empty.Put(new AnswerEntry("RES_MT01", "296296", "266", "Easy", new DateTimeOffset(T3, TimeSpan.Zero)));
        Assert.Equal(new LastTrialLine("Cinayeti Çöz · Seed #296", "Şifre: 266"), LastTrialLine.For(last!, saved, T3));
        Assert.Equal(new LastTrialLine("Cinayeti Çöz · Seed #296", "Şifre kayıtlı değil"), LastTrialLine.For(last!, AnswerTable.Empty, T3));
    }

    [Fact] public void Line_SeedWithoutShortForm_UsesRawSeed()
    {
        var (last, _, _) = Feed(Info("RES_MT01", "123456"), new MapLoadEvent(T3, MapKind.Lobby));
        Assert.Equal("Cinayeti Çöz · Seed 123456", LastTrialLine.For(last!, AnswerTable.Empty, T3).Summary);
    }

    static LastTrialLine LineFor(string trial, string seed, string? code)
    {
        var (last, _, _) = Feed(Info(trial, seed), new MapLoadEvent(T3, MapKind.Lobby));
        var table = code is null ? AnswerTable.Empty : AnswerTable.Empty.Put(new AnswerEntry(trial, seed, code, "Easy", new DateTimeOffset(T3, TimeSpan.Zero)));
        return LastTrialLine.For(last!, table, T3);
    }

    [Fact] public void LastTrialLine_Beguile_SplitsAroundIcons()
    {
        var l = LineFor("FPI_MT01", "296296", "moon spades heart moon");
        Assert.Equal("Şifre: ", l.CodeLine); Assert.Equal(new[] { "moon", "spades", "heart", "moon" }, l.Symbols); Assert.Equal("", l.SymbolsAfter);
    }
    [Fact] public void LastTrialLine_Truth_Digits()
    {
        var l = LineFor("FPI_MT02", "296296", CodeFormatTests.Partial);
        Assert.Equal("Şifre: 4729 · 3651 · ????", l.CodeLine); Assert.Null(l.Symbols);
    }
    [Fact] public void LastTrialLine_Decoder_IsStoredText()
    {
        var l = LineFor("MHS_MT01", "296296", "Triangle 438 · Skull 345 · Sun 574");
        Assert.Equal("Şifre: Triangle 438 · Skull 345 · Sun 574", l.CodeLine);
    }
    [Fact] public void LastTrialLine_NoneTrial_SaysNoCode()
    {
        Assert.Equal("Paylaşılacak bilgi yok", LineFor("ORS_MT01", "296296", null).CodeLine);
        Assert.Equal("Paylaşılacak bilgi yok", LineFor("ORS_MT01", "296296", "Taç 1").CodeLine);
    }

    // Final fix wave (ruling 1(b)): a Soon trial's stored code shows as for a known code; without one it is like a no-code trial.
    [Fact] public void LastTrial_Soon_ShowsItsStoredCode_ElseLikeNone()
    {
        var soon = LineFor("SRR_MT01", "296296", "Taç 1");
        Assert.Equal("Şifre: Taç 1", soon.CodeLine);
        Assert.Null(soon.Symbols);
        Assert.Equal("Paylaşılacak bilgi yok", LineFor("SRR_MT01", "296296", null).CodeLine);
        Assert.Equal("Paylaşılacak bilgi yok", LineFor("ORS_MT01", "296296", "Taç 1").CodeLine);
    }

    [Fact] public void Seedless_LastTrialLine_TitleOnly_NoCodeLine()
    {
        var (last, _, _) = Feed(LogParser.Parse(LogParserTests.SeedlessInfoLine)!, LogParser.Parse(LogParserTests.SeedlessReadyLine)!,
            new MapLoadEvent(T3, MapKind.Lobby));
        var saved = AnswerTable.Empty.Put(new AnswerEntry("RES_MT01", "296296", "266", "Easy", new DateTimeOffset(T3, TimeSpan.Zero)));
        Assert.Equal(new LastTrialLine("Cinayeti Çöz", null), LastTrialLine.For(last!, saved, T3));
        // A trial with no code at all reads the same: no code line without a seed.
        var (none, _, _) = Feed(Info("ORS_MT01", null), new MapLoadEvent(T3, MapKind.Lobby));
        Assert.Null(LastTrialLine.For(none!, AnswerTable.Empty, T3).CodeLine);
    }

    // Re-review N1: two lines built from the same Beguile code (each parse allocates its own symbols) are equal.
    [Fact] public void LastTrialLine_SameBeguileCode_ComparesEqual()
    {
        var a = LineFor("FPI_MT01", "296296", "moon spades heart moon");
        var b = LineFor("FPI_MT01", "296296", "moon spades heart moon");
        Assert.NotSame(a.Symbols, b.Symbols);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, LineFor("FPI_MT01", "296296", "moon spades heart star"));
    }

    // Final review M5: a seedless run that saved a code reads like a seeded one with a saved code; its title stays (no seed to name).
    [Fact] public void Seedless_LastTrialLine_WithTheRunsSavedCode_NamesTheCode()
    {
        var (last, _, _) = Feed(LogParser.Parse(LogParserTests.SeedlessInfoLine)!, LogParser.Parse(LogParserTests.SeedlessReadyLine)!,
            new MapLoadEvent(T3, MapKind.Lobby));
        var own = new AnswerEntry("RES_MT01", "", "266", "Easy", new DateTimeOffset(T3, TimeSpan.Zero));
        Assert.Equal(new LastTrialLine("Cinayeti Çöz", "Şifre: 266"), LastTrialLine.For(last!, AnswerTable.Empty, T3, own));
        var (none, _, _) = Feed(Info("ORS_MT01", null), new MapLoadEvent(T3, MapKind.Lobby));
        Assert.Null(LastTrialLine.For(none!, AnswerTable.Empty, T3, own with { Trial = "ORS_MT01" }).CodeLine);
    }

    [Fact] public void Seedless_SameTrialAgain_CapturesThePreviousRun()
    {
        var again = LogParser.Parse(LogParserTests.SeedlessInfoLine.Replace("09.39.11:347", "10.02.05:010", StringComparison.Ordinal))!;
        var (last, state, _) = Feed(LogParser.Parse(LogParserTests.SeedlessInfoLine)!, LogParser.Parse(LogParserTests.SeedlessReadyLine)!, again);
        Assert.Equal("RES_MT01|run:20261207T093911347", last!.State.RunKey);
        Assert.Equal("RES_MT01|run:20261207T100205010", state.RunKey);
    }

    const string Header = "Log file open, 12/04/26 13:00:00\r\n";
    const string StageInfoLine = "[2026.12.04-13.07.45:001][374]RB:  GameStageInfo changed. Program ID: programCHAIN, Trial ID: PSB_MT02, Program difficulty: Hard, Stage: PoliceStationBasement, Mission: PSB_MT02, Seed: 685685, EffectiveNumberOfPlayers: 4\r\n";
    const string StartedLine = "[2026.12.04-13.10.17:610][336]RB:  GamePhase changed to StageStarted from StageReady.\r\n";
    const string EndingLine = "[2026.12.04-13.18.13:000][336]RB:  GamePhase changed to StageEnding from StageStarted.\r\n";
    const string SuccessLine = "[2026.12.04-13.18.22:000][336]RB:  GamePhase changed to StageSuccess from StageEnding.\r\n";
    const string LobbyLine = "[2026.12.04-13.18.42:000][1]LogLoad: LoadMap: 203.0.113.10:7781/Game/Maps/Lobby/Lobby_Persistent?Source=x\r\n";

    [Fact] public void Monitor_LastTrial_SurvivesRotation()
    {
        Write(Header + StageInfoLine + StartedLine);
        var m = new TrialMonitor(new LogTailer(path));
        Assert.True(m.Poll());
        Assert.Null(m.LastTrial);

        Append(EndingLine + SuccessLine + LobbyLine);
        Assert.True(m.Poll());
        var last = m.LastTrial;
        Assert.NotNull(last);
        Assert.Equal(("PSB_MT02", "685685"), (last!.State.TrialId, last.State.Seed));
        Assert.Equal(new DateTime(2026, 12, 4, 13, 18, 22), last.State.EndedAt);
        Assert.False(m.State.Active);
        Assert.Equal(GameScene.Lobby, m.Scene);

        Write("Log file open, 12/04/26 14:00:00\r\n");
        m.Poll();
        Assert.Equal(GameScene.Starting, m.Scene); // the rotation happened
        Assert.Same(TrialState.Inactive, m.State);
        Assert.Same(last, m.LastTrial);
    }

    const string TrialMapLine = "[2026.12.04-13.07.40:000][1]LogLoad: LoadMap: 203.0.113.10:7781/Game/Maps/Global/OPP_Persistent?Source=x\r\n";
    const string Qos = "[2026.12.04-13.04.08:555][641]LogQos: Display: ";
    const string QosLines = Qos + "Current: EU-CENTRAL-1 \r\n" + Qos + "\t  Datacenter: eu-central-1 56ms (100.00%) Success\r\n";
    const string VariatorLine = "[2026.12.04-13.10.17:617][336]RB:  Variator Active: ExitRush\r\n";

    [Fact] public void Rotation_WhileActive_CapturesTheRun()
    {
        Write(Header + QosLines + TrialMapLine + StageInfoLine + StartedLine + VariatorLine);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.True(m.State.Active);
        Assert.Equal(GameScene.TrialLoading, m.Scene);
        Assert.Equal(new NetworkInfo("eu-central-1", 56), m.Network);
        Assert.Null(m.LastTrial);

        // The game crashed: no exit line, and the next start writes a new, shorter log.
        Write("Log file open, 12/04/26 14:00:00\r\n");
        Assert.True(m.Poll());
        Assert.Equal(GameScene.Starting, m.Scene);
        Assert.Same(TrialState.Inactive, m.State);
        var last = m.LastTrial;
        Assert.NotNull(last);
        Assert.Equal(("PSB_MT02", "685685"), (last!.State.TrialId, last.State.Seed));
        Assert.Equal(new DateTime(2026, 12, 4, 13, 10, 17, 610), last.State.StartedAt);
        Assert.Equal(last.State.StartedAt, last.State.EndedAt);
        Assert.Equal(new NetworkInfo("eu-central-1", 56), last.Network);
    }

    [Fact] public void Rotation_EndsAtEndPhaseElseStart()
    {
        var (_, ended, network) = Feed(Info(), new PhaseChangedEvent(T1, "StageStarted"), new PhaseChangedEvent(T2, "StageEnding"),
            new PhaseChangedEvent(T2.AddSeconds(9), "StageSuccess"));
        Assert.Equal(T2.AddSeconds(9), LastTrialRules.CaptureAtRotation(null, ended, network)!.State.EndedAt);
        // StageEnding alone is no end: a run cut off right after it ends like a running one.
        var (_, ending, _) = Feed(Info(), new PhaseChangedEvent(T1, "StageStarted"), new PhaseChangedEvent(T2, "StageEnding"));
        Assert.Equal(T1, LastTrialRules.CaptureAtRotation(null, ending, network)!.State.EndedAt);
        var (_, running, _) = Feed(Info(), new PhaseChangedEvent(T1, "StageStarted"));
        Assert.Equal(T1, LastTrialRules.CaptureAtRotation(null, running, network)!.State.EndedAt);
        var (_, loading, _) = Feed(Info());
        Assert.Null(LastTrialRules.CaptureAtRotation(null, loading, network)!.State.EndedAt);
        var (existing, inactive, _) = Feed(Info(), new MapLoadEvent(T3, MapKind.Lobby));
        Assert.Same(existing, LastTrialRules.CaptureAtRotation(existing, inactive, network));
    }

    [Fact] public void Poll_TrueWhenOnlyLastTrialChanges()
    {
        Write(Header);
        var m = new TrialMonitor(new LogTailer(path));
        Assert.False(m.Poll());

        // A whole run in one poll: State ends on the same Inactive object and Network does not change.
        Append(StageInfoLine + LobbyLine);
        Assert.True(m.Poll());
        Assert.Same(TrialState.Inactive, m.State);
        Assert.Same(NetworkInfo.Unknown, m.Network);
        Assert.Equal(("PSB_MT02", "685685"), (m.LastTrial!.State.TrialId, m.LastTrial.State.Seed));
    }
}
