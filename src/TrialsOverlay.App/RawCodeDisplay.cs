using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A stored code that does not parse in its trial's format (saved before the trial had a format, or in another one) as
/// raw text in the code font on a plate.
/// </summary>
public sealed class RawCodeDisplay : Border, ILookable
{
    readonly TextBlock text;

    public RawCodeDisplay(string code)
    {
        text = new TextBlock
        {
            Text = code, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 640,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        Padding = new Thickness(44, 22, 44, 22);
        MinWidth = 300;
        Child = text;
    }

    /// <summary>The look the display is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// Draws the display; nothing is drawn before the first call, so the plate's art is asked for only where Dark is drawn.
    /// <see cref="CodeLook.Dark"/> is the stage 1 drawing; <see cref="CodeLook.Paper"/> draws the text in ink on a
    /// ruled line; <see cref="CodeLook.Glass"/> on a glass plate. Only the plate's own drawing and the text change, never its placement.
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        var paper = look == CodeLook.Paper;
        var glass = look == CodeLook.Glass;
        // A switch, not a pick: only the Dark look reads the plate's art.
        Background = look switch
        {
            CodeLook.Paper => Brushes.Transparent,
            CodeLook.Glass => GlassInk.Plate,
            _ => ArtBrush.Fill(ArtNames.ListBackgroundDouble, ArtWidths.Plate),
        };
        BorderBrush = LookTokens.Pick<Brush?>(look, null, PaperInk.Ink, GlassInk.PlateEdge);
        BorderThickness = LookTokens.Pick(look, new Thickness(0), new Thickness(0, 0, 0, 2), new Thickness(1));
        CornerRadius = new CornerRadius(glass ? GlassInk.PlateRadius : 0);
        text.FontSize = paper ? 38 : 34;
        text.Foreground = LookTokens.Pick(look, Brushes.White, PaperInk.Ink, GlassInk.Ink);
        if (glass) GlassInk.Digits(text);
        else
        {
            text.FontWeight = paper ? FontWeights.Normal : FontWeights.Bold;
            text.SetResourceReference(TextBlock.FontFamilyProperty, paper ? "TitleFont" : "MonoFont");
            text.ClearValue(System.Windows.Documents.Typography.NumeralAlignmentProperty);
        }
    }
}
