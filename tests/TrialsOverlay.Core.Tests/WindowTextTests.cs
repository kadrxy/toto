namespace TrialsOverlay.Core.Tests;

public class WindowTextTests
{
    [Fact] public void Text_OwnEntry() => Assert.Equal("Senin kaydın · Giriş · 6.12.2026 14:32",
        WindowText.OwnEntry("Easy", new DateTimeOffset(2026, 12, 6, 14, 32, 5, TimeSpan.FromHours(3))));
    [Fact] public void Text_OwnEntry_NoDifficulty() => Assert.Equal("Senin kaydın · 6.12.2026 14:32",
        WindowText.OwnEntry(null, new DateTimeOffset(2026, 12, 6, 14, 32, 5, TimeSpan.FromHours(3))));
    [Fact] public void SoonKeys_Turkish()
    {
        Assert.Equal("Henüz bilgi yok", WindowText.SoonTitle);
        Assert.Equal("Bu imtihan hakkında henüz bir şey yok; yakında eklenebilir.", WindowText.SoonLine);
    }
    [Fact] public void SoonKeys_English()
    {
        Assert.Equal("No info yet", EnglishText.All["SoonTitle"]);
        Assert.Equal("There is nothing on this trial yet; it may be added soon.", EnglishText.All["SoonLine"]);
    }
    [Fact] public void Text_SaveFailed() => Assert.Equal("Kaydedilemedi: disk dolu", WindowText.SaveFailed("disk dolu"));
    [Fact] public void Text_Buttons()
    {
        Assert.Equal("Kaydet", WindowText.Save);
        Assert.Equal("Temizle", WindowText.Clear);
        Assert.Equal("Düzelt", WindowText.Edit);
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

    [Fact] public void DecoderKeys_Turkish()
    {
        Assert.Equal("Üçgen", WindowText.DecoderSymbol("Triangle")); Assert.Equal("Kafatası", WindowText.DecoderSymbol("Skull"));
        Assert.Equal("Sarmal", WindowText.DecoderSymbol("Spiral")); Assert.Equal("Güneş", WindowText.DecoderSymbol("Sun"));
        Assert.Equal("Göz", WindowText.DecoderSymbol("Eye")); Assert.Equal("Yıldız", WindowText.DecoderSymbol("Star"));
        Assert.Equal("Sil", WindowText.KeypadErase);
        Assert.Equal("Shipping Yard", WindowText.Place("ShippingYard")); Assert.Equal("Train Depot", WindowText.Place("TrainDepot"));
    }

    [Fact] public void NewKeys_Turkish()
    {
        Assert.Equal("Bu imtihanda paylaşılacak bilgi yok", WindowText.NoCodeTitle);
        Assert.Equal("Harita bilgisi yakında hizmete girecek.", WindowText.NoCodeLine);
        Assert.Equal("Ayna modu", WindowText.MirrorBadge);
        Assert.Equal("Ayna modu. Düz görmek için bas.", WindowText.MirrorToFlat);
        Assert.Equal("Ayna modu. Aynalı görmek için bas.", WindowText.MirrorToMirrored);
        Assert.Equal("Tur 2", WindowText.TruthRound(2));
        Assert.Equal("Zemin kat", WindowText.TruthGroundFloor);
        Assert.Equal("Üst katlar", WindowText.TruthUpperFloors);
        Assert.Equal("Kalp", WindowText.BeguileSymbol("heart"));
        Assert.Equal("Maça", WindowText.BeguileSymbol("spades"));
        Assert.Equal("El yıkama", WindowText.TruthSign("washhands"));
        Assert.Equal("Diş fırçalama", WindowText.TruthSign("brushteeth"));
        Assert.Equal(("Şifre: ", ""), WindowText.LastTrialCodeAround());
    }

    [Fact] public void Text_Stage3bStrings()
    {
        Assert.Equal("Genel", WindowText.TabGeneral);
        Assert.Equal("Dil", WindowText.SectionLanguage);
        Assert.Equal("İmleç", WindowText.SectionCursor);
        Assert.Equal("Oyun imleci", WindowText.CursorGame);
        Assert.Equal("Windows imleci", WindowText.CursorSystem);
        Assert.Equal("Bu bilgisayardaki tüm kayıtlı şifreleri ve topluluğa gönderdiklerini siler. Geri alınamaz.", WindowText.DeleteAllNote);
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

    [Fact] public void CodeKeyGate_FirstKeyChanges_SameKeyDoesNot()
    {
        var gate = new CodeKeyGate();
        Assert.True(gate.Changed("SMC_MT01|396396"));
        Assert.False(gate.Changed("SMC_MT01|396396"));
        Assert.True(gate.Changed("SMC_MT01|35035"));
        Assert.False(gate.Changed("SMC_MT01|35035"));
    }

    [Fact] public void CodeKeyGate_Reset_MakesSameKeyChange()
    {
        var gate = new CodeKeyGate();
        gate.Changed("A|1");
        gate.Reset();
        Assert.True(gate.Changed("A|1"));
    }

    [Fact] public void CodeKeyGate_NullKey_NeverChanges()
    {
        var gate = new CodeKeyGate();
        Assert.False(gate.Changed(null));
    }

    [Fact] public void CodeKeyGate_UnreadablePoll_HoldsWhateverIsShown()
    {
        Assert.True(CodeKeyGate.HoldsView(true, LiveKind.Empty));
        Assert.False(CodeKeyGate.HoldsView(false, LiveKind.Empty));
        Assert.False(CodeKeyGate.HoldsView(true, LiveKind.SceneText));
        Assert.False(CodeKeyGate.HoldsView(true, LiveKind.Trial));
    }
}

public class TruthTextTests
{
    // The two-line round plaque: the text before {n} on the first line, the number, the text after it small.
    [Fact] public void TruthRoundAround_Turkish() => Assert.Equal(("Tur ", ""), WindowText.TruthRoundAround());

    [Fact] public void TruthEntryName_Complete() =>
        Assert.Equal("Illusion Cube · Paylaşma · 4", WindowText.TruthEntryName("IllusionCube", "sharing", 4));

    [Fact] public void TruthEntryName_RoomKeyAnyCase() =>
        Assert.Equal("Wall of Eyes · Dambıl · 8", WindowText.TruthEntryName("wallofeyes", "dumbbells", 8));

    [Fact] public void TruthEntryName_Missing_IsUnknown() =>
        Assert.Equal(WindowText.Unknown, WindowText.TruthEntryName(null, null, null));

    [Fact] public void TruthEntryName_Partly_MissingPartsAreUnknown()
    {
        Assert.Equal("Rabbit Bedroom · — · —", WindowText.TruthEntryName("RabbitBedroom", null, null));
        Assert.Equal("— · Su · 7", WindowText.TruthEntryName(null, "water", 7));
        Assert.Equal(WindowText.Unknown, WindowText.TruthEntryName("NoSuchRoom", "nosuchsign", 0));
    }
}

[Collection("Language")]
public sealed class TruthTextLanguageTests
{
    [Fact]
    public void TruthRoundAround_FollowsLanguage()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build("zh-CN", TestLanguage.Load("zh-CN"), TestLanguage.Load(Locales.English)));
            Assert.Equal(("第 ", " 轮"), WindowText.TruthRoundAround());
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), TestLanguage.Load(Locales.English)));
            Assert.Equal(("Round ", ""), WindowText.TruthRoundAround());
        }
        finally { Strings.Use(previous); }
    }
}

[Collection("Language")]
public sealed class StatsTextTests
{
    [Theory]
    [InlineData("tr-TR", "İstatistik", "Kayıtlı şifre", "Şifresi olan imtihan", "Henüz şifre yok")]
    [InlineData("en-US", "Stats", "Saved codes", "Trials with codes", "No codes yet")]
    [InlineData("de-DE", "Statistik", "Gespeicherte Codes", "Trials mit Codes", "Noch keine Codes")]
    [InlineData("es-ES", "Estadísticas", "Códigos guardados", "Trials con códigos", "Aún no hay códigos")]
    [InlineData("fr-FR", "Statistiques", "Codes enregistrés", "Épreuves avec codes", "Pas encore de codes")]
    [InlineData("it-IT", "Statistiche", "Codici salvati", "Test con codici", "Ancora nessun codice")]
    [InlineData("pl-PL", "Statystyki", "Zapisane kody", "Próby z kodami", "Brak kodów")]
    [InlineData("ru-RU", "Статистика", "Сохранённые коды", "Испытания с кодами", "Кодов пока нет")]
    [InlineData("zh-CN", "统计", "已保存的密码", "有密码的试炼", "暂无密码")]
    [InlineData("ar-SA", "الإحصائيات", "الرموز المحفوظة", "تجارب لها رموز", "لا توجد رموز بعد")]
    public void StatsKeys_FollowLanguage(string id, string tab, string saved, string withCodes, string none)
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(id, TestLanguage.Load(id), TestLanguage.Load(Locales.English)));
            Assert.Equal(tab, WindowText.TabStats);
            Assert.Equal(saved, WindowText.StatsSavedCodes);
            Assert.Equal(withCodes, WindowText.StatsTrialsWithCodes);
            Assert.Equal(none, WindowText.StatsNoCodesYet);
        }
        finally { Strings.Use(previous); }
    }
}

// The contributors texts of İstatistik (Katkı verenler) and the maximize button's names; kept from the credits page's tests.
[Collection("Language")]
public sealed class ContributorsTextTests
{
    [Fact] public void Text_Contributors() => Assert.Equal("Katkı verenler", WindowText.CreditsContributors);
    [Fact] public void Text_CodeCount() => Assert.Equal("12 kod", WindowText.CreditsCodeCount(12));
    [Fact] public void Text_MaximizeAndRestore() => Assert.Equal(("Tam ekran", "Önceki boyut"), (WindowText.Maximize, WindowText.Restore));

    [Fact]
    public void Text_EnglishCountsAvoidPlurals()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(Locales.English, TestLanguage.Load(Locales.English), null));
            Assert.Equal("Codes: 1", WindowText.CreditsCodeCount(1));
            Assert.Equal(("Maximize", "Restore"), (WindowText.Maximize, WindowText.Restore));
        }
        finally
        {
            Strings.Use(previous);
        }
    }
}
