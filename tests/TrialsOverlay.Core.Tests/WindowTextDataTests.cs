using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class WindowTextDataTests
{
    [Fact] public void Text_ConfirmDelete() => Assert.Equal("Solve The Murder (#978) kaydı silinsin mi? Topluluğa gönderdiysen oradan da kaldırılır.", WindowText.ConfirmDelete("Solve The Murder", "#978"));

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
        Assert.Equal("İçe aktar", WindowText.Import);
        Assert.Equal("Herkesin kayıt biçimi farklı; kodlarını içe aktarmak için Kadrxy ile iletişime geç.", WindowText.ImportContact);
        Assert.Equal("Kadrxy'ye yaz", WindowText.ContactOwner);
        Assert.Equal("Bağlantı açılamadı.", WindowText.ContactFailed);
        Assert.Equal("Tümünü sil", WindowText.DeleteAll);
        Assert.Equal("Sil", WindowText.DeleteOne);
        Assert.Equal("Henüz kayıt yok", WindowText.Empty);
        Assert.Equal("Tüm kayıtların silinsin mi? Topluluğa gönderdiklerin de kaldırılır. Bu geri alınamaz.", WindowText.ConfirmDeleteAll);
    }
}
