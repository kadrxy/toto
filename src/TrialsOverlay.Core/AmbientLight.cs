namespace TrialsOverlay.Core;

/// <summary>
/// The soft colour wash behind the Modern shell: a trial photo reduced to a blurred, saturated, brightness-capped
/// <see cref="Width"/> x <see cref="Height"/> premultiplied BGRA image whose lower rows fade out (<see cref="Make"/>), then the opaque
/// picture of the same size the shell shows of it (<see cref="Compose"/>; <see cref="ComposeGlow"/> without a photo) and the mix of two
/// of them (<see cref="Mix"/>). Pure maths on bytes.
/// </summary>
public static class AmbientLight
{
    public const int Width = 128;
    public const int Height = 80;

    /// <summary>How far the photo reaches beyond each edge of the shell, as a share of the shell's width and height.</summary>
    public const double Overhang = 0.12;

    private const int CellsX = 32;
    private const int CellsY = 20;
    private const int Radius = 3;

    /// <summary>
    /// <paramref name="bgra"/> holds 4 bytes per pixel (B, G, R, A; alpha ignored), stride <c>width * 4</c>. Returns
    /// <c>Width * Height * 4</c> premultiplied BGRA bytes; fully transparent when the input is under 4 x 4 or too short.
    /// </summary>
    public static byte[] Make(ReadOnlySpan<byte> bgra, int width, int height)
    {
        var result = new byte[Width * Height * 4];
        if (width < 4 || height < 4 || bgra.Length < (long)width * height * 4) return result;

        // 1 crop the side bars (8 % each side), 2 average into a small grid
        var left = (int)Math.Round(width * 0.08);
        var cw = width - 2 * left;
        var grid = new double[CellsX * CellsY * 3];
        for (var cy = 0; cy < CellsY; cy++)
        {
            var y0 = cy * height / CellsY;
            var y1 = Math.Max(y0 + 1, (cy + 1) * height / CellsY);
            for (var cx = 0; cx < CellsX; cx++)
            {
                var x0 = left + cx * cw / CellsX;
                var x1 = Math.Max(x0 + 1, left + (cx + 1) * cw / CellsX);
                double r = 0, g = 0, b = 0;
                for (var y = y0; y < y1; y++)
                    for (var x = x0; x < x1; x++)
                    {
                        var i = (y * width + x) * 4;
                        b += bgra[i]; g += bgra[i + 1]; r += bgra[i + 2];
                    }
                var n = (double)(y1 - y0) * (x1 - x0);
                var o = (cy * CellsX + cx) * 3;
                grid[o] = r / n; grid[o + 1] = g / n; grid[o + 2] = b / n;
            }
        }

        // bilinear upscale to the output size
        var px = new double[Width * Height * 3];
        for (var y = 0; y < Height; y++)
        {
            var v = Math.Clamp((y + 0.5) / 4 - 0.5, 0, CellsY - 1);
            var v0 = (int)Math.Floor(v); var v1 = Math.Min(v0 + 1, CellsY - 1); var fv = v - v0;
            for (var x = 0; x < Width; x++)
            {
                var u = Math.Clamp((x + 0.5) / 4 - 0.5, 0, CellsX - 1);
                var u0 = (int)Math.Floor(u); var u1 = Math.Min(u0 + 1, CellsX - 1); var fu = u - u0;
                for (var c = 0; c < 3; c++)
                {
                    var top = grid[(v0 * CellsX + u0) * 3 + c] * (1 - fu) + grid[(v0 * CellsX + u1) * 3 + c] * fu;
                    var bottom = grid[(v1 * CellsX + u0) * 3 + c] * (1 - fu) + grid[(v1 * CellsX + u1) * 3 + c] * fu;
                    px[(y * Width + x) * 3 + c] = top * (1 - fv) + bottom * fv;
                }
            }
        }

        // 3 blur: 3 horizontal then 3 vertical box passes
        for (var pass = 0; pass < 3; pass++) Blur(px, horizontal: true);
        for (var pass = 0; pass < 3; pass++) Blur(px, horizontal: false);

        // 4 saturate (s = 2) and brighten, 5 cap the luminance, 6 fade the lower rows, premultiply
        const double s = 2;
        for (var y = 0; y < Height; y++)
        {
            var alpha = y <= 36 ? 255 : (int)Math.Round(255 * (1 - 0.55 * (y - 36) / 43.0));
            for (var x = 0; x < Width; x++)
            {
                var o = (y * Width + x) * 3;
                double r = px[o], g = px[o + 1], b = px[o + 2];
                var r2 = (0.213 + 0.787 * s) * r + (0.715 - 0.715 * s) * g + (0.072 - 0.072 * s) * b;
                var g2 = (0.213 - 0.213 * s) * r + (0.715 + 0.285 * s) * g + (0.072 - 0.072 * s) * b;
                var b2 = (0.213 - 0.213 * s) * r + (0.715 - 0.715 * s) * g + (0.072 + 0.928 * s) * b;
                r = Math.Clamp(Math.Clamp(r2, 0, 255) * 1.5, 0, 255);
                g = Math.Clamp(Math.Clamp(g2, 0, 255) * 1.5, 0, 255);
                b = Math.Clamp(Math.Clamp(b2, 0, 255) * 1.5, 0, 255);
                var l = (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255;
                if (l > 0.6) { var k = 0.6 / l; r *= k; g *= k; b *= k; }
                var i = (y * Width + x) * 4;
                result[i] = (byte)Math.Floor(b * alpha / 255.0);
                result[i + 1] = (byte)Math.Floor(g * alpha / 255.0);
                result[i + 2] = (byte)Math.Floor(r * alpha / 255.0);
                result[i + 3] = (byte)alpha;
            }
        }
        return result;
    }

    /// <summary>
    /// What the shell shows of <see cref="Make"/>'s picture <paramref name="photo"/>, the same size, opaque BGRA: the photo's middle (1 /
    /// 1.24 of it on each axis, <see cref="Overhang"/> beyond every edge, sampled bilinearly) over the window colour, under the shade. It is
    /// made to be scaled linearly over the shell with the centres of its outermost pixels on the shell's edges (<see cref="Fitted"/>).
    /// </summary>
    public static byte[] Compose(ReadOnlySpan<byte> photo) => Fitted(photo);

    /// <summary>
    /// The light without a photo, as <see cref="Compose"/> gives it: a faint red glow, #3D0B0C at (0.3, 0.35) of the shell fading to
    /// clear at 0.7 of its width and height, over the window colour and under the shade.
    /// </summary>
    public static byte[] ComposeGlow() => Fitted(default);

    /// <summary>
    /// The mix of two pictures of one length into <paramref name="into"/>: each byte <paramref name="t"/> of the way (0 to 1) from
    /// <paramref name="from"/> to <paramref name="to"/>, rounded; at 0 and 1 the picture itself.
    /// </summary>
    public static void Mix(ReadOnlySpan<byte> from, ReadOnlySpan<byte> to, double t, Span<byte> into)
    {
        for (var i = 0; i < into.Length; i++) into[i] = (byte)(from[i] + (to[i] - from[i]) * t + 0.5);
    }

    // The window colour, #060607.
    private const double WindowRed = 0x06, WindowGreen = 0x06, WindowBlue = 0x07;

    private static readonly (int X, int Y)[] Sides = { (-1, 0), (1, 0), (0, -1), (0, 1) };

    // The picture a linear scale turns back into the light (Look of <photo>, or of the glow without one): the light at each pixel's place,
    // plus half of what the scale would miss halfway to each of its neighbours. The photo's picture has sharp creases, and this one's pixels
    // stand elsewhere: with the light's own values alone the scale would cut each crease off by up to twice as much.
    private static byte[] Fitted(ReadOnlySpan<byte> photo)
    {
        var result = new byte[Width * Height * 4];
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var here = Look(photo, x, y);
                var (blue, green, red) = here;
                foreach (var side in Sides)
                {
                    if (x + side.X is < 0 or >= Width || y + side.Y is < 0 or >= Height) continue;
                    var next = Look(photo, x + side.X, y + side.Y);
                    var half = Look(photo, x + side.X / 2.0, y + side.Y / 2.0);
                    blue += (half.Blue - (here.Blue + next.Blue) / 2) / 2;
                    green += (half.Green - (here.Green + next.Green) / 2) / 2;
                    red += (half.Red - (here.Red + next.Red) / 2) / 2;
                }
                var i = (y * Width + x) * 4;
                result[i] = Rounded(blue);
                result[i + 1] = Rounded(green);
                result[i + 2] = Rounded(red);
                result[i + 3] = 255;
            }
        return result;
    }

    private static byte Rounded(double level) => (byte)(Math.Clamp(level, 0, 255) + 0.5);

    // The light at (<x>, <y>) of a composed picture, also between its pixels: column 0 stands on the shell's left edge, the last one on its
    // right edge, the rows likewise. The photo (none: the glow) over the window colour, then the shade over both: the window colour, clear at
    // (0.5, 0.2) of the shell, 0x40 of 255 at 0.65 of its radius (1.3 of the width, 1.0 of the height), 0xB3 from its rim on.
    private static (double Blue, double Green, double Red) Look(ReadOnlySpan<byte> photo, double x, double y)
    {
        var (u, v) = (x / (Width - 1), y / (Height - 1));
        double blue, green, red;
        if (photo.IsEmpty)
        {
            var glow = Math.Max(0, 1 - Math.Sqrt(Square(u - 0.3) + Square(v - 0.35)) / 0.7);
            blue = WindowBlue + (0x0C - WindowBlue) * glow;
            green = WindowGreen + (0x0B - WindowGreen) * glow;
            red = WindowRed + (0x3D - WindowRed) * glow;
        }
        else
        {
            var ((column, right), (row, down)) = (PhotoPixel(u, Width), PhotoPixel(v, Height));
            var i = (row * Width + column) * 4;
            double At(ReadOnlySpan<byte> from, int c) =>
                (from[i + c] * (1 - right) + from[i + 4 + c] * right) * (1 - down) + (from[i + Width * 4 + c] * (1 - right) + from[i + Width * 4 + 4 + c] * right) * down;
            var through = 1 - At(photo, 3) / 255;
            blue = At(photo, 0) + WindowBlue * through;
            green = At(photo, 1) + WindowGreen * through;
            red = At(photo, 2) + WindowRed * through;
        }
        var far = Math.Sqrt(Square((u - 0.5) / 1.3) + Square(v - 0.2));
        var shade = (far < 0.65 ? 0x40 * far / 0.65 : 0x40 + (0xB3 - 0x40) * (Math.Min(far, 1) - 0.65) / 0.35) / 255;
        return (blue + (WindowBlue - blue) * shade, green + (WindowGreen - green) * shade, red + (WindowRed - red) * shade);
    }

    // The photo's pixel at <at> of the shell (0 to 1 on one axis) and how far on its way to the next one that lies. The overhang keeps both
    // inside the photo.
    private static (int Pixel, double Next) PhotoPixel(double at, int size)
    {
        var place = (0.5 + (at - 0.5) / (1 + 2 * Overhang)) * size - 0.5;
        var pixel = (int)place;
        return (pixel, place - pixel);
    }

    private static double Square(double value) => value * value;

    /// <summary>One box-blur pass (7 taps, indices clamped at the edges) over the three channels.</summary>
    private static void Blur(double[] px, bool horizontal)
    {
        var length = horizontal ? Width : Height;
        var lines = horizontal ? Height : Width;
        var line = new double[length];
        for (var l = 0; l < lines; l++)
            for (var c = 0; c < 3; c++)
            {
                int Index(int p) => horizontal ? (l * Width + p) * 3 + c : (p * Width + l) * 3 + c;
                for (var p = 0; p < length; p++)
                {
                    double sum = 0;
                    for (var t = -Radius; t <= Radius; t++) sum += px[Index(Math.Clamp(p + t, 0, length - 1))];
                    line[p] = sum / (2 * Radius + 1);
                }
                for (var p = 0; p < length; p++) px[Index(p)] = line[p];
            }
    }
}
