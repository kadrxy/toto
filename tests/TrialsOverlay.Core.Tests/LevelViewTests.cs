namespace TrialsOverlay.Core.Tests;

public sealed class LevelViewTests
{
    static readonly DateTime T0 = new(2026, 12, 28, 13, 0, 0);
    static readonly DateTime First = T0.AddMinutes(1), Second = T0.AddMinutes(9);
    static readonly ProgressState Level87 = ProgressState.Empty.Entered(17, 87, 1485, 305, T0);

    // 1500 + 825 + 325 = 2650: from 87 with 1485 to 88 with 560.
    static ProgressMatch Match(DateTime run, int performance = 325) =>
        new(run, run.AddMinutes(2), "RES_MT01", "Insane", false, new MatchXp(1500, 825, performance, 0, 0), 1);

    static TrialState Run(DateTime start) => TrialState.Inactive with { Active = true, TrialId = "RES_MT01", RunStart = start };
    static LastTrial Ended(DateTime start) => new(Run(start) with { EndedAt = start.AddMinutes(2) }, NetworkInfo.Unknown);

    [Fact] public void NoLevelEntered_NoPanel()
    {
        Assert.Null(LevelView.For(ProgressState.Empty, TrialState.Inactive, null, null));
        Assert.Null(LevelView.For(ProgressState.Empty.With(Match(First)), TrialState.Inactive, Ended(First), null));
    }

    [Fact] public void BeforeAnyTrial_TheLevelAlone() =>
        Assert.Equal(new LevelView(17, 87, 1485, 3575, 0, null, false, false), LevelView.For(Level87, TrialState.Inactive, null, null));

    [Fact] public void TheTrialCountedLast_ShowsItsGain_AndTheRaisedLevel()
    {
        var state = Level87.With(Match(First));
        var expected = new LevelView(17, 88, 560, XpRules.Need(88), 2650, 2, true, false);
        // On its end screen, and in the lobby after it.
        Assert.Equal(expected, LevelView.For(state, Run(First), null, (First, 88)));
        Assert.Equal(expected, LevelView.For(state, TrialState.Inactive, Ended(First), (First, 88)));
        // Right after the start of the app no trial is known: the state's own last one.
        Assert.Equal(expected, LevelView.For(state, TrialState.Inactive, null, (First, 88)));
    }

    [Fact] public void TheNextTrial_AndOneThatGaveNothing_ShowNoGain()
    {
        var state = Level87.With(Match(First));
        foreach (var view in new[] { LevelView.For(state, Run(Second), Ended(First), (First, 88)), LevelView.For(state, TrialState.Inactive, Ended(Second), (First, 88)) })
            Assert.Equal((88, 560, 0, false), (view!.Level, view.Xp, view.Gain, view.Raised));
    }

    [Fact] public void Raised_OnlyByTheTrialCountedLast()
    {
        var state = Level87.With(Match(First)).With(Match(Second, performance: 200));
        Assert.Equal((88, 3085, 2525), (state.Level, state.Xp, state.LastGain));
        Assert.False(LevelView.For(state, TrialState.Inactive, Ended(Second), (First, 88))!.Raised);
        Assert.False(LevelView.For(state, TrialState.Inactive, Ended(Second), null)!.Raised);
    }

    // The gain is saved, what raised the level is not: a gain larger than the bar's XP tells it.
    [Fact] public void ARaisedLevel_StaysRaisedAfterARestart()
    {
        var saved = ProgressFile.Parse(ProgressFile.Serialize(Level87.With(Match(First))));
        Assert.Equal((2650, true), (LevelView.For(saved, TrialState.Inactive, Ended(First), null)!.Gain, LevelView.For(saved, TrialState.Inactive, Ended(First), null)!.Raised));
    }

    // Tasks give XP the log does not show: the player corrects the level by hand, and that is no level up.
    [Fact] public void AnEnteredLevel_IsNoLevelUp()
    {
        var store = new ProgressStore(Level87, _ => null);
        store.Take([Match(First)]);
        Assert.True(LevelView.For(store.State, TrialState.Inactive, Ended(First), store.LevelUp)!.Raised);
        store.Enter(17, 90, 100, 310, T0.AddMinutes(5));
        Assert.Null(store.LevelUp);
        var view = LevelView.For(store.State, TrialState.Inactive, Ended(First), (First, 88))!;
        Assert.Equal((90, 100, 0, false), (view.Level, view.Xp, view.Gain, view.Raised));
        store.Enter(17, 99, 0, 310, T0.AddMinutes(6));
        Assert.False(LevelView.For(store.State, TrialState.Inactive, Ended(First), (First, 88))!.Raised);
    }

    [Fact] public void ARunWithNoStart_IsNotTheOneCountedLast() =>
        Assert.Equal(0, LevelView.For(Level87.With(Match(First)), Run(First) with { RunStart = null }, Ended(First), null)!.Gain);

    [Fact] public void MoreTrialsAtTheLastLevel_RaiseNothing()
    {
        var state = ProgressState.Empty.Entered(17, 98, 1685, 355, T0).With(Match(First)).With(Match(Second));
        Assert.False(LevelView.For(state, TrialState.Inactive, Ended(Second), null)!.Raised);
    }

    [Fact] public void TheBar_IsWhatWasThereAndWhatTheTrialFilled()
    {
        var view = new LevelView(17, 97, 3000, 4000, 2000, 1, false, false);
        Assert.Equal((0.25, 0.5, false), (view.Earlier, view.Latest, view.Top));
        // A trial that raised the level filled this bar alone.
        view = view with { Xp = 1000, Gain = 2500, Raised = true };
        Assert.Equal((0d, 0.25), (view.Earlier, view.Latest));
        view = view with { Gain = 0 };
        Assert.Equal((0.25, 0d), (view.Earlier, view.Latest));
    }

    [Fact] public void TheLastLevel_HasAFullBar_AndNoTrialsLeft()
    {
        var view = LevelView.For(ProgressState.Empty.Entered(17, 98, 1685, 355, T0).With(Match(First)), TrialState.Inactive, Ended(First), (First, 99))!;
        Assert.Equal((99, 0, 0, true, null, true), (view.Level, view.Xp, view.Need, view.Top, view.Trials, view.Raised));
        Assert.Equal((1d, 0d), (view.Earlier, view.Latest));
    }

    [Fact] public void TheTrialsLeft_AreToTheNextLevel_WithTheXpTheCalculatorUses()
    {
        var state = Level87 with { Manual = true, ManualXp = 1000, Goal = 99 };
        Assert.Equal(3, LevelView.For(state, TrialState.Inactive, null, null)!.Trials);
        Assert.Null(LevelView.For(state with { ManualXp = 0 }, TrialState.Inactive, null, null)!.Trials);
    }

    [Fact] public void AMatchWithUnknownXp_IsShownAsUnsure() =>
        Assert.True(LevelView.For(Level87 with { Unsure = true }, TrialState.Inactive, null, null)!.Unsure);

    // The goal counter: the calculator's goal and the quicker way to it.
    [Fact] public void TheGoal_IsCountedTheQuickerWay()
    {
        var state = Level87 with { Manual = true, ManualXp = 2650, Goal = 90, Tokens = 0 };
        LevelGoal? Goal(ProgressState s) => LevelView.For(s, TrialState.Inactive, null, null, counter: true)!.Goal;
        var plan = ProgressPlan.For(state)!;
        Assert.Equal(new LevelGoal(90, plan.Trials, 0, 0, false), Goal(state));
        // Rebirths that have their tokens, and trials too slow to do without them.
        var rebirth = state with { Goal = 99, Tokens = 1000, ManualXp = 500 };
        plan = ProgressPlan.For(rebirth)!;
        Assert.True(plan.RebirthIsFaster);
        Assert.Equal(new LevelGoal(99, plan.RebirthTrials, plan.Rebirths, 0, false), Goal(rebirth));
        // The event tokens alone are enough: how many of them. Left out of the plan, trials again.
        var events = state with { Goal = 88, EventTokens = 397 };
        Assert.Equal(new LevelGoal(88, 0, 0, 150, false), Goal(events));
        Assert.Equal(new LevelGoal(88, 1, 0, 0, false), Goal(events with { UseEvents = false }));
        // No XP per trial is known: the goal alone.
        Assert.Equal(new LevelGoal(90, null, 0, 0, false), Goal(Level87 with { Goal = 90 }));
    }

    [Fact] public void TheGoal_IsReachedByAMatch_AndGoneAtTheLastLevel()
    {
        LevelGoal? Goal(ProgressState s, bool counter = true) => LevelView.For(s, TrialState.Inactive, null, null, counter)!.Goal;
        var state = Level87 with { Goal = 88 };
        Assert.Equal(new LevelGoal(88, null, 0, 0, false), Goal(state));
        state = state.With(Match(First));
        Assert.Equal(new LevelGoal(88, 0, 0, 0, true), Goal(state));
        Assert.True(Goal(state.With(Match(Second)))!.Reached);
        Assert.Null(Goal(state, counter: false));
        Assert.Null(Goal(state with { Level = XpRules.MaxLevel, Xp = 0 }));
        // The next prestige starts over: the goal is there again.
        Assert.False(Goal(state with { Level = 1, Xp = 0 })!.Reached);
    }

    [Fact] public void Setup_IsTheSettings()
    {
        Assert.Equal(new LevelSetup(LevelDesign.Plate, new HudPlace(1, 0.85), 100, 100, HudWhen.Always, LevelParts.All), LevelSetup.Default);
        Assert.Equal(LevelSetup.Default, AppSettings.Default.Hud.Level);
        var place = new HudPlace(0.2, 0.4);
        var setup = (AppSettings.Default with { LevelWhen = HudWhen.Never, LevelDesign = LevelDesign.Ring, LevelPlace = place, LevelSize = 150 }).Hud.Level;
        Assert.Equal(new LevelSetup(LevelDesign.Ring, place, 150, 100, HudWhen.Never, LevelParts.All), setup);
        Assert.Equal((1.5, 1d), (setup.Factor, LevelSetup.Default.Factor));
    }

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)] // hidden with Ctrl+Shift+H, or the game not in front
    [InlineData(true, false, true, false)] // the switch
    [InlineData(true, true, false, false)] // no level entered yet
    public void Shows_NeedsThePresenceTheSwitchAndALevel(bool islandShown, bool on, bool hasLevel, bool expected) =>
        Assert.Equal(expected, OverlayVisibility.LevelShows(islandShown, on, hasLevel));

    // The three default places never meet: top centre, bottom left, right.
    [Fact] public void DefaultPlace_IsAtTheRightEdge() =>
        Assert.Equal((HudAnchor.End, HudAnchor.End, true), (HudPlace.LevelDefault.Horizontal, HudPlace.LevelDefault.Vertical, HudPlace.LevelDefault.IsValid));
}
