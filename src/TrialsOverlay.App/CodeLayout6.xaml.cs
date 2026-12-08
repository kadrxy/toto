using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Design 6's page side: a ŞİFRE plate with the subtitle, the code scaled up to the mockup's machine size,
/// and the bottom panel in the vote panel's place. The code section's header part is left out (the plate is drawn here).
/// Win the Truth is narrow and unscaled: the saved rounds as three columns under the plate (truth-known-d6), the entry
/// restacked down the page side with Kaydet and Temizle on the switcher's line and no bottom panel (truth-entry-d6).
/// A saved broadcast code mirrors its entry (spec A): the panel at the entry panel's size and place, the stamp in the
/// slots' place at its right, the source line and Düzelt in the bottom panel where Kaydet and Temizle are. Under every
/// saved code the bottom panel holds the source line with the vote row under it (spec B), Düzelt at its right.
/// </summary>
public partial class CodeLayout6 : UserControl, ICodeLayout
{
    const double CodeScale = 176.0 / 150.0; // the mockup's machine is 176 px wide, the stage 1 machine 150
    const double CodeMaxWidth = 660;
    const double BeguileKeysDrop = 16; // the Beguile keys sit this much lower than design 5 spaces them (beguile-entry-d6)
    const double PageWidth = 710;
    const double CodeHeight = 320;
    const double TruthEntryLeft = 8;    // the entry's 694 px column starts at x 418 of the window (truth-entry-d6)
    const double TruthEntryWidth = 694;
    const double BroadcastStampScale = 1.4; // in the saved broadcast panel's side column, before the panel's own scale

    // Win the Truth's entry: Kaydet and Temizle on the switcher's line; the input with the error line under it. A long
    // floor label (PLANTAS SUPERIORES) widens the room grid past the column: the input then shrinks to fit, the error
    // line stays outside the fit so it wraps at the column's width.
    readonly StackPanel switcherActions = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel truthColumn = new();

    // The bottom panel's left side under a saved code: the source line, the vote row under it (spec B).
    readonly StackPanel sourceColumn = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly Viewbox truthFit = new()
    {
        Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = TruthEntryWidth,
        HorizontalAlignment = HorizontalAlignment.Center,
    };

    public CodeLayout6()
    {
        InitializeComponent();
        PlateImage.Source = Art.Image(ArtNames.BlackveilMedium);
        BottomCard.Background = ArtBrush.Fill(ArtNames.ListBackgroundDouble) ?? SpacedText.Hex("#17181D");
        SpacedText.Fill(PlateLetters, WindowText.CodeHeader, 28.8, Brushes.White, "TitleFont", FontWeights.Normal, 8.6);
    }

    public CodeLook Look => CodeLook.Dark;

    public CodeShape Shape => CodeShape.Narrow;

    public void Arrange(CodeParts parts, bool known, PuzzleFormat format)
    {
        NoCodeHost.Child = null;
        var none = PuzzleCatalog.ShowsPanel(format);
        Plate.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
        CodeHost.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
        NoCodeHost.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
        if (none)
        {
            // A trial without a code: the panel replaces the plate, the code and the bottom panel.
            BottomCard.Visibility = Visibility.Collapsed;
            NoCodeHost.Child = parts.NoCode;
            return;
        }

        // The plate's subtitle.
        CodeParts.Detach(parts.Subtitle);
        SubtitleHost.Child = parts.Subtitle;

        // The code, scaled. A broadcast panel is wider than the machines, so its scale is capped to fit the page side.
        // Win the Truth is drawn at its narrow size. Keyed on what is shown: a Truth code that does not parse is plain text.
        var code = known ? parts.Display : parts.Input;
        CodeParts.Detach(code);
        CodeHost.Child = null;
        truthColumn.Children.Clear();
        truthFit.Child = null;
        switcherActions.Children.Clear();
        var truthEntry = code is TruthInput;
        var truth = truthEntry || code is TruthDisplay;
        Canvas.SetLeft(CodeHost, truthEntry ? TruthEntryLeft : 0);
        CodeHost.Width = truthEntry ? TruthEntryWidth : PageWidth;
        CodeHost.Height = truth ? double.NaN : CodeHeight;
        if (code is FrameworkElement element)
        {
            element.LayoutTransform = Transform.Identity;
            if (!truth)
            {
                element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                var natural = element.DesiredSize.Width;
                var scale = natural > 0 ? Math.Min(CodeScale, CodeMaxWidth / natural) : CodeScale;
                // A taller code (the Decoder's stations with pads under them) also fits the code area's height.
                if (element.DesiredSize.Height > 0) scale = Math.Min(scale, CodeHeight / element.DesiredSize.Height);
                element.LayoutTransform = new ScaleTransform(scale, scale);
                if (element is BeguileInput) element.Height = element.DesiredSize.Height + BeguileKeysDrop / scale;
            }
            element.HorizontalAlignment = HorizontalAlignment.Center;
            element.VerticalAlignment = VerticalAlignment.Top;
            if (truthEntry)
            {
                truthFit.Child = element;
                truthColumn.Children.Add(truthFit);
                CodeHost.Child = truthColumn;
            }
            else CodeHost.Child = element;
        }
        // The Beguile monitors stay where they are between Known and Entry (beguile-entry-d6): their keys fit under them.
        // Win the Truth: the rounds' heads at y 206 of the window (truth-known-d6), the switcher's line at 190 (truth-entry-d6).
        // The saved broadcast panel stays where the entry's panel is.
        var broadcastKnown = code as BroadcastDisplay;
        Canvas.SetTop(CodeHost, truthEntry ? 154 : code is TruthDisplay || broadcastKnown is not null ? 170 : known || code is BeguileInput ? 193 : 170);

        // The bottom panel (none under the Truth entry: its buttons are on the switcher's line).
        BottomCard.Visibility = truthEntry ? Visibility.Collapsed : Visibility.Visible;
        KnownRow.Visibility = known ? Visibility.Visible : Visibility.Collapsed;
        EntryColumn.Visibility = known ? Visibility.Collapsed : Visibility.Visible;

        // The source line with the vote row under it on the left, Düzelt on the right.
        KnownRow.Children.Clear();
        sourceColumn.Children.Clear();
        Put(sourceColumn, parts.Source);
        Put(sourceColumn, parts.Votes);
        KnownRow.Children.Add(sourceColumn);
        Put(KnownRow, parts.EditButton);
        parts.OwnLine.Foreground = (Brush)FindResource("Muted");
        parts.OwnLine.FontSize = 15;
        parts.OwnLine.TextWrapping = TextWrapping.Wrap;
        parts.OwnLine.VerticalAlignment = VerticalAlignment.Center;
        // Right-to-left text stays next to the badge instead of at the card's far side (review R1), and a long adder's
        // name takes two lines at most, then an ellipsis, so the card keeps its height (review R4).
        parts.OwnLine.HorizontalAlignment = HorizontalAlignment.Left;
        CodeParts.CapLines(parts.OwnLine, 2);
        parts.Votes.Margin = new Thickness(0, 12, 0, 0);
        parts.Votes.HorizontalAlignment = HorizontalAlignment.Left;
        parts.EditButton.Margin = new Thickness(18, 0, 0, 0);
        parts.EditButton.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(sourceColumn, 0);
        Grid.SetColumn(parts.EditButton, 1);

        ButtonRow.Children.Clear();
        EntryColumn.Children.Remove(parts.ErrorLine);
        // A notepad (no seed in the log) has no Kaydet: Temizle takes its place, without the gap between the two.
        var saveShown = parts.SaveButton.Visibility == Visibility.Visible;
        if (code is TruthInput truthInput)
        {
            Put(switcherActions, parts.SaveButton);
            Put(switcherActions, parts.ClearButton);
            parts.SaveButton.Width = 150;
            parts.SaveButton.Height = 38;
            parts.ClearButton.Width = 150;
            parts.ClearButton.Height = 38;
            parts.ClearButton.Margin = new Thickness(saveShown ? 10 : 0, 0, 0, 0);
            truthInput.SetBesideSwitcher(switcherActions);
        }
        else
        {
            Put(ButtonRow, parts.SaveButton);
            Put(ButtonRow, parts.ClearButton);
            parts.SaveButton.Width = 190;
            parts.ClearButton.Width = 190;
            parts.ClearButton.Margin = new Thickness(saveShown ? 16 : 0, 0, 0, 0);
        }
        parts.ErrorLine.Margin = new Thickness(0, truthEntry ? 10 : 8, 0, 0);
        parts.ErrorLine.TextAlignment = TextAlignment.Center;
        parts.ErrorLine.HorizontalAlignment = HorizontalAlignment.Center;
        Put(truthEntry ? truthColumn : EntryColumn, parts.ErrorLine);

        CodeParts.Detach(parts.Stamp);
        parts.Stamp.Margin = new Thickness(0);
        if (broadcastKnown is not null)
        {
            // The saved broadcast panel: the stamp in the slots' place, scaled with the panel.
            parts.Stamp.HorizontalAlignment = HorizontalAlignment.Center;
            parts.Stamp.VerticalAlignment = VerticalAlignment.Center;
            parts.Stamp.LayoutTransform = new ScaleTransform(BroadcastStampScale, BroadcastStampScale);
            broadcastKnown.SetSide(parts.Stamp);
            return;
        }
        // The stamp over the plate's right end, last so it sits on top.
        parts.Stamp.LayoutTransform = new ScaleTransform(128.0 / 116.0, 128.0 / 116.0);
        Canvas.SetLeft(parts.Stamp, 524);
        Canvas.SetTop(parts.Stamp, 6);
        Root.Children.Add(parts.Stamp);
    }

    static void Put(Panel panel, UIElement part)
    {
        CodeParts.Detach(part);
        panel.Children.Add(part);
    }
}
