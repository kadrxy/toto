using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The safe-dial logo (option C of the stats-and-logo spec), drawn from vector shapes on a 256 x 256 canvas.
/// Every image (title-bar mark, window icon, tray icon) is built in memory from this one drawing. Nothing touches the disk.
/// </summary>
public static class AppLogo
{
    const double Canvas = 256;
    const double CenterX = 128;
    const double CenterY = 134;

    public static IReadOnlyList<int> IconSizes { get; } = new[] { 16, 20, 24, 32, 48, 256 };

    /// <summary>The simple drawing as an image, for the title bar.</summary>
    public static ImageSource Mark { get; } = MakeMark();

    static ImageSource MakeMark()
    {
        var image = new DrawingImage(Draw(true));
        image.Freeze();
        return image;
    }

    static SolidColorBrush Solid(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    static LinearGradientBrush Vertical(string top, string bottom)
    {
        var brush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90);
        brush.Freeze();
        return brush;
    }

    static Pen MakePen(Brush brush, double width, bool round = false)
    {
        var pen = new Pen(brush, width);
        if (round)
        {
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
        }
        pen.Freeze();
        return pen;
    }

    static Point OnDial(double angleDegrees, double radius)
    {
        double a = angleDegrees * Math.PI / 180;
        return new Point(CenterX + radius * Math.Sin(a), CenterY - radius * Math.Cos(a));
    }

    /// <summary>The logo on a 0..256 canvas, frozen. <paramref name="simple"/> is the 24 px and below detail level.</summary>
    public static Drawing Draw(bool simple)
    {
        var cream = Solid("#ECE6DC");
        var dark = Solid("#17181D");
        var group = new DrawingGroup();

        // Keeps the canvas at 0..256 whatever the strokes reach.
        group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, Canvas, Canvas))));
        group.Children.Add(new GeometryDrawing(Vertical("#22232A", "#0B0C0F"), MakePen(Solid("#1FFFFFFF"), simple ? 8 : 5),
            new RectangleGeometry(new Rect(8, 8, 240, 240), 54, 54)));
        group.Children.Add(new GeometryDrawing(dark, MakePen(cream, simple ? 16 : 10),
            new EllipseGeometry(new Point(CenterX, CenterY), 86, 86)));

        if (simple)
        {
            var pen = MakePen(cream, 12, round: true);
            for (int k = 0; k < 8; k++)
                group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(OnDial(k * 45, 50), OnDial(k * 45, 68))));
        }
        else
        {
            var longPen = MakePen(cream, 6, round: true);
            var shortPen = MakePen(cream, 3.5, round: true);
            for (int k = 0; k < 40; k++)
            {
                bool isLong = k % 5 == 0;
                group.Children.Add(new GeometryDrawing(null, isLong ? longPen : shortPen,
                    new LineGeometry(OnDial(k * 9, isLong ? 52 : 58), OnDial(k * 9, 68))));
            }
        }

        group.Children.Add(new GeometryDrawing(cream, null, new EllipseGeometry(new Point(CenterX, CenterY), simple ? 36 : 34, simple ? 36 : 34)));
        group.Children.Add(new GeometryDrawing(dark, null, new EllipseGeometry(new Point(CenterX, CenterY), simple ? 13 : 12, simple ? 13 : 12)));

        var tip = simple ? new Point(128, 74) : new Point(128, 70);
        var left = simple ? new Point(108, 36) : new Point(113, 40);
        var right = simple ? new Point(148, 36) : new Point(143, 40);
        var figure = new PathFigure(tip, new PathSegment[] { new LineSegment(left, true), new LineSegment(right, true) }, true);
        var pointer = new PathGeometry(new[] { figure });
        pointer.Freeze();
        group.Children.Add(new GeometryDrawing(Vertical("#F45B5B", "#D93636"), null, pointer));

        group.Freeze();
        return group;
    }

    /// <summary>The logo as PNG bytes at size x size, 96 dpi, in memory. The simple drawing is used at 24 px and below.</summary>
    public static byte[] Png(int size)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / Canvas, size / Canvas));
            dc.DrawDrawing(Draw(size <= 24));
            dc.Pop();
        }
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    /// <summary>An ICO with a PNG image for every size of <see cref="IconSizes"/>, in memory.</summary>
    public static byte[] Ico() => IcoContainer.Wrap(IconSizes.Select(s => (Png(s), s)).ToList());

    /// <summary>The window icon: the first frame of the in-memory ICO.</summary>
    public static ImageSource WindowIcon()
    {
        using var stream = new MemoryStream(Ico());
        var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var frame = decoder.Frames[0];
        frame.Freeze();
        return frame;
    }

    /// <summary>The tray icon at the system small-icon size.</summary>
    public static System.Drawing.Icon TrayIcon()
    {
        using var stream = new MemoryStream(Ico());
        return new System.Drawing.Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize);
    }
}
