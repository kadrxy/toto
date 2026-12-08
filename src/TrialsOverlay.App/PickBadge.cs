using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The red check circle on the picked card of the design, language and cursor pickers.</summary>
internal static class PickBadge
{
    /// <summary>
    /// A 24 px red circle with a 3 px ring in the page colour and a red glow, the game's check mark at 14 px inside. It sits
    /// at the top-right corner of its parent, 8 px outside it. Collapsed until the card is picked.
    /// </summary>
    public static FrameworkElement Create()
    {
        var ring = new System.Windows.Shapes.Ellipse { Margin = new Thickness(-3), Fill = Hex(0xFF, 0x0D, 0x0E, 0x12) };
        var disc = new System.Windows.Shapes.Ellipse
        {
            Width = 24,
            Height = 24,
            Fill = Hex(0xFF, 0xEF, 0x44, 0x44),
            Effect = new DropShadowEffect { Color = Color.FromRgb(0xEF, 0x44, 0x44), BlurRadius = 8, ShadowDepth = 2, Direction = 270, Opacity = 0.4 },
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
        if (Art.Image(ArtNames.ObjectiveCheckmark) is { } check)
            badge.Children.Add(new Image { Source = check, Width = 14, Height = 14, Stretch = Stretch.Uniform });
        return badge;
    }

    static Brush Hex(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
