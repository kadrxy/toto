using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A stored free-text code (or a code saved before its trial had a format) as raw text in the code font on a
/// dark plate.
/// </summary>
public sealed class FreeTextDisplay : Border, ILookable
{
    readonly TextBlock text;
    readonly Brush? darkPlate = ArtBrush.Fill(ArtNames.ListBackgroundDouble);

    public FreeTextDisplay(string code)
    {
        text = new TextBlock
        {
            Text = code, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 640,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        Padding = new Thickness(44, 22, 44, 22);
        MinWidth = 300;
        Child = text;
        SetLook(CodeLook.Dark);
    }

    /// <summary>The look the display is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// <see cref="CodeLook.Dark"/> is the stage 1 drawing; <see cref="CodeLook.Paper"/> draws the text typed in ink on a
    /// ruled line. Only the plate's own drawing and the text change, never its placement.
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        var paper = look == CodeLook.Paper;
        Background = paper ? Brushes.Transparent : darkPlate;
        BorderBrush = paper ? PaperInk.Ink : null;
        BorderThickness = paper ? new Thickness(0, 0, 0, 2) : new Thickness(0);
        text.FontSize = paper ? 38 : 34;
        text.FontWeight = paper ? FontWeights.Normal : FontWeights.Bold;
        text.Foreground = paper ? PaperInk.Ink : Brushes.White;
        text.SetResourceReference(TextBlock.FontFamilyProperty, paper ? "TitleFont" : "MonoFont");
    }
}
