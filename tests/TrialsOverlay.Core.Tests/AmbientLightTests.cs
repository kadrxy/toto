namespace TrialsOverlay.Core.Tests;

public sealed class AmbientLightTests
{
    private static byte[] Field(int w, int h, Func<int, int, (byte R, byte G, byte B)> color)
    {
        var d = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var (r, g, b) = color(x, y);
                var i = (y * w + x) * 4;
                d[i] = b; d[i + 1] = g; d[i + 2] = r; d[i + 3] = 255;
            }
        return d;
    }

    private static byte B(byte[] o, int i) => o[i * 4];
    private static byte G(byte[] o, int i) => o[i * 4 + 1];
    private static byte R(byte[] o, int i) => o[i * 4 + 2];
    private static byte A(byte[] o, int i) => o[i * 4 + 3];

    [Fact] public void Make_Size() { var o = AmbientLight.Make(Field(544, 344, (_, _) => (90, 120, 200)), 544, 344);
        Assert.Equal((128, 80, 40960), (AmbientLight.Width, AmbientLight.Height, o.Length)); }

    [Theory, InlineData("white"), InlineData("noise")] public void Make_LuminanceCapHolds(string kind)
    {   var rng = new Random(7);
        var input = kind == "white" ? Field(64, 40, (_, _) => (255, 255, 255)) : Field(64, 40, (_, _) => ((byte)rng.Next(256), (byte)rng.Next(256), (byte)rng.Next(256)));
        var o = AmbientLight.Make(input, 64, 40);
        for (var i = 0; i < 128 * 80; i++) Assert.True(0.2126 * R(o, i) + 0.7152 * G(o, i) + 0.0722 * B(o, i) <= 0.6 * 255 + 1e-6); }

    [Fact] public void Make_BlackSideBarsChangeNothing()
    {   (byte, byte, byte) Row(int y) => ((byte)(40 + 4 * y), 100, (byte)(200 - 3 * y));
        var a = AmbientLight.Make(Field(1000, 40, (x, y) => x < 80 || x >= 920 ? ((byte)0, (byte)0, (byte)0) : Row(y)), 1000, 40);
        var b = AmbientLight.Make(Field(840, 40, (_, y) => Row(y)), 840, 40);
        for (var i = 0; i < a.Length; i++) Assert.InRange(a[i] - b[i], -2, 2); }

    [Fact] public void Make_RedFieldStaysRed() { var o = AmbientLight.Make(Field(64, 40, (_, _) => (200, 40, 40)), 64, 40);
        for (var i = 0; i < 128 * 80; i++) Assert.True(R(o, i) > G(o, i) && R(o, i) > B(o, i)); }

    [Fact] public void Make_AlphaMask() { var o = AmbientLight.Make(Field(64, 40, (_, _) => (90, 120, 200)), 64, 40);
        for (var x = 0; x < 128; x++) { Assert.Equal(255, A(o, x)); Assert.InRange(A(o, 79 * 128 + x), 114, 116);
            for (var y = 0; y < 79; y++) Assert.True(A(o, (y + 1) * 128 + x) <= A(o, y * 128 + x)); } }

    [Fact] public void Make_IsPremultiplied() { var o = AmbientLight.Make(Field(64, 40, (x, y) => ((byte)(x * 4), (byte)(y * 6), 200)), 64, 40);
        for (var i = 0; i < 128 * 80; i++) Assert.True(R(o, i) <= A(o, i) && G(o, i) <= A(o, i) && B(o, i) <= A(o, i)); }

    [Theory, InlineData(3, 3, 36), InlineData(4, 3, 48), InlineData(0, 0, 0), InlineData(10, 10, 100)]
    public void Make_TinyOrShortInputIsTransparent(int w, int h, int bytes)
    {   var o = AmbientLight.Make(new byte[bytes], w, h); Assert.Equal(40960, o.Length); Assert.All(o, b => Assert.Equal(0, b)); }

    // A picture as Make gives it (premultiplied) with every pixel opaque.
    private static byte[] Photo(Func<int, int, (byte R, byte G, byte B)> color) => Field(AmbientLight.Width, AmbientLight.Height, color);

    private static byte[] Noise(int start)
    {
        var bytes = new byte[AmbientLight.Width * AmbientLight.Height * 4];
        new Random(start).NextBytes(bytes);
        return bytes;
    }

    private static byte[] Mixed(byte[] from, byte[] to, double t)
    {
        var into = new byte[from.Length];
        AmbientLight.Mix(from, to, t, into);
        return into;
    }

    [Fact]
    public void Mix_at_the_ends_is_the_input()
    {
        var (from, to) = (Noise(1), Noise(2));
        Assert.Equal(from, Mixed(from, to, 0));
        Assert.Equal(to, Mixed(from, to, 1));
    }

    [Fact]
    public void Mix_halfway_is_the_mean()
    {
        var (from, to) = (Noise(1), Noise(2));
        var mixed = Mixed(from, to, 0.5);
        for (var i = 0; i < mixed.Length; i++) Assert.Equal((from[i] + to[i] + 1) / 2, mixed[i]);
    }

    [Fact]
    public void Compose_is_opaque()
    {
        var made = AmbientLight.Make(Field(64, 40, (_, _) => (90, 120, 200)), 64, 40);
        Assert.InRange(A(made, 79 * 128), 114, 116); // the photo's own lower rows fade out
        foreach (var picture in new[] { AmbientLight.Compose(made), AmbientLight.Compose(new byte[made.Length]), AmbientLight.ComposeGlow() })
        {
            Assert.Equal(40960, picture.Length);
            for (var i = 0; i < 128 * 80; i++) Assert.Equal(255, A(picture, i));
        }
    }

    [Fact]
    public void Compose_is_darkest_at_the_bottom_corners()
    {
        var o = AmbientLight.Compose(Photo((_, _) => (200, 200, 200)));
        var (left, right) = (R(o, 79 * 128), R(o, 79 * 128 + 127));
        Assert.Equal(left, right);
        for (var i = 0; i < 128 * 80; i++) Assert.True(R(o, i) >= left, $"pixel {i % 128}, {i / 128} is darker");
        // The shade is clear at (0.5, 0.2), 0x40 of 255 at 0.65 of its radius and on its way to 0xB3 past it.
        Assert.InRange(R(o, 16 * 128 + 64), 199, 200);
        var far = Math.Sqrt(Math.Pow(0.5 / 1.3, 2) + Math.Pow(1 - 0.2, 2));
        var shade = (0x40 + (0xB3 - 0x40) * (far - 0.65) / 0.35) / 255;
        Assert.Equal(200 * (1 - shade) + 6 * shade, left, 0.51);
    }

    [Fact]
    public void Compose_shows_the_photos_middle()
    {
        // The shell cuts 12 % of its size off every side of the photo: 0.12 / 1.24 of 128 columns, 12.4.
        var dark = AmbientLight.Compose(Photo((_, _) => (0, 0, 0)));
        Assert.Equal(dark, AmbientLight.Compose(Photo((x, _) => x == 4 ? ((byte)255, (byte)255, (byte)255) : ((byte)0, (byte)0, (byte)0))));
        var edge = AmbientLight.Compose(Photo((x, _) => x == 13 ? ((byte)255, (byte)255, (byte)255) : ((byte)0, (byte)0, (byte)0)));
        Assert.True(R(edge, 10 * 128 + 1) > 100, "column 13 is not at the left edge");
        var middle = AmbientLight.Compose(Photo((x, _) => x is 63 or 64 ? ((byte)255, (byte)255, (byte)255) : ((byte)0, (byte)0, (byte)0)));
        // The outermost columns stand on the shell's very edges: 0.12 / 1.24 of the photo's width in, half a column off its first centre.
        var ramp = AmbientLight.Compose(Photo((x, _) => ((byte)(2 * x), (byte)0, (byte)0)));
        var shade = (double)0x40 * (0.5 / 1.3) / 0.65 / 255;
        Assert.Equal(2 * (0.12 / 1.24 * 128 - 0.5) * (1 - shade) + 6 * shade, R(ramp, 16 * 128), 0.6);
        Assert.Equal(2 * (1.12 / 1.24 * 128 - 0.5) * (1 - shade) + 6 * shade, R(ramp, 16 * 128 + 127), 0.6);
        Assert.True(R(middle, 16 * 128 + 63) > 200 && R(middle, 16 * 128 + 64) > 200 && R(middle, 16 * 128 + 60) < 10, "the middle columns moved");
    }

    [Fact]
    public void Compose_scaled_linearly_keeps_a_crease_of_the_photo()
    {
        // A roof of 24 levels a pixel on the photo's column 66, which falls between two columns of the picture: 4.8 levels would be cut off it.
        double Roof(double x) => 250 - 12 * Math.Abs(x - 66);
        var o = AmbientLight.Compose(Photo((x, _) => ((byte)Math.Max(0, Roof(x)), (byte)0, (byte)0)));
        var worst = 0.0;
        for (var x = 55.0; x <= 75; x += 0.05)
        {
            var photo = Roof((0.5 + (x / 127 - 0.5) / 1.24) * 128 - 0.5);
            var shade = 0x40 * Math.Sqrt(Math.Pow((x / 127 - 0.5) / 1.3, 2) + Math.Pow(16 / 79.0 - 0.2, 2)) / 0.65 / 255;
            var left = (int)x;
            var scaled = R(o, 16 * 128 + left) * (1 - (x - left)) + R(o, 16 * 128 + left + 1) * (x - left);
            worst = Math.Max(worst, Math.Abs(scaled - (photo * (1 - shade) + 6 * shade)));
        }
        Assert.InRange(worst, 0, 3);
    }

    [Fact]
    public void Compose_lets_the_window_colour_through_the_photo()
    {
        var o = AmbientLight.Compose(new byte[AmbientLight.Width * AmbientLight.Height * 4]);
        for (var i = 0; i < 128 * 80; i++) Assert.Equal((6, 6, 7), (R(o, i), G(o, i), B(o, i)));
    }

    [Fact]
    public void The_glow_is_reddest_near_its_centre()
    {
        var o = AmbientLight.ComposeGlow();
        var reddest = Enumerable.Range(0, 128 * 80).MaxBy(i => R(o, i));
        Assert.InRange(reddest % 128, 0.3 * 128 - 4, 0.3 * 128 + 4);
        Assert.InRange(reddest / 128, 0.35 * 80 - 4, 0.35 * 80 + 4);
        Assert.InRange(R(o, reddest), 0x3D - 6, 0x3D);
        Assert.True(R(o, reddest) > 4 * G(o, reddest));
        // Past its radius nothing of it is left: the window colour.
        Assert.Equal((6, 6, 7), (R(o, 79 * 128 + 127), G(o, 79 * 128 + 127), B(o, 79 * 128 + 127)));
    }
}
