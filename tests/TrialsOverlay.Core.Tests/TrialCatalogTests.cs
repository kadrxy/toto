namespace TrialsOverlay.Core.Tests;

[Collection("Language")]
public class TrialCatalogTests
{
    [Theory][InlineData("PSB_MT02", "Kilitlenmeyi Engelle")][InlineData("SMC_MT01", "Minotor'u İncele")][InlineData("AET_MT02", "KAÇ!")][InlineData("psb_mt02", "Kilitlenmeyi Engelle")][InlineData("release2_saigon_hard", "release2_saigon_hard")]
    public void TrialName_LooksUp(string id, string name) => Assert.Equal(name, TrialCatalog.TrialName(id));

    [Theory][InlineData("Easy", "Introductory")][InlineData("Normal", "Standard")][InlineData("Hard", "Intensive")][InlineData("Insane", "Psychosurgery")][InlineData("Undefined", null)][InlineData(null, null)]
    public void DifficultyName_Maps(string? raw, string? name) => Assert.Equal(name, TrialCatalog.DifficultyName(raw));

    [Fact] public void Catalog_HasAllSixtyFourTrials() => Assert.Equal(64, TrialCatalog.Count);

    [Theory]
    [InlineData("PFC_MT01", "Exfiltrate the Prison")] [InlineData("pfc_mt01", "Exfiltrate the Prison")]
    [InlineData("RES_MT03", "Escape the Beloved")] [InlineData("BL_Trial", "Defile the Blood Bag")] [InlineData("bl_trial", "Defile the Blood Bag")]
    public void Season8_EnglishNames(string id, string name)
    {
        var previous = Strings.Current;
        try { Strings.Use(StringTable.EnglishOnly); Assert.Equal(name, TrialCatalog.TrialName(id)); }
        finally { Strings.Use(previous); }
    }

    [Fact] public void Season8_Order()
    {
        var ids = TrialCatalog.Ids.ToList();
        Assert.Equal(ids.IndexOf("PF_Trial") + 1, ids.IndexOf("PFC_MT01"));
        Assert.Equal(ids.IndexOf("RES_MT02") + 1, ids.IndexOf("RES_MT03"));
        Assert.Equal("BL_Trial", ids[^1]);
    }

    [Fact] public void Unknown_NameIsTheId() => Assert.Equal("ZZ_MT01", TrialCatalog.TrialName("ZZ_MT01"));
}
