namespace TrialsOverlay.Core.Tests;

// The stage of an Escalation run on the page and the island (the owner's wish, 2026-12-30): from the statuses in the log, else one more than
// the stage just won. The lines are the log's own, anonymized.
[Collection("Language")]
public sealed class EscalationStageTests : TempLogTestBase
{
    static string Line(string time, string text) => "[2026.12.30-" + time + ":000][  1]" + text + "\r\n";

    static string Info(string time, string trial, string program = "programCHAIN") =>
        Line(time, "RB:  GameStageInfo changed. Program ID: " + program + ", Trial ID: " + trial + ", Program difficulty: Insane, Stage: X, Mission: " + trial);

    static string Status(string time, string trial, int stage) =>
        Line(time, "OnlineCoreLogs: RTA: Received message: {\"data\":{\"properties\":{\"trialId\":\"" + trial + "\",\"trialChain\":" + stage + ".0,\"programId\":\"programCHAIN\"}}}");

    static string Phase(string time, string phase) => Line(time, "RB:  GamePhase changed to " + phase + " from StageEnding.");

    static string Over(string time, string phase) =>
        Line(time, "RB:  GamePhase changed to StageStarted from StageReady.") + Line(time, "RB:  GamePhase changed to StageEnding from StageStarted.") + Phase(time, phase);

    static string Won(string time) => Over(time, "StageSuccess");

    static string TrialMap(string time) => Line(time, "LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Global/OPP_Persistent");

    static string Lobby(string time) => Line(time, "LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Lobby/Lobby_Persistent");

    TrialState Read(string text)
    {
        Write("Log file open, 12/30/26 13:00:00\r\n" + text);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        return m.State;
    }

    [Theory]
    [InlineData("10.00.46")]
    [InlineData("10.01.05")]
    public void AStatusOfTheRunningTrial_TellsItsStage(string at)
    {
        var status = Status(at, "MH_Trial", 20);
        var info = Info("10.01.00", "MH_Trial");
        Assert.Equal(20, Read(string.CompareOrdinal(at, "10.01.00") < 0 ? status + info : info + status).EscalationStage);
    }

    [Fact] public void AStatusOfAnotherTrial_OrFarFromTheRunsStart_SaysNothing()
    {
        Assert.Null(Read(Info("10.01.00", "MH_Trial") + Status("10.01.05", "CHJ_MT02", 14)).EscalationStage);
        Assert.Null(Read(Status("09.30.00", "MH_Trial", 5) + Info("10.01.00", "MH_Trial")).EscalationStage);
        Assert.Null(Read(Info("10.01.00", "MH_Trial") + Status("10.20.00", "MH_Trial", 5)).EscalationStage);
    }

    // A friend in another run comes to the same trial later: the stage stays the player's.
    [Fact] public void AKnownStage_IsNotAnotherRunsLater() =>
        Assert.Equal(20, Read(Info("10.01.00", "MH_Trial") + Status("10.01.05", "MH_Trial", 20) + Status("10.09.00", "MH_Trial", 3)).EscalationStage);

    [Fact] public void AfterAWin_TheNextTrialIsOneMore_WithoutAStatus()
    {
        var first = Info("10.01.00", "MH_Trial") + Status("10.01.05", "MH_Trial", 20) + Won("10.30.00");
        var second = Read(first + TrialMap("10.30.20") + Info("10.30.30", "MHS_MT02"));
        Assert.Equal(("MHS_MT02", 21), (second.TrialId, second.EscalationStage));
        Assert.Equal(22, Read(first + Info("10.30.30", "MHS_MT02") + Won("10.40.00") + Info("10.40.30", "CHA_MT01")).EscalationStage);
        // What a status says goes before the guess.
        Assert.Equal(113, Read(first + Info("10.30.30", "MHS_MT02") + Status("10.30.33", "MHS_MT02", 113)).EscalationStage);
    }

    [Fact] public void AfterALossOrTheLobby_NothingIsGuessed()
    {
        var first = Info("10.01.00", "MH_Trial") + Status("10.01.05", "MH_Trial", 20);
        Assert.Null(Read(first + Over("10.30.00", "StageFail") + Info("10.30.30", "MHS_MT02")).EscalationStage);
        Assert.Null(Read(first + Won("10.30.00") + Lobby("10.31.00") + Info("10.35.00", "MHS_MT02")).EscalationStage);
        Assert.Null(Read(first + Info("10.05.00", "MHS_MT02")).EscalationStage);
    }

    [Fact] public void OutsideOfEscalation_ThereIsNoStage()
    {
        Assert.Null(Read(Info("10.01.00", "MH_Trial", "programCoreAR") + Status("10.01.05", "MH_Trial", 20)).EscalationStage);
        Assert.Null(Read(Info("10.01.00", "MH_Trial") + Status("10.01.05", "MH_Trial", 20) + Won("10.30.00") + Info("10.30.30", "MHS_MT02", "programCoreAR")).EscalationStage);
    }

    [Fact] public void TheIsland_HasTheStage_WithItsMapPart()
    {
        var info = new IslandInfo(MapNames.Line("MH_Trial", 20), DifficultyBadge.For("Insane")) { Stage = 20 };
        var model = new IslandModel(IslandKind.Compact, "x") { Info = info };
        Assert.Equal(info, HudSetup.Default.Island.Cut(model).Info);
        Assert.Equal(20, (HudSetup.Default.Island with { Parts = IslandParts.All & ~IslandParts.Time }).Cut(model).Info!.Stage);
        var without = (HudSetup.Default.Island with { Parts = IslandParts.All & ~IslandParts.Map }).Cut(model).Info!;
        Assert.Equal((null, null), (without.MapName, without.Stage));
    }

    [Fact] public void TheLineUnderTheTitle_StartsWithTheStage()
    {
        var map = MapNames.For("MH_Trial");
        Assert.NotNull(map);
        Assert.Equal("20. aşama · " + map, MapNames.Line("MH_Trial", 20));
        Assert.Equal(map, MapNames.Line("MH_Trial", null));
        Assert.Null(MapNames.Line("NEWMODE_01", null));
        Assert.Equal("7. aşama", MapNames.Line("NEWMODE_01", 7));
        Assert.Equal("20. aşama · " + map, TrialCard.From(Read(Info("10.01.00", "MH_Trial") + Status("10.01.05", "MH_Trial", 20)), NetworkInfo.Unknown, DateTime.Now).MapName);
    }
}
