namespace TrialsOverlay.Core.Tests;

public class LogParserTests
{
    const string Ts = "[2026.12.04-13.07.45:001][374]";
    static readonly DateTime At = new(2026, 12, 4, 13, 7, 45, 1);

    [Fact] public void ParseTimestamp_ReadsLocalWallClock() => Assert.Equal(At, LogParser.ParseTimestamp(Ts + "RB:  x"));
    [Fact] public void ParseTimestamp_NoPrefix_Null() => Assert.Null(LogParser.ParseTimestamp("LogPakFile: Display: Found Pak file"));

    [Fact] public void Parse_StageInfo()
    {
        var e = Assert.IsType<StageInfoEvent>(LogParser.Parse(Ts + "RB:  GameStageInfo changed. Program ID: programCHAIN, Trial ID: SMC_MT01, Program difficulty: Easy, Stage: ShoppingMallCarrefour, Mission: SMC_MT01, Seed: 396396, EffectiveNumberOfPlayers: 4"));
        Assert.Equal(("programCHAIN", "SMC_MT01", "Easy", "396396", (DateTime?)At), (e.ProgramId, e.TrialId, e.Difficulty, e.Seed, e.Time));
    }

    [Fact] public void Parse_StageInfo_ProgramNone()
    {
        var e = Assert.IsType<StageInfoEvent>(LogParser.Parse(Ts + "RB:  GameStageInfo changed. Program ID: None, Trial ID: release2_saigon_hard, Program difficulty: Normal, Stage: X, Mission: Y, Seed: 459459, EffectiveNumberOfPlayers: 1"));
        Assert.Equal(("release2_saigon_hard", "459459"), (e.TrialId, e.Seed));
    }

    [Fact] public void Parse_StageReady()
    {
        var e = Assert.IsType<StageReadyEvent>(LogParser.Parse(Ts + "RB:  StageReady. Trial ID: SMC_MT01, Stage: ShoppingMallCarrefour, Mission: SMC_MT01, Seed: 396396, ENbPlayer: 4"));
        Assert.Equal(("SMC_MT01", "396396"), (e.TrialId, e.Seed));
    }

    [Fact] public void Parse_SeedFiveDigits() =>
        Assert.Equal("20020", Assert.IsType<StageReadyEvent>(LogParser.Parse(Ts + "RB:  StageReady. Trial ID: CHJ_MT02, Stage: S, Mission: M, Seed: 20020, ENbPlayer: 4")).Seed);

    [Theory]
    [InlineData("RB:  GamePhase changed to StageStarted from StageReady.", "StageStarted")]
    [InlineData("RB:  GamePhase changed to WaitingForPlayers from None.", "WaitingForPlayers")]
    public void Parse_PhaseChanged(string body, string phase) =>
        Assert.Equal(phase, Assert.IsType<PhaseChangedEvent>(LogParser.Parse(Ts + body)).Phase);

    [Fact] public void Parse_Variator() =>
        Assert.Equal("WE_Bundle_DualMandatorySecondaryObjectives", Assert.IsType<VariatorEvent>(LogParser.Parse(Ts + "RB:  Variator Active: WE_Bundle_DualMandatorySecondaryObjectives")).Name);

    [Theory]
    [InlineData("LogLoad: LoadMap: /Game/Maps/Global/MainMenu?Name=Player", MapKind.MainMenu)]
    [InlineData("LogLoad: LoadMap: /Game/Maps/Global/MainMenu", MapKind.MainMenu)]
    [InlineData("LogLoad: LoadMap: 203.0.113.10:7788/Game/Maps/Lobby/Lobby_Persistent?Source=MainMenu", MapKind.Lobby)]
    [InlineData("LogLoad: LoadMap: 203.0.113.10:7781/Game/Maps/Global/OPP_Persistent?Source=TrialChaining", MapKind.Trial)]
    public void Parse_LoadMap(string body, MapKind kind) =>
        Assert.Equal(kind, Assert.IsType<MapLoadEvent>(LogParser.Parse(Ts + body)).Kind);

    [Theory]
    [InlineData(Ts + "LogLoad: Took 2.400699 seconds to LoadMap(/Game/Maps/Global/MainMenu)")]
    [InlineData(Ts + "LogNet: Browse: /Game/Maps/Global/MainMenu?Name=Player")]
    [InlineData(Ts + "LogLoad: LoadMap: /Game/Maps/Other/Something")]
    [InlineData(Ts + "LogWorld: UWorld::CleanupWorld for EvaluationCorridor-01, bSessionEnded=true")]
    [InlineData(Ts + "RB:  GameStageInfo changed. Program ID: programCHAIN")]
    [InlineData("")]
    [InlineData("garbage")]
    public void Parse_IgnoresEverythingElse(string line) => Assert.Null(LogParser.Parse(line));

    [Fact] public void Parse_GameExit() => Assert.IsType<GameExitEvent>(LogParser.Parse(Ts + "LogExit: Exiting."));

    [Fact] public void Parse_NoTimestamp_TimeIsNull() =>
        Assert.Null(Assert.IsType<VariatorEvent>(LogParser.Parse("RB:  Variator Active: ExitRush")).Time);

    [Fact] public void Parse_LeadingBom_Tolerated() =>
        Assert.Equal(At, Assert.IsType<GameExitEvent>(LogParser.Parse("﻿" + Ts + "LogExit: Exiting.")).Time);

    [Fact] public void ParseTimestamp_KindIsUnspecified() =>
        Assert.Equal(DateTimeKind.Unspecified, LogParser.ParseTimestamp(Ts + "x")!.Value.Kind);

    [Fact] public void ParseTimestamp_NonAsciiDigits_NullWithoutThrowing() =>
        Assert.Null(LogParser.ParseTimestamp("[\u0662\u0660\u0662\u0666.12.04-13.07.45:001][374]RB:  x"));

    [Fact] public void Parse_LoadMap_OnlyPathCounts_NotQueryOptions() =>
        Assert.Equal(MapKind.Lobby, Assert.IsType<MapLoadEvent>(LogParser.Parse(Ts + "LogLoad: LoadMap: 203.0.113.10:7788/Game/Maps/Lobby/Lobby_Persistent?Source=/Game/Maps/Global/MainMenu")).Kind);

    [Fact] public void Parse_PrefilterHitRegexMiss_FallsThrough() =>
        Assert.IsType<VariatorEvent>(LogParser.Parse(Ts + "RB:  StageReady. broken Variator Active: ExitRush"));

    const string Q = "[2026.12.04-13.04.08:555][641]LogQos: Display: ";
    static readonly DateTime TQ = new(2026, 12, 4, 13, 4, 8, 555);

    [Fact] public void Parse_QosCurrentRegion() =>
        Assert.Equal(new QosRegionEvent(TQ, "ap-southeast-1"), LogParser.Parse(Q + "Current: AP-SOUTHEAST-1 "));
    [Fact] public void Parse_QosDatacenterSuccess() =>
        Assert.Equal(new QosPingEvent(TQ, "ap-southeast-1", 62), LogParser.Parse(Q + "\t  Datacenter: ap-southeast-1 62ms (100.00%) Success"));
    [Fact] public void Parse_QosDatacenterInvalid_NullPing() =>
        Assert.Equal(new QosPingEvent(TQ, "eu-central-1", null), LogParser.Parse(Q + "\t  Datacenter: eu-central-1 175ms (0.00%) Invalid"));
    [Theory][InlineData("Region Info:")][InlineData("Current: ")][InlineData("\t  Datacenter: ap-southeast-1 ms (100.00%) Success")]
    public void Parse_QosNoise_Null(string rest) => Assert.Null(LogParser.Parse(Q + rest));

    [Fact] public void StageInfo_ParsesPlayers() => Assert.Equal(4, Assert.IsType<StageInfoEvent>(LogParser.Parse(
        "[2026.12.05-17.56.27:340][430]RB:  GameStageInfo changed. Program ID: programReborn, Trial ID: DTS_MT03, Program difficulty: Normal, Stage: DowntownSewer, Mission: DTS_MT03, Seed: 995995, EffectiveNumberOfPlayers: 4")).Players);
    [Fact] public void StageInfo_WithoutPlayers_Null()
    {
        var e = Assert.IsType<StageInfoEvent>(LogParser.Parse(Ts + "RB:  GameStageInfo changed. Program ID: programCHAIN, Trial ID: SMC_MT01, Program difficulty: Easy, Stage: ShoppingMallCarrefour, Mission: SMC_MT01, Seed: 396396"));
        Assert.Null(e.Players);
        Assert.Equal(("programCHAIN", "SMC_MT01", "Easy", "396396"), (e.ProgramId, e.TrialId, e.Difficulty, e.Seed));
    }
    [Fact] public void StageReady_ParsesENbPlayer() => Assert.Equal(2, Assert.IsType<StageReadyEvent>(LogParser.Parse(
        "[2026.12.05-18.14.16:876][987]RB:  StageReady. Trial ID: DTS_MT02, Stage: DowntownSewer, Mission: DTS_MT02, Seed: 13013, ENbPlayer: 2")).Players);
    [Fact] public void StageReady_WithoutPlayers_Null()
    {
        var e = Assert.IsType<StageReadyEvent>(LogParser.Parse(Ts + "RB:  StageReady. Trial ID: DTS_MT02, Stage: DowntownSewer, Mission: DTS_MT02, Seed: 13013"));
        Assert.Null(e.Players);
        Assert.Equal("13013", e.Seed);
    }

    // The seedless log (Red Barrels, 2026-12-07): today's lines with the seed part removed.
    internal const string SeedlessInfoLine = "[2026.12.07-09.39.11:347][443]RB:  GameStageInfo changed. Program ID: programCoreRE, Trial ID: RES_MT01, Program difficulty: Easy, Stage: ResortSpa, Mission: RES_MT01, EffectiveNumberOfPlayers: 1";
    internal const string SeedlessReadyLine = "[2026.12.07-09.40.28:329][887]RB:  StageReady. Trial ID: RES_MT01, Stage: ResortSpa, Mission: RES_MT01, ENbPlayer: 1";

    [Fact] public void StageInfo_WithoutSeed_Parses()
    {
        var e = Assert.IsType<StageInfoEvent>(LogParser.Parse(SeedlessInfoLine));
        Assert.Null(e.Seed);
        Assert.Equal(("programCoreRE", "RES_MT01", "Easy", (int?)1), (e.ProgramId, e.TrialId, e.Difficulty, e.Players));
        Assert.Equal(new DateTime(2026, 12, 7, 9, 39, 11, 347), e.Time);
    }

    [Fact] public void StageReady_WithoutSeed_Parses()
    {
        var e = Assert.IsType<StageReadyEvent>(LogParser.Parse(SeedlessReadyLine));
        Assert.Null(e.Seed);
        Assert.Equal(("RES_MT01", (int?)1), (e.TrialId, e.Players));
        Assert.Equal(new DateTime(2026, 12, 7, 9, 40, 28, 329), e.Time);
    }

    [Fact] public void StageInfo_WithoutSeedOrPlayers_Parses()
    {
        var info = Assert.IsType<StageInfoEvent>(LogParser.Parse(Ts + "RB:  GameStageInfo changed. Program ID: programCoreRE, Trial ID: RES_MT01, Program difficulty: Easy, Stage: ResortSpa, Mission: RES_MT01"));
        Assert.Equal(("RES_MT01", "Easy", (string?)null, (int?)null), (info.TrialId, info.Difficulty, info.Seed, info.Players));
        var ready = Assert.IsType<StageReadyEvent>(LogParser.Parse(Ts + "RB:  StageReady. Trial ID: RES_MT01, Stage: ResortSpa, Mission: RES_MT01"));
        Assert.Equal(("RES_MT01", (string?)null, (int?)null), (ready.TrialId, ready.Seed, ready.Players));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("000")]
    [InlineData("+7007")]
    [InlineData("")]
    public void Seed_ZeroOrNegativeOrSigned_IsNoSeed(string seed)
    {
        var info = Assert.IsType<StageInfoEvent>(LogParser.Parse(Ts + "RB:  GameStageInfo changed. Program ID: programCoreRE, Trial ID: RES_MT01, Program difficulty: Easy, Stage: ResortSpa, Mission: RES_MT01, Seed: " + seed + ", EffectiveNumberOfPlayers: 2"));
        Assert.Equal(("RES_MT01", (string?)null, (int?)2), (info.TrialId, info.Seed, info.Players));
        var ready = Assert.IsType<StageReadyEvent>(LogParser.Parse(Ts + "RB:  StageReady. Trial ID: RES_MT01, Stage: ResortSpa, Mission: RES_MT01, Seed: " + seed + ", ENbPlayer: 2"));
        Assert.Equal(("RES_MT01", (string?)null, (int?)2), (ready.TrialId, ready.Seed, ready.Players));
    }
}
