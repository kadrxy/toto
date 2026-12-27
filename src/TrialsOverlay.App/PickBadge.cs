using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The accent check circle on the picked card of the design, language and cursor pickers.</summary>
internal static class PickBadge
{
    /// <summary>
    /// A 24 px accent circle (the theme's <c>PickDisc</c>) with a 3 px ring (<c>PickRing</c>) and a 14 px check mark inside: the
    /// game's where the theme draws art, else a line. It sits at the top-right corner of its parent, 8 px outside it.
    /// Collapsed until the card is picked.
    /// </summary>
    public static FrameworkElement Create()
    {
        var ring = new System.Windows.Shapes.Ellipse { Margin = new Thickness(-3), Fill = (Brush)Application.Current.FindResource("PickRing") };
        var disc = new System.Windows.Shapes.Ellipse
        {
            Width = 24,
            Height = 24,
            Style = (Style)Application.Current.FindResource("PickDisc"),
        };
        var badge = new Grid
        {
            Width = 24,
            Height = 24,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -8, -8, 0),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        Panel.SetZIndex(badge, 3);
        badge.Children.Add(ring);
        badge.Children.Add(disc);
        if (PageGlyphs.Icon(ArtNames.ObjectiveCheckmark, PageGlyphs.Check, 3) is { } check)
            badge.Children.Add(new Image { Source = check, Width = 14, Height = 14, Stretch = Stretch.Uniform });
        return badge;
    }
}
