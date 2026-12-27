namespace TrialsOverlay.Core.Tests;

// The Düzen tab's size rows (plan 2026-12-23 HUD sizing, Task 4): Turkish is the source; the English file and the compiled English agree,
// and every locale says all six in its own words.
[Collection("Language")]
public class HudSizingTextTests
{
    static readonly string[] Keys =
        { "IslandSizeSetting", "PanelSizeSetting", "PanelPerRowSetting", "PanelFlowSetting", "PanelFlowRows", "PanelFlowColumns" };

    static (string, string, string, string, string, string) Texts() =>
        (WindowText.IslandSizeSetting, WindowText.PanelSizeSetting, WindowText.PanelPerRowSetting, WindowText.PanelFlowSetting,
            WindowText.PanelFlowRows, WindowText.PanelFlowColumns);

    [Fact] public void Texts_Turkish() => Assert.Equal(("Ada boyutu", "Boyut", "Satır başına", "Yön", "Yan yana", "Üst üste"), Texts());

    [Fact] public void Texts_English()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            Assert.Equal(("Island size", "Size", "Per row", "Direction", "Side by side", "Stacked"), Texts());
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

    [Theory]
    [InlineData("tr-TR", "Ada boyutu", "Boyut", "Satır başına", "Yön", "Yan yana", "Üst üste")]
    [InlineData("en-US", "Island size", "Size", "Per row", "Direction", "Side by side", "Stacked")]
    [InlineData("de-DE", "Inselgröße", "Größe", "Pro Reihe", "Richtung", "Nebeneinander", "Übereinander")]
    [InlineData("es-ES", "Tamaño de la isla", "Tamaño", "Por fila", "Dirección", "Lado a lado", "Apilados")]
    [InlineData("fr-FR", "Taille de l'île", "Taille", "Par ligne", "Sens", "Côte à côte", "Empilés")]
    [InlineData("it-IT", "Dimensione dell'isola", "Dimensione", "Per riga", "Direzione", "Affiancati", "Impilati")]
    [InlineData("pl-PL", "Rozmiar wyspy", "Rozmiar", "W rzędzie", "Kierunek", "Obok siebie", "Jeden pod drugim")]
    [InlineData("ru-RU", "Размер острова", "Размер", "В ряду", "Направление", "В ряд", "Столбиком")]
    [InlineData("zh-CN", "悬浮岛大小", "大小", "每行", "方向", "并排", "堆叠")]
    [InlineData("ar-SA", "حجم الجزيرة", "الحجم", "لكل صف", "الاتجاه", "أفقي", "عمودي")]
    public void Texts_EveryLanguage(string id, string island, string size, string perRow, string direction, string rows, string columns)
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(id, TestLanguage.Load(id), TestLanguage.Load(Locales.English)));
            Assert.Equal((island, size, perRow, direction, rows, columns), Texts());
        }
        finally
        {
            Strings.Use(previous);
        }
    }
}
