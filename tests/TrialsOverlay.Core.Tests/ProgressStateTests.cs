using System.Collections.Immutable;

namespace TrialsOverlay.Core.Tests;

public sealed class ProgressStateTests
{
    static readonly DateTime T0 = new(2026, 12, 28, 13, 0, 0);
    static readonly MatchXp Xp = new(1500, 825, 325, 0, 0);

    static ProgressMatch Match(double minutes, string trial = "RES_MT01", MatchXp? xp = null, string difficulty = "Insane", bool escalation = false, double? took = 1) =>
        new(T0.AddMinutes(minutes), T0.AddMinutes(minutes + 2), trial, difficulty, escalation, xp ?? Xp, took);

    static ProgressMatch Rebirth(double minutes, double? took = 17.7) =>
        new(T0.AddMinutes(minutes), T0.AddMinutes(minutes + 18), "SRR_MT02", "Normal", false, null, took);

    static ProgressState Level87 => ProgressState.Empty.Entered(17, 87, 1485, 305, T0);

    [Fact] public void ATrial_RaisesTheLevel_GivesTokens_AndTheAverages()
    {
        var s = Level87.With(Match(1));
        Assert.Equal((88, 560, 310, 2650), (s.Level, s.Xp, s.Tokens, s.LastGain));
        s = s.With(Match(10, xp: new MatchXp(1500, 750, 200, 0, 0), took: 3));
        var runs = Assert.Single(s.Runs);
        Assert.Equal((2, 2550, 2, 4d), (runs.Count, runs.Average, runs.Timed, runs.Minutes));
        Assert.Equal(XpRules.LobbyMinutes + 2, runs.MinutesEach);
    }

    // The owner's screens of 2026-12-28: level 36 with 1885 XP before it, 41 after it.
    [Fact] public void ARebirthInTheMansion_RaisesTheLevelLikeAnyOther()
    {
        var before = Level87 with { Level = 36, Xp = 1885, Tokens = 335 };
        var s = before.With(Rebirth(1, 11.6) with { TrialId = "release2_morphogenic_hard" });
        Assert.Equal((41, 1335, 10000, 235, false), (s.Level, s.Xp, s.LastGain, s.Tokens, s.Unsure));
        Assert.Equal((before.Rebirths + 1, before.RebirthMinutes + 11.6, before.Runs.Count), (s.Rebirths, s.RebirthMinutes, s.Runs.Count));
    }

    [Fact] public void ARebirth_IsTenThousandXp_CostsTokens_AndIsNoTrial()
    {
        var s = Level87.With(Rebirth(1));
        Assert.Equal((90, 660, 205, 10000), (s.Level, s.Xp, s.Tokens, s.LastGain));
        Assert.Empty(s.Runs);
        Assert.Equal((1, 17.7), (s.Rebirths, s.RebirthMinutes));
        Assert.Equal(17.7 + XpRules.LobbyMinutes, s.RebirthEach, 6);
        Assert.Equal(XpRules.RebirthMinutes, Level87.RebirthEach);
        Assert.Equal(0, (Level87 with { Tokens = 40 }).With(Rebirth(1)).Tokens);
    }

    // The owner's own way: 99 with what was over lost, the next prestige, one more trial.
    [Fact] public void APrestige_StartsAtLevelOneAgain()
    {
        var s = ProgressState.Empty.Entered(17, 98, 1685, 355, T0).With(Match(1));
        Assert.Equal((17, 99, 0, 360), (s.Prestige, s.Level, s.Xp, s.Tokens));
        s = s.With(ProgressMatch.NextPrestige(T0.AddMinutes(4)));
        Assert.Equal((18, 1, 0, 360, 0), (s.Prestige, s.Level, s.Xp, s.Tokens, s.LastGain));
        Assert.Equal((0, 1, 99), (s.Rebirths, s.Runs[0].Count, s.Goal));
        s = s.With(Match(5, xp: new MatchXp(1500, 825, 225, 0, 0)));
        Assert.Equal((18, 3, 525, 365), (s.Prestige, s.Level, s.Xp, s.Tokens));
        // Read again, it counts once.
        Assert.Same(s, s.With(ProgressMatch.NextPrestige(T0.AddMinutes(4))));
    }

    [Fact] public void APrestige_CorrectsALevelThatWasBehind_AndNothingEnteredLater()
    {
        static ProgressMatch Prestige(double minutes) => ProgressMatch.NextPrestige(T0.AddMinutes(minutes));
        var s = (Level87 with { Unsure = true }).With(Prestige(5));
        Assert.Equal((18, 1, 0, false), (s.Prestige, s.Level, s.Xp, s.Unsure));
        s = Level87.With(Prestige(-5));
        Assert.Equal((17, 87, 1485), (s.Prestige, s.Level, s.Xp));
        Assert.False(ProgressState.Empty.With(Prestige(5)).HasLevel);
        Assert.Equal(999, (Level87 with { Prestige = 999 }).With(Prestige(5)).Prestige);
    }

    // The log is read again at every start, and the game may write a block twice.
    [Fact] public void ARun_CountsOnce()
    {
        var once = Level87.With(Match(1)).With(Match(5));
        Assert.Same(once, once.With(Match(5)));
        Assert.Same(once, once.With(Match(1)));
    }

    [Fact] public void WhatEndedBeforeTheLevelWasEntered_GivesAveragesOnly()
    {
        var s = Level87.With(Match(-10));
        Assert.Equal((87, 1485, 305, 0), (s.Level, s.Xp, s.Tokens, s.LastGain));
        Assert.Single(s.Runs);
        var none = ProgressState.Empty.With(Match(1));
        Assert.False(none.HasLevel);
        Assert.Single(none.Runs);
    }

    [Fact] public void AnUnknownMatch_LeavesTheLevelUnsure_UntilItIsEntered()
    {
        static ProgressMatch Unknown(double minutes) => Match(minutes) with { Xp = null, Unknown = true };
        var s = Level87.With(Match(1)).With(Unknown(5));
        Assert.Equal((88, 560, 310, 0, true), (s.Level, s.Xp, s.Tokens, s.LastGain, s.Unsure));
        Assert.Equal((0, 1), (s.Rebirths, s.Runs[0].Count));
        Assert.True(ProgressFile.Parse(ProgressFile.Serialize(s)).Unsure);
        Assert.True(s.With(Match(9)).Unsure);
        Assert.False(s.Entered(17, 88, 900, 305, T0.AddMinutes(30)).Unsure);
        // It says nothing about a level that was entered later, that is not there or that cannot rise.
        Assert.False(Level87.With(Unknown(-10)).Unsure);
        Assert.False(ProgressState.Empty.With(Unknown(1)).Unsure);
        Assert.False(ProgressState.Empty.Entered(17, 99, 0, 0, T0).With(Unknown(1)).Unsure);
    }

    // A goal button that is held draws every step and saves once.
    [Fact] public void AHeldStep_IsSavedWhenItIsLetGo()
    {
        var saved = new List<int>();
        var store = new ProgressStore(Level87, s => { saved.Add(s.Goal); return null; });
        store.SetGoal(98, keep: false);
        store.SetGoal(97, keep: false);
        Assert.Equal(97, store.State.Goal);
        Assert.Empty(saved);
        store.Keep();
        store.Keep();
        Assert.Equal(new[] { 97 }, saved);
        store.SetGoal(96, keep: false);
        store.UseManual(true);
        store.Keep();
        Assert.Equal(new[] { 97, 96 }, saved);
    }

    [Fact] public void KindsAreKeptApart()
    {
        var s = Level87.With(Match(1)).With(Match(5, difficulty: "Hard")).With(Match(9, escalation: true)).With(Match(13, "res_mt01"));
        Assert.Equal(3, s.Runs.Count);
        Assert.Equal(2, s.Find("RES_MT01", "Insane", false)!.Count);
        Assert.Equal(("RES_MT01", "Insane", false), s.Picked);
        Assert.Null((s with { PickTrial = "SM_Trial", PickDifficulty = "Hard" }).PickedRuns);
        Assert.Null((s with { PickTrial = "SM_Trial", PickDifficulty = "Hard" }).Each);
        Assert.Equal(3000, (s with { Manual = true, ManualXp = 3000 }).Each);
        Assert.Null((s with { Manual = true }).Each);
    }

    [Fact] public void Entered_StaysInTheGamesBounds()
    {
        var s = ProgressState.Empty.Entered(5000, 87, 90000, 5000, T0);
        Assert.Equal((999, 87, 3574, 1000), (s.Prestige, s.Level, s.Xp, s.Tokens));
        s = ProgressState.Empty.Entered(-1, 200, 50, -3, T0);
        Assert.Equal((0, 99, 0, 0), (s.Prestige, s.Level, s.Xp, s.Tokens));
        Assert.Equal(1, ProgressState.Empty.Entered(0, 0, 0, 0, T0).Level);
        // A goal that is behind the new level goes back to the last one.
        Assert.Equal(99, (ProgressState.Empty with { Goal = 60 }).Entered(1, 80, 0, 0, T0).Goal);
        Assert.Equal(60, (ProgressState.Empty with { Goal = 60 }).Entered(1, 20, 0, 0, T0).Goal);
    }

    // The owner's screen of 2026-12-29: 397 event tokens are 13 packs of 30, 500 XP each.
    [Fact] public void EventTokens_ShortenBothWays_AndNoTrialChangesThem()
    {
        var s = Level87.With(Match(-10)) with { Goal = 90, EventTokens = 397 };
        Assert.Equal(6500, s.EventXp);
        var plan = ProgressPlan.For(s)!;
        Assert.Equal((9340, 2), (plan.Remaining, plan.Trials));
        Assert.Equal(plan.Trials, ProgressPlan.Steps(s, 6)[^1].Trials);
        // No more packs than the goal needs; nothing is left to play then.
        var near = s with { Goal = 88 };
        Assert.Equal((2500, 0, 0, 0), (near.EventXp, ProgressPlan.For(near)!.Trials, ProgressPlan.For(near)!.RebirthTrials, ProgressPlan.For(near)!.Rebirths));
        Assert.Equal(0, (s with { EventTokens = 29 }).EventXp);
        Assert.Equal(397, s.With(Match(1)).With(Rebirth(10)).EventTokens);
        Assert.Equal(397, ProgressFile.Parse(ProgressFile.Serialize(s)).EventTokens);
        Assert.Equal(9999, ProgressState.Empty.Entered(1, 80, 0, 0, T0, 50000).EventTokens);
    }

    // The plan's switch: the tokens stay, the plan and its bars count without them.
    [Fact] public void EventTokensLeftOut_ChangeNoWay_AndAreStillThere()
    {
        var s = Level87.With(Match(-10)) with { Goal = 90, EventTokens = 397 };
        Assert.True(s.UseEvents);
        var saved = 0;
        var store = new ProgressStore(s, _ => { saved++; return null; });
        store.UseEvents(true);
        Assert.Equal(0, saved);
        store.UseEvents(false);
        var off = store.State;
        Assert.Equal((1, 397, 6500, 0), (saved, off.EventTokens, off.EventWorth, off.EventXp));
        Assert.Equal((9340, 4), (ProgressPlan.For(off)!.Remaining, ProgressPlan.For(off)!.Trials));
        Assert.Equal(4, ProgressPlan.Steps(off, 6)[^1].Trials);
        Assert.Equal(ProgressPlan.Steps(s with { EventTokens = 0 }, 6), ProgressPlan.Steps(off, 6));
        Assert.False(ProgressFile.Parse(ProgressFile.Serialize(off)).UseEvents);
        Assert.False(off.With(Match(1)).Entered(18, 40, 0, 0, T0, 60).UseEvents);
        // On in a file of an older version, and with anything but false.
        Assert.True(ProgressFile.Parse(ProgressFile.Serialize(off).Replace("\"useEvents\": false", "\"useEvents\": 0")).UseEvents);
        Assert.True(ProgressFile.Parse(ProgressFile.Serialize(off).Replace("\"useEvents\": false,", "")).UseEvents);
    }

    // A task's reward and event tokens spent: the log names neither, the player adds them.
    [Fact] public void Added_RaisesTheLevel_AndSpendsEventTokens()
    {
        var s = ProgressState.Empty.Entered(18, 55, 1385, 160, T0, 415);
        var task = s.Added(250);
        Assert.Equal((55, 1635, 250, 415, 160), (task.Level, task.Xp, task.LastGain, task.EventTokens, task.Tokens));
        var pack = s.Added(0, 1);
        Assert.Equal((55, 1885, 500, 385), (pack.Level, pack.Xp, pack.LastGain, pack.EventTokens));
        Assert.Equal((56, 135), (s.Added(1375).Level, s.Added(1375).Xp));
        // No more packs than there are, nothing without a level or at the last one, and a match after it counts as ever.
        Assert.Equal((13 * 500, 25), (s.Added(0, 99).LastGain, s.Added(0, 99).EventTokens));
        Assert.Same(s, s.Added(0));
        Assert.Same(ProgressState.Empty, ProgressState.Empty.Added(250));
        var top = s with { Level = 99, Xp = 0 };
        Assert.Same(top, top.Added(250, 1));
        Assert.Equal(1635 + 2650 - XpRules.Need(55), task.With(Match(1)).Xp);
    }

    [Fact] public void ReadyRebirths_AreThoseTheTokensPayNow()
    {
        var s = ProgressState.Empty.With(Match(1)).Entered(18, 48, 1110, 245, T0);
        var plan = ProgressPlan.For(s)!;
        Assert.True(plan.Rebirths > 2);
        Assert.Equal(2, plan.ReadyRebirths);
        Assert.Equal(1, ProgressPlan.For(s with { Goal = 50 })!.ReadyRebirths);
        Assert.Equal(0, ProgressPlan.For(s with { Tokens = 95 })!.ReadyRebirths);
    }

    [Fact] public void ThePlan_CountsBothWays()
    {
        var s = Level87.With(Match(-10)) with { Goal = 90, Tokens = 100 };
        var plan = ProgressPlan.For(s)!;
        Assert.Equal(3575 + 3600 + 3650 - 1485, plan.Remaining);
        Assert.Equal((2650, 4), (plan.Each, plan.Trials));
        Assert.Equal(4 * (XpRules.LobbyMinutes + 1), plan.Minutes, 6);
        Assert.Equal((0, 1), (ProgressPlan.For(s with { Xp = 3000 })!.RebirthTrials, ProgressPlan.For(s with { Xp = 3000 })!.Rebirths));
        Assert.Equal(XpRules.RebirthMinutes, ProgressPlan.For(s with { Xp = 3000 })!.RebirthMinutes, 6);
        // Four trials of 6.2 minutes against one Rebirth of 21; with 5000 XP a trial two of them are enough.
        Assert.True(plan.RebirthIsFaster);
        Assert.False(ProgressPlan.For(s with { Manual = true, ManualXp = 5000 })!.RebirthIsFaster);
        Assert.Null(ProgressPlan.For(ProgressState.Empty.With(Match(1))));
        Assert.Null(ProgressPlan.For(Level87));
    }

    [Fact] public void TheSteps_EndAtTheGoal()
    {
        var s = Level87.With(Match(-10));
        var steps = ProgressPlan.Steps(s, 6);
        Assert.Equal(6, steps.Count);
        Assert.Equal(99, steps[^1].Level);
        Assert.Equal(ProgressPlan.For(s)!.Trials, steps[^1].Trials);
        Assert.Equal(steps.OrderBy(x => x.Level), steps);
        Assert.Equal(2, ProgressPlan.Steps(s with { Goal = 89 }, 6).Count);
        Assert.Empty(ProgressPlan.Steps(s with { Level = 99, Xp = 0 }, 6));
        Assert.Empty(ProgressPlan.Steps(Level87, 6));
    }

    [Fact] public void TheStore_ShowsThenSaves_AndTellsTheNewLevel()
    {
        var told = new List<string>();
        ProgressStore store = null!;
        store = new ProgressStore(ProgressState.Empty, s => { told.Add("save " + s.Level); return null; });
        store.Changed += () => told.Add("show " + store.State.Level);
        store.Suggest(17, 39);
        Assert.Equal((17, 39), store.Suggested);
        Assert.Equal(new[] { "show 0" }, told);
        store.Enter(17, 87, 1485, 305, T0);
        Assert.Equal(new[] { "show 0", "show 87", "save 87" }, told);
        store.Suggest(17, 40);
        store.Suggest(17, 0);
        store.Suggest(17, 100);
        Assert.Equal(3, told.Count);
        Assert.Equal(87, store.State.Level);

        store.Take(new[] { Match(1) });
        Assert.Equal((T0.AddMinutes(1), 88), store.LevelUp);
        store.Take(new[] { Match(1) });
        Assert.Equal(5, told.Count);
        store.Take(new[] { Match(5, xp: new MatchXp(250, 150, 0, 0, 0)) });
        Assert.Null(store.LevelUp);
    }

    [Fact] public void TheHistory_IsReadOnce()
    {
        ProgressState? saved = null;
        var store = new ProgressStore(ProgressState.Empty, s => { saved = s; return null; });
        store.TakeHistory(Array.Empty<ProgressMatch>());
        Assert.True(saved!.HistoryRead);
        store.SetGoal(500);
        Assert.Equal(99, store.State.Goal);
        store.SetGoal(-4);
        Assert.Equal(1, store.State.Goal);
        store.Pick("SM_Trial", "Hard", true);
        Assert.Equal(("SM_Trial", "Hard", true), store.State.Picked);
        store.UseManual(true);
        store.SetManualXp(-5);
        Assert.Null(store.State.Each);
        store.SetManualXp(2400);
        Assert.Equal(2400, store.State.Each);
    }

    [Fact] public void TheFile_RoundTrips()
    {
        var s = Level87.With(Match(-10)).With(Match(1.25, "SM_Trial", new MatchXp(1500, 975, 1165, 500, 250), "Hard", true)).With(Rebirth(30));
        s = s with { Goal = 95, PickTrial = "SM_Trial", PickDifficulty = "Hard", PickEscalation = true, Manual = true, ManualXp = 2400, HistoryRead = true };
        var back = ProgressFile.Parse(ProgressFile.Serialize(s));
        Assert.Equal(s.Runs, back.Runs);
        Assert.Equal(s with { Runs = ImmutableList<TrialRuns>.Empty }, back with { Runs = ImmutableList<TrialRuns>.Empty });
        Assert.Equal(back, ProgressFile.Parse("\uFEFF" + ProgressFile.Serialize(s)) with { Runs = back.Runs });
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("[]")] [InlineData("null")] [InlineData("{")] [InlineData("{}")]
    [InlineData("{\"format\":\"trials-overlay-progress\",\"version\":2,\"level\":50}")]
    [InlineData("{\"format\":\"other\",\"version\":1,\"level\":50}")]
    public void ABadFile_IsAnEmptyStart(string? text) => Assert.Equal(ProgressState.Empty, ProgressFile.Parse(text));

    [Fact] public void ABadValue_IsItsDefault()
    {
        var s = ProgressFile.Parse("""
            {"format":"trials-overlay-progress","version":1,"prestige":-4,"level":87,"xp":99999,"tokens":"5","goal":1000,"levelAt":"soon","lastRun":5,
             "trial":"../x","difficulty":"Ultra","escalation":1,"manualXp":1e99,"rebirths":2.5,"rebirthMinutes":-1,
             "runs":[5,{"trial":"RES_MT01","difficulty":"Hard","count":0},{"trial":"Lobby","difficulty":"Hard","count":2},
              {"trial":"RES_MT01","difficulty":"Hard","count":2,"completion":1500,"grade":-5,"timed":9,"minutes":4},
              {"trial":"res_mt01","difficulty":"Hard","count":7,"completion":1}]}
            """);
        Assert.Equal((0, 87, 0, 0, 99), (s.Prestige, s.Level, s.Xp, s.Tokens, s.Goal));
        Assert.Null(s.LevelAt);
        Assert.Null(s.LastRun);
        Assert.Null(s.PickTrial);
        Assert.Equal(("Insane", false, 0, 0, 0d), (s.PickDifficulty, s.PickEscalation, s.ManualXp, s.Rebirths, s.RebirthMinutes));
        var runs = Assert.Single(s.Runs);
        Assert.Equal((2, 1500L, 0L, 0, 0d), (runs.Count, runs.Completion, runs.Grade, runs.Timed, runs.Minutes));
    }
}
