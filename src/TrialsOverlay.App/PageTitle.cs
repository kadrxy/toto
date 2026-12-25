using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A page's name at its top. Where the theme draws page art (<see cref="PageGlyphs.DrawsArt"/>) it is the game's black veil with the name
/// in the title font, 360 x 96 and centred; else it is the name alone, 26 bold in a 32 px row at the start of the 1000 px column (the
/// right in Arabic), or centred when <see cref="Centred"/>.
/// </summary>
public sealed class PageTitle : Grid
{
    bool centred;

    public PageTitle()
    {
        HasPlate = PageGlyphs.DrawsArt;
        VerticalAlignment = VerticalAlignment.Top;
        Label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        Label.Style = (Style)Label.FindResource("TitleText");
        if (HasPlate)
        {
            Width = 360;
            Height = 96;
            HorizontalAlignment = HorizontalAlignment.Center;
            Children.Add(new VeilImage { Source = Art.Image(ArtNames.BlackveilMedium), Stretch = Stretch.Fill });
            Label.FontSize = 31;
            Label.Margin = new Thickness(0, 0, 0, 3);
            Label.HorizontalAlignment = HorizontalAlignment.Center;
            // A live effect: WPF draws a text under one with softer glyphs, so without it the name itself would look different.
            Label.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1.4, Direction = 315, Opacity = 0.8 };
        }
        else
        {
            Height = 32;
            MaxWidth = 1000;
            Label.FontSize = 26;
            Label.FontWeight = FontWeights.Bold;
            // A taller face (Oswald needs 38.5 px) may draw 4 px above and below the row.
            Label.Margin = new Thickness(0, -4, 0, -4);
            Label.TextAlignment = TextAlignment.Left;
        }
        Children.Add(Label);
    }

    /// <summary>The page's name.</summary>
    public string Text
    {
        get => Label.Text;
        set => Label.Text = value;
    }

    /// <summary>The name is centred in its row (the gate); the plate is always centred.</summary>
    public bool Centred
    {
        get => centred;
        set
        {
            centred = value;
            if (!HasPlate) Label.TextAlignment = value ? TextAlignment.Center : TextAlignment.Left;
        }
    }

    /// <summary>The title is the plate with the game's art.</summary>
    public bool HasPlate { get; }

    /// <summary>The text block the name is in.</summary>
    public TextBlock Label { get; }
}
