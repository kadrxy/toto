using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The trial's modifiers as the game's ESC menu lists them: up to sixteen 76 DIP columns, each the game's own 40 DIP icon with the
/// modifier's name under it (Courier Prime bold, upper case, up to three lines, an ellipsis past that), in lines of
/// <see cref="PanelShape.PerRow"/> cells side by side (rows) or one under the other (columns) as <see cref="PanelGrid"/> arranges them.
/// Each line has a dark plate of its own and the window stays clear between and around the plates. The panel is drawn at its
/// <see cref="PanelShape.Size"/>, smaller when it would not fit the game's area (<see cref="PanelFit.Scale"/>). The grid reads left to
/// right in every language (a symbol is data); a name flows right to left only when it holds an Arabic letter
/// (<see cref="TextScript.HasArabicLetter"/>: an English fallback name in Arabic keeps its "?" on the right). A modifier with no art file, or whose art
/// cannot be decoded, gets a fallback icon (never an empty one); with more than sixteen the sixteenth cell is the "+N" for the ones left
/// out. No level digit is drawn: the name says the level, as the game's menu does. Code-built; the window that shows it is the host's
/// business (<see cref="ExtentChanged"/> gives the drawn size).
/// </summary>
public sealed class ModifierPanel : ContentControl, IOverlayContent
{
    /// <summary>The icon (the game's art or the fallback cell), centred at the top of its column, in DIPs.</summary>
    public const double Icon = 40;

    /// <summary>A cell's width: the icon's column and the width its name wraps in.</summary>
    public const double Column = 76;

    /// <summary>Between the icon and its name.</summary>
    public const double LabelGap = 4;

    /// <summary>The name's font size and line height (<see cref="LineStackingStrategy.BlockLineHeight"/>), and its most lines.</summary>
    public const double LabelSize = 10;
    public const double LabelLine = 12;
    public const int LabelLines = 3;

    /// <summary>
    /// The smallest size a name shrinks to, in <see cref="LabelStep"/> steps from <see cref="LabelSize"/>, so that no word of it is wider
    /// than the column (15 Courier Prime characters at 8 DIP) and it needs at most <see cref="LabelLines"/> lines; see <see cref="LabelSizeFor"/>.
    /// </summary>
    public const double LabelFloor = 8;
    public const double LabelStep = 0.5;

    /// <summary>Between two cells of a line and between two plates.</summary>
    public const double Gap = 6;
    public const double Inset = 6;

    /// <summary>The plate's rim in DIPs (the plate's size includes it, with the <see cref="Inset"/> padding).</summary>
    public const double Rim = 1;

    internal static readonly Brush PlateBrush = SpacedText.Hex("#B8000000");
    internal static readonly Brush RimBrush = SpacedText.Hex("#1AFFFFFF");
    internal static readonly Brush LabelInk = SpacedText.Hex("#D9FFFFFF");

    readonly Grid body;
    readonly List<Border> plates = new();

    public ModifierPanel()
    {
        // Whole device pixels at 125 and 150 % (the rims, the cells) while drawn at 100 %, like the island's pill (Show turns it off under
        // a scale); never takes focus, no part clickable.
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        IsHitTestVisible = false;
        Focusable = false;
        // No background: the window stays clear between and around the plates.
        body = new Grid
        {
            FlowDirection = FlowDirection.LeftToRight,
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        Content = body;
    }

    /// <summary>A grid with no background holding the lines' plates: collapsed while there is nothing to show.</summary>
    public FrameworkElement Body => body;

    /// <summary>The last <see cref="Show"/>'s grid; null before the first.</summary>
    public PanelGrid? Arrangement { get; private set; }

    /// <summary>The lines' plates in drawing order (<see cref="PanelGrid.Lines"/>), each one's child a <see cref="StackPanel"/> of its cells.</summary>
    public IReadOnlyList<Border> Plates => plates;

    /// <summary>The drawn size over the 100 % size: the shape's size, or less where the panel would not fit its room.</summary>
    public double Scale { get; private set; } = 1;

    /// <summary>
    /// The body's size at 100 % in its own DIPs, unrounded: what the fit reads (0 x 0 with nothing to show). It is not a drawn size:
    /// drawn rounded to device pixels at 100 % on a 125 or 150 % screen the body differs from it (799.33 DIP drawn for 794), and under a
    /// scale the transform draws it. The drawn size is what <see cref="ExtentChanged"/> gives, <c>Body.DesiredSize</c>, never
    /// Natural x Scale.
    /// </summary>
    public Size Natural { get; private set; }

    public event Action<Size>? ExtentChanged;

    /// <summary>
    /// Draws <paramref name="modifiers"/> with their names in the active language in the lines <see cref="PanelGrid.Of"/> gives for
    /// <paramref name="shape"/> (null: <see cref="PanelShape.Default"/>) and the anchors: a plate per line, the plates <see cref="Gap"/>
    /// apart in drawing order, each aligned across by <see cref="PanelGrid.LineAlign"/>. A row is as tall as its tallest cell (cells
    /// top-aligned); in columns every cell is as tall as the tallest, so at a top or bottom anchor a short column lines up slot by slot.
    /// The panel is drawn at the shape's size, or at what <see cref="PanelFit.Scale"/> leaves of it in <paramref name="room"/> (the game's
    /// area in DIPs; null: no fit). At 100 % it snaps to the screen's device pixels, unless its size so rounded outgrows the room: then it is
    /// drawn at 100 % unrounded. Raises <see cref="ExtentChanged"/> once with the drawn size (0 x 0 for an empty list, which draws no plate).
    /// </summary>
    public void Show(IReadOnlyList<IslandModifier> modifiers, HudAnchor horizontal, HudAnchor vertical, PanelShape? shape = null, Size? room = null)
    {
        shape ??= PanelShape.Default;
        var grid = PanelGrid.Of(modifiers.Count, shape.PerRow, shape.Flow, horizontal, vertical);
        Arrangement = grid;
        plates.Clear();
        body.Children.Clear();
        body.LayoutTransform = null;
        if (grid.Shown == 0)
        {
            body.Visibility = Visibility.Collapsed;
            Natural = new Size(0, 0);
            Scale = shape.Factor;
            Round(Scale == 1);
            ExtentChanged?.Invoke(new Size(0, 0));
            return;
        }

        // Ruling (plan 2026-12-23-hud-sizing, task 3): the 100 % size is the body in its own DIPs, unrounded, so the fit is the same on
        // every screen (rounded at 150 % a 1 DIP rim takes 2 device pixels, 4/3 DIP, and a column of eight would be 696.67 DIP, not 696).
        Round(false);
        var cells = new FrameworkElement[grid.Shown];
        for (var i = 0; i < cells.Length; i++) cells[i] = grid.Plus > 0 && i == cells.Length - 1 ? PlusOf(grid.Plus) : CellOf(modifiers[i]);
        var lines = new StackPanel { Orientation = grid.Columns ? Orientation.Horizontal : Orientation.Vertical, FlowDirection = FlowDirection.LeftToRight };
        foreach (var line in grid.Lines)
        {
            var stack = new StackPanel { Orientation = grid.Columns ? Orientation.Vertical : Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
            for (var i = line.First; i < line.First + line.Count; i++) stack.Children.Add(cells[i]);
            var plate = new Border
            {
                Background = PlateBrush,
                BorderBrush = RimBrush,
                BorderThickness = new Thickness(Rim),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(Inset),
                FlowDirection = FlowDirection.LeftToRight,
                Child = stack,
            };
            if (grid.Columns)
                plate.VerticalAlignment = grid.LineAlign switch { HudAnchor.Start => VerticalAlignment.Top, HudAnchor.End => VerticalAlignment.Bottom, _ => VerticalAlignment.Center };
            else
                plate.HorizontalAlignment = grid.LineAlign switch { HudAnchor.Start => HorizontalAlignment.Left, HudAnchor.End => HorizontalAlignment.Right, _ => HorizontalAlignment.Center };
            if (plates.Count > 0) plate.Margin = grid.Columns ? new Thickness(Gap, 0, 0, 0) : new Thickness(0, Gap, 0, 0);
            plates.Add(plate);
            lines.Children.Add(plate);
        }
        body.Children.Add(lines);
        body.Visibility = Visibility.Visible;
        if (grid.Columns)
        {
            // Ruling (plan 2026-12-23-hud-sizing, task 3): every cell is as tall as the panel's tallest, its slot, so a column is n slots
            // tall and, at a top or bottom anchor, a short column lines up with a full one slot by slot (centred, a column an odd number
            // of slots shorter sits half a slot off, as spec section 11 has it). Read before the gaps go in (a desired size holds the
            // margin).
            MeasureAfter(new UIElement[] { body });
            var slot = cells.Max(cell => cell.DesiredSize.Height);
            foreach (var cell in cells) cell.MinHeight = slot;
        }
        // Each cell after the first of its line the gap after the one before.
        foreach (var line in grid.Lines)
            for (var i = line.First + 1; i < line.First + line.Count; i++)
                cells[i].Margin = grid.Columns ? new Thickness(0, Gap, 0, 0) : new Thickness(Gap, 0, 0, 0);
        MeasureAfter(cells.Prepend<UIElement>(body));
        Natural = body.DesiredSize;
        Scale = room is { } area ? PanelFit.Scale((Natural.Width, Natural.Height), (area.Width, area.Height), shape.Factor) : shape.Factor;
        if (Scale == 1)
        {
            // Drawn at 100 %: whole device pixels. A rounding change only inherits, nothing measures again by itself: every element does.
            Round(true);
            MeasureAfter(Below(body).Prepend(body));
            // Ruling (hardening B, HUD task 3 minor 1): rounded, the body can outgrow the size the fit read (a 1 DIP rim takes 2 device
            // pixels at 150 %, about 2/3 DIP more a plate; five 76 DIP cells in a row, 522.5 device pixels at 125 %, take 524). Where the
            // rounded body no longer fits its room it is drawn at 100 % unrounded: its unrounded size is what the fit read, so it fits, and
            // Scale stays what PanelFit gives. Not scaled down instead: a scale would shrink the whole panel for a device pixel or two.
            if (room is { } fitRoom && PanelFit.Scale((body.DesiredSize.Width, body.DesiredSize.Height), (fitRoom.Width, fitRoom.Height), 1) < 1)
            {
                Round(false);
                MeasureAfter(Below(body).Prepend(body));
            }
        }
        else
        {
            // Ruling (the island's, plan 2026-12-23-hud-sizing task 2, measured on the panel in task 3): no rounding under the scale. A
            // length rounded in the body's own DIPs lands off the device pixels once scaled, and the body's desired size, which the
            // window is sized and aligned by, is rounded after the transform while the body is drawn unrounded: an anchored edge up to
            // half a device pixel off the inset. The body lays itself out in its own DIPs; the window sees the drawn size.
            var transform = new ScaleTransform(Scale, Scale);
            transform.Freeze();
            body.LayoutTransform = transform;
            MeasureAfter(new UIElement[] { body });
        }
        ExtentChanged?.Invoke(body.DesiredSize);
    }

    // Layout rounding for the panel and all it holds (the property inherits) and device-pixel snapping, together.
    void Round(bool on)
    {
        UseLayoutRounding = on;
        SnapsToDevicePixels = on;
    }

    // The UI elements under <root> in its visual tree.
    static IEnumerable<UIElement> Below(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is UIElement element) yield return element;
            foreach (var inner in Below(child)) yield return inner;
        }
    }

    // Measures the panel with no limit after <changed> changed. A clean element measured at the size it was last measured at keeps its old
    // size without asking its children, so every element from a changed one up to the panel is marked first (the panel too: before its
    // first layout the body is not yet its visual child). The panel itself is measured, not the body alone: the body only joins the visual
    // tree, and takes its window's DPI, when the panel's template is built, and layout rounding makes the size depend on the DPI.
    void MeasureAfter(IEnumerable<UIElement> changed)
    {
        foreach (var element in changed)
            for (DependencyObject? at = element; at is not null && at != this; at = VisualTreeHelper.GetParent(at))
                (at as UIElement)?.InvalidateMeasure();
        InvalidateMeasure();
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    }

    // One column: the icon at the top, centred, and the modifier's name under it; the column is named with the name.
    static FrameworkElement CellOf(IslandModifier modifier)
    {
        var column = NewColumn();
        var icon = IconOf(modifier);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Top;
        column.Children.Add(icon);
        var flow = FlowOf(modifier.Label);
        var label = LabelBlock(modifier.Label, LabelSizeFor(modifier.Label, flow), flow);
        label.MaxHeight = LabelLine * LabelLines;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.Margin = new Thickness(0, LabelGap, 0, 0);
        column.Children.Add(label);
        AutomationProperties.SetName(column, modifier.Label);
        return column;
    }

    /// <summary>
    /// A name's flow: right to left only when it holds an Arabic letter, else left to right in every language (an English fallback name
    /// in Arabic keeps its punctuation where it belongs; no invisible marks are added).
    /// </summary>
    public static FlowDirection FlowOf(string label) => TextScript.HasArabicLetter(label) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    /// <summary>
    /// A name's font size: <see cref="LabelSize"/>, lowered by <see cref="LabelStep"/> down to <see cref="LabelFloor"/> until no word of
    /// <paramref name="text"/> (measured in the label's typeface, the active language's culture and <paramref name="flow"/>) is wider than
    /// the <see cref="Column"/> and the whole name needs at most <see cref="LabelLines"/> lines in it. A word wider than its line would be
    /// broken between two letters, and a fourth line would end in an ellipsis: both hide letters. At the floor a still longer word does
    /// break and a still longer name does trim. Ideographs (CJK) are measured one by one: a line may break between any two of them.
    /// </summary>
    public static double LabelSizeFor(string text, FlowDirection flow)
    {
        var words = Words(text).ToArray();
        var typeface = new Typeface(Art.MonoFont, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var culture = Strings.Current.Culture;
        for (var size = LabelSize; size > LabelFloor; size -= LabelStep)
            if (words.All(word => new FormattedText(word, culture, flow, typeface, size, LabelInk, 1.0).Width <= Column)
                && LinesAt(text, size, flow) <= LabelLines)
                return size;
        return LabelFloor;
    }

    // How many lines <text> takes at <size> in the column, unbounded in height: the label's own block, measured alone.
    static int LinesAt(string text, double size, FlowDirection flow)
    {
        var block = LabelBlock(text, size, flow);
        block.Measure(new Size(Column, double.PositiveInfinity));
        return (int)Math.Round(block.DesiredSize.Height / LabelLine);
    }

    // A name's block as the panel draws it, before the cell caps its height, trims it and sets it under the icon.
    static TextBlock LabelBlock(string text, double size, FlowDirection flow) => new()
    {
        Text = text, FontFamily = Art.MonoFont, FontWeight = FontWeights.Bold, FontSize = size,
        LineHeight = LabelLine, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
        Foreground = LabelInk, FlowDirection = flow, Width = Column,
    };

    // The runs of text a line cannot break inside: split at white space, and each ideograph on its own.
    static IEnumerable<string> Words(string text)
    {
        var start = -1;
        for (var i = 0; i <= text.Length; i++)
        {
            var end = i == text.Length || char.IsWhiteSpace(text[i]) || Ideograph(text[i]);
            if (end && start >= 0)
            {
                yield return text[start..i];
                start = -1;
            }
            if (i == text.Length) break;
            if (Ideograph(text[i])) yield return text[i].ToString();
            else if (!char.IsWhiteSpace(text[i]) && start < 0) start = i;
        }
    }

    // CJK radicals to unified ideographs (kana and CJK punctuation included), Hangul syllables, compatibility ideographs, full-width forms.
    static bool Ideograph(char c) => (int)c is >= 0x2E80 and <= 0x9FFF or >= 0xAC00 and <= 0xD7AF or >= 0xF900 and <= 0xFAFF or >= 0xFF00 and <= 0xFFEF;

    // The game's icon when its art loads, else the fallback cell (no level digit on either: the name says the level).
    static FrameworkElement IconOf(IslandModifier modifier)
    {
        var symbol = ModifierIcons.For(modifier.Id);
        if (symbol.Art is { } art && Art.Image(art) is { } source)
        {
            var image = new Image { Source = source, Width = Icon, Height = Icon, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return image;
        }
        return SymbolCell.Fallback(symbol with { Art = null, Level = 0 }, modifier.Label, Icon);
    }

    // The "+N" for the modifiers left out: a 40 DIP circle at the top of its column, no name under it.
    static FrameworkElement PlusOf(int hidden)
    {
        var column = NewColumn();
        var plus = SymbolCell.Plus(hidden, Icon, false, CellShape.Circle);
        plus.HorizontalAlignment = HorizontalAlignment.Center;
        plus.VerticalAlignment = VerticalAlignment.Top;
        column.Children.Add(plus);
        AutomationProperties.SetName(column, AutomationProperties.GetName(plus));
        return column;
    }

    static StackPanel NewColumn() => new()
    {
        Orientation = Orientation.Vertical, Width = Column, VerticalAlignment = VerticalAlignment.Top,
        FlowDirection = FlowDirection.LeftToRight, IsHitTestVisible = false,
    };
}
