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
/// stamp). At the last level the next prestige stands in place of the numbers. What it says besides the level and its bar is
/// <see cref="LevelParts"/>'s: a look closes up over what is left out, with no empty line, pod or cell. The goal counter
/// (<see cref="LevelView.Goal"/>, <see cref="GoalDrawing"/>: the goal and what is left to it, a check once it is reached) is one more line
/// of the look under or over it, or a piece of its own in the same look on its left or right (<see cref="HudSide"/>). Numbers read left to
/// right in every language. Code-built, no effects; the window that shows it is the host's business (<see cref="ExtentChanged"/> gives the
/// drawn size).
/// </summary>
public sealed class LevelPanel : ContentControl, IOverlayContent
{
    const double PlateWidth = 336, RingSize = 96, PodGap = 7, PaperWidth = 300, PaperHeight = 106;
    // The sheet without its foot, what the goal's line adds to it under the rest and over it, and where the foot's rule is under the head.
    const double ShortPaper = 78, PaperGoal = 27, PaperGoalAbove = 30, FootRule = 56, FootRoom = 26;
    internal const double TapeRise = 3, EdgeRoom = 2;

    static readonly Duration GrowTime = new(TimeSpan.FromMilliseconds(500));

    internal static readonly Brush PlateBrush = SpacedText.Hex("#B8000000");
    static readonly Brush DiscBrush = SpacedText.Hex("#C7000000");
    internal static readonly Brush RimBrush = SpacedText.Hex("#1AFFFFFF");
    static readonly Brush PodBrush = SpacedText.Hex("#030303");
    static readonly Brush PodRim = SpacedText.Hex("#0FFFFFFF");
    internal static readonly Brush Ink = SpacedText.Hex("#D9FFFFFF");
    static readonly Brush Dim = SpacedText.Hex("#99FFFFFF");
    static readonly Brush Yellow = SpacedText.Hex("#FFD21F");
    static readonly Brush Gold = SpacedText.Hex("#F2A71B");
    static readonly Brush GoldLine = SpacedText.Hex("#59F2A71B");
    static readonly Brush ShieldFill = SpacedText.Hex("#120D04");
    static readonly Brush DiamondFill = SpacedText.Hex("#060606");
    static readonly Brush DiamondEdge = SpacedText.Hex("#8FB2CF");
    internal static readonly Brush PaperInk = SpacedText.Hex("#2B2A28");
    static readonly Brush PaperRule = SpacedText.Hex("#59000000");
    internal static readonly Brush PaperRed = SpacedText.Hex("#C8282D");
    static readonly Brush StampBack = SpacedText.Hex("#E6DEDBD5");
    internal static readonly Brush TapeBrush = SpacedText.Hex("#D9B9AB8E");
    internal static readonly Brush PaperBrush = new LinearGradientBrush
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
    // The same sheet with the goal's line, on 300 x 133.
    static readonly Geometry GoalSheetFigure = Geometry.Parse("M0,3.2 L9,0 165,1.6 297,0 300,52.4 297.9,130.9 180,133 6,131.5 1.8,79.6 z").Frozen();
    internal static readonly Geometry TargetFigure = ProgressParts.Figure("M3,12 A9,9 0 1 0 21,12 A9,9 0 1 0 3,12 Z", "M8.4,12 A3.6,3.6 0 1 0 15.6,12 A3.6,3.6 0 1 0 8.4,12 Z");
    static readonly Geometry FlagFigure = ProgressParts.Figure("M4,22 V4 c4,-3 8,3 16,0 v11 c-8,3 -12,-3 -16,0");
    static readonly Geometry RiseFigure = ProgressParts.Figure("M5,12 l7,-7 7,7 M12,5 v14");

    readonly Grid body;
    // The goal counter in the last drawing, and the rest of it where the two are apart (null: the counter is a line of the look itself).
    FrameworkElement? goalPart, mainPart;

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

    /// <summary>
    /// The goal counter in the last <see cref="Show"/>'s drawing, in the drawn body's own coordinates (the ones of
    /// <see cref="ExtentChanged"/>'s size); empty without one.
    /// </summary>
    public Rect GoalBounds => goalPart is { } part ? Drawn(part) : Rect.Empty;

    /// <summary>The same for the panel without its goal counter; the two never overlap.</summary>
    public Rect MainBounds
    {
        get
        {
            if (mainPart is { } part) return Drawn(part);
            var all = Drawn(body);
            if (goalPart is null) return all;
            var goal = GoalBounds;
            return goal.Top - all.Top > all.Bottom - goal.Bottom ? new Rect(all.TopLeft, new Point(all.Right, goal.Top)) : new Rect(new Point(all.Left, goal.Bottom), all.BottomRight);
        }
    }

    // Right after a Show the body is only measured: it takes its place here, as the window's layout would give it.
    Rect Drawn(FrameworkElement part)
    {
        if (!body.IsArrangeValid) body.Arrange(new Rect(body.DesiredSize));
        var box = new Rect(part.RenderSize);
        if (part != body) box = part.TransformToAncestor(body).TransformBounds(box);
        box.Scale(Scale, Scale);
        return box;
    }

    public event Action<Size>? ExtentChanged;

    /// <summary>
    /// Draws <paramref name="view"/> in <paramref name="design"/> and the active language at <paramref name="factor"/>, smaller where it
    /// would not fit <paramref name="room"/> (the game's area in DIPs; null: no fit), and raises <see cref="ExtentChanged"/> once.
    /// <paramref name="grow"/>: the yellow part grows from nothing (half a second), and a goal counter that changed comes in with it.
    /// <paramref name="parts"/> is what the panel says; the counter hangs on its <paramref name="goal"/> side (<see cref="HudSide.Free"/>: it is
    /// not drawn here, a <see cref="GoalPanel"/> has it).
    /// </summary>
    public void Show(LevelView view, LevelDesign design, double factor = 1, Size? room = null, bool grow = false, LevelParts parts = LevelParts.All, HudSide goal = HudSide.Below)
    {
        var before = Shown?.View.Goal;
        (goalPart, mainPart) = (null, null);
        body.Children.Clear();
        body.LayoutTransform = null;
        BodyFit.Round(this, false);
        var counter = view.Goal is { } target && goal != HudSide.Free ? new GoalDrawing(target) : null;
        var beside = counter is not null && goal is HudSide.Left or HudSide.Right;
        var drawn = Look(view, design, parts, beside ? null : counter, goal == HudSide.Above);
        body.Children.Add(beside ? Beside(drawn, counter!.Piece(design), goal == HudSide.Left, design) : drawn);
        BodyFit.MeasureAfter(this, new UIElement[] { body });
        (Natural, Scale) = BodyFit.Fit(this, body, room, factor);
        Shown = (view, design);
        if (grow && view.Latest > 0)
            Meter?.BeginAnimation(LevelMeter.LatestProperty,
                new DoubleAnimation(0, view.Latest, GrowTime) { EasingFunction = Motion.OutCurve, FillBehavior = FillBehavior.Stop });
        if (grow && before is not null && view.Goal != before) counter?.Arrive();
        ExtentChanged?.Invoke(body.DesiredSize);
    }

    // The panel in a look: what <parts> leaves of it, with the goal's line under or over the rest.
    FrameworkElement Look(LevelView view, LevelDesign design, LevelParts parts, GoalDrawing? goal, bool above) => design switch
    {
        LevelDesign.Capsule => Capsule(view, parts, goal, above),
        LevelDesign.Ring => Ring(view, parts, goal, above),
        LevelDesign.Bar => Bar(view, parts, goal, above),
        LevelDesign.Paper => Paper(view, parts, goal, above),
        _ => Plate(view, parts, goal, above),
    };

    // The goal's own piece on the left or right of the panel, at the middle of its height, as far off as the look's own pieces are.
    FrameworkElement Beside(FrameworkElement main, FrameworkElement goal, bool left, LevelDesign design)
    {
        (goalPart, mainPart) = (goal, main);
        main.VerticalAlignment = goal.VerticalAlignment = VerticalAlignment.Center;
        var (first, second) = left ? (goal, main) : (main, goal);
        second.Margin = new Thickness(design switch { LevelDesign.Plate => ModifierPanel.Gap, LevelDesign.Capsule => PodGap, LevelDesign.Bar => 12, _ => 8 }, 0, 0, 0);
        return Row(first, second);
    }

    // The panel and the goal's line apart from it, one over the other.
    FrameworkElement Stacked(FrameworkElement main, FrameworkElement goal, bool above)
    {
        (goalPart, mainPart) = (goal, main);
        return new StackPanel { Children = { above ? goal : main, above ? main : goal } };
    }

    static (bool Prestige, bool Numbers, bool Next) Of(LevelParts parts) =>
        (parts.HasFlag(LevelParts.Prestige), parts.HasFlag(LevelParts.Numbers), parts.HasFlag(LevelParts.Next));

    // ---- the five looks ----

    // The modifier panel's plate: the shield over the level in one of its cells, the numbers and the bar beside it. Without the prestige the
    // level itself stands in the shield's place.
    FrameworkElement Plate(LevelView view, LevelParts parts, GoalDrawing? goal, bool above)
    {
        var (prestige, numbers, next) = Of(parts);
        var name = Upper(WindowText.ProgressLevel) + (prestige ? " " + Digits(view.Level) : "");
        var flow = ModifierPanel.FlowOf(name);
        var label = Line(name, Art.MonoFont, ModifierPanel.LabelSizeFor(name, flow), Ink);
        label.TextAlignment = TextAlignment.Center;
        label.TextWrapping = TextWrapping.Wrap;
        label.LineHeight = ModifierPanel.LabelLine;
        label.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        label.Margin = new Thickness(0, prestige ? ModifierPanel.LabelGap : 0, 0, 0);
        var cell = new StackPanel { Width = ModifierPanel.Column, VerticalAlignment = VerticalAlignment.Center, Children = { prestige ? Shield(40, view.Prestige) : Large(view.Level, 27), label } };

        var said = view.Top ? next ? NextPrestige(view, 13) : null : numbers ? Sum(view, Art.MonoFont, 13, " " + WindowText.ProgressXp, Ink, Dim) : (FrameworkElement?)null;
        var risen = view.Raised ? Risen(view.Level, 13) : null;
        var meter = Measure(view, MeterLook.Round, PlateWidth - 2 - 2 * ModifierPanel.Inset - ModifierPanel.Column - ModifierPanel.Gap - 8, 9);
        var side = new StackPanel { Margin = new Thickness(ModifierPanel.Gap, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var head = said is not null || risen is not null;
        if (head) side.Children.Add(Sides(said, risen));
        meter.Margin = new Thickness(0, head ? 7 : 0, 0, next ? 8 : 0);
        side.Children.Add(meter);
        if (next && !view.Top) side.Children.Add(Sides(Next(view, 11, true), Gain(view, 11)));
        Grid.SetColumn(side, 1);
        var rows = new StackPanel
        {
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() },
                    Children = { cell, side },
                },
            },
        };
        if (goal is not null)
        {
            var line = new Border
            {
                BorderBrush = RimBrush, BorderThickness = above ? new Thickness(0, 0, 0, 1) : new Thickness(0, 1, 0, 0),
                Margin = above ? new Thickness(8, 0, 8, ModifierPanel.Inset) : new Thickness(8, ModifierPanel.Inset, 8, 0),
                Padding = above ? new Thickness(0, 3, 0, 7) : new Thickness(0, 7, 0, 3),
                Child = Sides(goal.Target(15, 14), goal.Rest(13, 15)),
            };
            rows.Children.Insert(above ? 0 : 1, goalPart = goal.Named(line));
        }
        return new Border
        {
            Background = PlateBrush, BorderBrush = view.Raised ? Yellow : RimBrush, BorderThickness = new Thickness(ModifierPanel.Rim),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(ModifierPanel.Inset), Child = rows,
        };
    }

    // The Kapsül island's black pods: the level and its bar, then the gain or the way to the next level; the goal in one under or over them.
    FrameworkElement Capsule(LevelView view, LevelParts parts, GoalDrawing? goal, bool above)
    {
        var (prestige, numbers, next) = Of(parts);
        var level = Line(Digits(view.Level), Art.UiFont, 15, Brushes.White);
        level.Margin = new Thickness(prestige ? 8 : 0, 0, 8, 0);
        var main = Row();
        if (prestige) main.Children.Add(Shield(23, view.Prestige));
        main.Children.Add(level);
        main.Children.Add(Measure(view, MeterLook.Round, 110, 7));
        if (!view.Top && numbers)
        {
            var sum = Sum(view, Art.MonoFont, 12, "", Ink, Dim);
            sum.Margin = new Thickness(8, 0, 0, 0);
            main.Children.Add(sum);
        }
        var pods = Row(Pod(main, prestige ? 8 : 13));
        // The raised level's chip ends the second pod, or the first where there is no second.
        var last = main;
        if (next)
        {
            last = Row(view.Top ? NextPrestige(view, 13) : (FrameworkElement?)Gain(view, 13) ?? Next(view, 12, false));
            var pod = Pod(last, 13);
            pod.Margin = new Thickness(PodGap, 0, 0, 0);
            pods.Children.Add(pod);
        }
        if (view.Raised)
        {
            var chip = IslandGain.LevelChip(view.Level);
            chip.Margin = new Thickness(8, 0, -5, 0);
            last.Children.Add(chip);
        }
        if (goal is null) return pods;
        var line = Pod(goal.Named(goal.Row(13, 15, 12)), 12);
        (line.Height, line.CornerRadius, line.Padding) = (30, new CornerRadius(15), new Thickness(10, 0, 13, 0));
        line.Margin = above ? new Thickness(0, 0, 0, 6) : new Thickness(0, 6, 0, 0);
        line.HorizontalAlignment = HorizontalAlignment.Center;
        return Stacked(pods, line, above);
    }

    // A dark disc with the bar around the level, the shield on its lower edge, one line under it and the goal's under that, or over the disc.
    FrameworkElement Ring(LevelView view, LevelParts parts, GoalDrawing? goal, bool above)
    {
        var (prestige, numbers, next) = Of(parts);
        var meter = Measure(view, MeterLook.Ring, RingSize - 12, RingSize - 12);
        var level = Line(Digits(view.Level), Art.UiFont, 29, Brushes.White);
        // Room to spare: rounded to a whole pixel, the widest digits (88) would lose their edge.
        (level.MinWidth, level.TextAlignment) = (48, TextAlignment.Center);
        level.HorizontalAlignment = HorizontalAlignment.Center;
        level.Margin = new Thickness(0, 0, 0, prestige ? 10 : 0);
        var disc = new Grid
        {
            Width = RingSize, Height = RingSize, HorizontalAlignment = HorizontalAlignment.Center,
            Children = { new Ellipse { Fill = DiscBrush, Stroke = view.Raised ? Yellow : RimBrush, StrokeThickness = 1 }, meter, level },
        };
        if (prestige)
        {
            var shield = Shield(30, view.Prestige);
            shield.VerticalAlignment = VerticalAlignment.Bottom;
            disc.Children.Add(shield);
        }
        var rows = new StackPanel { Children = { disc } };
        // The gain or the sum; the way to the next level only where the sum is left out.
        FrameworkElement? line = view.Top ? next ? NextPrestige(view, 11) : null
            : (next ? Gain(view, 11) : null) ?? (numbers ? Sum(view, Art.MonoFont, 11, "", Ink, Dim) : next ? Next(view, 11, false) : (FrameworkElement?)null);
        if (line is not null) rows.Children.Add(Under(line, 5));
        if (goal is null) return rows;
        var counter = Under(goal.Named(goal.Row(11, 13, 11)), 4);
        if (above) counter.Margin = new Thickness(0, 0, 0, 5);
        return Stacked(rows, counter, above);

        static Border Under(FrameworkElement line, double gap)
        {
            var pill = Pill(line, 10, new Thickness(8, 3, 8, 3));
            (pill.Margin, pill.HorizontalAlignment) = (new Thickness(0, gap, 0, 0), HorizontalAlignment.Center);
            return pill;
        }
    }

    // The game's own bar: a hatched strip with four marks, clear around it, every text with a black edge.
    FrameworkElement Bar(LevelView view, LevelParts parts, GoalDrawing? goal, bool above)
    {
        var (prestige, numbers, next) = Of(parts);
        var diamond = Diamond(34, view.Level, view.Raised ? Yellow : DiamondEdge);
        diamond.Margin = new Thickness(0, 0, 7, 0);
        var middle = new StackPanel { Width = 308, VerticalAlignment = VerticalAlignment.Center, Children = { Measure(view, MeterLook.Game, 308, 11) } };
        FrameworkElement? left = view.Top ? next ? Edged(PrestigeText(view), Brushes.White) : null
            : numbers ? Edged(Mark(view) + Digits(view.Xp) + " / " + Digits(view.Need), Brushes.White) : null;
        FrameworkElement? right = null;
        if (next && !view.Top)
        {
            right = GainText(view, true) is { } gain ? Edged(gain, Yellow) : Row(EdgedFigure.Icon(FlagFigure, 12, Brushes.White), Edged(NextText(view), Brushes.White));
            if (right is StackPanel row) ((FrameworkElement)row.Children[1]).Margin = new Thickness(5, 0, 0, 0);
        }
        if (left is not null || right is not null)
        {
            var under = Sides(left, right);
            under.Margin = new Thickness(0, 4, 0, 0);
            middle.Children.Add(under);
        }
        var line = goal?.Named(Sides(goal.EdgedTarget(13), goal.EdgedRest(15)));
        if (line is not null && !above)
        {
            line.Margin = new Thickness(0, 5, 0, 0);
            middle.Children.Add(goalPart = line);
        }
        var main = Row(diamond, middle);
        if (prestige)
        {
            var shield = Shield(20, view.Prestige);
            // Beside the bar; a bar with nothing under it has it at its middle, as the level.
            shield.VerticalAlignment = middle.Children.Count > 1 ? VerticalAlignment.Top : VerticalAlignment.Center;
            shield.Margin = new Thickness(6, 0, 0, 0);
            main.Children.Add(shield);
        }
        // The black edge of a text at the drawing's own end needs its room.
        else middle.Margin = new Thickness(0, 0, EdgeRoom, 0);
        if (line is null || !above) return main;
        // As wide as the bar, over it.
        (line.Width, line.HorizontalAlignment, line.Margin) = (middle.Width, HorizontalAlignment.Left, new Thickness(34 + 7, 0, 0, 5));
        return Stacked(main, line, true);
    }

    // The game's evaluation sheet: the level in its diamond, the sum and the bar, and a ruled line with the next level. The sheet is cut to
    // what is written on it.
    FrameworkElement Paper(LevelView view, LevelParts parts, GoalDrawing? goal, bool above)
    {
        var (prestige, numbers, next) = Of(parts);
        // The words of the last level are longer than any sum: small enough to end before the stamp in every language. Where neither is said
        // the word stands beside the prestige or the stamp.
        var text = view.Top ? next ? PrestigeText(view) : null : numbers ? Mark(view) + Digits(view.Xp) + "/" + Digits(view.Need) : null;
        var said = text is null ? prestige || view.Raised ? Line(Upper(WindowText.ProgressLevel), Art.TitleFont, 14, PaperInk, FontWeights.Normal) : null
            : Line(text, Art.TitleFont, view.Top ? 14 : 17, PaperInk, FontWeights.Normal);
        var corner = view.Raised || !prestige ? null : new Border
        {
            BorderBrush = PaperInk, BorderThickness = new Thickness(1.5), Padding = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = Line(Digits(view.Prestige), Art.SignFont, 12, PaperInk, FontWeights.SemiBold),
        };
        var meter = Measure(view, MeterLook.Paper, PaperWidth - 32 - 50 - 12, 13);
        var side = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        if (said is not null)
        {
            side.Children.Add(Sides(said, corner));
            meter.Margin = new Thickness(0, 5, 0, 0);
        }
        side.Children.Add(meter);
        Grid.SetColumn(side, 1);
        // Where the goal's line is over the rest, everything else is that much lower.
        var top = goal is not null && above ? PaperGoalAbove : 0;
        // The last level has nothing to say in the foot; only the whole panel's sheet keeps its height there, as it always had it.
        var foot = next && (!view.Top || parts == LevelParts.All && top == 0);
        var head = new Grid
        {
            Height = 50, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, top, 0, 0),
            ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() },
            Children = { Diamond(50, view.Level, view.Raised ? Yellow : DiamondEdge), side },
        };
        var content = new Grid { Margin = new Thickness(16, 14, 16, 0), Children = { head } };
        if (next && !view.Top)
            content.Children.Add(new Border
            {
                BorderBrush = PaperRule, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 5, 0, 0), Margin = new Thickness(0, top + FootRule, 0, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = Sides(Line(Upper(WindowText.ProgressLevel) + " " + Digits(view.Level + 1), Art.TitleFont, 12, PaperInk, FontWeights.Normal),
                    (GainText(view, true) ?? TrialsText(view)) is { } last ? Line(last, Art.TitleFont, 12, PaperInk, FontWeights.Normal) : null),
            });
        var height = foot ? PaperHeight : ShortPaper;
        if (goal is not null)
        {
            height += above ? PaperGoalAbove : PaperGoal;
            content.Children.Add(goalPart = goal.Named(new Border
            {
                BorderBrush = PaperRule, BorderThickness = above ? new Thickness(0, 0, 0, 1) : new Thickness(0, 1, 0, 0),
                Padding = above ? new Thickness(0, 0, 0, 3) : new Thickness(0, 3, 0, 0),
                Margin = new Thickness(0, above ? 0 : FootRule + (foot ? FootRoom : 0), 0, 0), VerticalAlignment = VerticalAlignment.Top,
                Child = Sides(goal.PenTarget(), goal.PenRest()),
            }));
        }
        var sheet = new Grid
        {
            Width = PaperWidth, Height = height, Margin = new Thickness(0, TapeRise, 0, 0),
            Children =
            {
                new Path { Data = height == PaperHeight ? SheetFigure : height == PaperHeight + PaperGoal ? GoalSheetFigure : SheetOf(PaperWidth, height), Fill = PaperBrush },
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
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 11 + top, 14, 0),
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

    /// <summary>The sheet's cut edge for a piece of paper of another size.</summary>
    internal static Geometry SheetOf(double width, double height)
    {
        var points = new Point[]
        {
            new(0, 3.2), new(Math.Min(9, width / 4), 0), new(width * 0.55, 1.6), new(width - 3, 0), new(width, height * 0.4), new(width - 2.1, height - 2.1), new(width * 0.6, height),
            new(6, height - 1.5), new(1.8, height * 0.6),
        };
        var figure = new StreamGeometry();
        using (var draw = figure.Open())
        {
            draw.BeginFigure(points[0], true, true);
            draw.PolyLineTo(points[1..], true, true);
        }
        return figure.Frozen();
    }

    // ---- parts ----

    LevelMeter Measure(LevelView view, MeterLook look, double width, double height) =>
        Meter = new LevelMeter(look, width, height) { Earlier = view.Earlier, Latest = view.Latest, VerticalAlignment = VerticalAlignment.Center };

    // The level alone in a cell of its own.
    static TextBlock Large(int level, double size)
    {
        var number = Line(Digits(level), Art.UiFont, size, Brushes.White);
        number.HorizontalAlignment = HorizontalAlignment.Center;
        return number;
    }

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

    internal static Border Pod(UIElement content, double left) => new()
    {
        Height = 36, CornerRadius = new CornerRadius(18), Background = PodBrush, BorderBrush = PodRim, BorderThickness = new Thickness(1),
        Padding = new Thickness(left, 0, 13, 0), Child = content,
    };

    internal static Border Pill(FrameworkElement content, double radius, Thickness padding) => new()
    {
        Background = PlateBrush, BorderBrush = RimBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(radius), Padding = padding, Child = content,
    };

    internal static EdgedFigure Edged(string text, Brush ink, double size = 13) => EdgedFigure.Text(text, Art.MonoFont, size, FontWeights.Bold, ink);

    internal static StackPanel Row(params UIElement[] parts)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        foreach (var part in parts) row.Children.Add(part);
        return row;
    }

    // One part at the left end, one at the right (either may be missing, not both); the left one gives way.
    static DockPanel Sides(FrameworkElement? left, FrameworkElement? right)
    {
        var line = new DockPanel { FlowDirection = FlowDirection.LeftToRight };
        if (right is not null)
        {
            DockPanel.SetDock(right, Dock.Right);
            // Alone it would fill the line from the left.
            if (left is null) right.HorizontalAlignment = HorizontalAlignment.Right;
            line.Children.Add(right);
        }
        if (left is null) return line;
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

    internal static string Digits(int number) => IslandInfo.ScoreText(number);

    internal static string Upper(string text) => text.ToUpper(Strings.Current.Culture);

    // A line of data; one that holds Arabic letters flows as they do.
    internal static TextBlock Line(string text, FontFamily font, double size, Brush ink, FontWeight? weight = null)
    {
        var line = ClassicSkin.Data(text, font, size, weight ?? FontWeights.Bold, ink);
        line.FlowDirection = ModifierPanel.FlowOf(text);
        line.VerticalAlignment = VerticalAlignment.Center;
        line.TextTrimming = TextTrimming.CharacterEllipsis;
        return line;
    }
}
