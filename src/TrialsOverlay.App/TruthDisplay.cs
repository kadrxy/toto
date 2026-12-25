using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A saved Win the Truth code: the three rounds' entry cards in the order they were entered, padded with <c>?</c> cards
/// to the code's devices (truth-known, truth-partial). Wide and dark (design 5): one row per round, the round's cream
/// plaque on the left; with two devices the cards are wider and the block stays centred (truth-known-2p). Narrow
/// (design 6): one column per round under a <c>TUR n</c> head (truth-known-d6). Paper (design 7): ink rows as wide as
/// the layout makes the control, the cards sharing the row (truth-known-d7). Glass: design 5's rows as glass cards. The look
/// and the shape only redraw it; it draws nothing before the first <see cref="SetLook"/>.
/// </summary>
public sealed class TruthDisplay : UserControl, ILookable, IShapeable, ILanguageAware
{
    const double RowGap = 8;
    const double InkRowGap = 6;
    const double ColumnGap = 14;
    const double HeadHeight = 36;
    const double HeadGap = 8;

    // Design 7's digit boxes are tilted by hand, a little differently in every card (by round, then device).
    static readonly double[][] PaperTilts =
    {
        new[] { -0.8, 0.9, -0.4, 0.6 }, new[] { 0.5, -0.7, 0.8, -0.3 }, new[] { -0.6, 0.4, -0.9, 0.7 },
    };

    readonly List<TruthPlaque> plaques = new();
    readonly List<TruthCard> cards = new();
    string code = "";
    bool drawn;

    public TruthDisplay()
    {
        SnapsToDevicePixels = true;
    }

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>The shape the control is arranged in (the paper look has one arrangement, rows).</summary>
    public CodeShape Shape { get; private set; }

    public void SetLook(CodeLook look)
    {
        if (drawn && look == Look) return;
        drawn = true;
        Look = look;
        Build();
    }

    public void SetShape(CodeShape shape)
    {
        if (shape == Shape) return;
        Shape = shape;
        Build();
    }

    /// <summary>The rooms of the shown cards whose names are not shown whole (the render harness reads them).</summary>
    public IReadOnlyList<string> CutRooms => cards.Where(card => card.RoomCut).Select(card => card.RoomText).ToList();

    /// <summary>Re-texts the plaques and the cards' accessible names and tooltips; the shown code stays.</summary>
    public void ApplyLanguage()
    {
        foreach (var plaque in plaques) plaque.ApplyLanguage();
        foreach (var card in cards) card.ApplyLanguage();
    }

    /// <summary>Shows a stored code such as <c>4|IllusionCube.sharing.4 ...|...|</c>. A code that does not parse shows four <c>?</c> cards per round.</summary>
    public void Show(string newCode)
    {
        code = newCode;
        Build();
    }

    void Build()
    {
        if (!drawn) return;
        plaques.Clear();
        cards.Clear();
        var parsed = TruthCode.TryParse(code, out var value);
        var devices = parsed ? value.Devices : 4;
        var rounds = new IReadOnlyList<TruthEntry>[TruthCode.RoundCount];
        for (var r = 0; r < rounds.Length; r++) rounds[r] = parsed ? value.Rounds[r] : Array.Empty<TruthEntry>();
        var size = TruthCardSize.For(Look, Shape, entry: false, devices);
        Content = Look == CodeLook.Paper ? InkRows(rounds, devices, size)
            : Shape == CodeShape.Narrow ? Columns(rounds, devices, size)
            : Rows(rounds, devices, size);
    }

    // Design 5: the plaque, then the round's cards in one panel.
    StackPanel Rows(IReadOnlyList<TruthEntry>[] rounds, int devices, TruthCardSize size)
    {
        var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        for (var r = 0; r < rounds.Length; r++)
        {
            var plaque = Plaque(r, oneLine: false);
            plaque.Root.Width = devices == 2 ? 80 : 74;
            var group = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(size.Spacing, 0, 0, 0) };
            for (var i = 0; i < devices; i++)
            {
                var card = Card(size, rounds[r], i, 0);
                card.Margin = new Thickness(i == 0 ? 0 : size.Spacing, 0, 0, 0);
                group.Children.Add(card);
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, r == 0 ? 0 : RowGap, 0, 0) };
            row.Children.Add(plaque.Root);
            row.Children.Add(group);
            panel.Children.Add(row);
        }
        return panel;
    }

    // Design 6: a column per round, the whole round label on one line over the cards.
    StackPanel Columns(IReadOnlyList<TruthEntry>[] rounds, int devices, TruthCardSize size)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
        };
        for (var r = 0; r < rounds.Length; r++)
        {
            var column = new StackPanel { Width = size.Width, Margin = new Thickness(r == 0 ? 0 : ColumnGap, 0, 0, 0) };
            var head = Plaque(r, oneLine: true);
            head.Root.Height = HeadHeight;
            column.Children.Add(head.Root);
            for (var i = 0; i < devices; i++)
            {
                var card = Card(size, rounds[r], i, 0);
                card.Margin = new Thickness(0, i == 0 ? HeadGap : size.Spacing, 0, 0);
                column.Children.Add(card);
            }
            panel.Children.Add(column);
        }
        return panel;
    }

    // Design 7: the plaque, then the cards sharing the rest of the row, each after a dotted rule.
    StackPanel InkRows(IReadOnlyList<TruthEntry>[] rounds, int devices, TruthCardSize size)
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        for (var r = 0; r < rounds.Length; r++)
        {
            var row = new Grid { Margin = new Thickness(0, r == 0 ? 0 : InkRowGap, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var plaque = Plaque(r, oneLine: false);
            plaque.Root.Width = 70;
            plaque.Root.Height = size.Height;
            row.Children.Add(plaque.Root);
            for (var i = 0; i < devices; i++)
            {
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(size.Spacing) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var card = Card(size, rounds[r], i, PaperTilts[r][i % PaperTilts[r].Length]);
                Grid.SetColumn(card, 2 + 2 * i);
                row.Children.Add(card);
            }
            panel.Children.Add(row);
        }
        return panel;
    }

    TruthPlaque Plaque(int round, bool oneLine)
    {
        var plaque = new TruthPlaque(round + 1, oneLine, Look);
        plaques.Add(plaque);
        return plaque;
    }

    TruthCard Card(TruthCardSize size, IReadOnlyList<TruthEntry> entries, int index, double paperTilt)
    {
        var card = new TruthCard(size, Look, paperTilt);
        if (index < entries.Count) card.SetState(entries[index].Room, entries[index].Sign, entries[index].Digit, false);
        else card.SetState(null, null, null, false);
        cards.Add(card);
        return card;
    }
}

/// <summary>
/// A round's cream plaque (the murder machine's sign). Two lines (designs 5 and 7): the round label split at its number,
/// the text before it in spaced capitals, the number large under it and any text after the number small beside it
/// (<c>TUR</c> over <c>1</c>); it takes the height its row gives it. One line (design 6's column head): the whole label
/// in spaced capitals (<c>TUR 1</c>). On paper it is glued on (a soft shadow) instead of standing out. Glass: a key face with
/// the same two lines, no cream and no shadow.
/// </summary>
internal sealed class TruthPlaque
{
    // Oswald's line box is 1.482 em; the plaque's lines are set 1 em high (the mockup's line-height 1), so the text
    // keeps its own height and the extra is taken back by negative margins, centred.
    const double OswaldLineSpacing = 1.482;
    const double OswaldDescent = 0.289;
    const double RimWidth = 2;

    static readonly Effect PlaqueShadow = new DropShadowEffect { Color = Colors.Black, Opacity = 0.6, BlurRadius = 15, ShadowDepth = 8, Direction = 270 }.Frozen();

    readonly int number;
    readonly bool oneLine;
    readonly bool glass;
    readonly StackPanel head = new() { HorizontalAlignment = HorizontalAlignment.Center };
    readonly TextBlock after = new() { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = MurderMachine.SignText, VerticalAlignment = VerticalAlignment.Bottom };

    public TruthPlaque(int number, bool oneLine = false, CodeLook look = CodeLook.Dark)
    {
        this.number = number;
        this.oneLine = oneLine;
        glass = look == CodeLook.Glass;
        if (glass)
        {
            Root = GlassPlaque();
            ApplyLanguage();
            return;
        }
        FrameworkElement lines;
        if (oneLine)
        {
            head.VerticalAlignment = VerticalAlignment.Center;
            head.Margin = new Thickness(RimWidth);
            lines = head;
        }
        else lines = TwoLines();
        // The machine's cream sign, with its dark rim drawn over the cream (the mockups' border shows the cream through).
        var paper = MurderMachine.SignPaper();
        paper.Margin = new Thickness(RimWidth);
        var layers = new Grid();
        layers.Children.Add(paper);
        layers.Children.Add(lines);
        layers.Children.Add(new Border
        {
            BorderThickness = new Thickness(RimWidth), BorderBrush = MurderMachine.SignRim, CornerRadius = new CornerRadius(3),
            IsHitTestVisible = false,
        });
        Root = new Border
        {
            Background = MurderMachine.SignCream, CornerRadius = new CornerRadius(3), Child = layers,
            Effect = look == CodeLook.Paper ? SignTile.GluedShadow : PlaqueShadow,
        };
        ApplyLanguage();
    }

    /// <summary>The plaque (the cream sign; a key face in Glass).</summary>
    public Border Root { get; }

    /// <summary>Re-texts the label in the active language, upper-cased in its culture.</summary>
    public void ApplyLanguage()
    {
        var culture = Strings.Current.Culture;
        var (ink, font) = glass ? (GlassInk.Faint, "UiFont") : (MurderMachine.SignText, "SignFont");
        if (oneLine)
        {
            SpacedText.Fill(head, WindowText.TruthRound(number).ToUpper(culture), 19, ink, font, FontWeights.SemiBold, 3);
        }
        else
        {
            var (before, rest) = WindowText.TruthRoundAround();
            SpacedText.Fill(head, before.Trim().ToUpper(culture), 14, ink, font, FontWeights.SemiBold, 3);
            after.Text = rest.Trim().ToUpper(culture);
            after.Visibility = after.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            head.Visibility = head.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        System.Windows.Automation.AutomationProperties.SetName(Root, WindowText.TruthRound(number));
    }

    // TUR (a 15 px line) over the number (a 30 px line), centred as a block; one line: the label alone.
    Border GlassPlaque()
    {
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        lines.Children.Add(head);
        if (!oneLine)
        {
            // A 15 px line without a height that would clip a letter's tail.
            head.Margin = new Thickness(0, -1, 0, -1);
            var digits = new TextBlock
            {
                Text = number.ToString(System.Globalization.CultureInfo.InvariantCulture), FontSize = 28, Foreground = GlassInk.Ink,
                LineHeight = 30, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            };
            GlassInk.Digits(digits);
            digits.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            after.Foreground = GlassInk.Faint;
            after.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            after.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
            after.Margin = new Thickness(3, 0, 0, 3);
            var numberRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            numberRow.Children.Add(digits);
            numberRow.Children.Add(after);
            lines.Children.Add(numberRow);
        }
        return new Border
        {
            Background = GlassInk.KeyFace, BorderBrush = GlassInk.KeyBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(GlassInk.KeyRadius), Child = lines,
        };
    }

    // TUR over the number, the text after the number small beside it on its baseline.
    StackPanel TwoLines()
    {
        var digits = new TextBlock
        {
            Text = number.ToString(System.Globalization.CultureInfo.InvariantCulture), FontSize = 28, FontWeight = FontWeights.SemiBold,
            Foreground = MurderMachine.SignText,
        };
        digits.SetResourceReference(TextBlock.FontFamilyProperty, "SignFont");
        after.SetResourceReference(TextBlock.FontFamilyProperty, "SignFont");
        after.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        // On the number's baseline: both sit at the row's bottom, so the small text goes up by the descents' difference.
        after.Margin = new Thickness(3, 0, 0, OswaldDescent * (28 - 14));
        head.Margin = new Thickness(0, Tight(14), 0, Tight(14));
        var numberRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2 + Tight(28), 0, Tight(28)) };
        numberRow.Children.Add(digits);
        numberRow.Children.Add(after);
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(RimWidth) };
        lines.Children.Add(head);
        lines.Children.Add(numberRow);
        return lines;
    }

    // The negative margin, top and bottom, that makes a line of Oswald at this size 1 em high.
    static double Tight(double fontSize) => -(OswaldLineSpacing - 1) * fontSize / 2;
}
