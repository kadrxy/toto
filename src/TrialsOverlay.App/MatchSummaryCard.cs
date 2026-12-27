using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Modern lobby's card of the last match (spec 2026-12-25, sections 3 and 4): a glass card with a 40 high head and rows of 36, one
/// table for one team, two side by side (the local player's first) for two, at most four rows each. A row: the accent mark on the local
/// player's, the name, the rigs and the Imposter tools as icons, in a Hunt both rounds' grades behind their role icons, the score and the grade. Another
/// player's name is shown in its row and put nowhere else. No effect, no mask, no texture.
/// </summary>
public sealed class MatchSummaryCard : Border
{
    public const double HeadHeight = 40;
    public const double RowHeight = 36;
    const int TableRows = 4;
    const int RigIcons = 6; // a player carries one rig and two or three tools
    const double FootHeight = 16;

    /// <summary>The card's height with four rows.</summary>
    public const double FullHeight = HeadHeight + TableRows * RowHeight + FootHeight;

    readonly Border inner = new() { BorderThickness = new Thickness(0, 1, 0, 0), CornerRadius = new CornerRadius(13), Padding = new Thickness(20, 0, 20, 0) };

    public MatchSummaryCard()
    {
        SetResourceReference(BackgroundProperty, "Glass");
        SetResourceReference(BorderBrushProperty, "GlassBorder");
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(14);
        inner.SetResourceReference(BorderBrushProperty, "GlassTopLine");
        Child = inner;
    }

    public void Show(MatchSummary summary)
    {
        var teams = summary.Teams.Take(2).Select(team => team.Take(TableRows).ToArray()).ToArray();
        var hunt = summary.Players.Any(p => p.Rounds.Count > 0);
        var local = summary.Players.Any(p => p.IsLocal);
        Height = HeadHeight + teams.Max(team => team.Length) * RowHeight + FootHeight;

        var tables = new Grid { VerticalAlignment = VerticalAlignment.Top };
        for (var i = 0; i < teams.Length; i++)
        {
            if (i > 0) tables.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            tables.ColumnDefinitions.Add(new ColumnDefinition());
            // One table is the last match; of two, each says whose it is (without a local player neither is anyone's own).
            var head = teams.Length == 1 || !local ? i == 0 ? WindowText.LastMatch : ""
                : teams[i].Any(p => p.IsLocal) ? WindowText.OwnTeam : WindowText.RivalTeam;
            var table = new StackPanel();
            table.Children.Add(Head(head));
            foreach (var player in teams[i]) table.Children.Add(Row(player, hunt));
            Grid.SetColumn(table, i * 2);
            tables.Children.Add(table);
        }
        inner.Child = tables;
    }

    static FrameworkElement Head(string text)
    {
        var label = Text(text, 11, FontWeights.Medium);
        label.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        label.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
        label.HorizontalAlignment = HorizontalAlignment.Left;
        label.Margin = new Thickness(10, 0, 0, 0);
        return new Border { Height = HeadHeight, Child = label };
    }

    static Grid Row(SummaryPlayer player, bool hunt)
    {
        var row = new Grid { Height = RowHeight };
        void Column(double width, FrameworkElement? part)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width > 0 ? new GridLength(width) : new GridLength(1, GridUnitType.Star) });
            if (part is null) return;
            Grid.SetColumn(part, row.ColumnDefinitions.Count - 1);
            row.Children.Add(part);
        }

        Column(10, !player.IsLocal ? null : new Border
        {
            Width = 3, Height = 14, CornerRadius = new CornerRadius(1.5), Background = GlassInk.Accent,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
        });

        var name = Text(player.Name, 14, player.IsLocal ? FontWeights.SemiBold : FontWeights.Normal);
        name.Foreground = GlassInk.Ink;
        name.Margin = new Thickness(0, 0, 8, 0);
        Column(0, name);

        var rigs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        RigId? before = null;
        foreach (var rig in player.Rigs.Take(RigIcons))
        {
            var (figure, path) = Icon(Figure(rig), WindowText.Rig(rig), 16);
            path.Stroke = GlassInk.Soft;
            // The tools stand a little apart from the rigs: another role's, another round's.
            figure.Margin = new Thickness(before is null ? 0 : Rigs.IsTool(rig) == Rigs.IsTool(before.Value) ? 6 : 12, 0, 0, 0);
            rigs.Children.Add(figure);
            before = rig;
        }
        Column(RigIcons * 16 + (RigIcons - 1) * 6 + 6 + 10, rigs); // the icons, the gap at the tools and one before the rounds

        if (hunt)
            for (var round = 1; round <= 2; round++)
                Column(44, player.Rounds.FirstOrDefault(r => r.Round == round) is { } played ? Round(played) : null);

        var score = Text(player.ScoreText(Strings.Current.Culture), 14, FontWeights.Medium);
        score.Foreground = GlassInk.Soft;
        score.HorizontalAlignment = HorizontalAlignment.Right;
        Typography.SetNumeralAlignment(score, FontNumeralAlignment.Tabular);
        Column(64, score);

        var grade = Text(player.Grade, 18, FontWeights.Bold);
        grade.Foreground = player.Grade.StartsWith('A') ? GlassInk.Good : player.Grade.StartsWith('F') ? GlassInk.Accent : GlassInk.Ink;
        grade.HorizontalAlignment = HorizontalAlignment.Right;
        Column(36, grade);
        return row;
    }

    // A Hunt round: the role's icon and the round's grade, both in the label colour.
    static FrameworkElement Round(SummaryRound round)
    {
        var cell = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var (figure, path) = Icon(round.Role == HuntRole.Imposter ? LiveGlyphs.RoleImposter : LiveGlyphs.RoleReagent, WindowText.Role(round.Role), 12);
        path.SetResourceReference(Shape.StrokeProperty, "Dim");
        var grade = Text(round.Grade, 12, FontWeights.Medium);
        grade.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        grade.Margin = new Thickness(4, 0, 0, 0);
        cell.Children.Add(figure);
        cell.Children.Add(grade);
        return cell;
    }

    static TextBlock Text(string text, double size, FontWeight weight)
    {
        var block = new TextBlock
        {
            Text = text, FontSize = size, FontWeight = weight, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        };
        block.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        return block;
    }

    // A line figure of the 24 grid drawn <size> wide. A Label holds it: it has an automation peer, which carries the icon's name.
    static (Label Figure, Path Path) Icon(Geometry figure, string name, double size)
    {
        var path = new Path
        {
            Data = figure, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        };
        var grid = new Canvas { Width = 24, Height = 24 };
        grid.Children.Add(path);
        var label = new Label
        {
            Content = new Viewbox { Width = size, Height = size, Child = grid }, Padding = new Thickness(0), Background = Brushes.Transparent,
            ToolTip = name, VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(label, name);
        return (label, path);
    }

    static Geometry Figure(RigId rig) => rig switch
    {
        RigId.Stun => LiveGlyphs.RigStun,
        RigId.Blind => LiveGlyphs.RigBlind,
        RigId.Barricade => LiveGlyphs.RigBarricade,
        RigId.Jammer => LiveGlyphs.RigJammer,
        RigId.Heal => LiveGlyphs.RigHeal,
        RigId.XRay => LiveGlyphs.RigXRay,
        RigId.Stim => LiveGlyphs.RigStim,
        RigId.SteelTrap => LiveGlyphs.RigSteelTrap,
        RigId.MotionSensor => LiveGlyphs.RigMotionSensor,
        RigId.Disguise => LiveGlyphs.RigDisguise,
        RigId.Lure => LiveGlyphs.RigLure,
        _ => throw new ArgumentOutOfRangeException(nameof(rig)),
    };
}
