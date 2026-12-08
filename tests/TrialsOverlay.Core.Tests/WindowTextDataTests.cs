using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class WindowTextDataTests
{
    [Fact] public void Text_ConfirmDelete() => Assert.Equal("Solve The Murder (#978) kaydı silinsin mi? Topluluğa gönderdiysen oradan da kaldırılır.", WindowText.ConfirmDelete("Solve The Murder", "#978"));

    [Fact]
    public void Text_Imported()
    {
        Assert.Equal("3 kayıt eklendi, 0 kayıt zaten vardı.", WindowText.Imported(3, 0, 0, 0));
        Assert.Equal("1 kayıt eklendi, 2 kayıt zaten vardı. 4 kayıtta şifre farklıydı, seninki korundu.", WindowText.Imported(1, 2, 4, 0));
        Assert.Equal("0 kayıt eklendi, 0 kayıt zaten vardı. 5 kayıt geçersizdi.", WindowText.Imported(0, 0, 0, 5));
        Assert.Equal("2 kayıt eklendi, 1 kayıt zaten vardı. 1 kayıtta şifre farklıydı, seninki korundu. 3 kayıt geçersizdi.", WindowText.Imported(2, 1, 1, 3));
    }

    [Fact] public void Text_Exported() => Assert.Equal("5 kayıt dışa aktarıldı.", WindowText.Exported(5));
    [Fact] public void Text_ExportFailed() => Assert.Equal("Dışa aktarılamadı: disk dolu", WindowText.ExportFailed("disk dolu"));
    [Fact] public void Text_ImportReadFailed() => Assert.Equal("İçe aktarılamadı: erişim reddedildi", WindowText.ImportReadFailed("erişim reddedildi"));
    [Fact] public void Text_EntryDate() => Assert.Equal("6.12.2026 14:32", WindowText.EntryDate(new DateTimeOffset(2026, 12, 6, 14, 32, 5, TimeSpan.FromHours(3))));
    [Fact] public void WindowText_DataLockedIsExact() =>
        Assert.Equal("Kayıt dosyası okunamadı; değişiklikler kaydedilmiyor. Uygulamayı yeniden başlat.", WindowText.DataLocked);
    [Fact] public void Text_BrokenFile() => Assert.Equal("Kayıt dosyası okunamadı; yedeği answers.broken-20261206-143205.json adıyla saklandı.", WindowText.BrokenFile("answers.broken-20261206-143205.json"));

    [Fact]
    public void Text_Constants()
    {
        Assert.Equal("İmtihan", WindowText.ColTrial);
        Assert.Equal("Seed", WindowText.ColSeed);
        Assert.Equal("Şifre", WindowText.ColCode);
        Assert.Equal("Tarih", WindowText.ColDate);
        Assert.Equal("Dışa aktar", WindowText.Export);
        Assert.Equal("İçe aktar", WindowText.Import);
        Assert.Equal("Tümünü sil", WindowText.DeleteAll);
        Assert.Equal("Sil", WindowText.DeleteOne);
        Assert.Equal("Henüz kayıt yok", WindowText.Empty);
        Assert.Equal("Tüm kayıtların silinsin mi? Topluluğa gönderdiklerin de kaldırılır. Bu geri alınamaz.", WindowText.ConfirmDeleteAll);
        Assert.Equal("İçe aktarılamadı: dosya geçerli bir Trials Overlay dosyası değil.", WindowText.ImportFailed);
    }
}

/// <summary>
/// Texts the Veriler page hands to the file dialogs and the import result line, under a swapped table. A locale value the
/// dialog would reject (a filter's setter throws, which would close the app) falls back to the compiled English value.
/// </summary>
[Collection("Language")]
public class WindowTextDataLanguageTests
{
    static T With<T>(Dictionary<string, string> app, Func<T> read)
    {
        var previous = Strings.Current;
        try
        {
            var selected = new LocaleData("Test", [], app, new Dictionary<string, string>(), new Dictionary<string, string>());
            Strings.Use(StringTable.Build(Locales.Turkish, selected, null));
            return read();
        }
        finally { Strings.Use(previous); }
    }

    static string Filter(string value) => With(new() { ["FileFilter"] = value }, () => WindowText.FileFilter);
    static string FileName(string value) => With(new() { ["ExportFileName"] = value }, () => WindowText.ExportFileName);

    [Theory]
    [InlineData("Kayıtlar (*.json)|*.json")]
    [InlineData("Trials Overlay 记录 (*.json)|*.json")]
    public void FileFilter_ValidValueIsUsed(string value) => Assert.Equal(value, Filter(value));

    [Theory]
    [InlineData("Kayıtlar (*.json)")]           // no '|': the dialog's Filter setter throws
    [InlineData("Kayıtlar|*.json|Hepsi|*.*")]   // more than one '|'
    [InlineData("Kayıtlar|*.json|")]
    [InlineData("|*.json")]                     // blank description
    [InlineData(" \t |*.json")]
    [InlineData("Kayıtlar|*.txt")]              // not the json pattern
    [InlineData("Kayıtlar|*.json;*.txt")]
    [InlineData("Kayıtlar| *.json")]
    [InlineData("Kayıtlar|")]
    public void FileFilter_InvalidValue_FallsBackToCompiledEnglish(string value)
    {
        Assert.Equal("Trials Overlay codes (*.json)|*.json", EnglishText.All["FileFilter"]);
        Assert.Equal(EnglishText.All["FileFilter"], Filter(value));
    }

    [Theory]
    [InlineData("trials-overlay-kayitlar.json")]
    [InlineData("记录.json")]
    public void ExportFileName_ValidValueIsUsed(string value) => Assert.Equal(value, FileName(value));

    [Theory]
    [InlineData("trials-overlay-kayitlar.txt")]   // not a .json name
    [InlineData("trials-overlay-kayitlar")]
    [InlineData(".json")]                         // nothing before the extension
    [InlineData("  .json")]
    [InlineData("kayitlar/eski.json")]            // a path, not a name
    public void ExportFileName_InvalidValue_FallsBackToCompiledEnglish(string value)
    {
        Assert.Equal("trials-overlay-codes.json", EnglishText.All["ExportFileName"]);
        Assert.Equal(EnglishText.All["ExportFileName"], FileName(value));
    }

    [Fact]
    public void ExportFileName_AnyInvalidFileNameCharacter_FallsBackToCompiledEnglish()
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            Assert.Equal(EnglishText.All["ExportFileName"], FileName("kayit" + c + "lar.json"));
    }

    // Chinese ends a sentence with 。 and puts no space after it; the other languages join with one space.
    [Fact]
    public void Imported_Chinese_JoinsSentencesWithoutASpace()
    {
        var zh = TestLanguage.Load("zh-CN");
        Assert.NotNull(zh);
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build("zh-CN", zh, TestLanguage.Load(Locales.English)));
            Assert.Equal("已添加 3 条，0 条已存在。", WindowText.Imported(3, 0, 0, 0));
            Assert.Equal("已添加 1 条，2 条已存在。4 条记录的密码不同，已保留你的记录。", WindowText.Imported(1, 2, 4, 0));
            Assert.Equal("已添加 0 条，0 条已存在。5 条记录无效，已跳过。", WindowText.Imported(0, 0, 0, 5));
            Assert.Equal("已添加 2 条，1 条已存在。1 条记录的密码不同，已保留你的记录。3 条记录无效，已跳过。", WindowText.Imported(2, 1, 1, 3));
        }
        finally { Strings.Use(previous); }
    }

    // The rule reads each sentence's own end: after 。 no space, after any other end one space.
    [Fact]
    public void Imported_SpaceDependsOnHowThePreviousSentenceEnds() =>
        Assert.Equal("1 eklendi, 2 vardı。4 farklı. 3 geçersiz。",
            With(new()
            {
                ["Imported"] = "{added} eklendi, {same} vardı。",
                ["ImportedDiffering"] = "{differing} farklı.",
                ["ImportedInvalid"] = "{invalid} geçersiz。",
            }, () => WindowText.Imported(1, 2, 4, 3)));
}
