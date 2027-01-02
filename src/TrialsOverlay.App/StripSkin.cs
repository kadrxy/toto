using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Şerit: one 34 DIP bar (corner radius 17, its own ground and rim) for every kind, drawn inside the pill's 4 DIP vertical
/// padding; the body behind it is clear.
/// </summary>
internal sealed class StripSkin : IIslandSkin
{
    const double BarHeight = 34, Gap = 10, PadRight = 12;

    static readonly Brush BarBack = SpacedText.Hex("#030303");
    static readonly Brush BarRim = SpacedText.Hex("#0FFFFFFF");
    static readonly Brush SepInk = SpacedText.Hex("#2C2C2C");
    static readonly Brush Amber = SpacedText.Hex("#F5A623");
    static readonly Brush Grey = SpacedText.Hex("#BDBDBD");
    static readonly Brush MapInk = SpacedText.Hex("#A9A9A9");
    static readonly Brush BadgeInk = SpacedText.Hex("#1B1B1B");
    static readonly Brush Live = SpacedText.Hex("#E5484D");
    static readonly Brush LiveHalo = SpacedText.Hex("#66E5484D");
    static readonly Brush LiveHaloEnd = SpacedText.Hex("#00E5484D");
    static readonly Brush Faint = SpacedText.Hex("#99FFFFFF");

    readonly IslandPill pill;

    public StripSkin(IslandPill pill)
    {
        this.pill = pill;
    }

    // The bar carries its own ground, rim and corners: the body is clear.
    public Brush Back => Brushes.Transparent;

    public Brush Rim => Brushes.Transparent;

    public double Radius(double height) => 0;

    // What is drawn has its own shape; the body is only the extent, so a morph never cuts a bar's caps.
    public bool ClipsBody => false;

    public FrameworkElement Build(IslandModel m)
    {
        pill.TitleBlock = null;
        var bar = m.Kind switch
        {
            IslandKind.Start => Start(m),
            IslandKind.Lobby => Lobby(m),
            _ => Compact(m),
        };
        return new Border { Padding = new Thickness(0, IslandPill.VerticalPadding, 0, IslandPill.VerticalPadding), Child = bar };
    }

    // ---- the kinds ----

    FrameworkElement Compact(IslandModel m)
    {
        var info = m.Info;
        var title = Title(m.Title);
        var stage = info?.Stage is { } n
            ? ClassicSkin.Text(WindowText.EscalationStage(n).ToUpper(Strings.Current.Culture), Art.SignFont, 12, FontWeights.Normal, MapInk, true)
            : null;
        var cells = new List<FrameworkElement?> { ClassicSkin.Logo(22), title, stage, info?.Difficulty is { } badge ? Badge(badge) : null };
        FrameworkElement? clock = null;
        if (m.Time is { } time) clock = TimeGroup(m.Live ? LiveDot() : ClockGlyph(), m.Live ? 6 : 5, time);
        Group(cells, clock);
        Group(cells, info?.Result is { } result ? Result(info, result) : null, IslandGain.Level(info));
        return Bar(cells, title, 7);
    }

    FrameworkElement Start(IslandModel m)
    {
        var photo = new Rectangle { Width = 44, Height = 24, RadiusX = 12, RadiusY = 12, Fill = ClassicSkin.PhotoFill(m.Photo) };
        var cells = new List<FrameworkElement?> { photo, Title(m.Title) };
        var map = m.MapName is { } name
            ? ClassicSkin.Text(name.ToUpper(Strings.Current.Culture), Art.SignFont, 12, FontWeights.Normal, MapInk, true)
            : null;
        Group(cells, map, m.Difficulty is { } badge ? Badge(badge) : null);
        return Bar(cells, (TextBlock)cells[1]!, 5);
    }

    FrameworkElement Lobby(IslandModel m)
    {
        var info = m.Info;
        var heading = ClassicSkin.Text(m.Heading ?? WindowText.LastTrialLabel, Art.UiFont, 11, FontWeights.Normal, Faint, true);
        var title = Title(m.Title);
        var cells = new List<FrameworkElement?> { ClassicSkin.Logo(22), heading, title };
        Group(cells, m.Time is { } time ? TimeGroup(ClockGlyph(), 5, time) : null);
        Group(cells, info?.Result is { } result ? Result(info, result) : null, IslandGain.Level(info));
        return Bar(cells, title, 7);
    }

    // ---- the bar ----

    // The bar: the cells in one row. Under the cap the title gives up its room (an ellipsis).
    static FrameworkElement Bar(List<FrameworkElement?> cells, TextBlock title, double padLeft)
    {
        var row = cells.OfType<FrameworkElement>().ToList();
        const double height = BarHeight;
        var grid = ClassicSkin.Cells(Gap, row.IndexOf(title), row.ToArray());
        grid.Margin = new Thickness(padLeft, 0, PadRight, 0);
        var bar = new Grid { Height = height, HorizontalAlignment = HorizontalAlignment.Center };
        bar.Children.Add(new Border { Background = BarBack, CornerRadius = new CornerRadius(height / 2) });
        bar.Children.Add(grid);
        bar.Children.Add(new Border { BorderBrush = BarRim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(height / 2), IsHitTestVisible = false });
        bar.FlowDirection = FlowDirection.LeftToRight;
        return bar;
    }

    // A separator and its cells, only when there are cells (no empty separator).
    static void Group(List<FrameworkElement?> cells, params FrameworkElement?[] group)
    {
        var present = group.OfType<FrameworkElement>().ToList();
        if (present.Count == 0) return;
        cells.Add(Sep());
        cells.AddRange(present);
    }

    // ---- parts ----

    TextBlock Title(string text)
    {
        var block = ClassicSkin.Text(text, Art.TitleFont, 15, FontWeights.Normal, Brushes.White, true);
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        block.TextWrapping = TextWrapping.NoWrap;
        pill.TitleBlock = block;
        return block;
    }

    static FrameworkElement Sep() => new Rectangle { Width = 1, Height = 16, Fill = SepInk };

    internal static FrameworkElement Badge(DifficultyBadge badge) => new Border
    {
        Background = SpacedText.Hex(badge.Color), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 2),
        Child = ClassicSkin.Text(badge.Label, Art.SignFont, 12, FontWeights.Normal, BadgeInk, true),
    };

    // The dot or the clock glyph, then the time (data: left to right in every language).
    internal static FrameworkElement TimeGroup(FrameworkElement lead, double space, string time)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        lead.VerticalAlignment = VerticalAlignment.Center;
        var text = ClassicSkin.Data(time, Art.UiFont, 14, FontWeights.Bold, Brushes.White);
        text.Margin = new Thickness(space, 0, 0, 0);
        text.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(lead);
        row.Children.Add(text);
        return row;
    }

    // The 7 DIP red dot with a soft halo (a radial gradient behind it, no effect).
    internal static FrameworkElement LiveDot()
    {
        var grid = new Grid { Width = 7, Height = 7 };
        grid.Children.Add(new Ellipse
        {
            Width = 19, Height = 19, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Fill = new RadialGradientBrush(((SolidColorBrush)LiveHalo).Color, ((SolidColorBrush)LiveHaloEnd).Color),
        });
        grid.Children.Add(new Ellipse { Fill = Live });
        return grid;
    }

    // The clock of an ended run: a ring and two hands on the 24 grid, drawn 14 DIP.
    internal static FrameworkElement ClockGlyph()
    {
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(new Ellipse { Width = 18, Height = 18, Stroke = Grey, StrokeThickness = 2.2, Margin = new Thickness(3) });
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M12,7 L12,12 L15,14"), Stroke = Grey, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        });
        return new Viewbox { Width = 14, Height = 14, Stretch = Stretch.Uniform, Child = canvas };
    }

    // The grade in the island's amber, then the score and the XP; data, left to right in every language.
    static FrameworkElement Result(IslandInfo info, TrialResult result)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        var grade = ClassicSkin.Data(result.Grade, Art.TitleFont, 15, FontWeights.Normal, Amber);
        var score = ClassicSkin.Data(IslandInfo.ScoreText(result.Score), Art.MonoFont, 14, FontWeights.Bold, Brushes.White);
        grade.VerticalAlignment = VerticalAlignment.Center;
        score.VerticalAlignment = VerticalAlignment.Center;
        score.Margin = new Thickness(6, 0, 0, 0);
        row.Children.Add(grade);
        row.Children.Add(score);
        if (IslandGain.Xp(info, Art.MonoFont, 14, FontWeights.Bold) is { } xp)
        {
            xp.Margin = new Thickness(9, 0, 0, 0);
            row.Children.Add(xp);
        }
        return row;
    }
}
