using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>What the last trial brought, beside its result on the island: its XP, and the level it reached when it went up. Data, so both
/// read left to right in every language.</summary>
internal static class IslandGain
{
    static readonly Brush XpInk = SpacedText.Hex("#F2C500");
    static readonly Brush LevelInk = SpacedText.Hex("#7BD88A");
    static readonly Brush LevelBack = SpacedText.Hex("#297BD88A");

    /// <summary>"+2650 TP", or null when the log did not tell every part of it.</summary>
    public static TextBlock? Xp(IslandInfo? info, FontFamily font, double size, FontWeight weight)
    {
        if (info?.Result?.Xp is not { } xp) return null;
        var text = ClassicSkin.Data(WindowText.IslandXp(IslandInfo.ScoreText(xp.Total)), font, size, weight, XpInk);
        text.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetAutomationId(text, "island-xp");
        return text;
    }

    /// <summary>The green chip with the new level, or null when the trial did not raise it.</summary>
    public static Border? Level(IslandInfo? info)
    {
        if (info?.NewLevel is not { } level) return null;
        var chip = LevelChip(level);
        AutomationProperties.SetAutomationId(chip, "island-level");
        AutomationProperties.SetName(chip, WindowText.ProgressLevel + " " + IslandInfo.ScoreText(level));
        return chip;
    }

    /// <summary>The green chip around a level that was reached.</summary>
    public static Border LevelChip(int level)
    {
        var chip = new Border
        {
            Background = LevelBack, Padding = new Thickness(7, 3, 8, 3), VerticalAlignment = VerticalAlignment.Center, Child = LevelLine(level, LevelInk, Art.UiFont, 12),
        };
        chip.SizeChanged += (_, e) => chip.CornerRadius = new CornerRadius(e.NewSize.Height / 2);
        return chip;
    }

    /// <summary>The rising line and the level, in one ink.</summary>
    public static StackPanel LevelLine(int level, Brush ink, FontFamily font, double size)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(new Path
        {
            Data = RailGlyphs.Progress, Stroke = ink, StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
        });
        row.Children.Add(new Viewbox { Width = size + 1, Height = size + 1, Child = canvas, VerticalAlignment = VerticalAlignment.Center });
        var text = ClassicSkin.Data(IslandInfo.ScoreText(level), font, size, FontWeights.Bold, ink);
        text.VerticalAlignment = VerticalAlignment.Center;
        text.Margin = new Thickness(4, 0, 0, 0);
        row.Children.Add(text);
        return row;
    }
}
