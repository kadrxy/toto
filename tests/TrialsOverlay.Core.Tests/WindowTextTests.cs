namespace TrialsOverlay.Core.Tests;

public class WindowTextTests
{
    [Fact] public void Text_SaveFailed() => Assert.Equal("Kaydedilemedi: disk dolu", WindowText.SaveFailed("disk dolu"));
    [Fact] public void Text_Buttons()
    {
        Assert.Equal("Kaydet", WindowText.Save);
        Assert.Equal("Temizle", WindowText.Clear);
    }

    [Fact] public void AppName_IsTheOutlastTrialsOverlay()
    {
        Assert.Equal("The Outlast Trials Overlay", WindowText.WindowTitle);
        Assert.StartsWith("The Outlast Trials Overlay ", WindowText.StartFailed("x"));
        Assert.StartsWith("The Outlast Trials Overlay ", WindowText.NotesDisclaimer);
        foreach (var file in Directory.GetFiles(TestLanguage.LocalesFolder, "*.json"))
        {
            var text = File.ReadAllText(file);
            var i = 0;
            while ((i = text.IndexOf("Trials Overlay", i, StringComparison.Ordinal)) >= 0)
            {
                Assert.True(i >= 12 && string.CompareOrdinal(text, i - 12, "The Outlast ", 0, 12) == 0, Path.GetFileName(file) + " at " + i);
                i++;
            }
        }
    }

    [Fact] public void Text_UpdateBar_Turkish()
    {
        Assert.Equal("Yeni sürüm 1.2.1 hazır", WindowText.UpdateAvailable("1.2.1"));
        Assert.Equal("İndir", WindowText.UpdateDownload);
        Assert.Equal("Güncelleme 1.2.1 hazır. Uygulamayı kapatınca kurulur.", WindowText.UpdateReady("1.2.1"));
        Assert.Equal("Şimdi yeniden başlat", WindowText.UpdateRestart);
    }

    [Fact] public void Text_Stage3bStrings()
    {
        Assert.Equal("Genel", WindowText.TabGeneral);
        Assert.Equal("Dil", WindowText.SectionLanguage);
        Assert.Equal("İmleç", WindowText.SectionCursor);
        Assert.Equal("Oyun imleci", WindowText.CursorGame);
        Assert.Equal("Windows imleci", WindowText.CursorSystem);
        Assert.Equal("The Outlast Trials Overlay resmi olmayan bir hayran projesidir; Red Barrels Inc. ile bağlantılı değildir, onlar tarafından onaylanmamış veya desteklenmemiştir. \"The Outlast Trials\" ve \"Outlast\", Red Barrels Inc.'in ticari markalarıdır; oyun görselleri sahiplerine aittir.",
            WindowText.NotesDisclaimer);
        Assert.Equal("PSİKOCERRAHİ", DifficultyBadge.For("Insane")!.Label);
    }

    // The renamed CreditsFooter: every locale keeps its old value word for word (taken from the commit before the rename).
    static readonly Dictionary<string, string> OldCreditsFooter = new()
    {
        ["tr-TR"] = "The Outlast Trials Overlay resmi olmayan bir hayran projesidir; Red Barrels Inc. ile bağlantılı değildir, onlar tarafından onaylanmamış veya desteklenmemiştir. \"The Outlast Trials\" ve \"Outlast\", Red Barrels Inc.'in ticari markalarıdır; oyun görselleri sahiplerine aittir.",
        ["ar-SA"] = "\"The Outlast Trials\" و \"Outlast\" علامتان تجاريتان لشركة Red Barrels Inc. The Outlast Trials Overlay مشروع معجبين غير رسمي غير تابع لهذه الشركة، ولم تعتمده ولا تدعمه؛ وصور اللعبة ملك لأصحابها.",
        ["de-DE"] = "The Outlast Trials Overlay ist ein inoffizielles Fanprojekt; es steht in keiner Verbindung zu Red Barrels Inc. und wird von dieser weder gebilligt noch unterstützt. „The Outlast Trials“ und „Outlast“ sind Marken von Red Barrels Inc.; die Spielgrafiken gehören ihren jeweiligen Eigentümern.",
        ["en-US"] = "The Outlast Trials Overlay is an unofficial fan project; it is not affiliated with Red Barrels Inc. and is not endorsed or supported by them. \"The Outlast Trials\" and \"Outlast\" are trademarks of Red Barrels Inc.; the game art belongs to its owners.",
        ["es-ES"] = "The Outlast Trials Overlay es un proyecto de fans no oficial; no está afiliado a Red Barrels Inc. ni cuenta con su aprobación o apoyo. \"The Outlast Trials\" y \"Outlast\" son marcas comerciales de Red Barrels Inc.; las imágenes del juego pertenecen a sus respectivos propietarios.",
        ["fr-FR"] = "The Outlast Trials Overlay est un projet de fan non officiel ; il n'est pas affilié à Red Barrels Inc. et n'est ni approuvé ni soutenu par celle-ci. « The Outlast Trials » et « Outlast » sont des marques de Red Barrels Inc. ; les images du jeu appartiennent à leurs propriétaires respectifs.",
        ["it-IT"] = "The Outlast Trials Overlay è un progetto non ufficiale creato da un fan; non è affiliato a Red Barrels Inc. e non è approvato né supportato da essa. \"The Outlast Trials\" e \"Outlast\" sono marchi di Red Barrels Inc.; le immagini del gioco appartengono ai rispettivi proprietari.",
        ["pl-PL"] = "The Outlast Trials Overlay to nieoficjalny projekt fanowski; nie jest powiązany z Red Barrels Inc. ani przez nią zatwierdzony czy wspierany. „The Outlast Trials” i „Outlast” są znakami towarowymi Red Barrels Inc.; grafiki z gry należą do ich prawowitych właścicieli.",
        ["ru-RU"] = "The Outlast Trials Overlay — неофициальный фанатский проект; он не связан с Red Barrels Inc., не одобрен и не поддерживается ею. «The Outlast Trials» и «Outlast» — товарные знаки Red Barrels Inc.; изображения игры принадлежат соответствующим владельцам.",
        ["zh-CN"] = "The Outlast Trials Overlay 是非官方的粉丝项目，与 Red Barrels Inc. 无关，也未获得其认可或支持。“The Outlast Trials”和“Outlast”是 Red Barrels Inc. 的商标；游戏图像归各自所有者所有。",
    };

    [Fact] public void NotesDisclaimer_KeepsTheFooterText()
    {
        Assert.Equal(Locales.All.Count, OldCreditsFooter.Count);
        foreach (var id in Locales.All)
        {
            var data = TestLanguage.Load(id)!;
            Assert.Equal(OldCreditsFooter[id], data.App["NotesDisclaimer"]);
            Assert.False(data.App.ContainsKey("CreditsFooter"), id);
        }
    }

    [Fact] public void Text_StartFailed() => Assert.Equal("The Outlast Trials Overlay başlatılamadı: erişim reddedildi", WindowText.StartFailed("erişim reddedildi"));

    [Fact] public void UnreadablePoll_HoldsWhateverIsShown()
    {
        Assert.True(LiveScreen.HoldsView(true, LiveKind.Empty));
        Assert.False(LiveScreen.HoldsView(false, LiveKind.Empty));
        Assert.False(LiveScreen.HoldsView(true, LiveKind.SceneText));
        Assert.False(LiveScreen.HoldsView(true, LiveKind.Trial));
    }
}

// The maximize button's names.
[Collection("Language")]
public sealed class MaximizeTextTests
{
    [Fact] public void Text_MaximizeAndRestore() => Assert.Equal(("Tam ekran", "Önceki boyut"), (WindowText.Maximize, WindowText.Restore));

    [Fact]
    public void Text_MaximizeAndRestore_English()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            Assert.Equal(("Maximize", "Restore"), (WindowText.Maximize, WindowText.Restore));
        }
        finally
        {
            Strings.Use(previous);
        }
    }
}
