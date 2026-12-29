namespace TrialsOverlay.Core.Tests;

// The words of Düzen's settings: when a piece shows, its look, what it says and where a part of it hangs.
[Collection("Language")]
public class HudTextTests
{
    static readonly string[] Keys = EnglishText.All.Keys.Where(key => key.StartsWith("Hud", StringComparison.Ordinal)).ToArray();

    [Fact] public void Texts_Turkish()
    {
        Assert.Equal(new[] { "Kalıcı", "Sadece imtihanda", "Sadece lobide", "Değişince", "Gizli" }, Enum.GetValues<HudShow>().Select(WindowText.HudShowName));
        Assert.Equal(new[] { "Altta", "Üstte", "Solda", "Sağda", "Serbest" }, Enum.GetValues<HudSide>().Select(WindowText.HudSideName));
        Assert.Equal(("Görünürlük", "Kaç saniye", "Tasarım", "Opaklık", "İçerik", "Konum", "Harita satırı"),
            (WindowText.HudVisible, WindowText.HudSeconds, WindowText.HudLook, WindowText.HudOpacity, WindowText.HudParts, WindowText.HudPosition, WindowText.HudMapSide));
        Assert.Equal(("Süre", "Harita", "Zorluk", "Sonuç", "İsimler", "Sonraki seviye"),
            (WindowText.HudTime, WindowText.HudMap, WindowText.HudDifficulty, WindowText.HudResult, WindowText.HudNames, WindowText.HudNext));
    }

    // The names of one choice never read alike, in any language.
    [Fact] public void Texts_TheOptionsOfAChoiceDiffer()
    {
        var previous = Strings.Current;
        try
        {
            foreach (var id in Locales.All)
            {
                Strings.Use(StringTable.Build(id, TestLanguage.Load(id), TestLanguage.Load(Locales.English)));
                Assert.Equal(5, Enum.GetValues<HudShow>().Select(WindowText.HudShowName).Distinct().Count());
                Assert.Equal(5, Enum.GetValues<HudSide>().Select(WindowText.HudSideName).Distinct().Count());
                Assert.Equal(4, new[] { WindowText.HudTime, WindowText.HudMap, WindowText.HudDifficulty, WindowText.HudResult }.Distinct().Count());
                foreach (var key in Keys)
                {
                    var text = Strings.Current.Get(key);
                    Assert.False(string.IsNullOrWhiteSpace(text) || text.Contains('{'), id + " " + key);
                }
            }
        }
        finally
        {
            Strings.Use(previous);
        }
    }
}
