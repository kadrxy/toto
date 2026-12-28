using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The left card: each action with its score and XP.</summary>
public sealed partial class TacticsView
{
    static readonly Geometry StarIcon = ProgressParts.Figure("M12 2.5l2.9 6 6.6.9-4.8 4.6 1.2 6.5L12 17.4l-5.9 3.1 1.2-6.5L2.5 9.4l6.6-.9z");
    static readonly Geometry FlagIcon = ProgressParts.Figure("M4 22V4c3-2 5-2 8 0s5 2 8 0v11c-3 2-5 2-8 0s-5-2-8 0");
    static readonly Geometry HandIcon = ProgressParts.Figure("M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2", "M5 7a4 4 0 1 0 8 0 4 4 0 1 0-8 0",
        "M19 8v6M22 11h-6");
    static readonly Geometry DocumentIcon = ProgressParts.Figure("M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8zM14 2v6h6M8 13h8M8 17h5");
    static readonly Geometry EyeIcon = ProgressParts.Figure("M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12zM12 9v6M9 12h6");
    static readonly Geometry BoltIcon = ProgressParts.Figure("M13 2L4 14h7l-1 8 9-12h-7z");
    static readonly Geometry HeadIcon = ProgressParts.Figure("M3 12a9 9 0 1 0 18 0 9 9 0 1 0-18 0", "M12 1v6M12 17v6M1 12h6M17 12h6");
    static readonly Geometry SoundIcon = ProgressParts.Figure("M11 5L6 9H2v6h4l5 4zM15.5 8.5a5 5 0 0 1 0 7M18.5 5.5a9 9 0 0 1 0 13");
    static readonly Geometry BrickIcon = ProgressParts.Figure("M4 7h16a1 1 0 0 1 1 1v8a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V8a1 1 0 0 1 1-1z",
        "M3 12h18M9 7v5M15 12v5");
    static readonly Geometry PillIcon = ProgressParts.Figure("M10.5 20.5l10-10a4.9 4.9 0 1 0-7-7l-10 10a4.9 4.9 0 1 0 7 7zM8.5 8.5l7 7");
    static readonly Geometry HideIcon = ProgressParts.Figure(
        "M2 12s3.5-7 10-7c2 0 3.8.7 5.2 1.6M22 12s-3.5 7-10 7c-2 0-3.8-.7-5.2-1.6M3 21L21 3");
    static readonly Geometry KeyIcon = ProgressParts.Figure("M2.5 15.5a5 5 0 1 0 10 0 5 5 0 1 0-10 0", "M11 12l9-9M16 7l3 3");
    static readonly Geometry DropIcon = ProgressParts.Figure("M12 3s7 7.2 7 11.8A7 7 0 0 1 5 14.8C5 10.2 12 3 12 3z");

    static FrameworkElement Table()
    {
        var actions = new (Geometry Icon, string Name, int Score, int Xp)[]
        {
            (StarIcon, WindowText.ActSecondary, 2000, 250),
            (FlagIcon, WindowText.ActCompletion, 10000, 200),
            (HandIcon, WindowText.ActHelpUp, 500, 50),
            (DocumentIcon, WindowText.ActDocument, 500, 50),
            (EyeIcon, WindowText.ActBlind, 150, 35),
            (BoltIcon, WindowText.ActStun, 100, 25),
            (HeadIcon, WindowText.ActHeadshot, 50, 25),
            (SoundIcon, WindowText.ActDistract, 50, 25),
            (BrickIcon, WindowText.ActThrow, 25, 25),
            (PillIcon, WindowText.ActItems, 25, 25),
            (HideIcon, WindowText.ActHide, 25, 25),
            (KeyIcon, WindowText.ActLockpick, 25, 15),
            (DropIcon, WindowText.ActDamage, -500, 0),
        };
        var table = new Grid();
        table.RowDefinitions.Add(new RowDefinition { Height = Px(28) });
        var head = TableRow();
        Put(head, ProgressParts.Label(WindowText.TacticsAction)).HorizontalAlignment = HorizontalAlignment.Left;
        Put(head, ProgressParts.Label(WindowText.TacticsScore), 1).HorizontalAlignment = HorizontalAlignment.Right;
        Put(head, ProgressParts.Label(WindowText.ProgressXp), 2).HorizontalAlignment = HorizontalAlignment.Right;
        Put(table, head);
        for (var i = 0; i < actions.Length; i++)
        {
            var (icon, name, score, xp) = actions[i];
            var harm = score < 0;
            table.RowDefinitions.Add(new RowDefinition { Height = Star() });
            var row = TableRow();

            var action = Columns(Px(26), Star());
            Put(action, ProgressParts.Icon(icon, 16, harm ? ProgressParts.Harm : Muted)).HorizontalAlignment = HorizontalAlignment.Left;
            // A long name takes a second line before it is cut.
            var text = ProgressParts.Text(name, 13, FontWeights.Medium);
            text.TextWrapping = TextWrapping.Wrap;
            text.LineHeight = 15.6;
            text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            text.MaxHeight = 31.2;
            text.HorizontalAlignment = HorizontalAlignment.Left;
            text.ToolTip = name;
            Put(action, text, 1);
            Put(row, action);

            Put(row, Number(ProgressParts.Number(score), 13, FontWeights.Normal, harm ? ProgressParts.Harm : Muted), 1);
            var gain = Number(ProgressParts.Number(xp), 14, FontWeights.Bold, null);
            if (i == 0)
            {
                var pair = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                pair.Children.Add(gain);
                var bonus = ProgressParts.Figures("+" + ProgressParts.Number(XpRules.SecondaryXp), 12, FontWeights.Bold, ProgressParts.Good);
                bonus.Margin = new Thickness(5, 1, 0, 0);
                pair.Children.Add(bonus);
                Put(row, pair, 2);
            }
            else Put(row, gain, 2);

            Put(table, new Border { Child = row, BorderBrush = ProgressParts.Line, BorderThickness = new Thickness(0, 1, 0, 0) }, 0, i + 1);
        }
        return table;
    }

    static Grid TableRow() => Columns(Star(), Px(74), Px(82));

    static TextBlock Number(string text, double size, FontWeight weight, Brush? ink)
    {
        var block = ProgressParts.Figures(text, size, weight, ink);
        block.HorizontalAlignment = HorizontalAlignment.Right;
        return block;
    }
}
