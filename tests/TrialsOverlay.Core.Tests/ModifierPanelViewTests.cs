using System.Collections.Immutable;

namespace TrialsOverlay.Core.Tests;

// The labels are read from Strings.Current: these run with the other language tests, one at a time.
[Collection("Language")]
public sealed class ModifierPanelViewTests
{
    static TrialState Run(string? trialId, params string[] modifiers) =>
        new(true, trialId, "Hard", null, null, ImmutableList.CreateRange(modifiers));

    static LastTrial Last(params string[] modifiers) =>
        new(new TrialState(true, "CHJ_MT02", "Easy", null, DateTime.UnixEpoch, ImmutableList.CreateRange(modifiers)), NetworkInfo.Unknown);

    static string[] Ids(IReadOnlyList<IslandModifier> list) => list.Select(m => m.Id).ToArray();

    [Fact] public void ActiveRun_GivesItsModifiersInLogOrder()
    {
        var list = ModifierPanelView.For(Run("CHJ_MT02", "ColdMines", "BadTrip1", "PrimeTime"), Last("EasyMode"));
        Assert.Equal(new[] { "ColdMines", "BadTrip1", "PrimeTime" }, Ids(list));
    }

    [Fact] public void Labels_AreTheGameTermsOfTheActiveLanguage()
    {
        var list = ModifierPanelView.For(Run("CHJ_MT02", "ColdMines"), null);
        Assert.Equal(ModifierNames.Text("ColdMines"), Assert.Single(list).Label);
    }

    [Theory] [InlineData("invasion_global")] [InlineData("INVASION_GLOBAL")] [InlineData("Invasion_Global")]
    public void HiddenIds_AreLeftOut(string hidden)
    {
        Assert.True(ModifierNames.IsHidden(hidden));
        var list = ModifierPanelView.For(Run("CHJ_MT02", "ColdMines", hidden, "PrimeTime"), null);
        Assert.Equal(new[] { "ColdMines", "PrimeTime" }, Ids(list));
    }

    [Fact] public void Says_ANewRunIsNews_TheEndOfOneIsNot()
    {
        var at = new DateTime(2026, 12, 29, 20, 0, 0, DateTimeKind.Utc);
        var run = Run("CHJ_MT02", "ColdMines", "invasion_global", "PrimeTime") with { RunStart = at };
        var said = ModifierPanelView.Says(run, null);
        Assert.Equal((at, "ColdMines|PrimeTime"), said);
        // Back in the lobby the panel still shows that run's.
        var last = new LastTrial(run with { EndedAt = at.AddMinutes(20) }, NetworkInfo.Unknown);
        Assert.Equal(said, ModifierPanelView.Says(TrialState.Inactive, last));
        // The same trial again, with the same modifiers, and one that comes later in the run.
        var again = run with { RunStart = at.AddMinutes(25) };
        Assert.NotEqual(said, ModifierPanelView.Says(again, last));
        Assert.NotEqual(ModifierPanelView.Says(again, last), ModifierPanelView.Says(again with { Modifiers = again.Modifiers.Add("BadTrip1") }, last));
        Assert.Equal((null, ""), ModifierPanelView.Says(TrialState.Inactive, null));
    }

    [Fact] public void NoActiveRun_GivesTheLastTrialsModifiers()
    {
        var list = ModifierPanelView.For(TrialState.Inactive, Last("EasyMode", "LargeGiftsSecondaryObj"));
        Assert.Equal(new[] { "EasyMode", "LargeGiftsSecondaryObj" }, Ids(list));
    }

    [Fact] public void ActiveRunWithoutTrialId_FallsBackToTheLastTrial()
    {
        var list = ModifierPanelView.For(Run(null, "ColdMines"), Last("EasyMode"));
        Assert.Equal(new[] { "EasyMode" }, Ids(list));
    }

    [Fact] public void NeitherRunNorLastTrial_IsEmpty()
    {
        Assert.Empty(ModifierPanelView.For(TrialState.Inactive, null));
        Assert.Empty(ModifierPanelView.For(Run(null, "ColdMines"), null));
    }

    [Fact] public void OnlyHiddenIds_IsEmpty() =>
        Assert.Empty(ModifierPanelView.For(Run("CHJ_MT02", "invasion_global"), null));

    // The owner's live test (2026-12-22): the log of release2_congo_hard names four modifiers; the game's ESC menu lists all four.
    [Fact] public void Owner_trial_gives_its_four_modifiers_with_the_menus_names()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.Turkish, TestLanguage.Load(Locales.Turkish), TestLanguage.Load(Locales.English)));
            var list = ModifierPanelView.For(Run("CHJ_MT02", "MirrorWorld", "Bundle_NPC2", "LimitedItems2", "Bundle_Traps2"), null);
            Assert.Equal(new[] { "MirrorWorld", "Bundle_NPC2", "LimitedItems2", "Bundle_Traps2" }, Ids(list));
            Assert.Equal(new[] { "AYNA", "ARTAN TEHDİT II", "SINIRLI EŞYA II", "DAHA FAZLA VE ÖLÜMCÜL TUZAKLAR II" }, list.Select(m => m.Label).ToArray());
        }
        finally { Strings.Use(previous); }
    }
}
