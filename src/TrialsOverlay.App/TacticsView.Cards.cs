using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The way to A+ and the three tiles.</summary>
public sealed partial class TacticsView
{
    const int APlusScore = 12000, AScore = 10800, AMinusScore = 9600, CompletionScore = 10000, SecondaryScore = 2000;

    static readonly Geometry RebirthIcon = ProgressParts.Figure("M3 12a9 9 0 1 0 3-6.7L3 8M3 3v5h5");
    static readonly Geometry UpIcon = ProgressParts.Figure("M22 7l-8.5 8.5-5-5L2 17", "M16 7h6v6");

    FrameworkElement APlus()
    {
        var card = new Grid();
        foreach (var height in new[] { GridLength.Auto, Star(), GridLength.Auto, Star(), GridLength.Auto })
            card.RowDefinitions.Add(new RowDefinition { Height = height });

        var top = Columns(Star(), GridLength.Auto);
        Put(top, ProgressParts.Label(WindowText.TacticsAPlus)).HorizontalAlignment = HorizontalAlignment.Left;
        var total = new StackPanel { Orientation = Orientation.Horizontal };
        total.Children.Add(ProgressParts.Figures(ProgressParts.Number(APlusScore), 16, FontWeights.Bold));
        var unit = ProgressParts.Text(WindowText.TacticsScoreUnit, 12, FontWeights.SemiBold, Muted);
        unit.Margin = new Thickness(5, 2, 0, 0);
        total.Children.Add(unit);
        Put(top, total, 1);
        Put(card, top);

        var scale = new StackPanel();
        // The marks' columns end where A- and A are reached.
        var names = MarkColumns();
        names.Height = 20;
        Put(names, MarkName("A-", -20), 1);
        Put(names, MarkName("A", -20), 2);
        var last = ProgressParts.Figures("A+", 13, FontWeights.Bold);
        last.HorizontalAlignment = HorizontalAlignment.Right;
        Put(names, last, 2);
        scale.Children.Add(names);

        var bar = new Grid { Height = 22 };
        var parts = Columns(Star(CompletionScore), Px(2), Star(SecondaryScore));
        parts.Height = 16;
        Put(parts, new Border { Background = ProgressParts.Completion, CornerRadius = new CornerRadius(4) });
        Put(parts, new Border { Background = ProgressParts.Grade, CornerRadius = new CornerRadius(4) }, 2);
        Grow(parts);
        bar.Children.Add(parts);
        var marks = MarkColumns();
        for (var column = 1; column <= 2; column++)
            Put(marks, new Border
            {
                Width = 2, Background = InkScale.Active.At(0xFF), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-1, 0, 0, 0),
            }, column);
        bar.Children.Add(marks);
        scale.Children.Add(bar);
        Put(card, scale, 0, 2);

        var legend = Columns(GridLength.Auto, GridLength.Auto, Star(), GridLength.Auto);
        legend.MinWidth = CardInner;
        Put(legend, Key(ProgressParts.Completion, WindowText.XpCompletion, CompletionScore));
        Put(legend, Key(ProgressParts.Grade, WindowText.ActSecondary, SecondaryScore), 1);
        var damage = new StackPanel { Orientation = Orientation.Horizontal };
        damage.Children.Add(ProgressParts.Icon(DropIcon, 13, ProgressParts.Harm));
        var rule = ProgressParts.Text(WindowText.TacticsDamage, 13, FontWeights.SemiBold, ProgressParts.Harm);
        rule.Margin = new Thickness(7, 0, 0, 0);
        damage.Children.Add(rule);
        Put(legend, damage, 3);
        Put(card, Fit(legend), 0, 4);
        return card;
    }

    static Grid MarkColumns() => Columns(Star(AMinusScore), Star(AScore - AMinusScore), Star(APlusScore - AScore));

    /// <summary>A grade's name, centred over the start of its column.</summary>
    static TextBlock MarkName(string name, double left)
    {
        var block = ProgressParts.Figures(name, 13, FontWeights.Bold);
        block.Width = -2 * left;
        block.TextAlignment = TextAlignment.Center;
        block.HorizontalAlignment = HorizontalAlignment.Left;
        block.Margin = new Thickness(left, 0, 0, 0);
        return block;
    }

    static StackPanel Key(Brush colour, string name, int score)
    {
        var key = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 22, 0) };
        key.Children.Add(new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(2), Background = colour, VerticalAlignment = VerticalAlignment.Center });
        var text = ProgressParts.Text(name, 13, FontWeights.SemiBold);
        text.Margin = new Thickness(7, 0, 6, 0);
        key.Children.Add(text);
        key.Children.Add(ProgressParts.Figures(ProgressParts.Number(score), 13, FontWeights.SemiBold, Muted));
        return key;
    }

    static Grid Tiles()
    {
        var tiles = Columns(Star(), Px(Gap), Star(), Px(Gap), Star());
        var xp = WindowText.ProgressXp;
        Put(tiles, Tile(BrickIcon, WindowText.TacticsHeadBrick, ProgressParts.Figures(ProgressParts.Number(75) + " " + xp, 21, FontWeights.ExtraBold),
            WindowText.TacticsHeadBrickNote));
        Put(tiles, Tile(RebirthIcon, WindowText.TacticsSame, ProgressParts.Text(WindowText.TacticsTimes(25), 21, FontWeights.ExtraBold),
            WindowText.TacticsAtMost), 2);
        Put(tiles, Tile(UpIcon, WindowText.XpPerformance,
            ProgressParts.Figures(ProgressParts.Number(XpRules.MaxPerformance) + " " + xp, 21, FontWeights.ExtraBold), WindowText.TacticsAtMost), 4);
        return tiles;
    }

    static Grid Tile(Geometry icon, string title, TextBlock value, string note)
    {
        var tile = new Grid();
        tile.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        tile.RowDefinitions.Add(new RowDefinition { Height = Star() });

        var name = new StackPanel { Orientation = Orientation.Horizontal };
        name.Children.Add(ProgressParts.Icon(icon, 16, Muted));
        var text = ProgressParts.Text(title, 13, FontWeights.SemiBold, Muted);
        text.Margin = new Thickness(8, 0, 0, 0);
        name.Children.Add(text);
        Put(tile, Fit(name));

        var sum = new StackPanel { Orientation = Orientation.Horizontal };
        sum.Children.Add(value);
        var small = ProgressParts.Text(note, 12, FontWeights.SemiBold, Dim);
        small.VerticalAlignment = VerticalAlignment.Bottom;
        small.Margin = new Thickness(7, 0, 0, 4);
        sum.Children.Add(small);
        var fit = Fit(sum);
        fit.VerticalAlignment = VerticalAlignment.Bottom;
        Put(tile, fit, 0, 1);
        return ProgressParts.Card(tile, new Thickness(15, 12, 15, 10));
    }
}
