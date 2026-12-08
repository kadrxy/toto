using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class WindowTextDesignTests
{
    [Fact]
    public void Text_DesignNames()
    {
        Assert.Equal("Plaka", WindowText.DesignName(DesignId.Design5));
        Assert.Equal("Afiş", WindowText.DesignName(DesignId.Design6));
        Assert.Equal("Dosya", WindowText.DesignName(DesignId.Design7));
        Assert.Equal("Plaka", WindowText.DesignName((DesignId)99));
    }

    [Fact]
    public void Text_DesignStrings()
    {
        Assert.Equal("Tasarım", WindowText.SectionDesign);
        Assert.Equal("Tasarım: Afiş", WindowText.DesignCardName("Afiş"));
        Assert.Equal("Seed #978 için tablonda var", WindowText.PosterKnown("#978"));
        Assert.Equal("Seed 12345 için henüz kayıt yok", WindowText.PosterEntry("12345"));
        Assert.Equal("Bu imtihan için notların", WindowText.PosterNotes);
        Assert.Equal("İMTİHAN DOSYASI", WindowText.FileHeader);
        Assert.Equal("SEED No. 978", WindowText.FileSeedNo("978"));
    }

    [Fact]
    public void Text_LastTrial()
    {
        Assert.Equal("Son imtihan", WindowText.LastTrialLabel);
        Assert.Equal("Solve The Murder · Seed #296", WindowText.LastTrialSummary("Solve The Murder", "#296"));
        Assert.Equal("Şifre: 266", WindowText.LastTrialCode("266"));
        Assert.Equal("Şifre kayıtlı değil", WindowText.LastTrialNoCode);
        Assert.Equal("Paylaşılacak bilgi yok", WindowText.LastTrialNothingToShare);
        Assert.Equal("Son imtihanı gör", WindowText.ShowLastTrial);
        Assert.Equal("Geri", WindowText.Back);
    }
}
