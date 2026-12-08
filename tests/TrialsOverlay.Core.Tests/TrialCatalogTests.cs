namespace TrialsOverlay.Core.Tests;

public class TrialCatalogTests
{
    [Theory][InlineData("PSB_MT02", "Sabotage the Lockdown")][InlineData("SMC_MT01", "Investigate the Minotaur")][InlineData("AET_MT02", "ESCAPE!")][InlineData("psb_mt02", "Sabotage the Lockdown")][InlineData("release2_saigon_hard", "release2_saigon_hard")]
    public void TrialName_LooksUp(string id, string name) => Assert.Equal(name, TrialCatalog.TrialName(id));

    [Theory][InlineData("Easy", "Introductory")][InlineData("Normal", "Standard")][InlineData("Hard", "Intensive")][InlineData("Insane", "Psychosurgery")][InlineData("Undefined", null)][InlineData(null, null)]
    public void DifficultyName_Maps(string? raw, string? name) => Assert.Equal(name, TrialCatalog.DifficultyName(raw));

    [Fact] public void Catalog_HasAllSixtyOneTrials() => Assert.Equal(61, TrialCatalog.Count);
}
