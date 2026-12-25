using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The small picture on a theme's Tasarım card: a window in that theme's colours (the rail with its items down the left, and that
/// theme's own page: for a theme that draws page art a glass panel with an accent bar over two glass cards, else the red glow from
/// the top, a hero panel, four tiles and a code panel), drawn from vectors with the theme dictionary's own tokens (<c>Bg</c>,
/// <c>RailBack</c>, <c>RailEdge</c>, <c>Accent</c>, <c>Glass</c>, <c>GlassBorder</c>, <c>ShellPageArt</c>, read from
/// <see cref="AppThemes.Load"/>): no image, no live miniature. It is a picture only (not hit-testable); the card carries the name.
/// </summary>
public static class ThemePreview
{
    /// <summary>The picture's size in DIPs.</summary>
    public const double Width = 112, Height = 56;

    const double Radius = 6;
    const double RailWidth = 14;

    /// <summary>A new picture of <paramref name="theme"/>.</summary>
    public static FrameworkElement Create(AppTheme theme)
    {
        var tokens = AppThemes.Load(theme);
        Brush Token(string key)
        {
            var brush = ((Brush)tokens[key]).CloneCurrentValue();
            brush.Freeze();
            return brush;
        }
        var back = Token("Bg");
        var railBack = Token("RailBack");
        var railEdge = Token("RailEdge");
        var accent = Token("Accent");
        var glass = Token("Glass");
        var glassBorder = Token("GlassBorder");

        var canvas = new Canvas
        {
            Width = Width,
            Height = Height,
            Background = back,
            IsHitTestVisible = false,
            Clip = Frozen(new RectangleGeometry(new Rect(0, 0, Width, Height), Radius, Radius)),
        };
        var art = tokens["ShellPageArt"] is true;
        if (!art) Add(canvas, Glow(((SolidColorBrush)accent).Color), 0, 0);
        // The rail (and its 1 px edge), the picked item in the accent or as a pale plate, the other items and Ayarlar at the bottom as
        // faint plates.
        Add(canvas, Box(RailWidth, Height, railBack), 0, 0);
        if (art) Add(canvas, Box(1, Height, railEdge), RailWidth - 1, 0);
        if (art) Add(canvas, Box(6, 6, accent, 2), 4, 9);
        else Add(canvas, Box(10, 10, Frozen(new SolidColorBrush(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF))), 3), 2, 7);
        Add(canvas, Box(6, 6, glassBorder, 2), 4, 19);
        Add(canvas, Box(6, 6, glassBorder, 2), 4, 29);
        Add(canvas, Box(6, 6, glassBorder, 2), 4, Height - 12);
        if (art)
        {
            // The page area: a glass panel with an accent bar, and two glass cards under it.
            Add(canvas, Box(86, 18, glass, 4, glassBorder), 20, 8);
            Add(canvas, Box(24, 6, accent, 3), 26, 14);
            Add(canvas, Box(41, 18, glass, 4, glassBorder), 20, 30);
            Add(canvas, Box(41, 18, glass, 4, glassBorder), 65, 30);
        }
        else
        {
            // The page area: the hero panel, four tiles under it and the code panel.
            Add(canvas, Box(86, 20, glass, 5, glassBorder), 20, 8);
            for (var i = 0; i < 4; i++) Add(canvas, Box(19, 9, glass, 3, glassBorder), 20 + i * (19 + 10.0 / 3), 31);
            Add(canvas, Box(86, 9, glass, 3, glassBorder), 20, 43);
        }
        // The window's own outline.
        Add(canvas, Box(Width, Height, null, Radius, glassBorder), 0, 0);
        return canvas;
    }

    // The accent from the top centre over the upper two thirds, fading to clear.
    static Rectangle Glow(Color accent)
    {
        var brush = new RadialGradientBrush
        {
            Center = new Point(0.5, 0),
            GradientOrigin = new Point(0.5, 0),
            RadiusX = 0.5,
            RadiusY = 1,
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x59, accent.R, accent.G, accent.B), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 1));
        return Box(Width, Height * 2 / 3, Frozen(brush));
    }

    static Rectangle Box(double width, double height, Brush? fill, double radius = 0, Brush? stroke = null) => new()
    {
        Width = width,
        Height = height,
        Fill = fill,
        RadiusX = radius,
        RadiusY = radius,
        Stroke = stroke,
        StrokeThickness = stroke is null ? 0 : 1,
    };

    static void Add(Canvas canvas, UIElement element, double left, double top)
    {
        Canvas.SetLeft(element, left);
        Canvas.SetTop(element, top);
        canvas.Children.Add(element);
    }

    static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
