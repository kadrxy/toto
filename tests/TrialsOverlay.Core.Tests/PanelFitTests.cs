using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class PanelFitTests
{
    static readonly (double Width, double Height) Area1440P150 = (2560 / 1.5, 1440 / 1.5);

    [Fact]
    public void Scale_Fits_IsChosen() => Assert.Equal(1.5, PanelFit.Scale((304, 166), Area1440P150, 1.5));

    [Fact]
    public void Scale_1440p150_ColumnsOfEightAt150_Shrinks()
    {
        var scale = PanelFit.Scale((90, 696), Area1440P150, 1.5);
        Assert.Equal(928.0 / 696, scale, 1e-12);
        Assert.True(696 * scale <= 960 - 28);
    }

    [Fact]
    public void Scale_SixteenRowsOfOne_At100_Shrinks() =>
        Assert.Equal(928.0 / 1590, PanelFit.Scale((90, 1590), Area1440P150, 1.0), 1e-12);

    [Fact]
    public void Scale_WidthBinds() => Assert.Equal(768.0 / 664, PanelFit.Scale((664, 166), (800, 600), 1.5), 1e-12);

    [Fact]
    public void Scale_NeverAboveChosen() => Assert.Equal(0.5, PanelFit.Scale((10, 10), (1000, 1000), 0.5));

    [Fact]
    public void Scale_TinyArea_IsLeast() => Assert.Equal(0.05, PanelFit.Scale((664, 166), (30, 30), 1));

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Scale_BadChosen_IsOne(double chosen) => Assert.Equal(1, PanelFit.Scale((10, 10), (1000, 1000), chosen));

    [Fact]
    public void Scale_BadExtentOrArea_IsChosen()
    {
        Assert.Equal(1.25, PanelFit.Scale((0, 0), (1000, 1000), 1.25));
        Assert.Equal(1.25, PanelFit.Scale((double.NaN, 10), (1000, 1000), 1.25));
        Assert.Equal(1.25, PanelFit.Scale((10, 10), (0, 960), 1.25));
    }
}
