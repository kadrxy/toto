using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The ŞİFRE header over the code. Dark and Paper: the 250 x 56 blackveil plate with spaced title-font letters. Glass: no plate, a
/// small spaced label in capitals, as wide as its text (the stamp pill stands beside it). A layout's arrangement puts the Dark width
/// back, so the look is set again after it (<see cref="CodeSection"/>).
/// </summary>
public sealed class CodeHeader : Grid, ILookable, ILanguageAware
{
    const double PlateWidth = 250;

    readonly Image plate = new() { Stretch = Stretch.Fill };
    readonly StackPanel letters = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

    public CodeHeader()
    {
        Height = 56;
        HorizontalAlignment = HorizontalAlignment.Center;
        Children.Add(plate);
        Children.Add(letters);
        Width = PlateWidth;
    }

    /// <summary>The look the header is drawn in.</summary>
    public CodeLook Look { get; private set; }

    public void SetLook(CodeLook look)
    {
        var changed = look != Look || letters.Children.Count == 0;
        Look = look;
        Width = look == CodeLook.Glass ? double.NaN : PlateWidth;
        if (changed) Draw();
    }

    // Nothing is drawn before the first SetLook: the plate's art is asked for only where Dark or Paper is drawn.
    public void ApplyLanguage()
    {
        if (letters.Children.Count > 0) Draw();
    }

    void Draw()
    {
        var glass = Look == CodeLook.Glass;
        plate.Source = glass ? null : Art.Image(ArtNames.BlackveilMedium);
        plate.Visibility = glass ? Visibility.Collapsed : Visibility.Visible;
        if (glass) SpacedText.Fill(letters, WindowText.CodeHeader.ToUpper(Strings.Current.Culture), 11, GlassInk.Faint, "UiFont", FontWeights.Medium, 1.54);
        else SpacedText.Fill(letters, WindowText.CodeHeader, 22, Brushes.White, "TitleFont", FontWeights.Normal, 7);
    }
}

/// <summary>
/// The KAYITLI stamp of a saved code. Dark and Paper: the 116 x 116 rubber stamp, tilted over the right edge of the header row
/// (design 5's place; a layout moves it). Glass: <see cref="Pill"/> alone, a check and the label in the good green, centred in the
/// stamp's box, whose size and place the layout sets.
/// </summary>
public sealed class CodeStamp : Grid, ILookable, ILanguageAware
{
    readonly Rectangle ink;
    readonly Border label;
    readonly TextBlock stampText = new() { FontSize = 13.5, Foreground = SpacedText.Hex("#0D0E12") };
    readonly TextBlock pillText = new();
    bool hasArt; // the rubber stamp's art was found (asked for when Dark or Paper is first drawn)

    /// <param name="ok">The theme's green of the rubber stamp and its label.</param>
    public CodeStamp(Brush ok)
    {
        ink = new Rectangle { Fill = ok, Visibility = Visibility.Collapsed };
        stampText.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
        stampText.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
        label = new Border
        {
            Background = ok, CornerRadius = new CornerRadius(2), Padding = new Thickness(7, 3, 7, 1),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = stampText,
        };

        Pill = GlassPill(pillText);
        Pill.Visibility = Visibility.Collapsed;

        var tilt = new RotateTransform(-14);
        tilt.Freeze();
        Width = 116;
        Height = 116;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        Margin = new Thickness(706, -40, 0, 0);
        Opacity = 0.92;
        IsHitTestVisible = false;
        RenderTransformOrigin = new Point(0.5, 0.5);
        RenderTransform = tilt;
        Children.Add(ink);
        Children.Add(label);
        Children.Add(Pill);
        ApplyLanguage();
    }

    /// <summary>
    /// The Glass stamp: a 28 high pill in the good green, a check and <paramref name="text"/> (its ink, font and flow are set here),
    /// centred where it stands. The candidate card's found stamp is one too.
    /// </summary>
    internal static Border GlassPill(TextBlock text)
    {
        text.FontSize = 12;
        text.FontWeight = FontWeights.SemiBold;
        text.Foreground = GlassInk.Good;
        text.Margin = new Thickness(6, 0, 0, 0);
        text.VerticalAlignment = VerticalAlignment.Center;
        text.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        text.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
        var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(new Path
        {
            Data = LiveGlyphs.Check, Width = 16, Height = 16, Stretch = Stretch.None, Stroke = GlassInk.Good, StrokeThickness = 2,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            VerticalAlignment = VerticalAlignment.Center,
        });
        content.Children.Add(text);
        return new Border
        {
            Height = 28, CornerRadius = new CornerRadius(14), Background = GlassInk.StampFill, BorderBrush = GlassInk.Good,
            BorderThickness = new Thickness(1), Padding = new Thickness(10, 0, 12, 0), Child = content,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
    }

    /// <summary>The Glass look's pill, shown in that look only.</summary>
    public Border Pill { get; }

    /// <summary>The look the stamp is drawn in.</summary>
    public CodeLook Look { get; private set; }

    public void SetLook(CodeLook look)
    {
        Look = look;
        var glass = look == CodeLook.Glass;
        if (!glass && !hasArt && ArtBrush.Fill(ArtNames.LevekupStamp, ArtWidths.Stamp) is ImageBrush stampBrush)
        {
            var mask = new ImageBrush(stampBrush.ImageSource) { Stretch = Stretch.Uniform };
            mask.Freeze();
            ink.OpacityMask = mask;
            hasArt = true;
        }
        // No stamp art: a solid green square would be worse than no ink at all.
        ink.Visibility = glass || !hasArt ? Visibility.Collapsed : Visibility.Visible;
        label.Visibility = glass ? Visibility.Collapsed : Visibility.Visible;
        Pill.Visibility = glass ? Visibility.Visible : Visibility.Collapsed;
    }

    public void ApplyLanguage()
    {
        stampText.Text = WindowText.Stamp;
        pillText.Text = WindowText.Stamp;
    }
}
