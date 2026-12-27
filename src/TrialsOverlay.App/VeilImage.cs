using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The game's black veil under a page's name, with its drop shadow (black, 18 px soft, 10 px down, 0.7) held as a picture: the title of
/// a page that scrolls is drawn on every frame, and in software a live DropShadowEffect is computed again each time.
/// </summary>
public sealed class VeilImage : Image
{
    // One shadow for each image, shared by every page's veil: it goes with the image, and a new size or scale replaces it.
    static readonly ConditionalWeakTable<ImageSource, ShapeShadow> Shadows = new();

    protected override void OnRender(DrawingContext dc)
    {
        if (Source is { } source)
        {
            var scale = SoftShadow.ScaleOf(this);
            if (!Shadows.TryGetValue(source, out var shadow) || !shadow.Fits(RenderSize, scale))
                Shadows.AddOrUpdate(source, shadow = new ShapeShadow(base.OnRender, RenderSize, scale, 18, 10, 0.7));
            shadow.Draw(dc);
        }
        base.OnRender(dc);
    }
}

/// <summary>
/// The black drop shadow of a drawn shape as one frozen picture, computed once with WPF's own numbers (<see cref="ShadowBlur"/>).
/// </summary>
sealed class ShapeShadow
{
    // A picture larger than this on a side is not made (no veil comes near it).
    const int MaxSide = 4096;

    readonly Size size;
    readonly double scale;
    readonly ImageSource? picture;
    readonly Rect place;

    /// <summary>
    /// The shadow of what <paramref name="shape"/> draws on an element of <paramref name="size"/> at <paramref name="scale"/> device pixels a
    /// unit, cast straight down; the rest as a DropShadowEffect's BlurRadius, ShadowDepth and Opacity.
    /// </summary>
    public ShapeShadow(Action<DrawingContext> shape, Size size, double scale, double radius, double depth, double opacity)
    {
        this.size = size;
        this.scale = scale;
        var drawn = new DrawingVisual();
        using (var dc = drawn.RenderOpen()) shape(dc);
        var box = drawn.ContentBounds;
        if (box.IsEmpty) return;
        var reach = ShadowBlur.DeviceRadius(radius, scale);
        int left = (int)Math.Floor(box.Left * scale) - reach, top = (int)Math.Floor(box.Top * scale) - reach;
        int width = (int)Math.Ceiling(box.Right * scale) + reach - left, height = (int)Math.Ceiling(box.Bottom * scale) + reach - top;
        if (width > MaxSide || height > MaxSide) return;

        drawn.Offset = new Vector(-left / scale, -top / scale);
        var root = new ContainerVisual();
        root.Children.Add(drawn);
        var target = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        target.Render(root);
        var pixels = new byte[width * height * 4];
        target.CopyPixels(pixels, width * 4, 0);
        var mask = new byte[width * height];
        for (var i = 0; i < mask.Length; i++) mask[i] = pixels[i * 4 + 3];
        pixels = ShadowBlur.Tint(ShadowBlur.Blur(mask, width, height, reach), ShadowBlur.DropAlpha(opacity), 0, 0, 0);
        picture = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4).Frozen();
        place = new Rect(left / scale, (top + ShadowBlur.DeviceOffset(depth, scale)) / scale, width / scale, height / scale);
    }

    /// <summary>Whether it was made for this size and scale.</summary>
    public bool Fits(Size other, double at) => size == other && scale == at;

    /// <summary>Draws the shadow; the shape is drawn over it.</summary>
    public void Draw(DrawingContext dc)
    {
        if (picture is not null) dc.DrawImage(picture, place);
    }
}
