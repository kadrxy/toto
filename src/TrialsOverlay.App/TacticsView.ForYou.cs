using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The player's own kinds of trial, the fastest way to the goal first.</summary>
public sealed partial class TacticsView
{
    const int Rows = 5;

    static readonly Geometry ClockIcon = ProgressParts.Figure("M4 13a8 8 0 1 0 16 0 8 8 0 1 0-16 0", "M12 9v4l2 2M10 2h4");

    FrameworkElement ForYou(ProgressState state)
    {
        var card = new Grid();
        card.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        card.RowDefinitions.Add(new RowDefinition { Height = Star() });

        var top = Columns(Star(), GridLength.Auto);
        if (state.HasLevel)
            Put(top, ProgressParts.Label(WindowText.TacticsForYou(state.Level, state.Goal))).HorizontalAlignment = HorizontalAlignment.Left;
        Put(top, ProgressParts.Icon(ClockIcon, 15, Dim), 1);
        Put(card, top);

        var ways = state.Kinds
            .Select(runs => (Runs: runs, Plan: ProgressPlan.For(state, runs)))
            .Where(way => way.Plan is not null)
            .Select(way => (way.Runs, Plan: way.Plan!))
            .OrderBy(way => way.Plan.Minutes)
            .Take(Rows)
            .ToList();
        var none = !state.HasLevel ? WindowText.TacticsNeedLevel
            : state.Level >= state.Goal ? WindowText.PlanReached
            : ways.Count == 0 ? WindowText.ProgressNoRuns
            : null;
        if (none is not null)
        {
            var note = ProgressParts.Text(none, 14, FontWeights.SemiBold, Muted);
            note.TextWrapping = TextWrapping.Wrap;
            note.TextAlignment = TextAlignment.Center;
            note.HorizontalAlignment = HorizontalAlignment.Center;
            Put(card, note, 0, 1);
            return card;
        }

        var list = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        Grid.SetIsSharedSizeScope(list, true);
        for (var i = 0; i < Rows; i++) list.RowDefinitions.Add(new RowDefinition { Height = Star() });
        var slowest = Math.Max(1, ways[^1].Plan.Minutes);
        for (var i = 0; i < ways.Count; i++) Put(list, Way(ways[i].Runs, ways[i].Plan, ways[i].Plan.Minutes / slowest, i), 0, i);
        Put(card, list, 0, 1);
        return card;
    }

    Grid Way(TrialRuns runs, ProgressPlan plan, double share, int index)
    {
        var row = Columns(Px(68), Px(218), Star(), Px(12), GridLength.Auto);
        row.ColumnDefinitions[4].MinWidth = 92;
        row.ColumnDefinitions[4].SharedSizeGroup = "Time";
        Put(row, ProgressParts.Thumb(runs.TrialId, 56, 36)).HorizontalAlignment = HorizontalAlignment.Left;

        var name = ProgressParts.Name(runs.TrialId, runs.Escalation);
        var kind = ProgressParts.Kind(runs);
        var who = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        foreach (var line in new[] { ProgressParts.Text(name, 13, FontWeights.SemiBold), ProgressParts.Text(kind, 11.5, FontWeights.Normal, Muted) })
        {
            if (line.Text.Length == 0) continue;
            line.HorizontalAlignment = HorizontalAlignment.Left;
            line.ToolTip = line.Text;
            who.Children.Add(line);
        }
        Put(row, who, 1);

        var track = Columns(Star(share), Star(1 - share));
        track.ColumnDefinitions[0].MinWidth = 4;
        track.VerticalAlignment = VerticalAlignment.Center;
        var fill = new Border
        {
            Height = 12, Background = ProgressParts.Completion, CornerRadius = new CornerRadius(0, 4, 4, 0), Opacity = index == 0 ? 1 : 0.55,
        };
        Grow(fill, index * 25);
        Put(track, fill);
        Put(row, track, 2);

        var time = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var line in new[]
        {
            ProgressParts.Text(ProgressParts.Span(plan.Minutes), 13, FontWeights.Bold),
            ProgressParts.Text(WindowText.TacticsTrials(plan.Trials), 11.5, FontWeights.Normal, Muted),
        })
        {
            line.HorizontalAlignment = HorizontalAlignment.Right;
            time.Children.Add(line);
        }
        Put(row, time, 4);
        return row;
    }
}
