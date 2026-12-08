namespace TrialsOverlay.Core.Tests;

// Release 1.3.0: the Emeği geçenler contributors texts and the maximize button's names.
[Collection("Language")]
public class CreditsTextTests
{
    [Fact] public void Text_Contributors() => Assert.Equal("Katkı verenler", WindowText.CreditsContributors);
    [Fact] public void Text_ContributorsSummary() => Assert.Equal("30 kişi · 213 kod", WindowText.CreditsContributorsSummary(30, 213));
    [Fact] public void Text_CodeCount() => Assert.Equal("12 kod", WindowText.CreditsCodeCount(12));
    [Fact] public void Text_Murkoff() => Assert.Equal("Murkoff", WindowText.CreditsMurkoff);
    [Fact] public void Text_MaximizeAndRestore() => Assert.Equal(("Tam ekran", "Önceki boyut"), (WindowText.Maximize, WindowText.Restore));

    [Fact]
    public void Text_MurkoffIsTheSameInEveryLanguage()
    {
        foreach (var id in Locales.All)
            Assert.Equal("Murkoff", TestLanguage.Load(id)!.App["CreditsMurkoff"]);
    }

    [Fact]
    public void Text_EnglishCountsAvoidPlurals()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            Assert.Equal("People: 1 · Codes: 1", WindowText.CreditsContributorsSummary(1, 1));
            Assert.Equal("Codes: 1", WindowText.CreditsCodeCount(1));
            Assert.Equal(("Maximize", "Restore"), (WindowText.Maximize, WindowText.Restore));
        }
        finally
        {
            Strings.Use(previous);
        }
    }
}
