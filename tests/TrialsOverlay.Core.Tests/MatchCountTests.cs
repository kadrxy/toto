namespace TrialsOverlay.Core.Tests;

// From the log's own lines (anonymized) to what İlerleme counts: a run once, a Rebirth, Escalation's stage, the older logs.
public sealed class MatchCountTests : TempLogTestBase
{
    const string Me = "11111111-1111-4111-8111-000000000001";
    const string Other = "22222222-2222-4222-8222-000000000002";
    const string Header = "Log file open, 12/28/26 13:00:00\r\n";
    const string Local = "[2026.12.28-10.00.47:247][  4]RB:  [local] Player Init Replicated. Player Id = LocalTester [ABCDE] [" + Me + "],  Player Slot = 0, IsLocallyControlled = Yes\r\n";

    static string Line(string time, string text) => "[2026.12.28-" + time + ":000][  1]" + text + "\r\n";

    static string Info(string time, string program, string trial, string difficulty) =>
        Line(time, "RB:  GameStageInfo changed. Program ID: " + program + ", Trial ID: " + trial + ", Program difficulty: " + difficulty + ", Stage: X, Mission: " + trial);

    static string Started(string time) => Line(time, "RB:  GamePhase changed to StageStarted from StageReady.");

    static string Block(string time, string program, string trial, string mode = "Standard", bool completed = true, string extra = "", int otherTeam = 0) =>
        Line(time, "RB:  Scoring: End of trial " + program + " " + trial + ", mode " + mode)
        + (otherTeam > 0 ? Line(time, "RB:  Scoring:   Player Someone, profile " + Other + ", Team" + otherTeam + ", grade C (0.5)") : "")
        + Line(time, "RB:  Scoring:   Player LocalTester, profile " + Me + ", Team1, grade AMinus (0.846)")
        + Line(time, "RB:  Scoring:       UsedItem_Battery \"{count} defa Pil kullandı\" x5, score 125 [0, 625], xp 125 [0, 625]")
        + Line(time, "RB:  Scoring:       TriggeredSoundTrap \"{count} defa ses tuzağı tetikledi\" x1, score -25 [-625, 0], xp 0 [0, 0]")
        + extra
        + (completed ? Line(time, "RB:  Scoring:       CompletedStageAlive \"Terapi tamamlandı\" x1, score 10000 [0, 10000], xp 200 [0, 200]") : "");

    static string Secondary(string time, string key) =>
        Line(time, "RB:  Scoring:       " + key + " \"İkincil hedef\" x1, score 2000 [0, 2000], xp 250 [0, 250]");

    static string Success(string time) => Line(time, "RB:  GamePhase changed to StageSuccess from StageEnding.");

    static string Lobby(string time) => Line(time, "LogLoad: LoadMap: 10.0.0.1:7777/Game/Maps/Lobby/Lobby_Persistent");

    TrialMonitor Read(string text)
    {
        Write(Header + Local + text);
        var m = new TrialMonitor(new LogTailer(path));
        m.Poll();
        return m;
    }

    [Fact] public void ACompletedTrial_IsCounted_WithItsXpAndItsTime()
    {
        var m = Read(Info("10.01.00", "programCoreAR", "RES_MT01", "Insane") + Started("10.02.00") + Block("10.05.00", "programCoreAR", "RES_MT01") + Success("10.05.01"));
        var match = Assert.Single(m.TakeMatches());
        Assert.Equal(new MatchXp(1500, 825, 325, 0, 0), match.Xp);
        Assert.Equal(("RES_MT01", "Insane", false, 2650, false), (match.TrialId, match.Difficulty, match.Escalation, match.Gain, match.IsRebirth));
        Assert.Equal(3, match.Minutes!.Value, 3);
        Assert.Equal(TimeSpan.FromMinutes(4), match.At - match.Run);
        Assert.Equal(match.Xp, m.State.Result!.Xp);
        Assert.Empty(m.TakeMatches());
    }

    [Fact] public void TheTrialThatIsEntered_IsTold_AsFarAsItsXpIsKnown()
    {
        Assert.Null(Read("").Playing);
        var first = Info("10.01.00", "programCoreAR", "res_mt01", "Insane");
        Assert.Equal(new TrialKind("RES_MT01", "Insane", false), Read(first).Playing);
        var lobby = first + Success("10.05.01") + Lobby("10.06.00");
        Assert.Equal(new TrialKind("RES_MT01", "Insane", false), Read(lobby).Playing);
        Assert.Equal(new TrialKind("PFC_MT01", "Easy", false), Read(lobby + Info("10.07.00", "programChristmas2026", "PFC_MT01", "Easy")).Playing);
        Assert.Equal(new TrialKind("SM_Trial", "Hard", true), Read(lobby + Info("10.07.00", "programCHAIN01", "SM_Trial", "Hard")).Playing);
        // A Hunt, a Rebirth and a trial in the mansion pay by other rules: the one before stays.
        foreach (var other in new[] { ("programHunt", "SMC_Hunt", "Normal"), ("programReborn", "SRR_MT02", "Normal"), ("", "release2_congo_hard", "Hard"), ("programCoreAR", "RES_MT02", "Ultra") })
            Assert.Equal(new TrialKind("RES_MT01", "Insane", false), Read(lobby + Info("10.07.00", other.Item1, other.Item2, other.Item3)).Playing);
    }

    // The game wrote the same block again 18 seconds later.
    [Fact] public void ABlockWrittenTwice_IsOneRunForTheStore()
    {
        var block = Block("10.05.00", "programCoreAR", "RES_MT01");
        var m = Read(Info("10.01.00", "programCoreAR", "RES_MT01", "Insane") + Started("10.02.00") + block + Success("10.05.01")
            + Block("10.05.18", "programCoreAR", "RES_MT01") + Success("10.05.19") + Lobby("10.06.00"));
        var store = new ProgressStore(ProgressState.Empty, _ => null);
        store.Take(m.TakeMatches());
        Assert.Equal(1, Assert.Single(store.State.Runs).Count);
    }

    [Fact] public void TheSecondaryObjective_IsFiveHundredMore()
    {
        var m = Read(Info("10.01.00", "programCoreAR", "SM_Trial", "Hard") + Started("10.02.00")
            + Block("10.05.00", "programCoreAR", "SM_Trial", extra: Secondary("10.05.00", "CompletedSecondaryObjective_A")) + Success("10.05.01"));
        Assert.Equal(new MatchXp(1500, 1050, 575, 500, 0), Assert.Single(m.TakeMatches()).Xp);
    }

    [Fact] public void WhatIsNotAKnownCompletedTrial_IsNotCounted()
    {
        string Run(string block) => Info("10.01.00", "programCoreAR", "RES_MT01", "Insane") + Started("10.02.00") + block + Success("10.05.01");
        Assert.Empty(Read(Run(Block("10.05.00", "programCoreAR", "RES_MT01", completed: false))).TakeMatches());
        Assert.Empty(Read(Run(Block("10.05.00", "programCoreAR", "RES_MT01", mode: "Hunt"))).TakeMatches());
        Assert.Empty(Read(Run(Block("10.05.00", "programCoreAR", "RES_MT01", otherTeam: 2))).TakeMatches());
        Assert.Empty(Read(Run(Block("10.05.00", "programCoreAR", "RES_MT01",
            extra: Secondary("10.05.00", "CompletedSecondaryObjective_A") + Secondary("10.05.00", "CompletedSecondaryObjective_B")))).TakeMatches());
        Assert.Single(Read(Run(Block("10.05.00", "programCoreAR", "RES_MT01", otherTeam: 1))).TakeMatches());
    }

    // The game paid something for it, so the level is behind: told once the run is over, unless a better block came.
    [Fact] public void ABlockWithoutAKnownXp_IsAnUnknownMatch_WhenTheRunIsOver()
    {
        var run = Info("10.01.00", "programCoreAR", "RES_MT01", "Insane") + Started("10.02.00");
        var bad = Block("10.05.00", "programCoreAR", "RES_MT01", mode: "Hunt");
        var match = Assert.Single(Read(run + bad + Lobby("10.06.00")).TakeMatches());
        Assert.Equal((true, false, 0, null), (match.Unknown, match.IsRebirth, match.Gain, match.Xp));
        Assert.Equal(TimeSpan.FromMinutes(4), match.At - match.Run);
        var m = Read(run + bad);
        Assert.Empty(m.TakeMatches());
        m.EndOfLog();
        Assert.True(Assert.Single(m.TakeMatches()).Unknown);
        Assert.False(Assert.Single(Read(run + bad + Success("10.05.01") + Block("10.05.18", "programCoreAR", "RES_MT01") + Lobby("10.06.00")).TakeMatches()).Unknown);
        // No block, no word about it.
        Assert.Empty(Read(run + Lobby("10.06.00")).TakeMatches());
    }

    [Fact] public void AStage_IsForOneRunOnly()
    {
        const string presence = "RB:  Presence {\"trialId\":\"SRR_MT03\",\"trialChain\":12.0,\"programId\":\"programCHAIN\"}";
        string Run(string h, string extra) => Info(h + ".01.00", "programCHAIN", "SRR_MT03", "Insane") + Started(h + ".02.00") + extra
            + Block(h + ".05.00", "programCHAIN", "SRR_MT03") + Success(h + ".05.01") + Lobby(h + ".06.00");
        var matches = Read(Run("10", Line("10.01.50", presence)) + Run("11", "")).TakeMatches();
        Assert.Equal(new[] { false, true }, matches.Select(m => m.Unknown));
        Assert.Equal(1000, matches[0].Xp!.Stage);
    }

    [Fact] public void Escalation_NeedsItsStage()
    {
        const string presence = "RB:  Presence {\"trialId\":\"SRR_MT03\",\"trialChain\":7.0,\"programId\":\"programCHAIN\"}";
        var run = Info("10.01.00", "programCHAIN", "SRR_MT03", "Insane") + Started("10.02.00");
        var end = Block("10.05.00", "programCHAIN", "SRR_MT03") + Success("10.05.01");
        Assert.Empty(Read(run + end).TakeMatches());
        var match = Assert.Single(Read(run + Line("10.01.50", presence) + end).TakeMatches());
        Assert.Equal(new MatchXp(1500, 825, 325, 0, 750), match.Xp);
        Assert.True(match.Escalation);
        // Another trial's stage says nothing about this one.
        Assert.Empty(Read(run + Line("10.01.50", presence.Replace("SRR_MT03", "RES_MT01")) + end).TakeMatches());
    }

    [Fact] public void ARebirth_HasNoBlock_AndIsCounted()
    {
        const string cutscene = "RB:  Pushing menu page: RebirthCutsceneMenuWidget_C_2147482000";
        var m = Read(Info("10.01.00", "programReborn", "SRR_MT02", "Normal") + Started("10.02.00") + Line("10.19.42", cutscene) + Lobby("10.21.00"));
        var match = Assert.Single(m.TakeMatches());
        Assert.True(match.IsRebirth);
        Assert.Equal(10000, match.Gain);
        Assert.Equal(17.7, match.Minutes!.Value, 3);
        // The same page in any other program is not one.
        Assert.Empty(Read(Info("10.01.00", "programCoreAR", "SRR_MT02", "Normal") + Started("10.02.00") + Line("10.19.42", cutscene)).TakeMatches());
    }

    // The owner's game of 2026-12-28 (release2_morphogenic_hard): a Rebirth with a block, 10,000 XP on its reward page whatever the grade.
    [Fact] public void ARebirthInTheMansion_IsOne_WhateverItsBlockSays()
    {
        const string id = "release2_morphogenic_hard";
        var run = Info("10.01.00", "None", id, "Normal") + Started("10.02.00");
        var match = Assert.Single(Read(run + Block("10.13.35", "None", id) + Success("10.13.36")).TakeMatches());
        Assert.Equal((10000, true, false, (MatchXp?)null), (match.Gain, match.IsRebirth, match.Unknown, match.Xp));
        Assert.Equal(11.583, match.Minutes!.Value, 3);
        // Not completed: what it gives is not known. Another trial with no program is none.
        Assert.True(Assert.Single(Read(run + Block("10.13.35", "None", id, completed: false) + Success("10.13.36") + Lobby("10.15.00")).TakeMatches()).Unknown);
        Assert.True(Assert.Single(Read(run.Replace(id, "RES_MT01") + Block("10.13.35", "None", "RES_MT01") + Success("10.13.36") + Lobby("10.15.00")).TakeMatches()).Unknown);
    }

    static string Page(string time, string page) => Line(time, "RB:  Pushing menu page: " + page + "_C_2146120135");

    // The prestige page alone is only a look at it; the reward right after it is the prestige taken.
    [Fact] public void ThePrestigePageAndItsReward_AreTheNextPrestige()
    {
        var run = Info("10.01.00", "programCoreAR", "RES_MT01", "Insane") + Started("10.02.00") + Block("10.05.00", "programCoreAR", "RES_MT01") + Success("10.05.01") + Lobby("10.06.00");
        var matches = Read(run + Page("10.07.00", "PrestigeMenu") + Line("10.07.01", "RB:  Popping menu page: PrestigeMenu_C_2146120135") + Page("10.07.14", "RewardMenu")).TakeMatches();
        Assert.Equal(new[] { false, true }, matches.Select(m => m.Prestige));
        Assert.Equal((new DateTime(2026, 12, 28, 10, 7, 14), 0, false), (matches[1].At, matches[1].Gain, matches[1].IsRebirth));
        // Left without taking it, and a reward of something else.
        Assert.False(Assert.Single(Read(run + Page("10.07.00", "PrestigeMenu") + Page("10.07.09", "CharacterSheet") + Page("10.07.14", "RewardMenu")).TakeMatches()).Prestige);
        Assert.False(Assert.Single(Read(run + Page("10.07.14", "RewardMenu")).TakeMatches()).Prestige);
        // One prestige, whatever rewards follow.
        Assert.Equal(2, Read(run + Page("10.07.00", "PrestigeMenu") + Page("10.07.14", "RewardMenu") + Page("10.07.20", "RewardMenu")).TakeMatches().Count);
    }

    [Fact] public void TheOlderLogs_AreReadOldestFirst_AndTheRunningOneIsNot()
    {
        string Log(string start, string end, string trial) => Header + Local + Info(start, "programCoreAR", trial, "Insane") + Started(start) + Block(end, "programCoreAR", trial);
        File.WriteAllText(Path.Combine(dir, "OPP-backup-2026.12.28-10.00.00.log"), Log("12.01.00", "12.05.00", "CHJ_MT02"));
        // Longer than one step of the reader, and its block is the last thing in it.
        File.WriteAllText(Path.Combine(dir, "OPP-backup-2026.12.28-11.00.00.log"), Header + string.Concat(Enumerable.Repeat(Line("10.00.01", "LogTemp: nothing"), 4000)) + Log("10.01.00", "10.05.00", "RES_MT01"));
        File.WriteAllText(Path.Combine(dir, "Other-backup-2026.log"), Log("08.01.00", "08.05.00", "SM_Trial"));
        Write(Log("14.01.00", "14.05.00", "PSB_MT02"));
        Assert.Equal(new[] { "RES_MT01", "CHJ_MT02" }, LogHistory.Read(path).Select(m => m.TrialId));
        Assert.Empty(LogHistory.Read(Path.Combine(dir, "missing", "OPP.log"), null, null, out var whole));
        Assert.True(whole);
        // Later starts read only what the game wrote since the run counted last.
        File.SetLastWriteTime(Path.Combine(dir, "OPP-backup-2026.12.28-11.00.00.log"), new DateTime(2026, 12, 28, 10, 5, 0));
        File.SetLastWriteTime(Path.Combine(dir, "OPP-backup-2026.12.28-10.00.00.log"), new DateTime(2026, 12, 28, 12, 5, 0));
        Assert.Equal(new[] { "CHJ_MT02" }, LogHistory.Read(path, new DateTime(2026, 12, 28, 11, 0, 0)).Select(m => m.TrialId));
        Assert.Equal(2, LogHistory.Read(path, new DateTime(2026, 12, 28, 10, 5, 0)).Count);
        // One that another program holds is skipped, and that is told.
        using (File.Open(Path.Combine(dir, "OPP-backup-2026.12.28-10.00.00.log"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(new[] { "RES_MT01" }, LogHistory.Read(path, null, null, out whole).Select(m => m.TrialId));
            Assert.False(whole);
        }
    }
}
