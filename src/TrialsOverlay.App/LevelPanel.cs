using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The player's level over the game (<see cref="LevelView"/>, İlerleme's own state): the prestige, the level, its bar (blue: what was
/// there, yellow: what the last trial gave) and how many trials are left to the next level. Five looks (Ayarlar &gt; Tasarım):
/// <see cref="LevelDesign.Plate"/> is the modifier panel's dark plate, <see cref="LevelDesign.Capsule"/> the island's black pods,
/// <see cref="LevelDesign.Ring"/> a disc with the bar around it, <see cref="LevelDesign.Bar"/> a bar as the game draws its own, clear
/// around it, and <see cref="LevelDesign.Paper"/> the game's evaluation sheet. A level that went up draws a yellow edge (the sheet: its
/// stamp). At the last level the next prestige stands in place of the numbers. Numbers read left to right in every language. Code-built,
/// no effects; the window that shows it is the host's business (<see cref="ExtentChanged"/> gives the drawn size).
/// </summary>
public sealed class LevelPanel : ContentControl, IOverlayContent
{
    const double PlateWidth = 336, RingSize = 96, PaperWidth = 300, PaperHeight = 106, TapeRise = 3;

    static readonly Duration GrowTime = new(TimeSpan.FromMilliseconds(500));

    static readonly Brush PlateBrush = SpacedText.Hex("#B8000000");
    static readonly Brush DiscBrush = SpacedText.Hex("#C7000000");
    static readonly Brush RimBrush = SpacedText.Hex("#1AFFFFFF");
    static readonly Brush PodBrush = SpacedText.Hex("#030303");
    static readonly Brush PodRim = SpacedText.Hex("#0FFFFFFF");
    static readonly Brush Ink = SpacedText.Hex("#D9FFFFFF");
    static readonly Brush Dim = SpacedText.Hex("#99FFFFFF");
    static readonly Brush Yellow = SpacedText.Hex("#FFD21F");
    static readonly Brush Gold = SpacedText.Hex("#F2A71B");
    static readonly Brush GoldLine = SpacedText.Hex("#59F2A71B");
    static readonly Brush ShieldFill = SpacedText.Hex("#120D04");
    static readonly Brush DiamondFill = SpacedText.Hex("#060606");
    static readonly Brush DiamondEdge = SpacedText.Hex("#8FB2CF");
    static readonly Brush PaperInk = SpacedText.Hex("#2B2A28");
    static readonly Brush PaperRule = SpacedText.Hex("#59000000");
    static readonly Brush PaperRed = SpacedText.Hex("#C8282D");
    static readonly Brush StampBack = SpacedText.Hex("#E6DEDBD5");
    static readonly Brush TapeBrush = SpacedText.Hex("#D9B9AB8E");
    static readonly Brush PaperBrush = new LinearGradientBrush
    {
        StartPoint = new Point(0, 0), EndPoint = new Point(1, 0.35),
        GradientStops = { new GradientStop(Color.FromRgb(0xDF, 0xDD, 0xD8), 0), new GradientStop(Color.FromRgb(0xCF, 0xCD, 0xC7), 0.6), new GradientStop(Color.FromRgb(0xD9, 0xD7, 0xD1), 1) },
    }.Frozen();
    static readonly Brush StainBrush = new RadialGradientBrush(Color.FromArgb(0x29, 0xAA, 0x14, 0x14), Color.FromArgb(0, 0xAA, 0x14, 0x14)).Frozen();

    static readonly Geometry ShieldFigure = Geometry.Parse("M4,3 h32 v24 L20,41 4,27 z").Frozen();
    static readonly Geometry ShieldLine = Geometry.Parse("M8,7 h24 v18.4 L20,35.6 8,25.4 z").Frozen();
    static readonly Geometry DiamondFigure = Geometry.Parse("M22,3 L41,22 22,41 3,22 z").Frozen();
    // The sheet's cut edge, on its 300 x 106.
    static readonly Geometry SheetFigure = Geometry.Parse("M0,3.2 L9,0 165,1.6 297,0 300,42.4 297.9,103.9 180,106 6,104.5 1.8,63.6 z").Frozen();
    static readonly Geometry FlagFigure = ProgressParts.Figure("M4,22 V4 c4,-3 8,3 16,0 v11 c-8,3 -12,-3 -16,0");
    static readonly Geometry RiseFigure = ProgressParts.Figure("M5,12 l7,-7 7,7 M12,5 v14");

    readonly Grid body;

    public LevelPanel()
    {
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        IsHitTestVisible = false;
        Focusable = false;
        body = new Grid { FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        Content = body;
    }

    /// <summary>The drawn part, with no background of its own.</summary>
    public FrameworkElement Body => body;

    /// <summary>The last <see cref="Show"/>'s view and look; null before the first.</summary>
    public (LevelView View, LevelDesign Design)? Shown { get; private set; }

    /// <summary>The body's size at 100 % in its own DIPs, unrounded: what the fit reads.</summary>
    public Size Natural { get; private set; }

    /// <summary>The drawn size over the 100 % size.</summary>
    public double Scale { get; private set; } = 1;

    /// <summary>The bar of the last <see cref="Show"/>.</summary>
    public LevelMeter? Meter { get; private set; }

    public event Action<Size>? ExtentChanged;

    /// <summary>
    /// Draws <paramref name="view"/> in <paramref name="design"/> and the active language at <paramref name="factor"/>, smaller where it
    /// would not fit <paramref name="room"/> (the game's area in DIPs; null: no fit), and raises <see cref="ExtentChanged"/> once.
    /// <paramref name="grow"/>: the yellow part grows from nothing (half a second).
    /// </summary>
    public void Show(LevelView view, LevelDesign design, double factor = 1, Size? room = null, bool grow = false)
    {
        body.Children.Clear();
        body.LayoutTransform = null;
        BodyFit.Round(this, false);
        body.Children.Add(design switch
        {
            LevelDesign.Capsule => Capsule(view),
            LevelDesign.Ring => Ring(view),
            LevelDesign.Bar => Bar(view),
            LevelDesign.Paper => Paper(view),
            _ => Plate(view),
        });
        BodyFit.MeasureAfter(this, new UIElement[] { body });
        (Natural, Scale) = BodyFit.Fit(this, body, room, factor);
        Shown = (view, design);
        if (grow && view.Latest > 0)
            Meter?.BeginAnimation(LevelMeter.LatestProperty,
                new DoubleAnimation(0, view.Latest, GrowTime) { EasingFunction = Motion.OutCurve, FillBehavior = FillBehavior.Stop });
        ExtentChanged?.Invoke(body.DesiredSize);
    }

    // ---- the five looks ----

    // The modifier panel's plate: the shield over the level in one of its cells, the numbers and the bar beside it.
    FrameworkElement Plate(LevelView view)
    {
        var name = Upper(WindowText.ProgressLevel) + " " + Digits(view.Level);
        var flow = ModifierPanel.FlowOf(name);
        var label = Line(name, Art.MonoFont, ModifierPanel.LabelSizeFor(name, flow), Ink);
        label.TextAlignment = TextAlignment.Center;
        label.TextWrapping = TextWrapping.Wrap;
        label.LineHeight = ModifierPanel.LabelLine;
        label.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        label.Margin = new Thickness(0, ModifierPanel.LabelGap, 0, 0);
        var cell = new StackPanel { Width = ModifierPanel.Column, Children = { Shield(40, view.Prestige), label } };

        var top = Sides(view.Top ? NextPrestige(view, 13) : Sum(view, Art.MonoFont, 13, " " + WindowText.ProgressXp, Ink, Dim),
            view.Raised ? Risen(view.Level, 13) : null);
        var meter = Measure(view, MeterLook.Round, PlateWidth - 2 - 2 * ModifierPanel.Inset - ModifierPanel.Column - ModifierPanel.Gap - 8, 9);
        meter.Margin = new Thickness(0, 7, 0, 8);
        var side = new StackPanel { Margin = new Thickness(ModifierPanel.Gap, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Children = { top, meter } };
        if (!view.Top) side.Children.Add(Sides(Next(view, 11, true), Gain(view, 11)));
        Grid.SetColumn(side, 1);
        return new Border
        {
            Background = PlateBrush, BorderBrush = view.Raised ? Yellow : RimBrush, BorderThickness = new Thickness(ModifierPanel.Rim),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(ModifierPanel.Inset),
            Child = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() },
                Children = { cell, side },
            },
        };
    }

    // The Kapsül island's black pods: the level and its bar, then the gain or the way to the next level.
    FrameworkElement Capsule(LevelView view)
    {
        var level = Line(Digits(view.Level), Art.UiFont, 15, Brushes.White);
        level.Margin = new Thickness(8, 0, 8, 0);
        var meter = Measure(view, MeterLook.Round, 110, 7);
        var main = Row(Shield(23, view.Prestige), level, meter);
        if (!view.Top)
        {
            var sum = Sum(view, Art.MonoFont, 12, "", Ink, Dim);
            sum.Margin = new Thickness(8, 0, 0, 0);
            main.Children.Add(sum);
        }
        var second = Row();
        second.Children.Add(view.Top ? NextPrestige(view, 13) : (FrameworkElement?)Gain(view, 13) ?? Next(view, 12, false));
        if (view.Raised)
        {
            var chip = IslandGain.LevelChip(view.Level);
            chip.Margin = new Thickness(8, 0, -5, 0);
            second.Children.Add(chip);
        }
        var pod = Pod(second, 13);
        pod.Margin = new Thickness(7, 0, 0, 0);
        return Row(Pod(main, 8), pod);
    }

    // A dark disc with the bar around the level, the shield on its lower edge and one line under it.
    FrameworkElement Ring(LevelView view)
    {
        var meter = Measure(view, MeterLook.Ring, RingSize - 12, RingSize - 12);
        var level = Line(Digits(view.Level), Art.UiFont, 29, Brushes.White);
        level.HorizontalAlignment = HorizontalAlignment.Center;
        level.Margin = new Thickness(0, 0, 0, 10);
        var shield = Shield(30, view.Prestige);
        shield.VerticalAlignment = VerticalAlignment.Bottom;
        var disc = new Grid
        {
            Width = RingSize, Height = RingSize, HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                new Ellipse { Fill = DiscBrush, Stroke = view.Raised ? Yellow : RimBrush, StrokeThickness = 1 }, meter, level, shield,
            },
        };
        FrameworkElement line = view.Top ? NextPrestige(view, 11) : Gain(view, 11) ?? Sum(view, Art.MonoFont, 11, "", Ink, Dim);
        return new StackPanel
        {
            Children =
            {
                disc,
                new Border
                {
                    Background = PlateBrush, BorderBrush = RimBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 5, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, Child = line,
                },
            },
        };
    }

    // The game's own bar: a hatched strip with four marks, clear around it, every text with a black edge.
    FrameworkElement Bar(LevelView view)
    {
        var diamond = Diamond(34, view.Level, view.Raised ? Yellow : DiamondEdge);
        diamond.Margin = new Thickness(0, 0, 7, 0);
        var meter = Measure(view, MeterLook.Game, 308, 11);
        FrameworkElement left, right;
        if (view.Top) (left, right) = (Edged(PrestigeText(view), Brushes.White), Row());
        else
        {
            left = Edged(Mark(view) + Digits(view.Xp) + " / " + Digits(view.Need), Brushes.White);
            right = GainText(view, true) is { } gain ? Edged(gain, Yellow) : Row(EdgedFigure.Icon(FlagFigure, 12, Brushes.White), Edged(NextText(view), Brushes.White));
            if (right is StackPanel row) ((FrameworkElement)row.Children[1]).Margin = new Thickness(5, 0, 0, 0);
        }
        var under = Sides(left, right);
        under.Margin = new Thickness(0, 4, 0, 0);
        var middle = new StackPanel { Width = 308, VerticalAlignment = VerticalAlignment.Center, Children = { meter, under } };
        var shield = Shield(20, view.Prestige);
        shield.VerticalAlignment = VerticalAlignment.Top;
        shield.Margin = new Thickness(6, 0, 0, 0);
        return Row(diamond, middle, shield);

        static EdgedFigure Edged(string text, Brush ink) => EdgedFigure.Text(text, Art.MonoFont, 13, FontWeights.Bold, ink);
    }

    // The game's evaluation sheet: the level in its diamond, the sum and the bar, and a ruled line with the next level.
    FrameworkElement Paper(LevelView view)
    {
        // The words of the last level are longer than any sum: small enough to end before the stamp in every language.
        var sum = view.Top ? Line(PrestigeText(view), Art.TitleFont, 14, PaperInk, FontWeights.Normal)
            : Line(Mark(view) + Digits(view.Xp) + "/" + Digits(view.Need), Art.TitleFont, 17, PaperInk, FontWeights.Normal);
        FrameworkElement? corner = view.Raised ? null : new Border
        {
            BorderBrush = PaperInk, BorderThickness = new Thickness(1.5), Padding = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = Line(Digits(view.Prestige), Art.SignFont, 12, PaperInk, FontWeights.SemiBold),
        };
        var meter = Measure(view, MeterLook.Paper, PaperWidth - 32 - 50 - 12, 13);
        meter.Margin = new Thickness(0, 5, 0, 0);
        var side = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { Sides(sum, corner), meter } };
        Grid.SetColumn(side, 1);
        var head = new Grid
        {
            Height = 50, VerticalAlignment = VerticalAlignment.Top,
            ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() },
            Children = { Diamond(50, view.Level, view.Raised ? Yellow : DiamondEdge), side },
        };
        var foot = view.Top ? null : new Border
        {
            BorderBrush = PaperRule, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 5, 0, 0), Margin = new Thickness(0, 56, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Child = Sides(Line(Upper(WindowText.ProgressLevel) + " " + Digits(view.Level + 1), Art.TitleFont, 12, PaperInk, FontWeights.Normal),
                (GainText(view, true) ?? TrialsText(view)) is { } last ? Line(last, Art.TitleFont, 12, PaperInk, FontWeights.Normal) : null),
        };
        var content = new Grid { Margin = new Thickness(16, 14, 16, 0), Children = { head } };
        if (foot is not null) content.Children.Add(foot);
        var sheet = new Grid
        {
            Width = PaperWidth, Height = PaperHeight, Margin = new Thickness(0, TapeRise, 0, 0),
            Children =
            {
                new Path { Data = SheetFigure, Fill = PaperBrush },
                new Ellipse
                {
                    Width = 90, Height = 70, Fill = StainBrush, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                },
                content,
            },
        };
        if (view.Raised)
            sheet.Children.Add(new Border
            {
                BorderBrush = PaperRed, BorderThickness = new Thickness(2.5), Background = StampBack, Padding = new Thickness(7, 1, 7, 2),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 11, 14, 0),
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-6).Frozen(),
                Child = Line(Upper(WindowText.LevelRaised), Art.SignFont, 12, PaperRed, FontWeights.SemiBold),
            });
        var tape = new Rectangle
        {
            Width = 62, Height = 13, Fill = TapeBrush, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(118, 0, 0, 0),
        };
        return new Grid { Children = { sheet, tape } };
    }

    // ---- parts ----

    LevelMeter Measure(LevelView view, MeterLook look, double width, double height) =>
        Meter = new LevelMeter(look, width, height) { Earlier = view.Earlier, Latest = view.Latest, VerticalAlignment = VerticalAlignment.Center };

    // The prestige in the game's gold shield.
    static FrameworkElement Shield(double width, int prestige)
    {
        var number = Line(Digits(prestige), Art.UiFont, prestige > 99 ? 11.5 : 16.5, Gold);
        number.HorizontalAlignment = HorizontalAlignment.Center;
        number.Margin = new Thickness(0, 0, 0, 8);
        return new Viewbox
        {
            Width = width, Height = width * 1.1, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
            Child = new Grid
            {
                Width = 40, Height = 44,
                Children =
                {
                    new Path { Data = ShieldFigure, Fill = ShieldFill, Stroke = Gold, StrokeThickness = 2.6 },
                    new Path { Data = ShieldLine, Stroke = GoldLine, StrokeThickness = 1 },
                    number,
                },
            },
        };
    }

    // The level in the game's diamond.
    static FrameworkElement Diamond(double size, int level, Brush edge)
    {
        var number = Line(Digits(level), Art.UiFont, 15, Brushes.White);
        number.HorizontalAlignment = HorizontalAlignment.Center;
        return new Viewbox
        {
            Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center,
            Child = new Grid { Width = 44, Height = 44, Children = { new Path { Data = DiamondFigure, Fill = DiamondFill, Stroke = edge, StrokeThickness = 3 }, number } },
        };
    }

    static Border Pod(UIElement content, double left) => new()
    {
        Height = 36, CornerRadius = new CornerRadius(18), Background = PodBrush, BorderBrush = PodRim, BorderThickness = new Thickness(1),
        Padding = new Thickness(left, 0, 13, 0), Child = content,
    };

    static StackPanel Row(params UIElement[] parts)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        foreach (var part in parts) row.Children.Add(part);
        return row;
    }

    // One part at the left end, one at the right; the left one gives way.
    static DockPanel Sides(FrameworkElement left, FrameworkElement? right)
    {
        var line = new DockPanel { FlowDirection = FlowDirection.LeftToRight };
        if (right is not null)
        {
            DockPanel.SetDock(right, Dock.Right);
            line.Children.Add(right);
        }
        left.HorizontalAlignment = HorizontalAlignment.Left;
        line.Children.Add(left);
        return line;
    }

    // "3.085 / 3.950 TP": the player's own number bright, the rest dim.
    static TextBlock Sum(LevelView view, FontFamily font, double size, string unit, Brush ink, Brush rest)
    {
        var line = Line("", font, size, ink);
        line.Inlines.Add(new Run(Mark(view) + ProgressParts.Number(view.Xp)));
        line.Inlines.Add(new Run((unit.Length > 0 ? " / " : "/") + ProgressParts.Number(view.Need) + unit) { Foreground = rest });
        return line;
    }

    // The flag, the next level and the trials left to it.
    static StackPanel Next(LevelView view, double size, bool word)
    {
        var row = Row(ProgressParts.Icon(FlagFigure, 12, Ink, 2.6), Line(Digits(view.Level + 1), Art.MonoFont, size, Ink));
        ((FrameworkElement)row.Children[1]).Margin = new Thickness(5, 0, 0, 0);
        if (view.Trials is not { } trials) return row;
        var dot = Line("·", Art.MonoFont, size, Dim);
        dot.Margin = new Thickness(5, 0, 5, 0);
        row.Children.Add(dot);
        row.Children.Add(Line(word ? TrialsText(view)! : ProgressParts.Number(trials), Art.MonoFont, size, Dim));
        return row;
    }

    // At the last level: the flag and the next prestige.
    static StackPanel NextPrestige(LevelView view, double size)
    {
        var row = Row(ProgressParts.Icon(FlagFigure, 12, Ink, 2.6), Line(PrestigeText(view), Art.MonoFont, size, Ink));
        ((FrameworkElement)row.Children[1]).Margin = new Thickness(5, 0, 0, 0);
        return row;
    }

    static StackPanel Risen(int level, double size)
    {
        var row = Row(ProgressParts.Icon(RiseFigure, 12, Yellow, 3), Line(Digits(level), Art.MonoFont, size, Yellow));
        ((FrameworkElement)row.Children[1]).Margin = new Thickness(4, 0, 0, 0);
        return row;
    }

    static TextBlock? Gain(LevelView view, double size) => GainText(view) is { } gain ? Line(gain, Art.MonoFont, size, Yellow) : null;

    // <plain>: as the game writes its own numbers, without the language's digit groups.
    static string? GainText(LevelView view, bool plain = false) =>
        view.Gain > 0 && !view.Top ? WindowText.IslandXp(plain ? Digits(view.Gain) : ProgressParts.Number(view.Gain)) : null;

    static string? TrialsText(LevelView view) => view.Trials is { } trials ? ProgressParts.Number(trials) + " " + Upper(WindowText.TrialWord(trials)) : null;

    static string NextText(LevelView view) => Digits(view.Level + 1) + (view.Trials is { } trials ? " · " + ProgressParts.Number(trials) : "");

    static string PrestigeText(LevelView view) => Upper(WindowText.ProgressPrestige) + " " + Digits(view.Prestige + 1);

    // A level that may be behind the game's (a trial's XP was not known).
    static string Mark(LevelView view) => view.Unsure ? "~" : "";

    static string Digits(int number) => IslandInfo.ScoreText(number);

    static string Upper(string text) => text.ToUpper(Strings.Current.Culture);

    // A line of data; one that holds Arabic letters flows as they do.
    static TextBlock Line(string text, FontFamily font, double size, Brush ink, FontWeight? weight = null)
    {
        var line = ClassicSkin.Data(text, font, size, weight ?? FontWeights.Bold, ink);
        line.FlowDirection = ModifierPanel.FlowOf(text);
        line.VerticalAlignment = VerticalAlignment.Center;
        line.TextTrimming = TextTrimming.CharacterEllipsis;
        return line;
    }
}
