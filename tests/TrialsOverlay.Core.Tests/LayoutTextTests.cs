namespace TrialsOverlay.Core.Tests;

// The Düzen tab's strings (spec 2026-12-22-modifier-panel-and-layout-design.md, "The Düzen tab"): Turkish is the source; the
// English file and the compiled English agree. Every locale file has the keys (LocaleFilesTests, once they are in EnglishText.All).
[Collection("Language")]
public class LayoutTextTests
{
    static readonly string[] Keys = { "SettingsLayout", "LayoutIsland", "LayoutPanel", "LayoutReset" };

    static (string, string, string, string) Texts() =>
        (WindowText.SettingsLayout, WindowText.LayoutIsland, WindowText.LayoutPanel, WindowText.LayoutReset);

    [Fact] public void Texts_Turkish() => Assert.Equal(("Düzen", "Ada", "Eklenti paneli", "Varsayılana dön"), Texts());

    [Fact] public void Texts_English()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            Assert.Equal(("Layout", "Island", "Modifier panel", "Reset to default"), Texts());
        }
        finally
        {
            Strings.Use(previous);
        }
    }

    [Fact] public void Texts_CompiledEnglish_HasEveryKeyWithNoPlaceholder()
    {
        foreach (var key in Keys)
        {
            Assert.True(EnglishText.All.TryGetValue(key, out var text), key + " is not compiled");
            Assert.DoesNotContain("{", text);
        }
    }

    // Every translated file says all four in its own words: none is blank and none is the English text (the fallback a missing or
    // untranslated key would show).
    [Fact] public void Texts_TranslatedFiles_SayEveryKeyInTheirOwnWords()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            var english = Texts();
            foreach (var id in Locales.All.Where(id => id != Locales.English))
            {
                Strings.Use(StringTable.Build(id, TestLanguage.Load(id), TestLanguage.Load(Locales.English)));
                var own = Texts();
                foreach (var (text, englishText) in new[] { (own.Item1, english.Item1), (own.Item2, english.Item2), (own.Item3, english.Item3), (own.Item4, english.Item4) })
                {
                    Assert.False(string.IsNullOrWhiteSpace(text), id);
                    Assert.True(text != englishText, id + " says the English '" + englishText + "'");
                }
            }
        }
        finally
        {
            Strings.Use(previous);
        }
    }

    // The reviewed wordings: Varsayılana dön says "to default" (not a bare "reset"), and the Chinese panel name is a plain term.
    [Theory]
    [InlineData("es-ES", "Panel de modificadores", "Restablecer valores predeterminados")]
    [InlineData("ru-RU", "Панель модификаторов", "Сбросить по умолчанию")]
    [InlineData("zh-CN", "附加项面板", "恢复默认")]
    public void Texts_PanelAndReset(string id, string panel, string reset)
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(id, TestLanguage.Load(id), TestLanguage.Load(Locales.English)));
            Assert.Equal((panel, reset), (WindowText.LayoutPanel, WindowText.LayoutReset));
        }
        finally
        {
            Strings.Use(previous);
        }
    }
}
