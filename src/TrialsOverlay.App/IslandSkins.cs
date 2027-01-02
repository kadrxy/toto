using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// One island design: its chrome (the body's ground, rim and corner rule) and the drawing of a model. The pill keeps the morph,
/// the extent and the reported title (<see cref="IslandPill.TitleBlock"/>); a skin reports it through the pill it was made for.
/// </summary>
internal interface IIslandSkin
{
    /// <summary>The body's ground.</summary>
    Brush Back { get; }

    /// <summary>The 1 DIP rim's brush.</summary>
    Brush Rim { get; }

    /// <summary>The body's corner radius at a given height.</summary>
    double Radius(double height);

    /// <summary>
    /// True when the pill clips its content to the body's rounded rectangle (Klasik: the body is the black pill, so during a morph
    /// the content grows with it). False when the content draws its own shapes (bars, pods, a paper sheet): the body is only the
    /// extent then, and a morph must not cut those shapes with the moving rectangle.
    /// </summary>
    bool ClipsBody { get; }

    /// <summary>The content of <paramref name="model"/> (padding and the info row included).</summary>
    FrameworkElement Build(IslandModel model);
}

/// <summary>Klasik: the black pill and, under the content, the info row.</summary>
internal sealed class ClassicSkin : IIslandSkin
{
    static readonly Brush BodyBack = SpacedText.Hex("#050506");
    static readonly Brush RimInk = SpacedText.Hex("#14FFFFFF");
    static readonly Brush Soft = SpacedText.Hex("#99FFFFFF");
    static readonly Brush Faint = SpacedText.Hex("#80FFFFFF");
    static readonly Brush Muted = SpacedText.Hex("#CCFFFFFF");
    static readonly Brush Amber = SpacedText.Hex("#F5A524");
    static readonly Brush AmberBack = SpacedText.Hex("#24F5A524");
    static readonly Brush BadgeInk = SpacedText.Hex("#111111");

    readonly IslandPill pill;

    public ClassicSkin(IslandPill pill) => this.pill = pill;

    public Brush Back => BodyBack;

    public Brush Rim => RimInk;

    public double Radius(double height) => Math.Min(34, height / 2);

    public bool ClipsBody => true;

    public FrameworkElement Build(IslandModel m)
    {
        pill.TitleBlock = null;
        FrameworkElement content = m.Kind switch
        {
            IslandKind.Start => Start(m),
            IslandKind.Lobby => Lobby(m),
            _ => Compact(m),
        };
        // The info row (the info key's): a second section under the content, a thin line between.
        if (m.Info is { } info)
        {
            var stack = new StackPanel();
            stack.Children.Add(content);
            stack.Children.Add(new Border { Height = 1, Margin = new Thickness(18, 0, 18, 0), Background = RimInk });
            stack.Children.Add(InfoRow(info));
            content = stack;
        }
        return new Border { Padding = new Thickness(0, IslandPill.VerticalPadding, 0, IslandPill.VerticalPadding), Child = content };
    }

    /// <summary>
    /// Klasik's content on Klasik's black pill for a skin whose own body is clear (Şerit, Kapsül): the same padded border with its ground
    /// and corners set here and the rim over it, so the pill is drawn with the content and a morph never has to size it.
    /// </summary>
    internal FrameworkElement Framed(IslandModel m)
    {
        var content = (Border)Build(m);
        content.Background = Back;
        var rim = new Border { BorderBrush = Rim, BorderThickness = new Thickness(1), IsHitTestVisible = false };
        var grid = new Grid();
        grid.Children.Add(content);
        grid.Children.Add(rim);
        // The corners from the height the content will have, so no frame is drawn square before the first layout.
        content.Measure(new Size(double.IsInfinity(pill.Cap) ? double.PositiveInfinity : pill.Cap, double.PositiveInfinity));
        var first = Radius(content.DesiredSize.Height);
        content.CornerRadius = new CornerRadius(first);
        rim.CornerRadius = new CornerRadius(first);
        grid.SizeChanged += (_, e) =>
        {
            var radius = Radius(e.NewSize.Height);
            content.CornerRadius = new CornerRadius(radius);
            rim.CornerRadius = new CornerRadius(radius);
        };
        return grid;
    }

    // ---- the info row ----

    const double InfoPad = 22;

    // The map and the difficulty, then the result chip on a line of its own. Language text flows as the language does; the lines sit
    // on the side the language reads from.
    static FrameworkElement InfoRow(IslandInfo info)
    {
        var side = Strings.Current.RightToLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        var column = new StackPanel { Margin = new Thickness(InfoPad, 10, InfoPad, 12) };
        if (info.MapName is not null || info.Difficulty is not null)
        {
            var head = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = side };
            if (info.MapName is { } map)
            {
                var text = Text(map.ToUpper(Strings.Current.Culture), Art.SignFont, 12, FontWeights.SemiBold, Faint, true);
                text.VerticalAlignment = VerticalAlignment.Center;
                head.Children.Add(text);
            }
            if (info.Difficulty is { } badge)
            {
                var label = Text(badge.Label, Art.UiFont, 12, FontWeights.ExtraBold, BadgeInk, true);
                head.Children.Add(new Border
                {
                    Background = SpacedText.Hex(badge.Color), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 2, 8, 2),
                    Margin = new Thickness(info.MapName is null ? 0 : 10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = label,
                });
            }
            column.Children.Add(head);
        }
        if (info.Result is { } result)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = side };
            line.Margin = new Thickness(0, column.Children.Count > 0 ? 8 : 0, 0, 0);
            line.Children.Add(ResultChip(result));
            if (IslandGain.Xp(info, Art.UiFont, 13, FontWeights.Bold) is { } xp)
            {
                xp.Margin = new Thickness(10, 0, 0, 0);
                line.Children.Add(xp);
            }
            if (IslandGain.Level(info) is { } level)
            {
                level.Margin = new Thickness(8, 0, 0, 0);
                line.Children.Add(level);
            }
            column.Children.Add(line);
        }
        return column;
    }

    // The end-of-trial result: the grade in bold in the island's accent (amber), then the score. Data, so it reads left to right in every language.
    static Border ResultChip(TrialResult result)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        var grade = Data(result.Grade, Art.UiFont, 13, FontWeights.ExtraBold, Amber);
        grade.VerticalAlignment = VerticalAlignment.Center;
        var score = Data(IslandInfo.ScoreText(result.Score), Art.UiFont, 12, FontWeights.SemiBold, Muted);
        score.Margin = new Thickness(7, 0, 0, 0);
        score.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(grade);
        row.Children.Add(score);
        var chip = new Border
        {
            Background = AmberBack, Padding = new Thickness(10, 3, 10, 3), Child = row, HorizontalAlignment = HorizontalAlignment.Left,
        };
        chip.SizeChanged += (_, e) => chip.CornerRadius = new CornerRadius(e.NewSize.Height / 2);
        return chip;
    }

    // A row of cells, the one at `star` taking the room the others leave (it trims); `gap` between the cells.
    internal static Grid Cells(double gap, int star, params FrameworkElement?[] cells)
    {
        var grid = new Grid { VerticalAlignment = VerticalAlignment.Center };
        var column = 0;
        foreach (var cell in cells)
        {
            if (cell is null) continue;
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = column == star ? new GridLength(1, GridUnitType.Star) : GridLength.Auto,
            });
            cell.VerticalAlignment = VerticalAlignment.Center;
            cell.Margin = new Thickness(column == 0 ? 0 : gap, 0, 0, 0);
            Grid.SetColumn(cell, column++);
            grid.Children.Add(cell);
        }
        return grid;
    }

    FrameworkElement Compact(IslandModel m)
    {
        var title = Title(m.Title, Art.TitleFont, 18, FontWeights.Normal, Brushes.White);
        var group = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        if (m.Live) group.Children.Add(LiveDot());
        if (m.Time is { } time)
        {
            group.Children.Add(ClockIcon());
            var text = Data(time, Art.UiFont, 16, FontWeights.Bold, Brushes.White);
            text.Margin = new Thickness(6, 0, 0, 0);
            group.Children.Add(text);
        }
        var logo = Logo(30);
        var dot = group.Children.Count > 0 ? Dot() : null;
        var clock = group.Children.Count > 0 ? group : null;
        var cells = Cells(14, 1, logo, title, dot, clock);
        return new Border { Height = 46, Padding = new Thickness(9, 0, 18, 0), Child = cells };
    }

    FrameworkElement Start(IslandModel m)
    {
        var photo = new Rectangle { Width = 150, Height = 95, RadiusX = 12, RadiusY = 12, Fill = PhotoFill(m.Photo) };
        var column = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        column.Children.Add(Title(m.Title, Art.TitleFont, 28, FontWeights.Normal, Brushes.White));
        if (m.MapName is { } map)
        {
            var mapText = Text(map.ToUpper(Strings.Current.Culture), Art.SignFont, 12, FontWeights.SemiBold, Faint, true);
            mapText.Margin = new Thickness(0, 2, 0, 0);
            column.Children.Add(mapText);
        }
        if (m.Difficulty is { } badge)
        {
            var label = Text(badge.Label, Art.UiFont, 13, FontWeights.ExtraBold, BadgeInk, true);
            column.Children.Add(new Border
            {
                Background = SpacedText.Hex(badge.Color), CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0), Child = label,
            });
        }
        var cells = Cells(20, 1, photo, column);
        return new Border { Padding = new Thickness(22, 18, 22, 18), Child = cells };
    }

    FrameworkElement Lobby(IslandModel m)
    {
        var heading = Text(m.Heading ?? "", Art.UiFont, 13, FontWeights.SemiBold, Soft, true);
        var title = Title(m.Title, Art.TitleFont, 16, FontWeights.Normal, Brushes.White);
        var cells = Cells(12, 2, Logo(24), heading, title,
            m.Time is { } time ? Data(time, Art.UiFont, 14, FontWeights.Bold, Brushes.White) : null);
        return new Border { Height = 40, Padding = new Thickness(9, 0, 18, 0), Child = cells };
    }

    // ---- parts ----

    // Language text: it flows as the language does (right to left in Arabic); the layout around it never moves.
    internal static TextBlock Text(string text, FontFamily font, double size, FontWeight weight, Brush ink, bool language)
    {
        var block = new TextBlock { Text = text, FontFamily = font, FontSize = size, FontWeight = weight, Foreground = ink };
        if (language) block.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        else block.FlowDirection = FlowDirection.LeftToRight;
        return block;
    }

    // Data (a time, a score) reads left to right in every language; times keep their digit width.
    internal static TextBlock Data(string text, FontFamily font, double size, FontWeight weight, Brush ink)
    {
        var block = Text(text, font, size, weight, ink, false);
        Typography.SetNumeralAlignment(block, FontNumeralAlignment.Tabular);
        return block;
    }

    // The trial's name: the one text that may end in an ellipsis. It takes what room the cells around it leave.
    TextBlock Title(string title, FontFamily font, double size, FontWeight weight, Brush ink)
    {
        var block = Text(title, font, size, weight, ink, true);
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        block.TextWrapping = TextWrapping.NoWrap;
        pill.TitleBlock = block;
        return block;
    }

    internal static FrameworkElement Logo(double size) =>
        new Image { Source = AppLogo.Mark, Width = size, Height = size, Stretch = Stretch.Uniform };

    static FrameworkElement Dot() => new Ellipse { Width = 4, Height = 4, Fill = SpacedText.Hex("#4DFFFFFF") };

    // The red live dot with a soft halo (a radial gradient behind it, no effect).
    static FrameworkElement LiveDot()
    {
        var halo = new Ellipse
        {
            Width = 22, Height = 22, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Fill = new RadialGradientBrush(Color.FromArgb(0x66, 0xEF, 0x44, 0x44), Color.FromArgb(0, 0xEF, 0x44, 0x44)),
        };
        var dot = new Ellipse { Width = 8, Height = 8, Fill = SpacedText.Hex("#EF4444"), VerticalAlignment = VerticalAlignment.Center };
        var grid = new Grid { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        grid.Children.Add(halo);
        grid.Children.Add(dot);
        return grid;
    }

    // A clock drawn as geometry: a ring and two hands.
    static FrameworkElement ClockIcon()
    {
        var ink = SpacedText.Hex("#D9FFFFFF");
        var canvas = new Canvas { Width = 16, Height = 16 };
        canvas.Children.Add(new Ellipse { Width = 13, Height = 13, Stroke = ink, StrokeThickness = 1.6, Margin = new Thickness(1.5) });
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M8,4.6 L8,8 L10.4,9.4"), Stroke = ink, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        });
        canvas.VerticalAlignment = VerticalAlignment.Center;
        return canvas;
    }

    internal static Brush PhotoFill(string? art) =>
        art is not null && Art.Image(art) is { } image
            ? new ImageBrush(image) { Stretch = Stretch.UniformToFill }
            : SpacedText.Hex("#1C1F24");
}
