namespace TrialsOverlay.Core.Tests;

// The card shadows held as pictures (SoftShadow, VeilImage): ShadowBlur computes what WPF's own BlurEffect and DropShadowEffect compute in
// software. The golden figures were read from WPF 8 on a Border under those effects; --memory shadows compares whole pictures.
public class SoftShadowTests
{
    [Theory]
    [InlineData(14, 1, 14)]
    [InlineData(14, 1.25, 17)]
    [InlineData(14, 1.5, 21)]
    [InlineData(14, 2, 28)]
    [InlineData(14.9, 1, 14)]
    [InlineData(80, 2, ShadowBlur.MaxRadius)]
    [InlineData(0, 1, 0)]
    [InlineData(-3, 1, 0)]
    [InlineData(14, 0, 0)]
    public void DeviceRadius_IsWholeBeforeAndAfterTheScale(double radius, double scale, int pixels) =>
        Assert.Equal(pixels, ShadowBlur.DeviceRadius(radius, scale));

    [Theory]
    [InlineData(10, 1, 10)]
    [InlineData(4, 1.5, 6)]
    [InlineData(10, 1.25, 12)]
    [InlineData(0, 2, 0)]
    public void DeviceOffset_IsCutToAWholePixel(double depth, double scale, int pixels) =>
        Assert.Equal(pixels, ShadowBlur.DeviceOffset(depth, scale));

    // 0.7 and 0.8 of 255 are 178 and 204: WPF's own division leaves less.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.7, 176)]
    [InlineData(0.8, 202)]
    public void DropAlpha_IsWpfs(double opacity, int alpha) => Assert.Equal(alpha, ShadowBlur.DropAlpha(opacity));

    [Theory]
    [InlineData(1)]
    [InlineData(14)]
    [InlineData(28)]
    [InlineData(100)]
    public void Weights_AddUpToOneAndAreSymmetric(int radius)
    {
        var weights = ShadowBlur.Weights(radius);
        Assert.Equal(2 * radius + 1, weights.Length);
        Assert.Equal(1, weights.Sum(w => (double)w), 4);
        Assert.Equal(weights, weights.Reverse());
        Assert.Equal(weights.Max(), weights[radius]);
    }

    // Down the middle of a wide box of #66 alpha with a blur of 14, from 14 px outside its edge inwards.
    [Fact]
    public void Blur_ProfileAtTheEdgeIsWpfs()
    {
        int[] wpf = { 0, 0, 1, 1, 2, 3, 5, 8, 12, 17, 23, 30, 38, 47, 55, 64, 72, 79, 85, 90, 94, 97, 99, 100, 101, 101, 102, 102 };
        const int Side = 80, Pad = 14, Stride = Side + 2 * Pad;
        var mask = ShadowBlur.Blur(ShadowBlur.Box(Side, Side, Pad, 8), Stride, Stride, 14);
        var pixels = ShadowBlur.Tint(mask, 0x66, 0, 0, 0);
        for (var row = 0; row < wpf.Length; row++) Assert.InRange(pixels[(row * Stride + Stride / 2) * 4 + 3], wpf[row] - 1, wpf[row] + 1);
    }

    // What lets a card share one picture: past the blur's reach and the corner, a row along the edge and the middle are of one value.
    [Fact]
    public void Blur_IsEvenBetweenTheCorners()
    {
        const int Width = 120, Height = 90, Reach = 14, Corner = 8, Side = Reach + Corner;
        const int Stride = Width + 2 * Reach;
        var mask = ShadowBlur.Blur(ShadowBlur.Box(Width, Height, Reach, Corner), Stride, Height + 2 * Reach, Reach);
        for (var row = 0; row < Height + 2 * Reach; row++)
            for (var x = Reach + Side; x < Reach + Width - Side; x++)
                Assert.Equal(mask[row * Stride + Reach + Side], mask[row * Stride + x]);
        Assert.Equal(255, mask[(Reach + Height / 2) * Stride + Reach + Width / 2]);
    }

    [Fact]
    public void Blur_OfNoRadiusChangesNothing()
    {
        var mask = ShadowBlur.Box(20, 10, 3, 4);
        var same = ShadowBlur.Blur(mask, 26, 16, 0);
        Assert.Equal(mask, same);
        Assert.NotSame(mask, same);
    }

    [Fact]
    public void Box_IsSolidInsideEmptyAroundAndCutAtItsCorners()
    {
        var mask = ShadowBlur.Box(20, 10, 3, 4);
        Assert.Equal(26 * 16, mask.Length);
        Assert.Equal(255, mask[8 * 26 + 13]);
        Assert.Equal(255, mask[3 * 26 + 13]);
        Assert.Equal(0, mask[2 * 26 + 13]);
        Assert.InRange(mask[3 * 26 + 3], 0, 40);
        Assert.Equal(mask, mask.Reverse());
    }

    [Fact]
    public void Box_WithARimIsItsEdgeAlone()
    {
        var mask = ShadowBlur.Box(40, 30, 2, 10, 2);
        const int Stride = 44, Middle = 17;
        Assert.Equal(new byte[] { 0, 0, 255, 255, 0, 0 }, mask[(Middle * Stride)..(Middle * Stride + 6)]);
        Assert.Equal(0, mask[Middle * Stride + 22]);
    }

    [Fact]
    public void Tint_IsPremultipliedBgra() =>
        Assert.Equal(new byte[] { 0, 0, 0, 0, 10, 20, 40, 51, 20, 40, 80, 102 },
            ShadowBlur.Tint(new byte[] { 0, 128, 255 }, 102, 200, 100, 50));
}
