using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Design 7's code area, 936 px wide, on the paper: a dashed divider, the ink ŞİFRE label, the code in paper look,
/// the stamp to its right, and under a ruled line the source line, the vote row and Düzelt (Known) or Kaydet, Temizle
/// and the error line (Entry). The ŞİFRE plate and the subtitle are not used. The Win the Truth entry needs the paper's
/// width and more height: it asks for the compact header (<see cref="WantsCompactHeader"/>) and grows down into the
/// room the header gives up (truth-entry-d7). A saved broadcast code mirrors its entry (spec A): the paper panel at the
/// entry panel's size and place, the stamp in the slots' place at its right, the own-entry line and Düzelt under the
/// ruled line where Kaydet and Temizle are.
/// </summary>
public partial class CodeLayout7 : UserControl, ICodeLayout
{
    const double AreaHeight = 336;
    const double CompactAreaHeight = 436; // from paper y 210 to the paper's bottom edge (646)
    const double StampRoom = 150;         // free room beside a saved Decoder code that the stamp at scale 1.3 needs
    const double PaperWidth = 836;        // the code's width between the paper's margins
    const double SideMargin = 50;         // the paper's side margins
    const double BandHeight = 188;        // the code band's height (310 in the tall band)
    const double TallBandHeight = 310;
    const double CandidatesWidth = 200;   // a seedless notepad's candidates card at the code band's right
    const double CandidatesGap = 16;
    const double ClearRoom = 176;         // the bottom row's room for Temizle left of a wide candidates card
    const double SaveRoom = 150;          // and the room Kaydet adds once a seedless code is complete
    const double PaperFoot = 12;          // the free strip above the paper's bottom edge

    // The Known part of the bottom row: the source line, the vote row and Düzelt within the paper's margins, so a long
    // adder's name ends in an ellipsis instead of pushing Düzelt past the paper's edge (review R4).
    readonly Grid sourceRow = CodeParts.SideBySide(PaperWidth);

    public CodeLayout7()
    {
        InitializeComponent();
        SpacedText.Fill(CodeLabel, WindowText.CodeHeader, 22, PaperInk.Ink, "TitleFont", FontWeights.Normal, 7.9);
    }

    public CodeLook Look => CodeLook.Paper;

    public CodeShape Shape => CodeShape.Wide;

    /// <summary>True exactly while the Win the Truth entry is shown: the page should give it the compact header.</summary>
    public bool WantsCompactHeader { get; private set; }

    /// <summary>Raised when <see cref="WantsCompactHeader"/> changes (in <see cref="Arrange"/>).</summary>
    public event EventHandler? WantsCompactHeaderChanged;

    public void Arrange(CodeParts parts, bool known, PuzzleFormat format)
    {
        NoCodeHost.Child = null;
        var none = PuzzleCatalog.ShowsPanel(format);
        var codeArea = none ? Visibility.Collapsed : Visibility.Visible;
        CodeLabel.Visibility = codeArea;
        Fit.Visibility = codeArea;
        Rule.Visibility = codeArea;
        BottomRow.Visibility = codeArea;
        NoCodeHost.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
        if (none)
        {
            // A trial without a code: the panel replaces the label, the code, the ruled line and the buttons.
            Fit.Child = null;
            CodeParts.Detach(parts.Stamp);
            Root.Children.Add(parts.Stamp);
            Height = AreaHeight;
            NoCodeHost.Child = parts.NoCode;
            SetCompactHeader(false);
            return;
        }

        Fit.Child = null;
        CodeParts.Detach(parts.Display);
        CodeParts.Detach(parts.Input);
        Fit.Child = known ? parts.Display : parts.Input;
        // Keyed on what is shown, not on the format: a Beguile code that does not parse is shown as plain text.
        var beguile = Fit.Child is BeguileDisplay or BeguileInput;
        var truthEntry = Fit.Child is TruthInput;
        var truthKnown = Fit.Child is TruthDisplay;
        var cardShown = !known && parts.Candidates.Visibility == Visibility.Visible;
        // The code's own size: the Decoder's band scale (the Viewbox's own rule: an entry that would be drawn below 0.8
        // takes the tall band) and the room a candidates card leaves.
        var decoder = Fit.Child is DecoderInput or DecoderDisplay;
        var natural = Size.Empty;
        if ((decoder || cardShown) && Fit.Child is FrameworkElement code)
        {
            code.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (code.DesiredSize.Width > 0 && code.DesiredSize.Height > 0) natural = code.DesiredSize;
        }
        var bandScale = decoder && !natural.IsEmpty ? Math.Min(1, Math.Min(PaperWidth / natural.Width, BandHeight / natural.Height)) : 1.0;
        var compact = Fit.Child is DecoderInput && bandScale < 0.8;
        var codeTall = truthEntry || compact;
        // A seedless notepad's candidates card never draws the code smaller than it is drawn without the card: at the band's
        // right when the code keeps its scale in the rest of the band (beside), else (a Decoder that needs the paper's whole
        // width) in the bottom row right of Temizle, the page taking the compact header for the room (under).
        var cardBeside = false;
        if (cardShown && !natural.IsEmpty)
        {
            var scale = Math.Min(1, Math.Min(PaperWidth / natural.Width, (codeTall ? TallBandHeight : BandHeight) / natural.Height));
            cardBeside = natural.Width * scale <= PaperWidth - CandidatesWidth - CandidatesGap + 0.5;
        }
        var cardUnder = cardShown && !cardBeside;
        var tall = codeTall || cardUnder;
        // The Beguile entry (monitors and symbol keys) is the paper's whole code band: it starts 4 px higher. The Truth
        // rounds start at paper y 358 (truth-known-d7); the Truth entry's tabs at 254, under the compact header.
        var fitTop = tall ? 44 : truthKnown ? 48 : beguile && !known ? 50 : 54;
        Fit.Margin = cardBeside ? new Thickness(SideMargin, fitTop, SideMargin + CandidatesWidth + CandidatesGap, 0) : new Thickness(0, fitTop, 0, 0);
        Fit.MaxWidth = cardBeside ? PaperWidth - CandidatesWidth - CandidatesGap : PaperWidth;
        Fit.MaxHeight = codeTall ? TallBandHeight : BandHeight;
        // The ink rows share the paper's width out between the devices.
        if (Fit.Child is TruthDisplay rounds) rounds.Width = PaperWidth;
        Height = tall ? CompactAreaHeight : AreaHeight;
        CodeLabel.Margin = new Thickness(0, tall ? 10 : 18, 0, 0);
        // Under the code band: at the tall band's foot, or with a card under it at the normal band's (the code keeps it).
        var ruleTop = codeTall ? 360 : cardUnder ? fitTop + BandHeight + 12 : 252;
        Rule.Margin = new Thickness(50, ruleTop, cardBeside ? SideMargin + CandidatesWidth + CandidatesGap : 50, 0);
        // The Truth entry's buttons are the mockup's 34 px ink buttons, centred in its 42 px bottom row (truth-entry-d7).
        BottomRow.Margin = new Thickness(50, ruleTop + 14, 0, 0);
        CodeParts.Detach(parts.Candidates);
        if (cardShown)
        {
            // Top-anchored with nothing under it: the card's height follows its codes and nothing else moves.
            var card = parts.Candidates;
            card.HorizontalAlignment = HorizontalAlignment.Right;
            card.VerticalAlignment = VerticalAlignment.Top;
            if (cardBeside)
            {
                // The band's right end, down to the paper's foot past the shortened ruled line.
                card.Width = CandidatesWidth;
                card.MaxHeight = Height - fitTop - PaperFoot;
                card.Margin = new Thickness(0, fitTop, SideMargin, 0);
            }
            else
            {
                // Under a code in the tall band (a compact Decoder entry, none today) this leaves the card about 50 px:
                // CANDIDATE-CHECK fails a scene whose card is shorter than its content instead of letting it clip.
                card.Shape = CandidateShape.Wide;
                card.Width = PaperWidth - ClearRoom - (parts.SaveButton.Visibility == Visibility.Visible ? SaveRoom : 0);
                card.MaxHeight = Height - (ruleTop + 14) - PaperFoot;
                card.Margin = new Thickness(0, ruleTop + 14, SideMargin, 0);
            }
            Root.Children.Add(card);
        }

        BottomRow.Children.Clear();
        // Known: the source line, the vote row (when it shows) and Düzelt in one row.
        sourceRow.Children.Clear();
        BottomRow.Children.Add(sourceRow);
        PlaceIn(sourceRow, parts.Source, 0);
        PlaceIn(sourceRow, parts.Votes, 1);
        parts.Votes.Margin = new Thickness(20, 0, 0, 0);
        PlaceIn(sourceRow, parts.EditButton, 2);
        Place(parts.SaveButton);
        Place(parts.ClearButton);
        Place(parts.ErrorLine);

        var own = parts.OwnLine;
        own.Foreground = PaperInk.Soft;
        own.FontSize = 16;
        own.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
        own.FontWeight = FontWeights.Bold;
        own.VerticalAlignment = VerticalAlignment.Center;

        var error = parts.ErrorLine;
        error.Foreground = PaperInk.Red;
        error.FontSize = 15;
        error.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
        error.MaxWidth = cardBeside ? 400 : 500;
        error.Margin = new Thickness(20, 0, 0, 0);
        error.VerticalAlignment = VerticalAlignment.Center;

        Ink(parts.EditButton, new Thickness(20, 0, 0, 0), 34);
        Ink(parts.SaveButton, new Thickness(0), codeTall ? 34 : 42);
        // A notepad (no seed in the log) shows Kaydet only once its code is complete: without it Temizle takes its place, with no gap.
        var clearGap = parts.SaveButton.Visibility != Visibility.Visible ? 0 : codeTall ? 20 : 14;
        Ink(parts.ClearButton, new Thickness(clearGap, 0, 0, 0), codeTall ? 34 : 42);

        // The stamp is tilted and grown a little, to the right of the code (mockup 7). Four Beguile monitors reach
        // further right, so there it moves right and down, beside monitor 4 (beguile-known-d7). The Truth rounds fill
        // the paper's width: a smaller stamp sits at the bottom right, over the ruled line (truth-known-d7: its centre
        // at paper 800, 574, measured on the tilted paper).
        var stamp = parts.Stamp;
        var stampScale = truthKnown ? 0.9 : 1.3;
        stamp.LayoutTransform = new ScaleTransform(stampScale, stampScale);
        stamp.RenderTransform = new RotateTransform(-16);
        stamp.Opacity = 0.85;
        CodeParts.Detach(stamp);
        if (Fit.Child is BroadcastDisplay broadcastKnown)
        {
            // The saved broadcast panel: the stamp in the slots' place, scaled with the panel.
            stamp.Margin = new Thickness(0);
            stamp.HorizontalAlignment = HorizontalAlignment.Center;
            stamp.VerticalAlignment = VerticalAlignment.Center;
            broadcastKnown.SetSide(stamp);
        }
        else
        {
            // A saved Decoder code that leaves less than 150 px free beside it takes the Truth known place, smaller.
            var crowded = Fit.Child is DecoderDisplay && Fit.Child is FrameworkElement shown && (PaperWidth - shown.DesiredSize.Width * bandScale) / 2 < StampRoom;
            if (crowded) stamp.LayoutTransform = new ScaleTransform(0.9, 0.9);
            stamp.Margin = truthKnown || crowded ? new Thickness(749, 210, 0, 0) : beguile ? new Thickness(760, 34, 0, 0) : new Thickness(724, 24, 0, 0);
            Root.Children.Add(stamp);
        }

        SetCompactHeader(tall);
    }

    void SetCompactHeader(bool compact)
    {
        if (WantsCompactHeader == compact) return;
        WantsCompactHeader = compact;
        WantsCompactHeaderChanged?.Invoke(this, EventArgs.Empty);
    }

    void Place(UIElement part)
    {
        CodeParts.Detach(part);
        BottomRow.Children.Add(part);
    }

    static void PlaceIn(Grid row, UIElement part, int column)
    {
        CodeParts.Detach(part);
        row.Children.Add(part);
        Grid.SetColumn(part, column);
    }

    // An ink-outlined paper button. Replacing the style keeps Focusable off, as the stage 1 button style does.
    void Ink(Button button, Thickness margin, double height)
    {
        button.Style = (Style)Resources["PaperButton"];
        button.Background = Brushes.Transparent;
        button.Foreground = PaperInk.Ink;
        button.BorderBrush = PaperInk.Ink;
        button.BorderThickness = new Thickness(2);
        button.Padding = new Thickness(22, 0, 22, 0);
        button.FontSize = 16;
        button.FontWeight = FontWeights.Normal;
        button.SetResourceReference(Control.FontFamilyProperty, "TitleFont");
        button.Margin = margin;
        button.Height = height;
        button.VerticalAlignment = VerticalAlignment.Center;
    }
}
