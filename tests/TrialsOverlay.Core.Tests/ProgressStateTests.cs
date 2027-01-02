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
        Assert.Null((s with { Follow = false, PickTrial = "SM_Trial", PickDifficulty = "Hard" }).PickedRuns);
        Assert.Null((ProgressState.Empty with { Follow = false, PickTrial = "SM_Trial", PickDifficulty = "Hard" }).Each);
        Assert.Equal(3000, (s with { Manual = true, ManualXp = 3000 }).Each);
        Assert.Null((s with { Manual = true }).Each);
    }

    // The owner, 2026-12-31: the calculator goes with the trial that is entered, and by the last three of it.
    [Fact] public void TheAverage_IsOfTheLastThreeOfAKind()
    {
        var s = Level87.With(Match(1, xp: new MatchXp(1500, 1000, 3000, 500, 0), took: 60)).With(Match(2, difficulty: "Hard", xp: new MatchXp(750, 150, 0, 0, 0)));
        Assert.Equal(6000, (s with { Playing = new TrialKind("RES_MT01", "Insane", false) }).Each);
        s = s.With(Match(3, xp: new MatchXp(1500, 700, 0, 0, 0), took: 2)).With(Match(4, "res_mt01", xp: new MatchXp(1500, 800, 100, 0, 0), took: 4)).With(Match(5, xp: new MatchXp(1500, 900, 200, 0, 0), took: null));
        Assert.Equal((4, 3300), (s.PickedRuns!.Count, s.PickedRuns.Average));
        var basis = s.Basis!;
        Assert.Equal((3, 2400, 4500L, 2400L, 300L, 0L), (basis.Count, basis.Average, basis.Completion, basis.Grade, basis.Performance, basis.Bonus));
        Assert.Equal((2400, false), (s.Each, s.Guessed));
        Assert.Equal(XpRules.LobbyMinutes + 3, basis.MinutesEach);
        Assert.Equal(3 + 1, s.Recent.Count);
        Assert.Equal(ProgressPlan.For(s), ProgressPlan.For(s, s.PickedRuns));
        // Without the last ones (their logs are gone) all of them count.
        Assert.Equal(3300, (s with { Recent = ImmutableList<RecentTrial>.Empty }).Each);
    }

    [Fact] public void TheOlderLogs_FillTheLastThree_AndCountNothing()
    {
        var s = Level87.With(Match(1)).With(Match(5)).With(Match(9)).With(Match(13));
        var before = s with { Recent = s.Recent.TakeLast(1).ToImmutableList() };
        var matches = new[] { Match(1), Match(5), Match(9), Match(13), Match(3, "SM_Trial", difficulty: "Hard"), Rebirth(20), Match(30) with { Xp = null, Unknown = true } };
        var after = before.WithRecent(matches);
        Assert.Equal(new[] { 3.0, 5, 9, 13 }, after.Recent.Select(r => (r.Run - T0).TotalMinutes));
        Assert.True(after.RecentRead);
        Assert.Equal(before, after with { Recent = before.Recent, RecentRead = false });

        ProgressState? saved = null;
        var store = new ProgressStore(before, next => { saved = next; return null; });
        store.TakeRecent(matches, true);
        Assert.Equal(after.Recent, saved!.Recent);
    }

    // An update while the game's running log still holds trials the older version counted: they are among the last ones too.
    [Fact] public void TheRunningLogsCountedTrials_AreAmongTheLastOnes()
    {
        var before = Level87.With(Match(1)).With(Match(5)).With(Match(9)) with { Recent = ImmutableList<RecentTrial>.Empty, HistoryRead = true, Playing = null };
        ProgressStore Updated()
        {
            var store = new ProgressStore(before, _ => null);
            store.TakeHistory(Array.Empty<ProgressMatch>());
            store.Take(new[] { Match(5), Match(9) });
            return store;
        }
        var store = Updated();
        store.TakeRecent(new[] { Match(1, xp: new MatchXp(1500, 150, 0, 0, 0)) }, true);
        Assert.Equal(new[] { 1.0, 5, 9 }, store.State.Recent.Select(r => (r.Run - T0).TotalMinutes));
        Assert.True(store.State.RecentRead);
        Assert.Equal((3, new TrialKind("RES_MT01", "Insane", false)), (store.State.PickedRuns!.Count, store.State.Playing));
        store.Take(new[] { Match(13) });
        Assert.Equal(4, store.State.PickedRuns!.Count);
        // A log that could not be read: what is there is kept, and the next start reads them again.
        store = Updated();
        store.TakeRecent(Array.Empty<ProgressMatch>(), false);
        Assert.Equal((2, false), (store.State.Recent.Count, store.State.RecentRead));
    }

    // The owner, 2026-12-31: every stage of Escalation brings another trial, so its last three count, whichever they were.
    [Fact] public void Escalation_IsOneKind_WhicheverTrialAStageBrings()
    {
        static ProgressMatch Stage(double minutes, string trial, string difficulty, int stage, double took) =>
            Match(minutes, trial, new MatchXp(1500, 900, 300, 0, stage), difficulty, true, took);
        var s = Level87.With(Match(1)).With(Match(5)).With(Stage(9, "SM_Trial", "Hard", 0, 30)).With(Stage(13, "CHJ_MT03", "Insane", 1000, 5)).With(Stage(17, "SRR_MT03", "Hard", 1500, 7))
            .With(Stage(21, "DT_Trial", "Insane", 2000, 18));
        Assert.Equal(new[] { ("RES_MT01", false, 2), ("DT_Trial", true, 4) }, s.Kinds.Select(k => (k.TrialId, k.Escalation, k.Count)));
        // The next stage brings a trial never played in it: no estimate, the last three stages.
        s = s with { Playing = new TrialKind("PFC_MT01", "Hard", true) };
        Assert.Equal((2700 + 1500, false, 4), (s.Each, s.Guessed, s.PickedRuns!.Count));
        Assert.Equal(XpRules.LobbyMinutes + 10, s.Basis!.MinutesEach);
        Assert.Equal(7, s.TokensEach("PFC_MT01", true));
        Assert.Equal(ProgressPlan.For(s), ProgressPlan.For(s, s.Kinds[1]));
        Assert.Equal(2 + 3, s.Recent.Count);
        // Out of it the trial's own last ones count again.
        Assert.Equal(Xp.Total, (s with { Playing = new TrialKind("RES_MT01", "Insane", false) }).Each);
        // Read from the older logs it is one kind too.
        var read = (Level87 with { Runs = s.Runs }).WithRecent(new[] { Stage(1, "SM_Trial", "Hard", 0, 1), Stage(2, "CHJ_MT03", "Hard", 0, 1), Stage(3, "SRR_MT03", "Hard", 0, 1), Stage(4, "DT_Trial", "Hard", 0, 1), Match(5) });
        Assert.Equal(new[] { 2.0, 3, 4, 5 }, read.Recent.Select(r => (r.Run - T0).TotalMinutes));
    }

    [Fact] public void LastTrialsWithoutATime_TakeTheKindsOwn()
    {
        var s = Level87;
        for (var i = 0; i < 20; i++) s = s.With(Match(i * 4, took: 2));
        for (var i = 20; i < 23; i++) s = s.With(Match(i * 4, xp: new MatchXp(1500, 500, 0, 0, 0), took: null));
        Assert.Equal((2000, XpRules.LobbyMinutes + 2), (s.Basis!.Average, s.Basis.MinutesEach));
    }

    // The older logs are gone: the estimate comes from the sums.
    [Fact] public void AnEstimate_NeedsNoSingleTrials()
    {
        var s = Level87.With(Match(1, xp: new MatchXp(1500, 800, 200, 500, 0))).With(Match(5, xp: new MatchXp(1500, 900, 400, 0, 0)))
            with { Recent = ImmutableList<RecentTrial>.Empty, Playing = new TrialKind("PFC_MT01", "Easy", false) };
        Assert.Equal((250 + 850 + 300, true), (s.Each, s.Guessed));
    }

    [Fact] public void TheCalculator_FollowsTheTrialThatIsEntered_UntilOneIsPicked()
    {
        var store = new ProgressStore(Level87.With(Match(1)).With(Match(5)).With(Match(9, "SM_Trial", difficulty: "Hard")), _ => null);
        Assert.Equal(("SM_Trial", "Hard", false), store.State.Picked);
        store.Play(new TrialKind("PFC_MT01", "Easy", false));
        Assert.Equal(("PFC_MT01", "Easy", false), store.State.Picked);
        store.Pick("RES_MT01", "Insane", false);
        store.Play(new TrialKind("SM_Trial", "Hard", true));
        store.Take(new[] { Match(13, "SM_Trial", difficulty: "Hard") });
        Assert.Equal(("RES_MT01", "Insane", false), store.State.Picked);
        store.Follow();
        Assert.Equal(("SM_Trial", "Hard", false), store.State.Picked);
        var told = 0;
        store.Changed = () => told++;
        store.Follow();
        store.Play(new TrialKind("SM_Trial", "Hard", false));
        Assert.Equal(0, told);
    }

    [Fact] public void AKindNeverPlayed_IsEstimatedFromTheLastTrialsMostLikeIt()
    {
        var s = Level87.With(Match(1, "SM_Trial", new MatchXp(1500, 1050, 900, 500, 0), "Hard", took: 20)).With(Match(5, xp: new MatchXp(1500, 800, 200, 0, 0), took: 1))
            .With(Match(9, xp: new MatchXp(1500, 900, 300, 500, 0), took: 3));
        s = s with { Playing = new TrialKind("PFC_MT01", "Easy", false) };
        // What completing it gives is known; the grade and the actions are those of the other small trials, no secondary objective.
        Assert.Equal((250 + 850 + 250, true), (s.Each, s.Guessed));
        Assert.Equal(XpRules.LobbyMinutes + 2, s.Basis!.MinutesEach);
        s = s with { Playing = new TrialKind("DT_Trial", "Insane", false) };
        Assert.Equal(3000 + 1050 + 900, s.Each);
        // Escalation has none of its own yet: the same trials outside of it, without a stage.
        s = s with { Playing = new TrialKind("PFC_MT01", "Easy", true) };
        Assert.Equal((250 + 850 + 250, true), (s.Each, s.Guessed));
        Assert.False((s with { Manual = true, ManualXp = 10 }).Each is not 10);
        Assert.Null((ProgressState.Empty with { Playing = new TrialKind("PFC_MT01", "Easy", false) }).Basis);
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
        s = s with { Goal = 95, Follow = false, PickTrial = "SM_Trial", PickDifficulty = "Hard", PickEscalation = true, Manual = true, ManualXp = 2400, HistoryRead = true, RecentRead = true };
        var back = ProgressFile.Parse(ProgressFile.Serialize(s));
        Assert.Equal(s.Runs, back.Runs);
        Assert.Equal(s.Recent, back.Recent);
        Assert.Equal(new TrialKind("SM_Trial", "Hard", true), back.Playing);
        static ProgressState Bare(ProgressState state) => state with { Runs = ImmutableList<TrialRuns>.Empty, Recent = ImmutableList<RecentTrial>.Empty };
        Assert.Equal(Bare(s), Bare(back));
        Assert.Equal(Bare(back), Bare(ProgressFile.Parse("\uFEFF" + ProgressFile.Serialize(s))));
    }

    // A file from before 27.1: the picked trial gives way to the one that is entered, and the older logs are to be read for the last trials.
    [Fact] public void AnOlderFile_Follows()
    {
        var s = ProgressFile.Parse("{\"format\":\"trials-overlay-progress\",\"version\":1,\"level\":37,\"historyRead\":true,\"trial\":\"SM_Trial\",\"difficulty\":\"Hard\"}");
        Assert.Equal((true, true, false, "SM_Trial"), (s.Follow, s.HistoryRead, s.RecentRead, s.PickTrial));
        Assert.NotEqual("SM_Trial", s.Picked.TrialId);
    }

    [Fact] public void TheLargestFile_IsReadBack()
    {
        var many = Enumerable.Range(0, ProgressFile.MaxRuns).Select(i => new TrialRuns($"RELEASETRIAL{i:000}LONGNAME_MT01", "Normal", true, 999999, 1L << 38, 1L << 38, 1L << 38, 1L << 38, 999999, 123456789.12)).ToImmutableList();
        var last = Enumerable.Range(0, 1200).Select(i => new RecentTrial(T0.AddMinutes(i), many[i % 600].TrialId, "Normal", true, 99999, 99999, 99999, 99999, 1234.56)).ToImmutableList();
        var text = ProgressFile.Serialize(Level87 with { Runs = many, Recent = last });
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(text) <= ProgressFile.MaxBytes);
        var back = ProgressFile.Parse(text);
        Assert.Equal((ProgressFile.MaxRuns, ProgressFile.MaxRecent), (back.Runs.Count, back.Recent.Count));
        Assert.Equal(last[^1], back.Recent[^1]);
        // Fewer kinds than that: as many of the last trials as leave the file short enough for the versions up to 26.12 (128 KB).
        text = ProgressFile.Serialize(Level87 with { Runs = many.Take(150).ToImmutableList(), Recent = last });
        back = ProgressFile.Parse(text);
        Assert.InRange(text.Length, 120 * 1024, 128 * 1024);
        Assert.Equal((150, last[^1]), (back.Runs.Count, back.Recent[^1]));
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
              {"trial":"res_mt01","difficulty":"Hard","count":7,"completion":1}],
             "follow":"no","playing":{"trial":"Lobby","difficulty":"Hard"},
             "recent":[7,{"trial":"RES_MT01","difficulty":"Hard"},{"trial":"RES_MT01","difficulty":"Hard","run":"2026-12-31T08:12:00.000","completion":-1,"grade":825,"minutes":-4}]}
            """);
        Assert.Equal((0, 87, 0, 0, 99), (s.Prestige, s.Level, s.Xp, s.Tokens, s.Goal));
        Assert.Null(s.LevelAt);
        Assert.Null(s.LastRun);
        Assert.Null(s.PickTrial);
        Assert.Equal(("Insane", false, 0, 0, 0d), (s.PickDifficulty, s.PickEscalation, s.ManualXp, s.Rebirths, s.RebirthMinutes));
        var runs = Assert.Single(s.Runs);
        Assert.Equal((2, 1500L, 0L, 0, 0d), (runs.Count, runs.Completion, runs.Grade, runs.Timed, runs.Minutes));
        Assert.True(s.Follow);
        Assert.Null(s.Playing);
        Assert.Equal(new RecentTrial(new DateTime(2026, 12, 31, 8, 12, 0), "RES_MT01", "Hard", false, 0, 825, 0, 0, null), Assert.Single(s.Recent));
    }
}
