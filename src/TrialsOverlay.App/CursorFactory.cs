using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The game's hand cursor, normal and pressed, for one DPI scale.</summary>
public sealed class CursorSet
{
    // The cursors borrow these icons' handles: the icons stay referenced here and are never disposed.
    readonly System.Drawing.Icon[] icons;

    internal CursorSet(Cursor normal, Cursor pressed, System.Drawing.Icon[] icons)
    {
        Normal = normal;
        Pressed = pressed;
        this.icons = icons;
    }

    public Cursor Normal { get; }
    public Cursor Pressed { get; }
}

/// <summary>
/// Builds the game's hand cursor in memory: the art is drawn on a padded canvas with the fingertip at the centre
/// (<see cref="CursorCanvas"/>), wrapped as a PNG icon and handed to WPF as an icon handle. An icon's hotspot is its
/// centre. Nothing touches the disk: WPF's stream constructor would copy the stream to %TEMP%, so it is never used.
/// </summary>
public static class CursorFactory
{
    /// <summary>The PNG of the padded canvas at <paramref name="dpiScale"/>, or null when the art is missing.</summary>
    public static byte[]? Compose(double dpiScale, bool pressed)
    {
        var art = Art.Image(pressed ? ArtNames.CursorPressed : ArtNames.Cursor);
        if (art is null) return null;
        var canvas = CursorCanvas.For(dpiScale);

        // WPF reads the scaling mode from a DrawingGroup (or a UIElement), not from a bare DrawingVisual: the art is
        // shrunk up to 4x, and the default linear mode would skip source pixels and alias the outline.
        var group = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.HighQuality);
        group.Children.Add(new ImageDrawing(art, new Rect(canvas.HandLeft, canvas.HandTop, canvas.HandSize, canvas.HandSize)));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawDrawing(group);

        var bitmap = new RenderTargetBitmap(canvas.Size, canvas.Size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var png = new MemoryStream();
        encoder.Save(png);
        return png.ToArray();
    }

    /// <summary>Both cursors at <paramref name="dpiScale"/>, or null when either image is missing or anything fails.</summary>
    public static CursorSet? Create(double dpiScale)
    {
        try
        {
            var normalPng = Compose(dpiScale, pressed: false);
            var pressedPng = Compose(dpiScale, pressed: true);
            if (normalPng is null || pressedPng is null) return null;
            int size = CursorCanvas.For(dpiScale).Size;
            var normal = LoadIcon(normalPng, size);
            var pressed = LoadIcon(pressedPng, size);
            return new CursorSet(ToCursor(normal), ToCursor(pressed), new[] { normal, pressed });
        }
        catch (Exception)
        {
            return null;
        }
    }

    static System.Drawing.Icon LoadIcon(byte[] png, int size)
    {
        using var ico = new MemoryStream(IcoContainer.Wrap(png, size));
        return new System.Drawing.Icon(ico, size, size);
    }

    static Cursor ToCursor(System.Drawing.Icon icon) => CursorInteropHelper.Create(new BorrowedIconHandle(icon.Handle));

    // Hands the icon's handle to WPF without giving it away: the icon (kept alive by CursorSet) owns it.
    sealed class BorrowedIconHandle : SafeHandle
    {
        public BorrowedIconHandle(IntPtr handle) : base(IntPtr.Zero, ownsHandle: false) => SetHandle(handle);

        public override bool IsInvalid => handle == IntPtr.Zero;

        protected override bool ReleaseHandle() => true;
    }
}
