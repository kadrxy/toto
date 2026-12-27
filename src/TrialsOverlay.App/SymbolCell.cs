using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The ground of a symbol cell (public: the render harness draws cells too): a disc, a rounded box, or none (the glyph alone).</summary>
public enum CellShape { Circle, Box, Bare }

/// <summary>
/// One modifier as a symbol in a cell: the glyph's figures drawn stroke-only (2 grid units on the 24 grid, round caps and joins, no
/// fill) in the tint's ink for the ground, a level digit at the top right from level 2, the modifier's label as the accessible name.
/// A symbol is data: a cell reads left to right in every language.
/// </summary>
public static class SymbolCell
{
    static readonly Dictionary<SymbolTint, (Brush Dark, Brush Paper)> Inks = new()
    {
        [SymbolTint.None] = (SpacedText.Hex("#E8E8E8"), SpacedText.Hex("#232220")),
        [SymbolTint.Fire] = (SpacedText.Hex("#FB923C"), SpacedText.Hex("#B45309")),
        [SymbolTint.Cold] = (SpacedText.Hex("#67E8F9"), SpacedText.Hex("#0E7490")),
        [SymbolTint.Psy] = (SpacedText.Hex("#C4B5FD"), SpacedText.Hex("#6D28D9")),
        [SymbolTint.Toxic] = (SpacedText.Hex("#86EFAC"), SpacedText.Hex("#15803D")),
        [SymbolTint.Deadly] = (SpacedText.Hex("#F87171"), SpacedText.Hex("#B91C1C")),
        [SymbolTint.Prime] = (SpacedText.Hex("#F5A524"), SpacedText.Hex("#92400E")),
        [SymbolTint.Off] = (SpacedText.Hex("#9CA3AF"), SpacedText.Hex("#6B7280")),
    };

    static readonly Brush DarkGround = SpacedText.Hex("#14FFFFFF");
    static readonly Brush PaperGround = SpacedText.Hex("#14232220");
    static readonly Brush DarkLevel = SpacedText.Hex("#F5A524");
    static readonly Brush PaperLevel = SpacedText.Hex("#92400E");
    static readonly Brush DarkPlus = SpacedText.Hex("#CCFFFFFF");
    static readonly Brush PaperPlus = SpacedText.Hex("#232220");

    // A glyph's parsed figures, kept per name (frozen geometry).
    static readonly Dictionary<string, Geometry[]> Figures = new(StringComparer.Ordinal);

    /// <summary>The tint's ink on the dark pill or on paper.</summary>
    public static Brush SymbolInk(SymbolTint tint, bool paper) =>
        paper ? Inks[tint].Paper : Inks[tint].Dark;

    /// <summary>The modifier's cell: <paramref name="cell"/> square, its glyph <paramref name="glyph"/> square in the middle.</summary>
    public static FrameworkElement Create(IslandModifier modifier, double cell, double glyph, bool paper, CellShape shape) =>
        Create(ModifierIcons.For(modifier.Id), modifier.Label, cell, glyph, paper, shape);

    /// <summary>A cell for a symbol itself (the harness's icon sheet), named <paramref name="name"/>.</summary>
    public static FrameworkElement Create(ModifierSymbol symbol, string name, double cell, double glyph, bool paper, CellShape shape)
    {
        var root = Ground(cell, paper, shape);
        root.Children.Add(Glyph(symbol, glyph, paper));
        if (symbol.Level >= 2)
        {
            var digit = Label(symbol.Level.ToString(System.Globalization.CultureInfo.InvariantCulture), 8, FontWeights.ExtraBold, paper ? PaperLevel : DarkLevel);
            digit.HorizontalAlignment = HorizontalAlignment.Right;
            digit.VerticalAlignment = VerticalAlignment.Top;
            digit.Margin = new Thickness(0, 0, 1.5, 0);
            root.Children.Add(digit);
        }
        AutomationProperties.SetName(root, name);
        return root;
    }

    /// <summary>The "+N" cell that stands for the <paramref name="hidden"/> symbols a row has no room for.</summary>
    public static FrameworkElement Plus(int hidden, double cell, bool paper, CellShape shape)
    {
        var root = Ground(cell, paper, shape);
        var text = Label("+" + hidden.ToString(System.Globalization.CultureInfo.InvariantCulture), 10, FontWeights.Bold, paper ? PaperPlus : DarkPlus);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.VerticalAlignment = VerticalAlignment.Center;
        root.Children.Add(text);
        // A text wider than its cell (two digits in a small cell) gets a cell as wide as the text plus 4 DIP.
        text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        if (text.DesiredSize.Width > cell) root.Width = text.DesiredSize.Width + 4;
        AutomationProperties.SetName(root, text.Text);
        return root;
    }

    static readonly Brush FallbackBack = SpacedText.Hex("#1A1A1A");
    static readonly Brush FallbackRim = SpacedText.Hex("#59FFFFFF");
    static readonly Brush FallbackInk = SpacedText.Hex("#E8E8E8");

    /// <summary>
    /// The cell of a modifier with no game art: a dark disc with a white 35 % rim (1.5 DIP), the glyph stroked in light grey at 22 DIP
    /// and a level digit at the top right from level 2 (<see cref="ModifierSymbol.DigitLevel"/>), <paramref name="name"/> as the accessible name.
    /// </summary>
    public static FrameworkElement Fallback(ModifierSymbol symbol, string name, double cell)
    {
        var root = new Grid { Width = cell, Height = cell, FlowDirection = FlowDirection.LeftToRight, IsHitTestVisible = false };
        root.Children.Add(new Ellipse { Fill = FallbackBack, Stroke = FallbackRim, StrokeThickness = 1.5, Margin = new Thickness(0.75) });
        var canvas = new Canvas { Width = 24, Height = 24 };
        foreach (var figure in FiguresOf(symbol.Glyph))
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = figure, Stroke = FallbackInk, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, Fill = null,
            });
        root.Children.Add(new Viewbox { Width = 22, Height = 22, Stretch = Stretch.Uniform, Child = canvas, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        if (symbol.DigitLevel >= 2)
        {
            var digit = Label(symbol.DigitLevel.ToString(System.Globalization.CultureInfo.InvariantCulture), 10, FontWeights.ExtraBold, DarkLevel);
            digit.HorizontalAlignment = HorizontalAlignment.Right;
            digit.VerticalAlignment = VerticalAlignment.Top;
            digit.Margin = new Thickness(0, 1, 2, 0);
            root.Children.Add(digit);
        }
        AutomationProperties.SetName(root, name);
        return root;
    }

    static Grid Ground(double cell, bool paper, CellShape shape)
    {
        var root = new Grid { Width = cell, Height = cell, FlowDirection = FlowDirection.LeftToRight, IsHitTestVisible = false };
        var ground = paper ? PaperGround : DarkGround;
        if (shape == CellShape.Circle) root.Children.Add(new Ellipse { Fill = ground });
        else if (shape == CellShape.Box) root.Children.Add(new Border { Background = ground, CornerRadius = new CornerRadius(cell / 4) });
        return root;
    }

    static TextBlock Label(string text, double size, FontWeight weight, Brush ink) => new()
    {
        Text = text, FontFamily = Art.UiFont, FontSize = size, FontWeight = weight, Foreground = ink, FlowDirection = FlowDirection.LeftToRight,
    };

    // The glyph's figures on their 24 grid, scaled to <size>: the stroke scales with them.
    static FrameworkElement Glyph(ModifierSymbol symbol, double size, bool paper)
    {
        var ink = SymbolInk(symbol.Tint, paper);
        var canvas = new Canvas { Width = 24, Height = 24 };
        foreach (var figure in FiguresOf(symbol.Glyph))
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = figure, Stroke = ink, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, Fill = null,
            });
        return new Viewbox { Width = size, Height = size, Stretch = Stretch.Uniform, Child = canvas, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    /// <summary>The parsed, frozen figures of a glyph (the harness draws the sheet and checks the bounds through it).</summary>
    internal static Geometry[] FiguresOf(string glyph)
    {
        if (Figures.TryGetValue(glyph, out var kept)) return kept;
        var parsed = ModifierGlyphs.Figures(glyph).Select(data =>
        {
            var geometry = Geometry.Parse(data);
            geometry.Freeze();
            return geometry;
        }).ToArray();
        Figures[glyph] = parsed;
        return parsed;
    }
}
