using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>A value per <see cref="LiveLook"/>: a part that draws all three looks picks by the look it is in.</summary>
internal static class LookTokens
{
    /// <summary>The value of <paramref name="look"/>. Every argument is evaluated: a brush that loads art is picked by a switch instead.</summary>
    public static T Pick<T>(LiveLook look, T dark, T paper, T glass) => look switch
    {
        LiveLook.Paper => paper,
        LiveLook.Glass => glass,
        _ => dark,
    };

    /// <summary>The Motion feedback of a key or pick in <paramref name="look"/>: Glass glows as Dark does.</summary>
    public static Feedback Feedback(LiveLook look) => Pick(look, TrialsOverlay.App.Feedback.LiveDark, TrialsOverlay.App.Feedback.LivePaper, TrialsOverlay.App.Feedback.LiveDark);
}

/// <summary>The tokens of the Glass look (spec 2026-12-23, section 8, and the Glass value sheet) and the pieces its parts share.</summary>
internal static class GlassInk
{
    public static readonly Brush Ink = SpacedText.Hex("#ECECEF");
    public static readonly Brush Soft = SpacedText.Hex("#B8FFFFFF");
    public static readonly Brush Faint = SpacedText.Hex("#8CFFFFFF");
    /// <summary>A plain line with nothing of its own under it (a divider).</summary>
    public static readonly Brush Lines = SpacedText.Hex("#33FFFFFF");
    public static readonly Brush Red = SpacedText.Hex("#E5484D");
    public static readonly Brush Good = SpacedText.Hex("#5FBF6A");
    public static readonly Brush Accent = SpacedText.Hex("#E5484D");
    public static readonly Brush Plate = SpacedText.Hex("#610A0A0C");
    public static readonly Brush Inset = SpacedText.Hex("#40000000");


    /// <summary>
    /// Restyles a lent button as a Modern button <paramref name="height"/> high: the local brushes, border, padding and fonts of its
    /// Dark or Paper look are cleared, so the style's values show (<see cref="PartLook"/> puts them back before the next arrangement).
    /// </summary>
    public static void Button(Button button, Style style, double height)
    {
        button.Style = style;
        button.Height = height;
        foreach (var property in new[]
        {
            Control.BackgroundProperty, Control.ForegroundProperty, Control.BorderBrushProperty, Control.BorderThicknessProperty,
            Control.PaddingProperty, Control.FontSizeProperty, Control.FontWeightProperty,
        })
            button.ClearValue(property);
    }

    /// <summary>The tiles' glass card around <paramref name="child"/>: the fill, the 1 px border and the line inside its top edge.</summary>
    public static Border Card(UIElement child, Thickness padding)
    {
        var inner = new Border { BorderThickness = new Thickness(0, 1, 0, 0), CornerRadius = new CornerRadius(13), Padding = padding, Child = child };
        inner.SetResourceReference(Border.BorderBrushProperty, "GlassTopLine");
        var card = new Border { BorderThickness = new Thickness(1), Child = inner };
        card.SetResourceReference(Border.BackgroundProperty, "Glass");
        card.SetResourceReference(Border.BorderBrushProperty, "GlassBorder");
        card.SetResourceReference(Border.CornerRadiusProperty, "GlassRadius");
        return card;
    }
}
