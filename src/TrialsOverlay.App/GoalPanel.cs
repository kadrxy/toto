using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The goal counter on its own place of the screen (Ayarlar &gt; Düzen, <see cref="HudSide.Free"/>): the goal and what is left to it, a check
/// once it is reached, in the level panel's look. It is the piece the panel hangs on its left or right side (<see cref="GoalDrawing.Piece"/>), so
/// it stays itself while it is carried from there. Code-built, no effects; the window that shows it is the host's business
/// (<see cref="ExtentChanged"/> gives the drawn size).
/// </summary>
public sealed class GoalPanel : ContentControl, IOverlayContent
{
    readonly Grid body;

    public GoalPanel()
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

    /// <summary>The last <see cref="Show"/>'s goal and look; null before the first.</summary>
    public (LevelGoal Goal, LevelDesign Design)? Shown { get; private set; }

    /// <summary>The body's size at 100 % in its own DIPs, unrounded: what the fit reads.</summary>
    public Size Natural { get; private set; }

    /// <summary>The drawn size over the 100 % size.</summary>
    public double Scale { get; private set; } = 1;

    public event Action<Size>? ExtentChanged;

    /// <summary>
    /// Draws <paramref name="goal"/> in <paramref name="design"/> and the active language at <paramref name="factor"/>, smaller where it would not
    /// fit <paramref name="room"/> (the game's area in DIPs; null: no fit), and raises <see cref="ExtentChanged"/> once. <paramref name="grow"/>:
    /// a goal that changed comes in as it does on the level panel.
    /// </summary>
    public void Show(LevelGoal goal, LevelDesign design, double factor = 1, Size? room = null, bool grow = false)
    {
        var before = Shown?.Goal;
        var drawing = new GoalDrawing(goal);
        body.Children.Clear();
        body.LayoutTransform = null;
        BodyFit.Round(this, false);
        body.Children.Add(drawing.Piece(design));
        BodyFit.MeasureAfter(this, new UIElement[] { body });
        (Natural, Scale) = BodyFit.Fit(this, body, room, factor);
        Shown = (goal, design);
        if (grow && before is not null && goal != before) drawing.Arrive();
        ExtentChanged?.Invoke(body.DesiredSize);
    }
}

/// <summary>
/// One drawing of a <see cref="LevelGoal"/>, for the level panel that carries it and for the <see cref="GoalPanel"/>: its parts (the target with
/// the goal, what is left to it) and the whole of it as a piece of its own.
/// </summary>
internal sealed class GoalDrawing
{
    static readonly Duration ArriveTime = new(TimeSpan.FromMilliseconds(240));

    // The pen's ring around the goal on the sheet, on 34 x 21.
    static readonly Geometry PenRing = Geometry.Parse("M24,2.4 C15,-0.6 3.6,2 2,9.4 C0.6,16.6 9,20 17.6,19.6 C27,19.2 33,15 32.4,9.4 C31.8,3.8 24,1.6 14.6,2.6").Frozen();
    static readonly Geometry CheckFigure = ProgressParts.Figure("M20,6 L9,17 l-5,-5");

    readonly LevelGoal goal;
    // The part that moves when the goal changed: what is left, or the check.
    FrameworkElement? rest;

    public GoalDrawing(LevelGoal goal) => this.goal = goal;

    /// <summary>The counter on its own, two short lines on the look's own ground: beside the level panel, or anywhere on the screen.</summary>
    public FrameworkElement Piece(LevelDesign design) => Named(design switch
    {
        // One of the pods, as high as the others.
        LevelDesign.Capsule => LevelPanel.Pod(Row(13, 15, 12), 12),
        LevelDesign.Ring => LevelPanel.Pill(Lines(Target(15, 13), Rest(11, 13), 2), 12, new Thickness(11, 6, 11, 6)),
        LevelDesign.Bar => new Border { Padding = new Thickness(LevelPanel.EdgeRoom), Child = Lines(EdgedTarget(15), EdgedRest(15), 4) },
        LevelDesign.Paper => Note(),
        _ => new Border
        {
            Background = LevelPanel.PlateBrush, BorderBrush = LevelPanel.RimBrush, BorderThickness = new Thickness(ModifierPanel.Rim), CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12, 8, 12, 9), Child = Lines(Target(17, 15), Rest(12, 14), 4),
        },
    });

    /// <summary>The target and the goal: white, green once it is reached.</summary>
    public StackPanel Target(double size, double icon)
    {
        var ink = goal.Reached ? ProgressParts.Good : Brushes.White;
        var number = LevelPanel.Line(LevelPanel.Digits(goal.Level), Art.UiFont, size, ink);
        number.Margin = new Thickness(6, 0, 0, 0);
        return LevelPanel.Row(ProgressParts.Icon(LevelPanel.TargetFigure, icon, ink, 2.6), number);
    }

    /// <summary>The target, the goal and what is left to it in one line.</summary>
    public StackPanel Row(double size, double icon, double restSize)
    {
        var row = Target(size, icon - 2);
        if (Rest(restSize, icon) is not { } left) return row;
        left.Margin = new Thickness(goal.Reached ? 6 : 10, 0, 0, 0);
        row.Children.Add(left);
        return row;
    }

    public FrameworkElement? Rest(double size, double icon) =>
        Rest(icon, text => LevelPanel.Line(text, Art.MonoFont, size, LevelPanel.Ink), ProgressParts.Icon(CheckFigure, icon + 1, ProgressParts.Good, 3.4));

    /// <summary>The target and the goal over the bare game, with a black edge.</summary>
    public StackPanel EdgedTarget(double size)
    {
        var ink = goal.Reached ? ProgressParts.Good : Brushes.White;
        var number = LevelPanel.Edged(LevelPanel.Digits(goal.Level), ink, size);
        number.Margin = new Thickness(5, 0, 0, 0);
        return LevelPanel.Row(EdgedFigure.Icon(LevelPanel.TargetFigure, size, ink), number);
    }

    public FrameworkElement? EdgedRest(double icon) =>
        Rest(icon, text => LevelPanel.Edged(text, Brushes.White), EdgedFigure.Icon(CheckFigure, 16, ProgressParts.Good));

    /// <summary>The goal ringed with the pen, as someone marking the sheet would.</summary>
    public StackPanel PenTarget()
    {
        var ringed = LevelPanel.Line(LevelPanel.Digits(goal.Level), Art.TitleFont, 13, LevelPanel.PaperInk, FontWeights.Normal);
        ringed.HorizontalAlignment = HorizontalAlignment.Center;
        ringed.Margin = new Thickness(0, 2, 0, 0);
        return LevelPanel.Row(LevelPanel.Line(LevelPanel.Upper(WindowText.ProgressGoal), Art.TitleFont, 12, LevelPanel.PaperInk, FontWeights.Normal), new Grid
        {
            Width = 34, Height = 21, Margin = new Thickness(5, 0, 0, 0),
            Children = { new Path { Data = PenRing, Stroke = LevelPanel.PaperRed, StrokeThickness = 1.7, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }, ringed },
        });
    }

    /// <summary>What is left on the sheet; the check is the pen's too.</summary>
    public FrameworkElement? PenRest() =>
        Rest(15, text => LevelPanel.Line(text, Art.TitleFont, 12, LevelPanel.PaperInk, FontWeights.Normal), ProgressParts.Icon(CheckFigure, 20, LevelPanel.PaperRed, 3));

    /// <summary>Names a part of a panel for a screen reader: the goal and what is left to it.</summary>
    public T Named<T>(T part) where T : FrameworkElement
    {
        var left = goal.Reached ? WindowText.PlanReached
            : string.Join(" + ", new[]
            {
                goal.EventTokens > 0 ? $"{WindowText.ProgressEventTokens} {goal.EventTokens}" : "", goal.Trials > 0 ? $"{goal.Trials} {WindowText.TrialWord(goal.Trials.Value)}" : "",
                goal.Rebirths > 0 ? $"{goal.Rebirths} {WindowText.PlanRebirthUnit}" : "",
            }.Where(part => part.Length > 0));
        AutomationProperties.SetName(part, $"{WindowText.ProgressGoal} {goal.Level}" + (left.Length > 0 ? ", " + left : ""));
        return part;
    }

    /// <summary>A new count slides up into its place, a check that was just earned grows into it. After the last part was drawn.</summary>
    public void Arrive()
    {
        if (rest is not { } part) return;
        if (goal.Reached)
        {
            var size = new ScaleTransform(1, 1);
            (part.RenderTransform, part.RenderTransformOrigin) = (size, new Point(0.5, 0.5));
            Run(size, ScaleTransform.ScaleXProperty, 0.4, 1);
            Run(size, ScaleTransform.ScaleYProperty, 0.4, 1);
        }
        else
        {
            var slide = new TranslateTransform();
            part.RenderTransform = slide;
            Run(slide, TranslateTransform.YProperty, 6, 0);
        }
        part.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, ArriveTime) { EasingFunction = Motion.OutCurve, FillBehavior = FillBehavior.Stop });

        static void Run(Animatable target, DependencyProperty property, double from, double to) =>
            target.BeginAnimation(property, new DoubleAnimation(from, to, ArriveTime) { EasingFunction = Motion.OutCurve, FillBehavior = FillBehavior.Stop });
    }

    // What is left to the goal: the trials, the Rebirths beside the token they cost, or the event tokens to spend when they are enough; the
    // check once it is reached, nothing while no XP per trial is known.
    FrameworkElement? Rest(double icon, Func<string, FrameworkElement> text, FrameworkElement check)
    {
        if (goal.Reached) return rest = check;
        if (goal.Trials is not { } trials) return null;
        var row = LevelPanel.Row();
        if (goal.EventTokens > 0) Token(TokenKind.Event, ProgressParts.Number(goal.EventTokens));
        if (trials > 0) row.Children.Add(text(ProgressParts.Number(trials) + " " + LevelPanel.Upper(WindowText.TrialWord(trials))));
        if (goal.Rebirths > 0) Token(TokenKind.Rebirth, ProgressParts.Number(goal.Rebirths));
        return rest = row;

        void Token(TokenKind kind, string count)
        {
            if (row.Children.Count > 0)
            {
                var plus = text("+");
                plus.Margin = new Thickness(5, 0, 5, 0);
                row.Children.Add(plus);
            }
            var number = text(count);
            number.Margin = new Thickness(4, 0, 0, 0);
            row.Children.Add(new TokenIcon(kind, icon));
            row.Children.Add(number);
        }
    }

    // A slip of the same paper with its own piece of tape.
    FrameworkElement Note()
    {
        var lines = Lines(PenTarget(), PenRest(), 3);
        lines.Margin = new Thickness(15, 13, 15, 10);
        return new Grid
        {
            Children =
            {
                new PaperSheet { Margin = new Thickness(0, LevelPanel.TapeRise, 0, 0) }, lines,
                new Rectangle { Width = 38, Height = 11, Fill = LevelPanel.TapeBrush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top },
            },
        };
    }

    // One line over the other, both in the middle.
    static StackPanel Lines(FrameworkElement first, FrameworkElement? second, double gap)
    {
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { first } };
        first.HorizontalAlignment = HorizontalAlignment.Center;
        if (second is null) return lines;
        second.HorizontalAlignment = HorizontalAlignment.Center;
        second.Margin = new Thickness(0, gap, 0, 0);
        lines.Children.Add(second);
        return lines;
    }

    // The paper cut to whatever is written on it.
    sealed class PaperSheet : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc) => dc.DrawGeometry(LevelPanel.PaperBrush, null, LevelPanel.SheetOf(ActualWidth, ActualHeight));
    }
}
