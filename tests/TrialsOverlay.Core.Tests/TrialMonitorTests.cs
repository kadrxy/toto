namespace TrialsOverlay.Core.Tests;

public sealed class TrialMonitorTests : TempLogTestBase
{
    const string Header = "Log file open, 12/04/26 13:00:00\r\n";
    const string StageInfo = "[2026.12.04-13.07.45:001][374]RB:  GameStageInfo changed. Program ID: programCHAIN, Trial ID: PSB_MT02, Program difficulty: Hard, Stage: PoliceStationBasement, Mission: PSB_MT02, Seed: 685685, EffectiveNumberOfPlayers: 4\r\n";

    [Fact] public void Monitor_ReplayMidTrial_UsesLogTimestamps()
    {
        Write(Header
            + "[2026.12.04-13.07.44:167][350]LogLoad: LoadMap: 203.0.113.10:7781/Game/Maps/Global/OPP_Persistent?Source=Lobby\r\n"
            + StageInfo
            + "[2026.12.04-13.10.17:610][336]RB:  GamePhase changed to StageStarted from StageReady.\r\n"
            + "[2026.12.04-13.10.17:617][336]RB:  Variator Active: ExitRush\r\n");
        var m = new TrialMonitor(new LogTailer(path));
        Assert.True(m.Poll());
        var card = TrialCard.From(m.State, m.Network, new DateTime(2026, 12, 4, 13, 15, 17, 610));
        Assert.Equal(("685685", "Kilitlenmeyi Engelle", "5:00"), (card.Seed, card.Title, card.Elapsed));
        Assert.Equal(new[] { "ExitRush" }, m.State.Modifiers);
    }

    const string LobbyLine = "[2026.12.04-13.03.00:000][1]LogLoad: LoadMap: 203.0.113.10:7781/Game/Maps/Lobby/Lobby_Persistent?Source=x\r\n";
    const string MenuLine = "[2026.12.04-13.02.00:000][1]LogLoad: LoadMap: /Game/Maps/Global/MainMenu?Name=Player\r\n";

    [Fact] public void Monitor_Scene_FollowsMapLoads()
    {
        Write(Header + LobbyLine);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.Equal(GameScene.Lobby, m.Scene);
        Assert.True(m.LogFound);
    }

    [Fact] public void Monitor_Scene_ExitIsClosed()
    {
        Write(Header + MenuLine + "[2026.12.04-13.30.00:000][1]LogExit: Exiting.\r\n");
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.Equal(GameScene.Closed, m.Scene);
    }

    [Fact] public void Monitor_Rotation_ResetsSceneToStarting()
    {
        Write(Header + LobbyLine);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Write("Log file open, 12/04/26 14:00:00\r\n");
        m.Poll();
        Assert.Equal(GameScene.Starting, m.Scene);
    }

    [Fact] public void Monitor_MissingLog_LogFoundFalse()
    {
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.False(m.LogFound);
        Assert.Equal(GameScene.Starting, m.Scene);
    }

    const string Q = "[2026.12.04-13.04.08:555][641]LogQos: Display: ";
    const string QosBlock = Q + "Region Info:\r\n" + Q + "Current: AP-SOUTHEAST-1 \r\n"
        + Q + "\t  Datacenter: eu-central-1 175ms (100.00%) Success\r\n" + Q + "\t  Datacenter: ap-southeast-1 62ms (100.00%) Success\r\n";

    [Fact] public void Monitor_QosInLobby_CarriesIntoTrial()
    {
        Write(Header + "[2026.12.04-13.03.00:000][1]LogLoad: LoadMap: 203.0.113.10:7781/Game/Maps/Lobby/Lobby_Persistent?Source=x\r\n" + QosBlock + StageInfo);
        var m = new TrialMonitor(new LogTailer(path));
        Assert.True(m.Poll());
        Assert.True(m.State.Active);
        Assert.Equal(new NetworkInfo("ap-southeast-1", 62), m.Network);
    }

    [Fact] public void Monitor_QosOnly_ReturnsTrue()
    {
        Write(Header);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Append(QosBlock);
        Assert.True(m.Poll());
        Assert.False(m.State.Active);
        Assert.Equal(new NetworkInfo("ap-southeast-1", 62), m.Network);
    }

    [Fact] public void Monitor_Rotation_ResetsNetwork()
    {
        Write(Header + QosBlock);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Write("Log file open, 12/04/26 13:59:59\r\n");
        Assert.True(m.Poll());
        Assert.Same(NetworkInfo.Unknown, m.Network);
    }

    [Fact] public void Monitor_Rotation_ResetsState()
    {
        Write(Header + StageInfo);
        var m = new TrialMonitor(new LogTailer(path));
        Assert.True(m.Poll());
        Assert.True(m.State.Active);
        Write("Log file open, 12/04/26 13:59:59\r\n");
        Assert.True(m.Poll());
        Assert.Same(TrialState.Inactive, m.State);
    }

    [Fact] public void Monitor_NoNewLines_ReturnsFalse()
    {
        Write(Header + StageInfo);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.False(m.Poll());
    }

    [Fact] public void Monitor_IrrelevantLines_ReturnsFalse()
    {
        Write(Header + StageInfo);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Append("[2026.12.04-13.11.00:000][1]LogNet: Warning: x\r\n");
        Assert.False(m.Poll());
    }

    [Fact] public void Monitor_RotationWhileInactive_ReturnsFalse()
    {
        Write(Header + "[2026.12.04-13.00.01:000][1]LogNet: Warning: x\r\n");
        var m = new TrialMonitor(new LogTailer(path));
        Assert.False(m.Poll());
        Write("Log file open, 12/04/26 13:59:59\r\n");
        Assert.False(m.Poll());
    }

    [Fact] public void Monitor_LargeLog_CatchesUpToLastTrial()
    {
        const string Pad = "[2026.12.04-13.05.00:000][1]LogTemp: padding padding padding padding padding padding padding padding\r\n";
        const string Ready = "[2026.12.04-13.20.00:000][1]RB:  GamePhase changed to StageStarted from StageReady.\r\n";
        const string Ending = "[2026.12.04-13.29.00:000][1]RB:  GamePhase changed to StageEnding from StageStarted.\r\n";
        var current = StageInfo.Replace("PSB_MT02", "SMC_MT01").Replace("Seed: 685685", "Seed: 396396");
        using (var w = new StreamWriter(path, false, new System.Text.UTF8Encoding(false)))
        {
            w.Write(Header + StageInfo + Ready);
            for (int i = 0; i < 52000; i++) w.Write(Pad); // over 4 MiB: the old run is still unfinished when the first capped poll ends
            w.Write(Ending);
            w.Write(current);
        }
        Assert.True(new FileInfo(path).Length > 4 * 1024 * 1024);

        var m = new TrialMonitor(new LogTailer(path));
        Assert.False(m.CaughtUp);
        m.Poll();
        Assert.False(m.CaughtUp);
        for (int i = 0; i < 5; i++) m.Poll();
        Assert.True(m.CaughtUp);
        Assert.Equal("SMC_MT01", m.State.TrialId);
        Assert.Equal("396396", m.State.Seed);
    }

    [Fact] public void Monitor_RebirthOrder_KeepsMirrorWorld()
    {
        const string Load = "[2026.12.04-13.07.44:167][350]LogLoad: LoadMap: 203.0.113.10:7781/Game/Maps/Global/OPP_Persistent?Source=Lobby" + Eol;
        const string Rebirth = "[2026.12.04-13.07.44:300][350]RB:  Variator Active: RebirthVariator" + Eol;
        const string Mirror = "[2026.12.04-13.07.44:301][350]RB:  Variator Active: MirrorWorld" + Eol;
        Write(Header + Load + Rebirth + Mirror + StageInfo);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.True(m.State.Mirrored);
        Assert.Equal(4, m.State.Players);
    }

    const string LocalId = "1b2c3d4e-57f1-64a9-d5d3-7da70df6d424";
    const string LocalLine = "[2026.12.07-10.43.46:334][101]RB:  [local] Player Init Replicated. Player Id = Moth 99 [0TJbT] [" + LocalId + "],  Player Slot = 11, IsLocallyControlled = Yes " + Eol;
    const string OtherLine = "[2026.12.07-10.43.40:000][100]RB:  [local] Player Init Replicated. Player Id = local [a1B2c] [a905ebdf-0000-4000-8000-000000000001],  Player Slot = 14, IsLocallyControlled = No " + Eol;

    [Fact] public void Monitor_LocalPlayer_NullUntilTheLocalLine()
    {
        Write(Header + OtherLine);
        var m = new TrialMonitor(new LogTailer(path));
        Assert.True(m.Poll());
        Assert.Null(m.LocalPlayer);
        // Another player's line changes the roster only (the rival panel reads it), never who is playing here.
        Assert.Equal("local", Assert.Single(m.Roster.Players).Name);
        Assert.False(m.Roster.Players[0].IsLocal);
        Assert.False(m.Poll());
        Append(LocalLine + OtherLine);
        m.Poll();
        Assert.Equal(new LocalPlayer(LocalId, "Moth 99"), m.LocalPlayer);
    }

    [Fact] public void Monitor_LocalPlayer_LatestWinsAndSurvivesARotation()
    {
        Write(Header + LocalLine);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        var first = m.LocalPlayer;
        Append(LocalLine.Replace("0TJbT", "1krfE"));
        m.Poll();
        Assert.Same(first, m.LocalPlayer);
        Write("Log file open, 12/04/26 13:59:59\r\n");
        m.Poll();
        Assert.Same(first, m.LocalPlayer);
        Append(LocalLine.Replace("Moth 99", "Other Me").Replace(LocalId, "9f8e7d6c-0000-4000-8000-00000000abcd"));
        m.Poll();
        Assert.Equal(new LocalPlayer("9f8e7d6c-0000-4000-8000-00000000abcd", "Other Me"), m.LocalPlayer);
    }
    const string Eol = "\r\n";
}
