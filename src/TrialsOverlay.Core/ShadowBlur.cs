namespace TrialsOverlay.Core;

/// <summary>
/// The numbers of a soft shadow as WPF's own BlurEffect and DropShadowEffect compute them in software (dotnet/wpf, WpfGfx/core/resources,
/// BlurEffect.cpp and DropShadowEffect.cpp), so a shadow held as a picture looks as the live effect did: the radius in whole device pixels,
/// a Gaussian of a third of it as the deviation over 2 x radius + 1 pixels, down and then across, each pass rounded to bytes. Pure maths on
/// bytes; a mask is one byte of coverage a pixel.
/// </summary>
public static class ShadowBlur
{
    /// <summary>The widest radius WPF blurs with, in device pixels.</summary>
    public const int MaxRadius = 100;

    // The heights inside a pixel row the box's edge is read at (WPF's rasterizer reads eight too).
    private const int Samples = 8;

    /// <summary>An effect's radius in device pixels at <paramref name="scale"/>: whole before and after the scale, both cut down.</summary>
    public static int DeviceRadius(double radius, double scale) =>
        radius > 0 && scale > 0 ? (int)Math.Min((float)Math.Floor(radius) * (float)scale, MaxRadius) : 0;

    /// <summary>A drop shadow's offset along one axis in device pixels: whole, cut towards the shape.</summary>
    public static int DeviceOffset(double depth, double scale) => (int)(float)(depth * scale);

    /// <summary>
    /// The alpha a DropShadowEffect of <paramref name="opacity"/> gives beside a solid part: WPF divides by 65536 where 255 x 255 is meant,
    /// so 0.7 is 176, not 178.
    /// </summary>
    public static byte DropAlpha(double opacity) => (byte)((int)(Math.Clamp(opacity, 0, 1) * 255) * 255 * 255 / 65536);

    /// <summary>The 2 x <paramref name="radius"/> + 1 weights of one pass, which add up to 1.</summary>
    public static float[] Weights(int radius)
    {
        if (radius <= 0) return new[] { 1f };
        var weights = new float[2 * radius + 1];
        var deviation = radius / 3.0;
        var sum = 0.0;
        for (var i = 0; i <= radius; i++)
        {
            var weight = (float)(1 / (deviation * Math.Sqrt(2 * Math.PI)) * Math.Exp(-(i * (double)i) / (2 * deviation * deviation)));
            weights[radius + i] = weights[radius - i] = weight;
            sum += i == 0 ? weight : 2.0 * weight;
        }
        // What is missing to 1 (the Gaussian's cut tails) goes to every weight alike.
        var rest = (float)((1 - sum) / (2.0 * radius + 1));
        for (var i = 0; i < weights.Length; i++) weights[i] += rest;
        return weights;
    }

    /// <summary>
    /// The coverage of a rounded box of <paramref name="width"/> x <paramref name="height"/> px with <paramref name="pad"/> empty px on every
    /// side, row by row. With a <paramref name="rim"/> only its edge, that wide, as a Border draws one: <paramref name="corner"/> is then the
    /// radius of the edge's middle line.
    /// </summary>
    public static byte[] Box(int width, int height, int pad, double corner, double rim = 0)
    {
        var stride = width + 2 * pad;
        var cover = new double[stride * (height + 2 * pad)];
        Fill(cover, stride, pad, width, height, 0, corner + rim / 2, 1);
        if (rim > 0) Fill(cover, stride, pad, width, height, rim, corner - rim / 2, -1);
        var mask = new byte[cover.Length];
        for (var i = 0; i < mask.Length; i++) mask[i] = ToByte(cover[i] * 255);
        return mask;
    }

    /// <summary>The mask blurred as WPF blurs it; what lies outside it is empty. A radius of 0 changes nothing.</summary>
    public static byte[] Blur(byte[] mask, int width, int height, int radius)
    {
        if (radius <= 0) return (byte[])mask.Clone();
        var weights = Weights(radius);
        var down = new byte[mask.Length];
        var sums = new float[width];
        for (var y = 0; y < height; y++)
        {
            Array.Clear(sums);
            for (var from = Math.Max(0, y - radius); from <= Math.Min(height - 1, y + radius); from++)
            {
                var weight = weights[from - y + radius];
                var row = from * width;
                for (var x = 0; x < sums.Length; x++) sums[x] += weight * mask[row + x];
            }
            for (var x = 0; x < sums.Length; x++) down[y * width + x] = ToByte(sums[x]);
        }
        var across = new byte[mask.Length];
        for (var y = 0; y < height; y++)
        {
            var row = y * width;
            for (var x = 0; x < width; x++)
            {
                var sum = 0f;
                for (var from = Math.Max(0, x - radius); from <= Math.Min(width - 1, x + radius); from++) sum += weights[from - x + radius] * down[row + from];
                across[row + x] = ToByte(sum);
            }
        }
        return across;
    }

    /// <summary>The mask in one colour: 4 premultiplied bytes a pixel (B, G, R, A), <paramref name="alpha"/> where the mask is solid.</summary>
    public static byte[] Tint(byte[] mask, byte alpha, byte red, byte green, byte blue)
    {
        var pixels = new byte[mask.Length * 4];
        for (var i = 0; i < mask.Length; i++)
        {
            var a = mask[i] * alpha / 255.0;
            pixels[i * 4] = ToByte(a * blue / 255);
            pixels[i * 4 + 1] = ToByte(a * green / 255);
            pixels[i * 4 + 2] = ToByte(a * red / 255);
            pixels[i * 4 + 3] = ToByte(a);
        }
        return pixels;
    }

    // Adds <sign> x the coverage of the box moved in by <inset> on every side.
    private static void Fill(double[] cover, int stride, int pad, int width, int height, double inset, double corner, int sign)
    {
        double right = width - inset, bottom = height - inset;
        if (right <= inset || bottom <= inset) return;
        corner = Math.Clamp(corner, 0, Math.Min(right - inset, bottom - inset) / 2);
        for (var sample = 0; sample < height * Samples; sample++)
        {
            var y = (sample + 0.5) / Samples;
            if (y < inset || y > bottom) continue;
            // How far the corner's arc cuts this height in from the side.
            var into = corner - Math.Min(y - inset, bottom - y);
            var cut = into > 0 ? corner - Math.Sqrt(corner * corner - into * into) : 0;
            double from = inset + cut, to = right - cut;
            var row = (pad + sample / Samples) * stride + pad;
            for (var x = (int)from; x < to; x++) cover[row + x] += sign * (Math.Min(to, x + 1) - Math.Max(from, x)) / Samples;
        }
    }

    private static byte ToByte(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);
}
