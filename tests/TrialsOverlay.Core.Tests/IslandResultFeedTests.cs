namespace TrialsOverlay.Core.Tests;

// The owner's CHJ_MT02 run (real anonymized OPP.log lines) from the log through the parser and the monitor to the island's info row:
// the result chip's grade and score exist from the scoring block on, at StageSuccess and in the lobby after ReturnToLobby.
public sealed class IslandResultFeedTests : TempLogTestBase
{
    const string LocalLine = "[2026.12.19-21.41.47:247][  4]RB:  [local] Player Init Replicated. Player Id = LocalTester [ABCDE] [11111111-1111-4111-8111-000000000001],  Player Slot = 0, IsLocallyControlled = Yes \r\n";
    const string Header = "Log file open, 12/19/26 21:41:00\r\n";
    const string MapLine = "[2026.12.19-21.41.43:000][1]LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Global/OPP_Persistent\r\n";
    const string InfoLine = "[2026.12.19-21.41.43:998][867]RB:  GameStageInfo changed. Program ID: programCoreCH, Trial ID: CHJ_MT02, Program difficulty: Insane, Stage: CourthouseJudicial, Mission: CHJ_MT02, EffectiveNumberOfPlayers: 1\r\n";
    const string ModLine = "[2026.12.19-21.41.44:100][867]RB:  Variator Active: ExitRush\r\n";
    const string StartedLine = "[2026.12.19-21.43.10:172][437]RB:  GamePhase changed to StageStarted from StageReady.\r\n";
    const string EndingLine = "[2026.12.19-21.47.37:056][777]RB:  GamePhase changed to StageEnding from StageStarted.\r\n";
    const string Scoring =
        "[2026.12.19-21.47.46:333][886]RB:  Scoring: End of trial programCoreCH CHJ_MT02, mode Standard\r\n" +
        "[2026.12.19-21.47.46:333][886]RB:  Scoring:   Player LocalTester, profile 11111111-1111-4111-8111-000000000001, Team1, grade AMinus (0.846)\r\n" +
        "[2026.12.19-21.47.46:335][886]RB:  Scoring:       UsedItem_Battery \"{count} defa Pil kullandı\" x1, score 25 [0, 625], xp 25 [0, 625]\r\n" +
        "[2026.12.19-21.47.46:335][886]RB:  Scoring:       Skill_Amp_AffectedEnemy \"{count} kez Sersemletme kullandı\" x1, score 100 [0, 2500], xp 25 [0, 625]\r\n" +
        "[2026.12.19-21.47.46:335][886]RB:  Scoring:       PropagandaPosterCollected \"{count} propaganda posteri topladı\" x1, score 50 [0, 250], xp 25 [0, 125]\r\n" +
        "[2026.12.19-21.47.46:335][886]RB:  Scoring:       TriggeredSoundTrap \"{count} defa ses tuzağı tetikledi\" x1, score -25 [-625, 0], xp 0 [0, 0]\r\n" +
        "[2026.12.19-21.47.46:335][886]RB:  Scoring:       CompletedStageAlive \"Terapi tamamlandı\" x1, score 10000 [0, 10000], xp 200 [0, 200]\r\n";
    const string SuccessLine = "[2026.12.19-21.47.46:473][901]RB:  GamePhase changed to StageSuccess from StageEnding.\r\n";
    const string ReturnLine = "[2026.12.19-21.48.30:000][901]RB:  GamePhase changed to ReturnToLobby from StageSuccess.\r\n";
    const string LobbyLine = "[2026.12.19-21.48.35:775][432]LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Lobby/Lobby_Persistent\r\n";

    static IslandInfo? InfoOf(TrialMonitor m, DateTime now) =>
        IslandView.For(new IslandInput(m.State, m.Network, m.LastTrial, now) { Info = true })?.Info;

    [Fact] public void ResultChip_NoneBeforeScoring_ThenAtStageSuccess_ThenInTheLobby()
    {
        var now = new DateTime(2026, 12, 19, 21, 50, 0);
        Write(Header + MapLine + LocalLine + InfoLine + ModLine + StartedLine + EndingLine);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        Assert.Null(InfoOf(m, now)!.Result);

        Append(Scoring + SuccessLine);
        m.Poll();
        Assert.True(m.State.Active);
        Assert.Equal(new TrialResult("A-", 10150, new MatchXp(1500, 825, 275, 0, 0)), InfoOf(m, now)!.Result);
        Assert.Equal("10150", IslandInfo.ScoreText(InfoOf(m, now)!.Result!.Score));

        Append(ReturnLine + LobbyLine);
        m.Poll();
        Assert.False(m.State.Active);
        var lobby = IslandView.For(new IslandInput(m.State, m.Network, m.LastTrial, now) { Info = true })!;
        Assert.Equal(IslandKind.Lobby, lobby.Kind);
        Assert.Equal(new TrialResult("A-", 10150, new MatchXp(1500, 825, 275, 0, 0)), lobby.Info!.Result);
    }
}
