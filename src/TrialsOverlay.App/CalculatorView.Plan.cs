using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

// The way to the goal on the trial's photo, and the trials it takes up to each level.
public sealed partial class CalculatorView
{
    const int PlanPhoto = 420;
    const int Bars = 12;
    const double BarTop = 196;
    const string None = "–";

    static readonly Brush PlanShade = Shade();

    readonly PageCard planPhoto;
    readonly TextBlock wayText = ProgressParts.Figures("", 22, FontWeights.Bold);
    readonly TextBlock remainingText = ProgressParts.Figures("", 18, FontWeights.Bold);
    readonly EventSwitch eventSwitch = new();
    readonly Grid results = Columns(Star, new GridLength(14), Star);
    readonly StackPanel stepsLabel = LabelHost();
    readonly Grid steps = Rows(Star, new GridLength(1), new GridLength(26));
    string? shownPhoto;

    static LinearGradientBrush Shade() =>
        new LinearGradientBrush(Color.FromArgb(0x40, 6, 8, 10), Color.FromArgb(0xDB, 6, 8, 10), 90).Frozen();

    Grid BuildPlan(out PageCard card)
    {
        var shade = new Border { Background = PlanShade };
        shade.SetResourceReference(Border.CornerRadiusProperty, "GlassRadius");
        var head = Columns(Star, GridLength.Auto, GridLength.Auto);
        head.Margin = new Thickness(20, 18, 20, 0);
        eventSwitch.Margin = new Thickness(12, 0, 14, 0);
        eventSwitch.Picked += on => store?.UseEvents(on);
        Place(head, wayText, 0);
        Place(head, eventSwitch, 1);
        Place(head, remainingText, 2);
        results.Margin = new Thickness(20, 0, 20, 20);

        var body = Rows(new GridLength(62), Star);
        Place(body, shade, 0, 0, 2);
        head.VerticalAlignment = VerticalAlignment.Top;
        head.Height = 30;
        Place(body, head, 0, 0);
        Place(body, results, 0, 1);
        var host = ProgressParts.Card(body, default);
        card = (PageCard)host.Children[1];
        return host;
    }

    void ShowPlan(ProgressState state)
    {
        ShowPhoto(state.Picked.TrialId);
        ShowWay(state);
        results.Children.Clear();
        var plan = ProgressPlan.For(state);
        if (Reached(state))
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var check = ProgressParts.Icon(CheckFigure, 32, ProgressParts.Good, 2.4);
            check.Margin = new Thickness(0, 0, 14, 0);
            row.Children.Add(check);
            row.Children.Add(ProgressParts.Text(WindowText.PlanReached, 30, FontWeights.Bold));
            var reached = ResultCard(Shrink(row, HorizontalAlignment.Center), true);
            Grid.SetColumnSpan(reached, 3);
            results.Children.Add(reached);
            return;
        }

        var only = Sum((plan is null ? None : ProgressParts.Number(plan.Trials), WindowText.TrialWord(plan?.Trials ?? 0)));
        var both = plan switch
        {
            null => Sum((None, WindowText.PlanTrialUnit), (None, WindowText.PlanRebirthUnit)),
            { Rebirths: 0 } => Sum((None, "")),
            { RebirthTrials: 0 } => Sum((ProgressParts.Number(plan.Rebirths), WindowText.PlanRebirthUnit)),
            _ => Sum((ProgressParts.Number(plan.RebirthTrials), WindowText.TrialWord(plan.RebirthTrials)), ("+" + ProgressParts.Number(plan.Rebirths), WindowText.PlanRebirthUnit)),
        };
        // One way alone is not the faster of two.
        var compared = plan is { Rebirths: > 0 };
        Place(results, Result(WindowText.PlanTrialsOnly, only, plan is null ? None : Time(plan.Minutes), compared && !plan!.RebirthIsFaster), 0);
        Place(results, Result(WindowText.PlanWithRebirth, both, plan is null ? None : compared ? Time(plan.RebirthMinutes) : null,
            compared && plan!.RebirthIsFaster, plan?.ReadyRebirths ?? 0, new TokenIcon(TokenKind.Rebirth, 22)), 2);

        static string Time(double minutes) => "≈ " + ProgressParts.Span(minutes);
    }

    static bool Reached(ProgressState state) => state.HasLevel && state.Level >= state.Goal;

    // From the level (the one being typed, while there is none) to the goal, and the XP between them.
    void ShowWay(ProgressState state)
    {
        var level = state.HasLevel ? state.Level : Typed(levelBox) is >= 1 and <= XpRules.MaxLevel and var typed ? typed : 0;
        wayText.Text = Reached(state) ? Plain(level) : $"{(level > 0 ? Plain(level) : None)} → {Plain(state.Goal)}";
        remainingText.Inlines.Clear();
        var events = state.HasLevel ? state.EventWorth : 0;
        eventSwitch.Show(state.UseEvents, events);
        eventSwitch.Visibility = events > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!state.HasLevel || Reached(state)) return;
        remainingText.Inlines.Add(Part(ProgressParts.Number(XpRules.Remaining(state.Level, state.Xp, state.Goal)), 18, FontWeights.Bold));
        remainingText.Inlines.Add(Part(" " + WindowText.ProgressXp, 13, FontWeights.SemiBold, Soft));
    }

    void ShowPhoto(string trial)
    {
        if (shownPhoto == trial) return;
        shownPhoto = trial;
        if (Photo(trial, PlanPhoto, new Rect(0.076, 0.19, 0.848, 0.52), passing: true) is { } photo) planPhoto.Background = photo;
        else planPhoto.ClearValue(Border.BackgroundProperty);
    }

    static PageCard ResultCard(UIElement content, bool best)
    {
        var card = new PageCard { Child = content, Padding = new Thickness(20, 16, 20, 16) };
        card.SetResourceReference(StyleProperty, "PageCard");
        if (best) card.BorderBrush = ProgressParts.GoodEdge;
        return card;
    }

    /// <summary>
    /// One way to the goal: its name (after its <paramref name="icon"/>), what it takes, the time and how many Rebirths have their tokens
    /// (<paramref name="ready"/>, none: not shown); no <paramref name="time"/> leaves the last row empty.
    /// </summary>
    static PageCard Result(string name, TextBlock sum, string? time, bool best, int ready = 0, FrameworkElement? icon = null)
    {
        var head = Columns(Star, GridLength.Auto);
        head.Height = 24;
        // In the language's direction: the icon stands where the name begins.
        var title = new DockPanel();
        title.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
        if (icon is not null)
        {
            icon.Margin = new Thickness(0, 0, 8, 0);
            title.Children.Add(icon);
        }
        var words = ProgressParts.Text(name, 14, FontWeights.SemiBold, Soft);
        // It takes the direction of its row: with a reference of its own to the same resource it stays left to right.
        words.ClearValue(FlowDirectionProperty);
        title.Children.Add(words);
        Place(head, title, 0);
        if (best)
        {
            var text = ChipText(ProgressParts.Good);
            text.Text = WindowText.PlanFastest;
            var chip = Chip(CheckFigure, text, ProgressParts.Good);
            chip.Margin = new Thickness(8, 0, 0, 0);
            Place(head, chip, 1);
        }
        var foot = new StackPanel { Orientation = Orientation.Horizontal, Height = 20 };
        if (time is not null)
        {
            var text = ProgressParts.Text(time, 14, FontWeights.SemiBold, Soft);
            text.Margin = new Thickness(7, 0, 0, 0);
            foot.Children.Add(ProgressParts.Icon(ClockFigure, 14, Soft));
            foot.Children.Add(text);
        }
        if (ready > 0)
        {
            var text = ProgressParts.Text(WindowText.PlanReady(ready), 14, FontWeights.SemiBold, TokenEdge);
            text.Margin = new Thickness(7, 0, 0, 0);
            foot.Children.Add(new TokenIcon(TokenKind.Rebirth, 18) { Margin = new Thickness(time is null ? 0 : 18, 0, 0, 0) });
            foot.Children.Add(text);
        }
        var rows = Rows(GridLength.Auto, Star, GridLength.Auto);
        Place(rows, head, 0, 0);
        Place(rows, Shrink(sum), 0, 1);
        Place(rows, foot, 0, 2);
        return ResultCard(rows, best);
    }

    /// <summary>Large numbers with their units on one base line.</summary>
    static TextBlock Sum(params (string Number, string Unit)[] parts)
    {
        var block = ProgressParts.Figures("", 54, FontWeights.ExtraBold);
        foreach (var (number, unit) in parts)
        {
            if (block.Inlines.Count > 0) block.Inlines.Add(Part(" ", 40, FontWeights.SemiBold));
            block.Inlines.Add(Part(number, 54, FontWeights.ExtraBold));
            if (unit.Length == 0) continue;
            block.Inlines.Add(Part(" ", 26, FontWeights.SemiBold));
            block.Inlines.Add(Part(unit, 19, FontWeights.SemiBold, Soft, true));
        }
        return block;
    }

    // --- The trials up to each level ---

    Grid BuildSteps()
    {
        var rows = Rows(GridLength.Auto, Star);
        Place(rows, stepsLabel, 0, 0);
        Place(rows, steps, 0, 1);
        return ProgressParts.Card(rows, CardPadding);
    }

    void ShowSteps(ProgressState state, bool animate)
    {
        var list = ProgressPlan.Steps(state, Bars);
        var empty = list.Count == 0;
        // Without a plan the bars only stand for the ones to come: faint, no number on them.
        if (empty) list = Enumerable.Range(1, 10).Select(i => (0, i)).ToArray();
        stepsCard.Opacity = empty ? FormFade : 1;

        steps.Children.Clear();
        steps.ColumnDefinitions.Clear();
        double most = Math.Max(1, list.Max(s => s.Trials));
        for (var i = 0; i < list.Count; i++)
        {
            steps.ColumnDefinitions.Add(new ColumnDefinition { Width = Star });
            var last = i == list.Count - 1;
            var height = Math.Max(3, BarTop * list[i].Trials / most);
            var grown = new ScaleTransform(1, 1);
            var bar = new Border
            {
                Width = 24, Height = height, CornerRadius = new CornerRadius(4, 4, 0, 0), Background = ProgressParts.Completion, Opacity = last ? 1 : 0.55,
                RenderTransform = grown, RenderTransformOrigin = new Point(0.5, 1), VerticalAlignment = VerticalAlignment.Bottom,
            };
            Place(steps, bar, i, 0);
            Grow(grown, ScaleTransform.ScaleYProperty, 0, 1, animate);
            if (empty) continue;

            // The number rides on its bar.
            var ride = new TranslateTransform();
            var count = ProgressParts.Figures(ProgressParts.Number(list[i].Trials), 14, FontWeights.Bold, last ? Strong : Soft);
            count.HorizontalAlignment = HorizontalAlignment.Center;
            count.VerticalAlignment = VerticalAlignment.Bottom;
            count.Margin = new Thickness(0, 0, 0, height + 6);
            count.RenderTransform = ride;
            Place(steps, count, i, 0);
            Grow(ride, TranslateTransform.YProperty, height, 0, animate);
            var level = ProgressParts.Figures(Plain(list[i].Level), 13, FontWeights.SemiBold, last ? Strong : Faint);
            level.HorizontalAlignment = HorizontalAlignment.Center;
            level.VerticalAlignment = VerticalAlignment.Bottom;
            Place(steps, level, i, 2);
        }
        var line = new Border { Background = ChipEdge };
        Grid.SetColumnSpan(line, list.Count);
        Place(steps, line, 0, 1);
    }
}
