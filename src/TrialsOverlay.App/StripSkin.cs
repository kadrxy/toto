using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Şerit: one 34 DIP bar (corner radius 17, its own ground and rim) for Compact, Start, Lobby and Saved, drawn inside the pill's
/// 4 DIP vertical padding; the body behind it is clear. The rich, short-lived kinds (Found and Candidates expanded, Entry, RefEntry)
/// draw Klasik's content on Klasik's black pill, chrome included (spec ruling), so the bar never has to hold tiles and slots.
/// </summary>
internal sealed class StripSkin : IIslandSkin
{
    const double BarHeight = 34, Gap = 10, PadRight = 12, CodeLeast = 48;

    static readonly Brush BarBack = SpacedText.Hex("#030303");
    static readonly Brush BarRim = SpacedText.Hex("#0FFFFFFF");
    static readonly Brush SepInk = SpacedText.Hex("#2C2C2C");
    static readonly Brush Amber = SpacedText.Hex("#F5A623");
    static readonly Brush AmberBack = SpacedText.Hex("#3A2908");
    static readonly Brush Grey = SpacedText.Hex("#BDBDBD");
    static readonly Brush KeyRim = SpacedText.Hex("#555555");
    static readonly Brush MapInk = SpacedText.Hex("#A9A9A9");
    static readonly Brush BadgeInk = SpacedText.Hex("#1B1B1B");
    static readonly Brush Live = SpacedText.Hex("#E5484D");
    static readonly Brush LiveHalo = SpacedText.Hex("#66E5484D");
    static readonly Brush LiveHaloEnd = SpacedText.Hex("#00E5484D");
    static readonly Brush Faint = SpacedText.Hex("#99FFFFFF");
    static readonly Brush GreenInk = SpacedText.Hex("#7BD88A");
    static readonly Brush GreenBack = SpacedText.Hex("#297BD88A");

    readonly IslandPill pill;
    readonly ClassicSkin classic;

    public StripSkin(IslandPill pill)
    {
        this.pill = pill;
        classic = new ClassicSkin(pill);
    }

    // The bar carries its own ground, rim and corners: the body is clear.
    public Brush Back => Brushes.Transparent;

    public Brush Rim => Brushes.Transparent;

    public double Radius(double height) => 0;

    // The bar and Klasik's rich pill are the shapes; the body is only the extent, so a morph never cuts a bar's caps.
    public bool ClipsBody => false;

    public FrameworkElement Build(IslandModel m)
    {
        if (m.Kind is IslandKind.Found or IslandKind.Candidates or IslandKind.Entry or IslandKind.RefEntry) return Rich(m);
        pill.TitleBlock = null;
        pill.CodeLineBlock = null;
        pill.FieldTrimmed = false;
        var bar = m.Kind switch
        {
            IslandKind.Start => Start(m),
            IslandKind.Saved => Saved(m),
            IslandKind.Lobby => Lobby(m),
            _ => Compact(m),
        };
        return new Border { Padding = new Thickness(0, IslandPill.VerticalPadding, 0, IslandPill.VerticalPadding), Child = bar };
    }

    // Klasik's content on Klasik's black pill (its ground, rim and corners drawn with the content, see ClassicSkin.Framed).
    FrameworkElement Rich(IslandModel m) => classic.Framed(m);

    // ---- the kinds ----

    FrameworkElement Compact(IslandModel m)
    {
        var info = m.Info;
        var title = Title(m.Title);
        var cells = new List<FrameworkElement?> { ClassicSkin.Logo(22), title, info?.Difficulty is { } badge ? Badge(badge) : null };
        FrameworkElement? clock = null;
        if (m.Time is { } time) clock = TimeGroup(m.Live ? LiveDot() : ClockGlyph(), m.Live ? 6 : 5, time);
        Group(cells, clock);
        TextBlock? line = null;
        FrameworkElement? code = null;
        if (m.Symbols is { Count: > 0 } symbols) code = SymbolStrip.Build(symbols, 18, 3, false);
        else if (m.CodeText is { } text) code = line = ClassicSkin.Data(text, Art.MonoFont, 13, FontWeights.Bold, Brushes.White);
        Group(cells, code, m.Chip is { } chip ? Chip(chip, Amber, AmberBack) : null);
        Group(cells, info?.Result is { } result ? Result(result) : null);
        return Bar(cells, title, line, 7, KeyCap(m.OpenKey));
    }

    FrameworkElement Start(IslandModel m)
    {
        var photo = new Rectangle { Width = 44, Height = 24, RadiusX = 12, RadiusY = 12, Fill = ClassicSkin.PhotoFill(m.Photo) };
        var cells = new List<FrameworkElement?> { photo, Title(m.Title) };
        var map = m.MapName is { } name
            ? ClassicSkin.Text(name.ToUpper(Strings.Current.Culture), Art.SignFont, 12, FontWeights.Normal, MapInk, true)
            : null;
        Group(cells, map, m.Difficulty is { } badge ? Badge(badge) : null);
        return Bar(cells, (TextBlock)cells[1]!, null, 5, null);
    }

    FrameworkElement Lobby(IslandModel m)
    {
        var info = m.Info;
        var heading = ClassicSkin.Text(m.Heading ?? WindowText.LastTrialLabel, Art.UiFont, 11, FontWeights.Normal, Faint, true);
        var title = Title(m.Title);
        var cells = new List<FrameworkElement?> { ClassicSkin.Logo(22), heading, title };
        Group(cells, m.Time is { } time ? TimeGroup(ClockGlyph(), 5, time) : null);
        if (m.SavedChip is { } saved) cells.Add(Chip(saved, GreenInk, GreenBack));
        Group(cells, info?.Result is { } result ? Result(result) : null);
        return Bar(cells, title, null, 7, KeyCap(m.OpenKey));
    }

    FrameworkElement Saved(IslandModel m)
    {
        var heading = ClassicSkin.Text(m.Heading ?? "", Art.UiFont, 13, FontWeights.Bold, GreenInk, true);
        var cells = new List<FrameworkElement?> { CheckCircle(), heading };
        TextBlock? line = null;
        if (m.Symbols is { Count: > 0 } symbols) cells.Add(SymbolStrip.Build(symbols, 18, 3, false));
        else if (m.CodeText is { } text) cells.Add(line = ClassicSkin.Data(text, Art.MonoFont, 13, FontWeights.Bold, Brushes.White));
        if (m.NoSeedChip is { } chip) cells.Add(Chip(chip, GreenInk, GreenBack));
        Group(cells, m.Time is { } time ? ClassicSkin.Data(time, Art.UiFont, 14, FontWeights.Bold, Brushes.White) : null);
        return Bar(cells, null, line, 7, null);
    }

    // ---- the bar ----

    // The bar: the cells in one row with the keycap at its end. Under the cap the room is given up in this order: the one-line code first
    // (an ellipsis, at its least CodeLeast), the title last.
    FrameworkElement Bar(List<FrameworkElement?> cells, TextBlock? title, TextBlock? line, double padLeft, FrameworkElement? key)
    {
        var padding = padLeft + PadRight;
        var row = cells.OfType<FrameworkElement>().ToList();
        if (key is not null) row.Add(key);
        if (line is not null) FitCode(line, padding, row);
        var grid = ClassicSkin.Cells(Gap, title is null ? -1 : row.IndexOf(title), row.ToArray());
        grid.Margin = new Thickness(padLeft, 0, PadRight, 0);
        var bar = new Grid { Height = BarHeight, HorizontalAlignment = HorizontalAlignment.Center };
        bar.Children.Add(new Border { Background = BarBack, CornerRadius = new CornerRadius(BarHeight / 2) });
        bar.Children.Add(grid);
        bar.Children.Add(new Border { BorderBrush = BarRim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(BarHeight / 2), IsHitTestVisible = false });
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

    static double Width(FrameworkElement cell)
    {
        cell.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return cell.DesiredSize.Width;
    }

    // The one-line code of the Compact bar or the Saved bar: it ends in an ellipsis once the title at its natural width and the other cells
    // leave it too little room (never below CodeLeast), so the title is the last to give; the body never passes the cap.
    void FitCode(TextBlock line, double padding, List<FrameworkElement> row)
    {
        var natural = Width(line);
        // The pill rounds its layout to device pixels (at 100 %), so each cell, the code included, can lay out up to a pixel wider than it
        // measures here; the code gives that up as well, or the title (the bar's star column) would lose it and end in an ellipsis with room
        // to spare (a long code under "Kasayı Boşalt" at 720p100). Drawn at another size nothing rounds, and the code takes exactly its room.
        var pixel = pill.UseLayoutRounding ? 1 / VisualTreeHelper.GetDpi(pill).DpiScaleX : 0;
        var used = padding + row.Where(c => !ReferenceEquals(c, line)).Sum(Width) + Gap * (row.Count - 1) + pixel * row.Count;
        line.TextWrapping = TextWrapping.NoWrap;
        line.TextTrimming = TextTrimming.CharacterEllipsis;
        // A code that does not fit gets exactly the room (a trimmed TextBlock reports only the width of the characters that fit, which leaves
        // the bar a glyph or two short of the cap).
        var room = Math.Max(Math.Min(CodeLeast, natural), pill.Limit - used);
        if (natural > room) line.Width = room;
        pill.CodeLineBlock = line;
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

    internal static Border Chip(string text, Brush ink, Brush back)
    {
        var chip = new Border { Background = back, Padding = new Thickness(8, 3, 8, 3), Child = ClassicSkin.Text(text, Art.UiFont, 12, FontWeights.Bold, ink, true) };
        chip.SizeChanged += (_, e) => chip.CornerRadius = new CornerRadius(e.NewSize.Height / 2);
        return chip;
    }

    internal static FrameworkElement? KeyCap(string? name) => name is null ? null : new Border
    {
        BorderBrush = KeyRim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 1, 4, 1),
        Child = ClassicSkin.Data(name, Art.UiFont, 10, FontWeights.Bold, Grey),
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

    internal static FrameworkElement CheckCircle()
    {
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M7,12.5 L10.5,16 L17,8.5"), Stroke = GreenInk, StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        });
        var grid = new Grid { Width = 18, Height = 18 };
        grid.Children.Add(new Ellipse { Fill = GreenBack });
        grid.Children.Add(new Viewbox { Width = 12, Height = 12, Stretch = Stretch.Uniform, Child = canvas });
        return grid;
    }

    // The grade in the island's amber, then the score; data, left to right in every language.
    static FrameworkElement Result(TrialResult result)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        var grade = ClassicSkin.Data(result.Grade, Art.TitleFont, 15, FontWeights.Normal, Amber);
        var score = ClassicSkin.Data(IslandInfo.ScoreText(result.Score), Art.MonoFont, 14, FontWeights.Bold, Brushes.White);
        grade.VerticalAlignment = VerticalAlignment.Center;
        score.VerticalAlignment = VerticalAlignment.Center;
        score.Margin = new Thickness(6, 0, 0, 0);
        row.Children.Add(grade);
        row.Children.Add(score);
        return row;
    }
}
