using System.Collections.Immutable;

namespace TrialsOverlay.Core.Tests;

// The labels are read from Strings.Current: these run with the other language tests, one at a time.
[Collection("Language")]
public sealed class ModifierPanelViewTests
{
    static TrialState Run(string? trialId, params string[] modifiers) =>
        new(true, trialId, "Hard", "1", null, null, ImmutableList.CreateRange(modifiers));

    static LastTrial Last(params string[] modifiers) =>
        new(new TrialState(true, "CHJ_MT02", "Easy", "2", null, DateTime.UnixEpoch, ImmutableList.CreateRange(modifiers)), NetworkInfo.Unknown);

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
