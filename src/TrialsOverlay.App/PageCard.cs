using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>
/// A page's card: a <see cref="Border"/> that can also draw a line just inside its top edge (<see cref="TopLine"/>, the glass cards'
/// highlight). The line is drawn, not a second element, so the content sits where a plain Border puts it; with no line the card draws
/// exactly what a Border draws.
/// </summary>
public sealed class PageCard : Border
{
    public static readonly DependencyProperty TopLineProperty = DependencyProperty.Register(
        nameof(TopLine), typeof(Brush), typeof(PageCard), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    Geometry? line;
    (Size Size, double Radius, double One) drawn;

    /// <summary>The 1 px line inside the top edge, along the rounded corners; null draws none.</summary>
    public Brush? TopLine
    {
        get => (Brush?)GetValue(TopLineProperty);
        set => SetValue(TopLineProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (TopLine is not { } brush) return;
        // The crescent WPF draws for a border 0,1,0,0, inside the card's own 1 px border.
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double one = UseLayoutRounding ? Math.Max(1, Math.Round(dpi)) / dpi : 1;
        var now = (new Size(ActualWidth, ActualHeight), Math.Max(0, CornerRadius.TopLeft - one), one);
        if (line is null || now != drawn)
        {
            var (size, r, _) = drawn = now;
            line = null;
            if (size.Width - 2 * one <= 0 || size.Height - 2 * one <= 0) return;
            var outer = new Rect(one, one, size.Width - 2 * one, size.Height - 2 * one);
            line = Geometry.Combine(new RectangleGeometry(outer, r, r),
                new RectangleGeometry(new Rect(outer.X, outer.Y + one, outer.Width, outer.Height + r), r, r), GeometryCombineMode.Exclude, null);
            line.Freeze();
        }
        dc.DrawGeometry(brush, null, line);
    }
}
