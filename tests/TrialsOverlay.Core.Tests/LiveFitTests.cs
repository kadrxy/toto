namespace TrialsOverlay.Core.Tests;

// Final review M3 / review S2d-r2 I1: the live page's layout scales down, uniformly and never up, when the room left under
// the bars is smaller than the layout; when it fits it stays as drawn (scale exactly 1).
public class LiveFitTests
{
    [Theory]
    [InlineData(1120, 684)]
    [InlineData(1120, 900)]
    [InlineData(1920, 1080)]
    [InlineData(1119.8, 683.8)]
    public void Fits_IsExactlyOne(double width, double height) => Assert.Equal(1.0, LiveFit.Scale(width, height, 1120, 684));

    [Fact] public void ShorterRoom_ScalesByHeight() => Assert.Equal(630 / 684.0, LiveFit.Scale(1120, 630, 1120, 684), 10);

    [Fact] public void NarrowerRoom_ScalesByWidth() => Assert.Equal(1000 / 1120.0, LiveFit.Scale(1000, 684, 1120, 684), 10);

    [Fact] public void BothSmaller_TakesTheSmallerRatio() => Assert.Equal(600 / 684.0, LiveFit.Scale(1000, 600, 1120, 684), 10);

    // A side with no usable size is left out; the other side still decides.
    [Theory]
    [InlineData(double.PositiveInfinity, double.PositiveInfinity)]
    [InlineData(double.NaN, 684)]
    [InlineData(0, 684)]
    [InlineData(1120, 0)]
    [InlineData(-5, 684)]
    [InlineData(0, 0)]
    public void NoUsableRoom_IsOne(double width, double height) => Assert.Equal(1.0, LiveFit.Scale(width, height, 1120, 684));

    [Fact] public void OneSideInfinite_ScalesByTheOther() => Assert.Equal(630 / 684.0, LiveFit.Scale(double.PositiveInfinity, 630, 1120, 684), 10);
}
