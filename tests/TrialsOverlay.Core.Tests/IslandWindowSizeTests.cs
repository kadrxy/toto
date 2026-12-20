namespace TrialsOverlay.Core.Tests;

// The island's window is its pill's extent. A window turns its DIP size into whole pixels; one that lands below the pill's width
// squeezes the pill, and the title (the one text that trims) then ends in an ellipsis with room to spare.
public class IslandWindowSizeTests
{
    [Theory]
    [InlineData(575.77, 1.5)]
    [InlineData(575.77, 1.25)]
    [InlineData(363.2, 1.0)]
    [InlineData(852.99, 1.5)]
    [InlineData(100.0, 1.75)]
    public void WindowSize_IsWholePixelsAndNeverBelowTheExtent(double dip, double scale)
    {
        var size = IslandFit.WindowSize(dip, scale);
        var pixels = size * scale;
        Assert.True(size >= dip + 1 / scale - 1e-9, size + " is under " + dip + " plus a pixel");
        Assert.True(Math.Abs(pixels - Math.Round(pixels)) < 1e-9, pixels + " is not whole pixels");
        Assert.True(Math.Floor(pixels) / scale >= dip, "a window that rounds down would squeeze the pill");
    }

    [Fact] public void WindowSize_UnknownScaleIsPlainDips() => Assert.Equal(102.0, IslandFit.WindowSize(100.2, 0));
}
