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
        Assert.Equal("İMTİHAN DOSYASI", WindowText.FileHeader);
    }

    [Fact]
    public void Text_LastTrial()
    {
        Assert.Equal("Son imtihan", WindowText.LastTrialLabel);
        Assert.Equal("Son imtihanı gör", WindowText.ShowLastTrial);
        Assert.Equal("Geri", WindowText.Back);
    }
}
