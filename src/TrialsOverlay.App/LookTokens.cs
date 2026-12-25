using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace TrialsOverlay.App;

/// <summary>A value per <see cref="CodeLook"/>: a part that draws all three looks picks by the look it is in.</summary>
internal static class LookTokens
{
    /// <summary>The value of <paramref name="look"/>. Every argument is evaluated: a brush that loads art is picked by a switch instead.</summary>
    public static T Pick<T>(CodeLook look, T dark, T paper, T glass) => look switch
    {
        CodeLook.Paper => paper,
        CodeLook.Glass => glass,
        _ => dark,
    };

    /// <summary>The Motion feedback of a key or pick in <paramref name="look"/>: Glass glows as Dark does.</summary>
    public static Feedback Feedback(CodeLook look) => Pick(look, TrialsOverlay.App.Feedback.LiveDark, TrialsOverlay.App.Feedback.LivePaper, TrialsOverlay.App.Feedback.LiveDark);
}

/// <summary>The tokens of the Glass code look (spec 2026-12-23, section 8, and the Glass value sheet) and the pieces its parts share.</summary>
internal static class GlassInk
{
    public static readonly Brush Ink = SpacedText.Hex("#ECECEF");
    public static readonly Brush Soft = SpacedText.Hex("#B8FFFFFF");
    public static readonly Brush Faint = SpacedText.Hex("#8CFFFFFF");
    /// <summary>The idle "?" of an empty screen: faint at 0.82, held in the brush (the element stays opaque).</summary>
    public static readonly Brush IdleHint = SpacedText.Hex("#73FFFFFF");
    /// <summary>A plain line with nothing of its own under it (the broadcast divider, the REF rule).</summary>
    public static readonly Brush Lines = SpacedText.Hex("#33FFFFFF");
    public static readonly Brush Red = SpacedText.Hex("#E5484D");
    public static readonly Brush RedWash = SpacedText.Hex("#29E5484D");
    public static readonly Brush Amber = SpacedText.Hex("#F5A524");
    public static readonly Brush Good = SpacedText.Hex("#5FBF6A");
    public static readonly Brush Accent = SpacedText.Hex("#E5484D");
    public static readonly Brush OnAccent = SpacedText.Hex("#FFFFFF");
    public static readonly Brush KeyFace = SpacedText.Hex("#1AFFFFFF");
    // The edges. The approved pictures come from HTML, where a part's fill also lies UNDER its 1 px edge; WPF's Border paints the fill
    // only inside the edge. So an edge brush here is the sheet's edge colour already laid over that fill: a = 1 - (1 - fill)(1 - edge),
    // colour = (edge a * edge + (1 - edge a) * fill a * fill) / a. An opaque edge (the accent) and an edge laid over something already
    // drawn need no sum.
    /// <summary>A key's edge: #24FFFFFF over <see cref="KeyFace"/>.</summary>
    public static readonly Brush KeyBorder = SpacedText.Hex("#3AFFFFFF");
    public const double KeyRadius = 8;
    public static readonly Brush Plate = SpacedText.Hex("#610A0A0C");
    /// <summary>A plate's edge: #17FFFFFF over <see cref="Plate"/>.</summary>
    public static readonly Brush PlateEdge = SpacedText.Hex("#6F3D3D3E");
    /// <summary>A plate's edge as an overlay over a plate that is filled to its rim already (the broadcast panel, a decoder station, its keypad).</summary>
    public static readonly Brush PlateLine = SpacedText.Hex("#17FFFFFF");
    public const double PlateRadius = 14;
    public static readonly Brush Inset = SpacedText.Hex("#40000000");
    /// <summary>The edge of a screen or slot: #33FFFFFF over <see cref="Inset"/>.</summary>
    public static readonly Brush ScreenEdge = SpacedText.Hex("#667F7F7F");
    public static readonly Brush StampFill = SpacedText.Hex("#295FBF6A");

    /// <summary>Draws <paramref name="text"/> as a digit or a code character: the chosen font, SemiBold, tabular numerals.</summary>
    public static void Digits(TextBlock text)
    {
        text.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
        text.FontWeight = FontWeights.SemiBold;
        Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
    }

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
