using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class MiniatureFitTests
{
    // The owner's display: 2560 x 1440 at 150 % (the game area, 16:9) and its 1706.67 x 912 work area maximized at 75 %.
    static readonly (double Width, double Height) Owner = (2560 / 1.5, 1440 / 1.5);
    static readonly (double Width, double Height) Owner75 = (1706.67 / 0.75 - 64, 912 / 0.75 - 36);

    // Today's rule: the game area's aspect inside 620 x 428.
    static double Today(double width, double height) => Math.Min(620 / width, 428 / height);

    [Fact]
    public void Box_DesignPageArea_IsTodays() => Assert.Equal((620.0, 428.0), MiniatureFit.Box(1120, 684));

    [Fact]
    public void Box_WiderAndTaller_GrowsByTheDifference()
    {
        var (width, height) = MiniatureFit.Box(Owner75.Width, Owner75.Height);
        Assert.Equal(620 + Owner75.Width - 1120, width, 1e-9);
        Assert.Equal(428 + Owner75.Height - 684, height, 1e-9);
    }

    [Fact]
    public void Box_WiderOnly_GrowsInWidthOnly() => Assert.Equal((782.5, 428.0), MiniatureFit.Box(1282.5, 684));

    [Fact]
    public void Box_TallerOnly_GrowsInHeightOnly() => Assert.Equal((620.0, 1760.0), MiniatureFit.Box(1120, 2016));

    [Theory]
    [InlineData(1000, 600)]
    [InlineData(1119.5, 683.5)]
    [InlineData(1120, 640)]
    [InlineData(900, 684)]
    public void Box_SmallerPageArea_NeverBelowTodays(double width, double height) =>
        Assert.Equal((620.0, 428.0), MiniatureFit.Box(width, height));

    [Fact]
    public void Box_SmallerInOneDirection_StillGrowsInTheOther() => Assert.Equal((620.0, 644.0), MiniatureFit.Box(1000, 900));

    [Theory]
    [InlineData(double.NaN, 684)]
    [InlineData(double.PositiveInfinity, 684)]
    [InlineData(0, 684)]
    [InlineData(-5, 684)]
    [InlineData(1120, double.NaN)]
    [InlineData(1120, double.PositiveInfinity)]
    [InlineData(1120, 0)]
    [InlineData(1120, -1)]
    public void Box_UnusablePageSide_IsTodaysOnThatSide(double width, double height) =>
        Assert.Equal((620.0, 428.0), MiniatureFit.Box(width, height));

    // In a page area of the design size every aspect is today's size: 16:9, 21:9, 16:10, 4:3, 5:4 and portrait.
    [Theory]
    [InlineData(2560 / 1.5, 1440 / 1.5)]
    [InlineData(1920, 1080)]
    [InlineData(3440, 1440)]
    [InlineData(1920, 1200)]
    [InlineData(1024, 768)]
    [InlineData(1280, 1024)]
    [InlineData(1080 / 1.25, 1920 / 1.25)]
    public void Scale_DesignPageArea_IsTodays(double width, double height) =>
        Assert.Equal(Today(width, height), MiniatureFit.Scale(1120, 684, width, height));

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(3440, 1440)]
    [InlineData(1024, 768)]
    [InlineData(1080, 1920)]
    public void Scale_SmallerPageArea_IsTodays(double width, double height) =>
        Assert.Equal(Today(width, height), MiniatureFit.Scale(1000, 600, width, height));

    // 75 % on the owner's display: the box is 1711.6 x 924, so a 16:9 area is held by the height (1642.7 x 924).
    [Fact]
    public void Scale_Owner75_16x9_FillsTheBoxHeight()
    {
        var scale = MiniatureFit.Scale(Owner75.Width, Owner75.Height, Owner.Width, Owner.Height);
        Assert.Equal((428 + Owner75.Height - 684) / Owner.Height, scale, 1e-12);
        Assert.True(Owner.Width * scale > 1600 && Owner.Width * scale <= 620 + Owner75.Width - 1120 + 1e-9);
    }

    // A wide page area (Otomatik maximized, about 1282.6 x 684): the box only widens, so a 16:9 area grows to the box's 428 height.
    [Fact]
    public void Scale_WideRoom_16x9_GrowsToTheBoxHeight()
    {
        var scale = MiniatureFit.Scale(1282.6, 684, Owner.Width, Owner.Height);
        Assert.Equal(428 / Owner.Height, scale, 1e-12);
        Assert.True(Owner.Width * scale > 620);
    }

    // The same wide page area holds an ultra-wide area by its width.
    [Fact]
    public void Scale_WideRoom_21x9_IsHeldByTheWidth() => Assert.Equal(782.6 / 3440, MiniatureFit.Scale(1282.6, 684, 3440, 1440), 1e-12);

    // A tall page area (a portrait monitor maximized, 1120 x 2016): a 16:9 area stays 620 wide, a portrait one grows to the full width.
    [Fact]
    public void Scale_TallRoom_16x9_StaysTodays() => Assert.Equal(620 / 1920.0, MiniatureFit.Scale(1120, 2016, 1920, 1080), 1e-12);

    [Fact]
    public void Scale_TallRoom_Portrait_IsHeldByTheWidth() => Assert.Equal(620 / 864.0, MiniatureFit.Scale(1120, 2016, 864, 1536), 1e-12);

    [Fact]
    public void Scale_TallRoom_5x4_IsHeldByTheWidth() => Assert.Equal(620 / 1280.0, MiniatureFit.Scale(1120, 1300, 1280, 1024), 1e-12);

    // A 4:3 area in a page area 100 px wider and taller than the design: the box is 720 x 528, the height holds it (704 x 528).
    [Fact]
    public void Scale_LargerRoom_4x3_KeepsTheAspectInsideTheBox()
    {
        var scale = MiniatureFit.Scale(1220, 784, 1024, 768);
        Assert.Equal(528 / 768.0, scale, 1e-12);
        Assert.True(1024 * scale <= 720 + 1e-9 && 768 * scale <= 528 + 1e-9);
    }

    // A larger page area never gives a smaller miniature.
    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(3440, 1440)]
    [InlineData(1280, 1024)]
    [InlineData(1080, 1920)]
    public void Scale_GrowsWithThePageArea(double width, double height)
    {
        var previous = 0.0;
        foreach (var (pageWidth, pageHeight) in new[] { (900.0, 600.0), (1120.0, 684.0), (1283.0, 684.0), (1642.7, 876.0), (2211.6, 1180.0), (3349.3, 1788.0) })
        {
            var scale = MiniatureFit.Scale(pageWidth, pageHeight, width, height);
            Assert.True(scale >= previous, pageWidth + " x " + pageHeight + " gives " + scale + ", less than " + previous);
            previous = scale;
        }
    }

    // The card under it takes its height first: what is left holds the miniature, down to 240; a room larger than the box changes nothing.
    [Theory]
    [InlineData(900, 428)]
    [InlineData(double.PositiveInfinity, 428)]
    [InlineData(double.NaN, 428)]
    [InlineData(400, 400)]
    [InlineData(100, 240)]
    [InlineData(-5, 240)]
    public void Scale_IsHeldByTheRoomAboveTheCard(double room, double height) =>
        Assert.Equal(height / 1024, MiniatureFit.Scale(1120, 684, 1024, 1024, room), 1e-12);

    [Theory]
    [InlineData(double.NaN, 1080)]
    [InlineData(1920, 0)]
    [InlineData(-1920, 1080)]
    [InlineData(double.PositiveInfinity, 1080)]
    public void Scale_UnusableArea_IsA1920x1080Screens(double width, double height) =>
        Assert.Equal(Today(1920, 1080), MiniatureFit.Scale(1120, 684, width, height));
}
