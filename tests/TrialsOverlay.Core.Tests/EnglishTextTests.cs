using System.Reflection;

namespace TrialsOverlay.Core.Tests;

/// <summary>The compiled English table: pinned to <c>locales/en-US.json</c>, and complete for every string the app asks for.</summary>
[Collection("Language")]
public sealed class EnglishTextTests
{
    [Fact]
    public void EnglishText_MatchesEnUsFile()
    {
        var file = TestLanguage.Load(Locales.English);
        Assert.NotNull(file);
        var missing = EnglishText.All.Keys.Where(k => !file!.App.ContainsKey(k)).ToList();
        var extra = file!.App.Keys.Where(k => !EnglishText.All.ContainsKey(k)).ToList();
        Assert.True(missing.Count == 0, "not in en-US.json: " + string.Join(", ", missing));
        Assert.True(extra.Count == 0, "not compiled: " + string.Join(", ", extra));
        foreach (var (key, value) in EnglishText.All)
            Assert.True(file.App[key] == value, $"{key}: compiled '{value}', en-US.json '{file.App[key]}'");
    }

    [Fact]
    public void WindowText_EveryStringPropertyHasACompiledKey()
    {
        var names = typeof(WindowText).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(string)).Select(p => p.Name).ToList();
        Assert.True(names.Count > 40, "expected the translated WindowText strings to be properties");
        var missing = names.Where(n => !EnglishText.All.ContainsKey(n)).ToList();
        Assert.True(missing.Count == 0, "no compiled key for: " + string.Join(", ", missing));
    }

    [Fact]
    public void WindowText_EverySceneAndDesignHasACompiledKey()
    {
        foreach (var scene in Enum.GetValues<GameScene>())
            Assert.True(EnglishText.All.ContainsKey("Scene." + scene), "no compiled key for scene " + scene);
        foreach (var design in Designs.All)
            Assert.True(EnglishText.All.ContainsKey("Design." + (int)design), "no compiled key for design " + design);
    }

    [Fact]
    public void NoLocaleFiles_CompiledEnglishWithEnglishUpperCase()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.Turkish, null, null));
            Assert.Equal("Back", WindowText.Back);
            Assert.Equal("BACK", WindowText.Back.ToUpper(Strings.Current.Culture));
            Assert.Equal("You're in the lobby", WindowText.Scene(GameScene.Lobby));
            Assert.Equal("INTRODUCTORY", DifficultyBadge.For("Easy")!.Label);
        }
        finally { Strings.Use(previous); }
    }
}
