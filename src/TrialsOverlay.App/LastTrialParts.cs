using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The last trial's two buttons: <see cref="Open"/> (<c>Son imtihanı gör</c>, in the strip under the scene text) and
/// <see cref="Back"/> (<c>Geri</c>, in the last trial view). The live view owns them and lends them to the active
/// layout. <see cref="Lend"/> takes a button out of its old parent and gives it back its design 5 look first (the plate's
/// art only under Dark and Paper), so a layout may restyle it as it likes and a design switch leaves nothing
/// behind.
/// </summary>
internal sealed class LastTrialButtons
{
    // The values set in Build; Lend puts them back. FontFamily is a resource reference, set again by Lend.
    readonly PartLook openLook;
    readonly PartLook backLook;

    /// <param name="resources">Where the stage 1 button style comes from: the live view.</param>
    public LastTrialButtons(FrameworkElement resources, Action open, Action back)
    {
        // Open is the strip's one action: the stage 1 primary look. Back is secondary.
        Open = Build(resources, WindowText.ShowLastTrial, 42, "#16171B", open);
        Back = Build(resources, WindowText.Back, 34, "#D9FFFFFF", back);
        openLook = new PartLook(Open, PartLook.Placement, PartLook.Limits, PartLook.ButtonLook);
        backLook = new PartLook(Back, PartLook.Placement, PartLook.Limits, PartLook.ButtonLook);
    }

    public Button Open { get; }

    public Button Back { get; }

    /// <summary>Re-texts both buttons and their accessible names in the active language; their look and place stay.</summary>
    public void ApplyLanguage()
    {
        SetText(Open, WindowText.ShowLastTrial);
        SetText(Back, WindowText.Back);
    }

    /// <summary>Frees <paramref name="button"/> from its old parent and puts back its design 5 look for a layout of
    /// <paramref name="look"/>; returns it.</summary>
    public Button Lend(Button button, LiveLook look)
    {
        PartLook.Detach(button);
        var isOpen = ReferenceEquals(button, Open);
        (isOpen ? openLook : backLook).Restore();
        button.SetResourceReference(Control.FontFamilyProperty, "UiFont");
        // Glass draws its own plate. Without the art the plate is a plain colour, never invisible.
        if (look != LiveLook.Glass)
            button.Background = isOpen
                ? ArtBrush.Fill(ArtNames.BaseButton) ?? SpacedText.Hex("#D9D6CF")
                : ArtBrush.Fill(ArtNames.BlackveilMedium) ?? SpacedText.Hex("#111111");
        return button;
    }

    // The design 5 look. Focusable is a local value, so no layout style can turn it back
    // on (Space would click the button again).
    static Button Build(FrameworkElement resources, string text, double height, string ink, Action click)
    {
        var label = new TextBlock();
        label.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey); // language text; the label is centred, so it does not move
        var button = new Button
        {
            Style = (Style)resources.FindResource("ArtButton"),
            Content = label,
            Focusable = false,
            Height = height,
            Padding = new Thickness(18, 0, 18, 0),
            FontSize = 14,
            FontWeight = FontWeights.ExtraBold,
            Foreground = SpacedText.Hex(ink),
        };
        button.SetResourceReference(Control.FontFamilyProperty, "UiFont");
        SetText(button, text);
        button.Click += (_, _) => click();
        return button;
    }

    // The label is upper-cased with the language's culture; the accessible name keeps the text as written.
    static void SetText(Button button, string text)
    {
        ((TextBlock)button.Content).Text = text.ToUpper(Strings.Current.Culture);
        AutomationProperties.SetName(button, text);
    }
}

/// <summary>Shared drawing of the last trial's strip and back bar in the three looks.</summary>
internal static class LastTrialLook
{
    /// <summary>The spaced capital <c>SON İMTİHAN</c> label of the look.</summary>
    public static StackPanel Label(LiveLook look, double fontSize, Brush ink)
    {
        var label = new StackPanel();
        var text = WindowText.LastTrialLabel.ToUpper(Strings.Current.Culture);
        if (look == LiveLook.Paper) SpacedText.Fill(label, text, fontSize, ink, "MonoFont", FontWeights.Bold, 1.7);
        else SpacedText.Fill(label, text, fontSize, ink, "UiFont", FontWeights.SemiBold, 1.5);
        return label;
    }

    /// <summary>Restyles a lent button as design 7's ink-outlined paper button.</summary>
    public static void Ink(Button button, Style paperButton, double height, double fontSize)
    {
        button.Style = paperButton;
        button.Background = Brushes.Transparent;
        button.Foreground = PaperInk.Ink;
        button.BorderBrush = PaperInk.Ink;
        button.BorderThickness = new Thickness(2);
        button.Padding = new Thickness(18, 0, 18, 0);
        button.FontSize = fontSize;
        button.FontWeight = FontWeights.Normal;
        button.SetResourceReference(Control.FontFamilyProperty, "TitleFont");
        button.Height = height;
    }

    /// <summary>Puts a lent button into <paramref name="host"/> (null clears it).</summary>
    public static void Place(Decorator host, Button? button)
    {
        if (button is not null) PartLook.Detach(button);
        host.Child = button;
    }
}

/// <summary>
/// The strip under the scene text: the <c>SON İMTİHAN</c> label, the trial's name and the <c>Son imtihanı gör</c> button.
/// Dark (designs 5 and 6): a panel of its own under the scene plate. Paper (design 7): ink under a dashed line, on the scene
/// card's paper. Glass (Modern): a glass card as wide as its place.
/// </summary>
internal sealed class LastTrialStrip
{
    readonly LiveLook look;
    readonly Style? button;
    // Language lines: they read in the language's direction and stay at the left (the strip never mirrors).
    readonly TextBlock summary = new() { HorizontalAlignment = HorizontalAlignment.Left, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly Border buttonHost = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };

    /// <param name="button">The button's style: design 7's paper button (Paper), the Modern primary button (Glass), none (Dark).</param>
    public LastTrialStrip(LiveLook look, Style? button = null)
    {
        this.look = look;
        this.button = button;
        summary.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (var i = 0; i < 3; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        StackPanel label;
        if (look == LiveLook.Paper)
        {
            label = LastTrialLook.Label(look, 14, PaperInk.Ink);
            summary.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
            summary.FontSize = 26;
            summary.Foreground = PaperInk.Ink;
            summary.Margin = new Thickness(0, 8, 0, 0);
            buttonHost.Margin = new Thickness(16, 14, 0, 0);
        }
        else
        {
            label = LastTrialLook.Label(look, look == LiveLook.Glass ? 11 : 10.5, look == LiveLook.Glass ? GlassInk.Faint : SpacedText.Hex("#73FFFFFF"));
            summary.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            summary.FontSize = 19;
            summary.FontWeight = FontWeights.SemiBold;
            summary.Foreground = look == LiveLook.Glass ? GlassInk.Ink : Brushes.White;
            summary.Margin = new Thickness(0, 7, 0, 0);
            buttonHost.Margin = new Thickness(16, 12, 0, 0);
        }
        Grid.SetRow(summary, 1);
        // The button stands beside the two lines.
        Grid.SetRowSpan(buttonHost, 2);
        buttonHost.Margin = new Thickness(16, 0, 0, 0);
        Grid.SetColumn(buttonHost, 1);
        grid.Children.Add(label);
        grid.Children.Add(summary);
        grid.Children.Add(buttonHost);

        if (look == LiveLook.Paper)
        {
            // Paper: on the card itself, under a dashed rule. A fixed height, so the
            // card can be sized without measuring (the paper art behind it would otherwise size the card).
            var column = new StackPanel { Margin = new Thickness(56, 0, 56, 0), Height = PaperHeight };
            column.Children.Add(new Line
            {
                X2 = 1,
                Stretch = Stretch.Fill,
                Stroke = SpacedText.Hex("#801B1B1B"),
                StrokeThickness = 2,
                StrokeDashArray = new DoubleCollection { 3, 1.5 },
            });
            grid.Margin = new Thickness(0, 18, 0, 0);
            column.Children.Add(grid);
            Root = column;
        }
        else if (look == LiveLook.Glass)
        {
            // Glass: the tiles' card, as wide as the place the layout gives it.
            Root = GlassInk.Card(grid, new Thickness(20, 14, 20, 16));
        }
        else
        {
            // Dark: a panel of its own under the scene plate, the info panel's art (plain panel colour without it).
            Root = new Border
            {
                Width = 600,
                Margin = new Thickness(0, 14, 0, 0),
                Padding = new Thickness(32, 18, 26, 20),
                Background = ArtBrush.Fill(ArtNames.ListBackgroundDouble, ArtWidths.Plate) ?? SpacedText.Hex("#17181D"),
                Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.7, BlurRadius = 18, ShadowDepth = 12, Direction = 270 },
                Child = grid,
            };
        }
        Root.Visibility = Visibility.Collapsed;
    }

    /// <summary>The height the paper strip takes on its card.</summary>
    public const double PaperHeight = 126;

    /// <summary>What the layout puts under its scene text. Collapsed while there is no last trial.</summary>
    public FrameworkElement Root { get; }

    /// <summary>Shows the strip for <paramref name="line"/> holding <paramref name="open"/>; null leaves both out.</summary>
    public void Show(LastTrialLine? line, Button open)
    {
        if (line is null)
        {
            LastTrialLook.Place(buttonHost, null);
            Root.Visibility = Visibility.Collapsed;
            return;
        }
        summary.Text = line.Summary;
        if (look == LiveLook.Paper && button is not null) LastTrialLook.Ink(open, button, 42, 16);
        else if (look == LiveLook.Glass && button is not null) GlassInk.Button(open, button, 36);
        LastTrialLook.Place(buttonHost, open);
        Root.Visibility = Visibility.Visible;
    }
}

/// <summary>
/// The bar at the top-left of the last trial view: the <c>Geri</c> button and the <c>SON İMTİHAN</c> tag. Dark: the
/// stage 1 button and a quiet outlined tag. Paper: an ink button and a red-ink stamp tag. Glass: a Modern button and a pill tag.
/// </summary>
internal sealed class LastTrialBackBar
{
    readonly LiveLook look;
    readonly Style? button;
    readonly Border buttonHost = new() { VerticalAlignment = VerticalAlignment.Center };

    /// <param name="button">The button's style: design 7's paper button (Paper), the Modern secondary button (Glass), none (Dark).</param>
    public LastTrialBackBar(LiveLook look, Style? button = null)
    {
        this.look = look;
        this.button = button;
        var tag = look switch
        {
            LiveLook.Paper => new Border
            {
                BorderBrush = PaperInk.Red,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(8, 3, 6, 2),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new RotateTransform(-3),
                Child = LastTrialLook.Label(look, 13, PaperInk.Red),
            },
            LiveLook.Glass => new Border
            {
                BorderBrush = SpacedText.Hex("#8F5B5B5B"), // #33FFFFFF over the tag's fill (see GlassInk's edges)
                BorderThickness = new Thickness(1),
                Background = SpacedText.Hex("#73000000"),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(10, 4, 10, 3),
                Child = LastTrialLook.Label(look, 11, GlassInk.Ink),
            },
            _ => new Border
            {
                BorderBrush = SpacedText.Hex("#59FFFFFF"),
                BorderThickness = new Thickness(1),
                Background = SpacedText.Hex("#99000000"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 6, 9, 5),
                Child = LastTrialLook.Label(look, 11, SpacedText.Hex("#D9FFFFFF")),
            },
        };
        tag.VerticalAlignment = VerticalAlignment.Center;
        tag.Margin = new Thickness(14, 0, 0, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
        bar.Children.Add(buttonHost);
        bar.Children.Add(tag);
        Root = bar;
    }

    /// <summary>What the layout puts at its page's top-left. Collapsed outside the last trial view.</summary>
    public FrameworkElement Root { get; }

    /// <summary>Shows the bar holding <paramref name="back"/>; null leaves both out.</summary>
    public void Show(Button? back)
    {
        if (back is not null && look == LiveLook.Paper && button is not null) LastTrialLook.Ink(back, button, 32, 15);
        else if (back is not null && look == LiveLook.Glass && button is not null) GlassInk.Button(back, button, 32);
        LastTrialLook.Place(buttonHost, back);
        Root.Visibility = back is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
