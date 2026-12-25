using System.Windows;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The rail items' own symbols, drawn by the Outlast rail where an item has no game art (its <c>Tag</c>) and by the Modern
/// rail in its place (the theme's <c>RailItem</c>): frozen figures on the 24 x 24 grid, stroked with round caps and joins
/// and no fill, as the modifier symbols are (Outlast at 2, Modern at 2.27 in an 18 x 18 box: 1.7 on screen).
/// <see cref="Live"/> (a target) and <see cref="Extra"/> (a circled question mark, the extra item's fallback) are the
/// modifier table's own Lucide figures (<see cref="ModifierGlyphs"/>); <see cref="Stats"/> (chart-column),
/// <see cref="Notes"/> (notepad-text), <see cref="Settings"/> (settings) and <see cref="Keyboard"/> (keyboard) are lucide-static
/// 1.85.0's figures written as WPF path data the way tools/make-glyphs.py writes the modifier figures (ISC; see
/// THIRD-PARTY-NOTICES.txt). An item carries its symbol in the attached <see cref="FigureProperty"/>, which the rail item's
/// template draws; a segmented tab takes one as an image (<see cref="Icon"/>).
/// </summary>
public static class RailGlyphs
{
    public static readonly DependencyProperty FigureProperty = DependencyProperty.RegisterAttached(
        "Figure", typeof(Geometry), typeof(RailGlyphs), new PropertyMetadata(null));

    public static Geometry? GetFigure(DependencyObject element) => (Geometry?)element.GetValue(FigureProperty);

    public static void SetFigure(DependencyObject element, Geometry? value) => element.SetValue(FigureProperty, value);

    /// <summary>Canlı durum: a target.</summary>
    public static readonly Geometry Live = Group(ModifierGlyphs.Figures("target"));

    /// <summary>İstatistik: a bar chart on its axes.</summary>
    public static readonly Geometry Stats = Group(new[]
    {
        "M 3,3 v 16 a 2,2 0 0 0 2,2 h 16",
        "M 18,17 V 9",
        "M 13,17 V 5",
        "M 8,17 v -3",
    });

    /// <summary>Notlar: a ruled note pad with its three rings.</summary>
    public static readonly Geometry Notes = Group(new[]
    {
        "M 8,2 v 4",
        "M 12,2 v 4",
        "M 16,2 v 4",
        "M 6,4 H 18 A 2,2 0 0 1 20,6 V 20 A 2,2 0 0 1 18,22 H 6 A 2,2 0 0 1 4,20 V 6 A 2,2 0 0 1 6,4 Z",
        "M 8,10 h 6",
        "M 8,14 h 8",
        "M 8,18 h 5",
    });

    /// <summary>Ayarlar: a gear.</summary>
    public static readonly Geometry Settings = Group(new[]
    {
        "M 9.671,4.136 a 2.34,2.34 0 0 1 4.659,0 a 2.34,2.34 0 0 0 3.319,1.915 a 2.34,2.34 0 0 1 2.33,4.033 "
            + "a 2.34,2.34 0 0 0 0,3.831 a 2.34,2.34 0 0 1 -2.33,4.033 a 2.34,2.34 0 0 0 -3.319,1.915 a 2.34,2.34 0 0 1 -4.659,0 "
            + "a 2.34,2.34 0 0 0 -3.32,-1.915 a 2.34,2.34 0 0 1 -2.33,-4.033 a 2.34,2.34 0 0 0 0,-3.831 A 2.34,2.34 0 0 1 6.35,6.051 "
            + "a 2.34,2.34 0 0 0 3.319,-1.915",
        "M 9,12 A 3,3 0 1 0 15,12 A 3,3 0 1 0 9,12 Z",
    });

    /// <summary>The extra item's fallback when its icon is null: a circled question mark.</summary>
    public static readonly Geometry Extra = Group(ModifierGlyphs.Figures("circle-help"));

    /// <summary>Ayarlar &gt; Kısayollar's tab: a keyboard with two rows of keys and a space bar (the game's art has no keyboard).</summary>
    public static Geometry Keyboard { get; } = Group(new[]
    {
        "M4,4 H20 A2,2 0 0 1 22,6 V18 A2,2 0 0 1 20,20 H4 A2,2 0 0 1 2,18 V6 A2,2 0 0 1 4,4 Z",
        "M6,8 H6.01",
        "M10,8 H10.01",
        "M14,8 H14.01",
        "M18,8 H18.01",
        "M8,12 H8.01",
        "M12,12 H12.01",
        "M16,12 H16.01",
        "M7,16 H17",
    });

    /// <summary>Every rail symbol by its item's name (the harness checks each one).</summary>
    public static IReadOnlyDictionary<string, Geometry> All { get; } = new Dictionary<string, Geometry>(StringComparer.Ordinal)
    {
        [nameof(Live)] = Live,
        [nameof(Stats)] = Stats,
        [nameof(Notes)] = Notes,
        [nameof(Settings)] = Settings,
        [nameof(Extra)] = Extra,
        [nameof(Keyboard)] = Keyboard,
    };

    /// <summary>
    /// A symbol as a frozen image for a segmented tab's icon (its <c>Tag</c>): a transparent 24 x 24 square (the grid, so the figure keeps
    /// its place in it), then the figure stroked white at <paramref name="stroke"/> (grid units) with round caps and joins, no fill.
    /// </summary>
    public static ImageSource Icon(Geometry figure, double stroke = 2)
    {
        var pen = new Pen(Brushes.White, stroke) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24))));
        drawing.Children.Add(new GeometryDrawing(null, pen, figure));
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }

    // Each figure is parsed on its own (a figure may start with a relative move, which only means something at its own
    // start), then the figures are drawn as one frozen group.
    internal static Geometry Group(IEnumerable<string> figures)
    {
        var group = new GeometryGroup();
        foreach (var data in figures) group.Children.Add(Geometry.Parse(data));
        group.Freeze();
        return group;
    }
}
