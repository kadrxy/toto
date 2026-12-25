using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A soft shadow (or glow) under a rounded box of the element's own size: what a Border with a BlurEffect, or a DropShadowEffect, draws,
/// without an Effect. The app draws in software, where every Effect in view is computed again on each scroll frame. This one draws one small
/// frozen picture in nine parts: the four corners as they are, the edges and the middle stretched. The picture is computed once
/// (<see cref="ShadowBlur"/>, WPF's own numbers) for each look and device scale and shared by every shadow that has them; it goes with the last
/// of them. Its reach lies outside the element's box, which takes no more room than a Border did, no mouse and no place in the automation tree.
/// A box too small for two corners has a picture of its own size.
/// </summary>
public sealed class SoftShadow : FrameworkElement
{
    public static readonly DependencyProperty RadiusProperty = Look(nameof(Radius), 0.0);
    public static readonly DependencyProperty CornerRadiusProperty = Look(nameof(CornerRadius), 0.0);
    public static readonly DependencyProperty ColorProperty = Look(nameof(Color), Colors.Transparent);
    public static readonly DependencyProperty DepthProperty = Look(nameof(Depth), 0.0);
    public static readonly DependencyProperty RimProperty = Look(nameof(Rim), 0.0);

    // The pictures in use, by look and size in device pixels.
    static readonly Dictionary<Key, WeakReference<Parts>> Shared = new();

    Parts? parts;

    public SoftShadow()
    {
        IsHitTestVisible = false;
        // The picture is drawn pixel for pixel and stretched only along lines of one colour.
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
    }

    /// <summary>The blur, as the Radius of a BlurEffect or the BlurRadius of a DropShadowEffect.</summary>
    public double Radius
    {
        get => (double)GetValue(RadiusProperty);
        set => SetValue(RadiusProperty, value);
    }

    /// <summary>The box's corners, all four alike.</summary>
    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    /// <summary>The shadow's colour; its alpha is the shadow's strength (the element's own Opacity is left for fades). Clear draws nothing.</summary>
    public Color Color
    {
        get => (Color)GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    /// <summary>How far down the shadow lies, as the ShadowDepth of a DropShadowEffect cast at 270 degrees.</summary>
    public double Depth
    {
        get => (double)GetValue(DepthProperty);
        set => SetValue(DepthProperty, value);
    }

    /// <summary>Above 0 the shadow is of the box's edge alone, that wide (an outline's glow; <see cref="CornerRadius"/> as a Border's).</summary>
    public double Rim
    {
        get => (double)GetValue(RimProperty);
        set => SetValue(RimProperty, value);
    }

    /// <summary>
    /// The colour a DropShadowEffect of <paramref name="color"/> and <paramref name="opacity"/> really gives, for a <see cref="Color"/> that
    /// takes its place: in software WPF takes the channels as linear light, so #EF4444 glows as #DC0F0F.
    /// </summary>
    public static Color DropColor(Color color, double opacity) =>
        Color.FromArgb(ShadowBlur.DropAlpha(opacity), Linear(color.ScR), Linear(color.ScG), Linear(color.ScB));

    static byte Linear(float light) => (byte)Math.Round(light * 255);

    /// <summary>What it drew last: the same object for every shadow that shares the picture, null when it draws nothing.</summary>
    public object? Picture => parts;

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        parts = null;
        if (Color.A == 0 || ActualWidth <= 0 || ActualHeight <= 0) return;
        // A scale that changes without a new drawing (the window's size step) stretches the picture made for the old one: over the app's dark
        // pages that is at most a level away from one made again.
        var scale = ScaleOf(this);
        var key = new Key(ShadowBlur.DeviceRadius(Radius, scale), Math.Round(CornerRadius * scale, 2), Math.Round(Rim * scale, 2), Color,
            Math.Max(1, (int)Math.Round(ActualWidth * scale)), Math.Max(1, (int)Math.Round(ActualHeight * scale))).Cut();
        parts = PartsFor(key);
        double[] x = Lines(ActualWidth, key.Wide), y = Lines(ActualHeight, key.Tall);
        // The parts meet on whole device pixels wherever the element lies, or their edges would show as lines.
        var guides = new GuidelineSet(x, y);
        guides.Freeze();
        var depth = ShadowBlur.DeviceOffset(Depth, scale) / scale;
        if (depth > 0) dc.PushTransform(new TranslateTransform(0, depth).Frozen());
        dc.PushGuidelineSet(guides);
        for (var row = 0; row < y.Length - 1; row++)
            for (var column = 0; column < x.Length - 1; column++)
            {
                var at = new Rect(new Point(x[column], y[row]), new Point(x[column + 1], y[row + 1]));
                if (parts.Pictures[row, column] is { } picture) dc.DrawImage(picture, at);
                else if (parts.Middle is { } middle) dc.DrawRectangle(middle, null, at);
            }
        dc.Pop();
        if (depth > 0) dc.Pop();

        // Where the parts begin and end along one side.
        double[] Lines(double size, bool cut)
        {
            double reach = key.Reach / scale, side = key.Side / scale;
            return cut ? new[] { -reach, side, size - side, size + reach } : new[] { -reach, size + reach };
        }
    }

    /// <summary>
    /// The device pixels one unit of <paramref name="visual"/> takes: the screen's DPI and every scale above the visual (the window's
    /// Viewbox), the smaller of the two axes, as WPF scales an effect.
    /// </summary>
    internal static double ScaleOf(Visual visual)
    {
        DependencyObject root = visual;
        while (VisualTreeHelper.GetParent(root) is { } parent) root = parent;
        var matrix = root != visual && visual.TransformToAncestor((Visual)root) is Transform way ? way.Value : Matrix.Identity;
        var dpi = VisualTreeHelper.GetDpi(visual);
        var scale = Math.Min(new Vector(matrix.M11, matrix.M12).Length * dpi.DpiScaleX, new Vector(matrix.M21, matrix.M22).Length * dpi.DpiScaleY);
        return scale > 0 && double.IsFinite(scale) ? scale : 1;
    }

    static DependencyProperty Look<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(SoftShadow),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    static Parts PartsFor(Key key)
    {
        if (Shared.TryGetValue(key, out var kept) && kept.TryGetTarget(out var known)) return known;
        foreach (var gone in Shared.Where(p => !p.Value.TryGetTarget(out _)).Select(p => p.Key).ToList()) Shared.Remove(gone);
        var parts = new Parts(key);
        Shared[key] = new WeakReference<Parts>(parts);
        return parts;
    }

    // One picture: the look and the box it is computed for, in device pixels.
    readonly record struct Key(int Reach, double Corner, double Rim, Color Color, int Width, int Height)
    {
        /// <summary>From the box's edge inwards, the pixels a corner's blur can still change.</summary>
        public int Side => Reach + (int)Math.Ceiling(Math.Max(Corner + Rim / 2, Rim));

        public bool Wide => Width > 2 * Side;
        public bool Tall => Height > 2 * Side;

        /// <summary>The smallest box that holds the same corners: one pixel between them on an axis long enough for two.</summary>
        public Key Cut() => this with { Width = Wide ? 2 * Side + 1 : Width, Height = Tall ? 2 * Side + 1 : Height };
    }

    // The parts of a picture, row by row. The middle of a box is one colour (null: clear), drawn as a brush.
    sealed class Parts
    {
        public Parts(Key key)
        {
            int width = key.Width + 2 * key.Reach, height = key.Height + 2 * key.Reach;
            var mask = ShadowBlur.Blur(ShadowBlur.Box(key.Width, key.Height, key.Reach, key.Corner, key.Rim), width, height, key.Reach);
            var pixels = ShadowBlur.Tint(mask, key.Color.A, key.Color.R, key.Color.G, key.Color.B);
            var corner = key.Reach + key.Side;
            var x = key.Wide ? new[] { 0, corner, corner + 1, width } : new[] { 0, width };
            var y = key.Tall ? new[] { 0, corner, corner + 1, height } : new[] { 0, height };
            Pictures = new ImageSource?[y.Length - 1, x.Length - 1];
            for (var row = 0; row < y.Length - 1; row++)
                for (var column = 0; column < x.Length - 1; column++)
                {
                    if (key.Wide && key.Tall && row == 1 && column == 1) continue;
                    Pictures[row, column] = Piece(pixels, width, x[column], y[row], x[column + 1] - x[column], y[row + 1] - y[row]);
                }
            if (!key.Wide || !key.Tall) return;
            var alpha = pixels[(corner * width + corner) * 4 + 3];
            if (alpha > 0) Middle = new SolidColorBrush(Color.FromArgb(alpha, key.Color.R, key.Color.G, key.Color.B)).Frozen();
        }

        public ImageSource?[,] Pictures { get; }
        public Brush? Middle { get; }

        static BitmapSource Piece(byte[] pixels, int stride, int left, int top, int width, int height)
        {
            var piece = new byte[width * height * 4];
            for (var row = 0; row < height; row++)
                Buffer.BlockCopy(pixels, ((top + row) * stride + left) * 4, piece, row * width * 4, width * 4);
            return BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, piece, width * 4).Frozen();
        }
    }
}
