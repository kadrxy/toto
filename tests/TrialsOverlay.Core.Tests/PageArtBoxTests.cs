namespace TrialsOverlay.Core.Tests;

// The page art's box (the live feedback of 2026-12-24, ruling L21): the art reaches both sides of the page area in every window.
// Up to the width the art has at 720 high (1280 for the 1920 x 1080 art) it is drawn as at 1120 (720 high, centred, cut at its
// sides); wider it is the page area's width and keeps its aspect, so it grows down with it.
public class PageArtBoxTests
{
    const int ArtWidth = 1920, ArtHeight = 1080;

    // The normal window's page area (1120) and the width the art has at 720 high (1280) give today's 1280 x 720 picture, its height
    // exactly 720 (the normal window keeps its pixels).
    [Theory]
    [InlineData(1120)]
    [InlineData(1200)]
    [InlineData(1280)]
    public void UpToItsWidthAt720_IsTodaysPicture(double pageWidth)
    {
        var box = ShellFrame.ArtBoxFor(pageWidth, ArtWidth, ArtHeight);
        Assert.Equal(1280, box.Width);
        Assert.Equal(720, box.Height);
    }

    // The owner's screen at 75 % (2560 x 1440 at 150 %: a 2211.56 design px page area): the art is as wide as the page area and
    // keeps its aspect.
    [Fact]
    public void OwnersScreenAt75_IsThePageAreaWide()
    {
        var box = ShellFrame.ArtBoxFor(2211.56, ArtWidth, ArtHeight);
        Assert.Equal(2211.56, box.Width, 9);
        Assert.Equal(1244.0, box.Height, 2);
    }

    // Never narrower than the page area; wider than 1280 it is exactly the page area's width at the art's aspect.
    [Theory]
    [InlineData(1281)]
    [InlineData(1282.6)]
    [InlineData(1642.67)]
    [InlineData(1706.2)]
    [InlineData(3349.33)]
    public void WiderThan1280_FollowsThePageAreaAndKeepsTheAspect(double pageWidth)
    {
        var box = ShellFrame.ArtBoxFor(pageWidth, ArtWidth, ArtHeight);
        Assert.Equal(pageWidth, box.Width, 9);
        Assert.Equal(pageWidth * ArtHeight / ArtWidth, box.Height, 9);
    }

    [Theory]
    [InlineData(1120)]
    [InlineData(1279.5)]
    [InlineData(1500)]
    [InlineData(2211.56)]
    [InlineData(5000)]
    public void NeverNarrowerThanThePageArea_NorShorterThan720(double pageWidth)
    {
        var box = ShellFrame.ArtBoxFor(pageWidth, ArtWidth, ArtHeight);
        Assert.True(box.Width >= pageWidth);
        Assert.True(box.Height >= 720);
    }

    // It grows with the page area, never shrinks.
    [Fact]
    public void GrowsWithThePageArea()
    {
        var last = ShellFrame.ArtBoxFor(1120, ArtWidth, ArtHeight);
        for (var width = 1130.0; width <= 4000; width += 10)
        {
            var box = ShellFrame.ArtBoxFor(width, ArtWidth, ArtHeight);
            Assert.True(box.Width >= last.Width && box.Height >= last.Height, $"at {width}");
            last = box;
        }
    }

    // A bitmap of no usable size (none decoded) gives today's box: the page area wide, 720 high.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1080)]
    [InlineData(1920, 0)]
    [InlineData(-1920, 1080)]
    [InlineData(1920, -1080)]
    public void NoUsableBitmap_IsTodaysBox(int pixelWidth, int pixelHeight)
    {
        Assert.Equal(new ArtBox(1120, 720), ShellFrame.ArtBoxFor(1120, pixelWidth, pixelHeight));
        Assert.Equal(new ArtBox(2211.56, 720), ShellFrame.ArtBoxFor(2211.56, pixelWidth, pixelHeight));
    }

    // A page narrower than 1120, or of no usable width, counts as 1120 (a page area is never narrower).
    [Theory]
    [InlineData(800)]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void NarrowOrUnusablePage_CountsAs1120(double pageWidth)
    {
        Assert.Equal(new ArtBox(1280, 720), ShellFrame.ArtBoxFor(pageWidth, ArtWidth, ArtHeight));
        Assert.Equal(new ArtBox(1120, 720), ShellFrame.ArtBoxFor(pageWidth, 0, 0));
    }

    // Art of another aspect: its width at 720 high is where it starts to grow; art narrower than the page at 720 high is as wide as
    // the page from the start.
    [Fact]
    public void OtherAspects()
    {
        var wide = ShellFrame.ArtBoxFor(1120, 2560, 1080);
        Assert.Equal(720.0 * 2560 / 1080, wide.Width, 9);
        Assert.Equal(720, wide.Height);
        var tall = ShellFrame.ArtBoxFor(1120, 1080, 1920);
        Assert.Equal(1120, tall.Width, 9);
        Assert.Equal(1120.0 * 1920 / 1080, tall.Height, 9);
    }
}
