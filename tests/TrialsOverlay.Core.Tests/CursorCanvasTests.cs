namespace TrialsOverlay.Core.Tests;

public class CursorCanvasTests
{
    // An icon's hotspot is its centre: the fingertip must land there, and the hand must fit the canvas.
    [Theory, InlineData(1.0), InlineData(1.25), InlineData(1.5), InlineData(2.0), InlineData(3.0)]
    public void Canvas_TipAtCentre(double scale)
    {
        var c = CursorCanvas.For(scale);
        Assert.Equal(2 * c.HandSize, c.Size);
        Assert.InRange(c.HandLeft + CursorCanvas.TipX * c.HandSize, c.Size / 2.0 - 0.5, c.Size / 2.0 + 0.5);
        Assert.InRange(c.HandTop + CursorCanvas.TipY * c.HandSize, c.Size / 2.0 - 0.5, c.Size / 2.0 + 0.5);
        Assert.True(c.HandLeft >= 0 && c.HandTop >= 0 && c.HandLeft + c.HandSize <= c.Size && c.HandTop + c.HandSize <= c.Size);
    }

    [Fact] public void Canvas_HandSizeFollowsDpi()
    {
        Assert.Equal(32, CursorCanvas.For(1).HandSize);
        Assert.Equal(48, CursorCanvas.For(1.5).HandSize);
        Assert.Equal(16, CursorCanvas.For(0.25).HandSize);
        Assert.Equal(127, CursorCanvas.For(10).HandSize);
    }

    [Fact] public void Canvas_FitsIcoLimit() => Assert.Equal(254, IcoContainer.Wrap(new byte[8], CursorCanvas.For(10).Size)[6]);
}
