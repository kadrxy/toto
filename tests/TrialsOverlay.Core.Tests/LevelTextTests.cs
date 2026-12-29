namespace TrialsOverlay.Core.Tests;

// The level panel's texts: the switch and the block of Düzen, the five designs and the goal counter of Tasarım, the stamp of the paper and the
// two trial words.
[Collection("Language")]
public class LevelTextTests
{
    static readonly string[] Keys =
        { "LayoutLevel", "LevelCounter", "PlanUseEvents", "LevelDesignPlate", "LevelDesignRing", "LevelDesignBar", "LevelDesignPaper", "LevelRaised", "PlanTrialOne", "PlanTrialFew", "PlanTrialUnit" };

    static T In<T>(string id, Func<T> read)
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(id, TestLanguage.Load(id), TestLanguage.Load(Locales.English)));
            return read();
        }
        finally
        {
            Strings.Use(previous);
        }
    }

    static string Designs() => string.Join("|", Enum.GetValues<LevelDesign>().Select(WindowText.LevelDesignName));

    [Fact] public void Texts_CompiledEnglish_HasEveryKeyWithNoPlaceholder()
    {
        foreach (var key in Keys)
        {
            Assert.True(EnglishText.All.TryGetValue(key, out var text), key + " is not compiled");
            Assert.DoesNotContain("{", text);
        }
    }

    [Theory]
    [InlineData("tr-TR", "Seviye paneli", "Panel|Kapsül|Halka|Bar|Kâğıt", "Seviye atlandı")]
    [InlineData("en-US", "Level panel", "Panel|Capsule|Ring|Bar|Paper", "Level up")]
    public void Texts_InTurkishAndEnglish(string id, string panel, string designs, string raised) =>
        Assert.Equal((panel, designs, raised), In(id, () => (WindowText.LayoutLevel, Designs(), WindowText.LevelRaised)));

    [Theory]
    [InlineData("tr-TR", "Hedef sayacı", "Etkinlik jetonlarını hesaba kat")]
    [InlineData("en-US", "Goal counter", "Count the event tokens")]
    public void Texts_OfTheGoalCounter(string id, string counter, string events) =>
        Assert.Equal((counter, events), In(id, () => (WindowText.LevelCounter, WindowText.PlanUseEvents)));

    [Fact] public void Texts_EveryLanguage_NamesTheFiveDesignsApart()
    {
        foreach (var id in Locales.All)
            Assert.Equal(5, In(id, () => Designs().Split('|').Distinct().Count()));
    }

    // One word where the language has one for every number (Turkish, Chinese), else the form the number takes.
    [Theory]
    [InlineData("tr-TR", "maç", "maç", "maç")]
    [InlineData("zh-CN", "场", "场", "场")]
    [InlineData("en-US", "trial", "trials", "trials")]
    [InlineData("de-DE", "Prüfung", "Prüfungen", "Prüfungen")]
    [InlineData("ru-RU", "испытание", "испытания", "испытаний")]
    [InlineData("pl-PL", "próba", "próby", "prób")]
    [InlineData("ar-SA", "تجربة", "تجارب", "تجربة")]
    public void TrialWord_FollowsTheNumber(string id, string one, string three, string twelve) =>
        Assert.Equal((one, three, twelve), In(id, () => (WindowText.TrialWord(1), WindowText.TrialWord(3), WindowText.TrialWord(12))));

    [Theory]
    [InlineData("ru", "1 21 101", "2 3 4 22 104", "0 5 11 12 14 20 111 112")]
    [InlineData("pl", "1", "2 3 4 22 104", "0 5 11 12 14 21 101 112")]
    [InlineData("ar", "1", "3 10 103", "0 2 11 12 99 100")]
    [InlineData("en", "1", "", "0 2 3 11 21")]
    public void PluralForms_FollowTheLanguage(string language, string one, string few, string many)
    {
        foreach (var (numbers, form) in new[] { (one, PluralForm.One), (few, PluralForm.Few), (many, PluralForm.Many) })
            foreach (var number in numbers.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                Assert.Equal((number, form), (number, PluralForms.Of(language, int.Parse(number))));
    }
}
