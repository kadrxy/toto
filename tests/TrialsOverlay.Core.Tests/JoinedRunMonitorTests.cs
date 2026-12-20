namespace TrialsOverlay.Core.Tests;

// Sample 3 of the owner's runs (an invasion joined in progress, real anonymized lines) walked through a real TrialMonitor: from the
// server's note on, the window card and the island show no Start card and no time, until the run is left.
[Collection("Language")]
public sealed class JoinedRunMonitorTests : TempLogTestBase
{
    static readonly string[] Lines =
    {
        "[2026.12.19-19.47.55:274][350]LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Global/OPP_Persistent",
        "[2026.12.19-19.47.56:490][388]RB:  Variator Active: NoJaeger",
        "[2026.12.19-19.47.56:490][388]RB:  Variator Active: invasion_global",
        "[2026.12.19-19.47.56:490][388]RB:  Variator Active: LargeGiftsSecondaryObj",
        "[2026.12.19-19.47.56:490][388]RB:  Server GamePhase changed to StageStarted but forcing populating state.",
        "[2026.12.19-19.47.56:490][388]RB:  GamePhase changed to WaitingForClientsPopulate from None.",
        "[2026.12.19-19.47.56:491][388]RB:  Server GamePhase changed to StageStarted but forcing populating state.",
        "[2026.12.19-19.47.56:491][388]RB:  GameStageInfo changed. Program ID: programCoreSM, Trial ID: SMC_MT02, Program difficulty: Normal, Stage: ShoppingMallCarrefour, Mission: SMC_MT02, Seed: 0, EffectiveNumberOfPlayers: 1",
        "[2026.12.19-19.48.14:800][627]RB:  GamePhase changed to StageStarted from WaitingForClientsPopulate.",
        "[2026.12.19-19.48.14:800][627]RB:  StageReady. Trial ID: SMC_MT02, Stage: ShoppingMallCarrefour, Mission: SMC_MT02, Seed: 0, ENbPlayer: 1",
    };

    [Fact] public void EveryPollFromTheStageInfoOn_ShowsNoStartCardAndNoTime()
    {
        Write("Log file open, 12/19/26 19:47:00\r\n");
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        var now = new DateTime(2026, 12, 19, 19, 48, 5);
        var checkedAfterInfo = 0;
        foreach (var line in Lines)
        {
            Append(line + "\r\n");
            m.Poll();
            if (!m.State.Active) continue;
            checkedAfterInfo++;
            Assert.False(IslandTimers.ShowsStart(m.State), "Start card after: " + line);
            Assert.Null(TrialCard.From(m.State, m.Network, now).TimeText);
            var island = IslandView.For(new IslandInput(m.State, m.Network, null, now, null, AnswerTable.Empty) { ShowsStart = IslandTimers.ShowsStart(m.State) })!;
            Assert.Null(island.Time);
            Assert.NotEqual(IslandKind.Start, island.Kind);
        }
        Assert.Equal(3, checkedAfterInfo);   // the stage info, StageStarted and StageReady lines
        Assert.Equal("SMC_MT02|run:20261219T194756491", m.State.RunKey);
    }
}
