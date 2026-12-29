using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Kapsül: up to three black 36 DIP pods in one row (the start photo, the main pod, a data pod), centred together, and an optional
/// line under them (map and difficulty; on the start card the map), or over, left or right of them (<see cref="IslandPill.MapSide"/>). A
/// pod with nothing to show is not drawn. The pods draw their own ground, rim and corners, so the body is clear: it is only their
/// bounding box (and the pill's 4 DIP of air above and below), and the gaps between pods show the game.
/// </summary>
internal sealed class CapsuleSkin : IIslandSkin
{
    const double PodHeight = 36, PodGap = 7, UnderGap = 4, UnderItemGap = 6, CellGap = 8, TitleLeast = 48;
    const double MainLeft = 7, MainRight = 12, SidePad = 12;
    // A trimmed map never gets narrower than this.
    const double MapLeast = 32;

    static readonly Brush PodBack = SpacedText.Hex("#030303");
    static readonly Brush PodRim = SpacedText.Hex("#0FFFFFFF");
    static readonly Brush Amber = SpacedText.Hex("#F5A623");
    static readonly Brush MapInk = SpacedText.Hex("#A9A9A9");
    static readonly Brush Faint = SpacedText.Hex("#99FFFFFF");

    readonly IslandPill pill;

    public CapsuleSkin(IslandPill pill)
    {
        this.pill = pill;
    }

    // The pods carry their own ground, rim and corners: the body is clear.
    public Brush Back => Brushes.Transparent;

    public Brush Rim => Brushes.Transparent;

    public double Radius(double height) => 0;

    // The pods are the shapes; the body is only the extent, so a morph never cuts a pod's round ends.
    public bool ClipsBody => false;

    public FrameworkElement Build(IslandModel m)
    {
        pill.TitleBlock = null;
        var content = m.Kind switch
        {
            IslandKind.Start => Start(m),
            IslandKind.Lobby => Lobby(m),
            _ => Compact(m),
        };
        return new Border { Padding = new Thickness(0, IslandPill.VerticalPadding, 0, IslandPill.VerticalPadding), Child = content };
    }

    // ---- the kinds ----

    FrameworkElement Compact(IslandModel m)
    {
        var info = m.Info;
        var title = Title(m.Title);
        var main = new List<FrameworkElement?> { ClassicSkin.Logo(22), title };
        if (m.Time is { } time) main.Add(StripSkin.TimeGroup(m.Live ? StripSkin.LiveDot() : StripSkin.ClockGlyph(), m.Live ? 5 : 4, time));
        var right = new List<FrameworkElement?>();
        if (info?.Result is { } result) right.AddRange(Result(info, result));
        var pods = new Pods(null, new Plan(main, MainLeft, MainRight), title, new Plan(right, SidePad, SidePad));
        return Stack(pods, info?.MapName, info?.Difficulty);
    }

    FrameworkElement Start(IslandModel m)
    {
        var photo = new Grid { Width = PodHeight, Height = PodHeight, FlowDirection = FlowDirection.LeftToRight };
        photo.Children.Add(new Border { Background = PodBack, CornerRadius = new CornerRadius(PodHeight / 2) });
        photo.Children.Add(new Ellipse { Fill = ClassicSkin.PhotoFill(m.Photo) });
        photo.Children.Add(new Border { BorderBrush = PodRim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(PodHeight / 2), IsHitTestVisible = false });
        var title = Title(m.Title);
        var main = new List<FrameworkElement?> { ClassicSkin.Logo(22), title };
        var right = new List<FrameworkElement?> { m.Difficulty is { } badge ? StripSkin.Badge(badge) : null };
        return Stack(new Pods(photo, new Plan(main, MainLeft, MainRight), title, new Plan(right, SidePad, SidePad)), m.MapName, null);
    }

    FrameworkElement Lobby(IslandModel m)
    {
        var info = m.Info;
        var heading = ClassicSkin.Text(m.Heading ?? WindowText.LastTrialLabel, Art.UiFont, 11, FontWeights.Normal, Faint, true);
        var title = Title(m.Title);
        var main = new List<FrameworkElement?> { ClassicSkin.Logo(22), heading, title };
        var right = new List<FrameworkElement?>();
        if (m.Time is { } time) right.Add(StripSkin.TimeGroup(StripSkin.ClockGlyph(), 4, time));
        if (info?.Result is { } result) right.AddRange(Result(info, result));
        return Stack(new Pods(null, new Plan(main, MainLeft, MainRight), title, new Plan(right, SidePad, SidePad)), null, null);
    }

    // ---- the row of pods ----

    // One pod's cells and its paddings; null cells are skipped (a pod with nothing to show is not drawn).
    sealed record Plan(List<FrameworkElement?> Cells, double Left, double Right)
    {
        public List<FrameworkElement> Present => Cells.OfType<FrameworkElement>().ToList();
    }

        // What a row of pods is built from: the photo, the main pod with its title and the data pod.
        sealed record Pods(FrameworkElement? Photo, Plan Main, TextBlock Title, Plan Right)
        {
        /// <summary>The row's width with every cell at its natural width.</summary>
        public double Whole => (Photo is null ? 0 : PodHeight + PodGap) + PlanWidth(Main) + (Right is { Present.Count: > 0 } right ? PodGap + PlanWidth(right) : 0);

        /// <summary>The row's width with the texts that trim at their least.</summary>
        public double Least => Whole - Spare(Title, TitleLeast);

        static double Spare(TextBlock? text, double least) => text is null ? 0 : Math.Max(0, Width(text) - least);
    }

    // The pods in one row, centred: [photo] [main] [data]. Under <limit> (the pill's cap, less what a line beside them takes) the title
    // gives up its room (an ellipsis); the row never passes the limit.
    FrameworkElement Row(Pods pods, double limit)
    {
        var (photo, main, title, right) = pods;
        var rightPresent = right.Present.Count > 0;
        var photoWidth = photo is null ? 0 : PodHeight;
        var count = (photo is null ? 0 : 1) + 1 + (rightPresent ? 1 : 0);
        var rightWidth = rightPresent ? PlanWidth(right) : 0;
        var mainMax = limit - photoWidth - rightWidth - PodGap * (count - 1);
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center };
        void Add(FrameworkElement pod)
        {
            pod.Margin = new Thickness(row.Children.Count == 0 ? 0 : PodGap, 0, 0, 0);
            row.Children.Add(pod);
        }
        if (photo is not null) Add(photo);
        Add(MakePod(main, title, Math.Max(TitleLeast, mainMax), PodHeight));
        if (rightPresent) Add(MakePod(right, null, double.PositiveInfinity, PodHeight));
        return row;
    }

    // The row of pods and the optional line on its side (<see cref="IslandPill.MapSide"/>): 4 DIP under or over it, or as far left or right of it
    // as the pods are from each other, at its middle. A line beside the pods shares the cap with them: the map trims first, then the pods have
    // what is left. Where the texts of both would be trimmed under their least (a very narrow cap) the line goes under the pods.
    FrameworkElement Stack(Pods pods, string? map, DifficultyBadge? badge)
    {
        var side = pill.MapSide;
        var beside = side is HudSide.Left or HudSide.Right;
        var room = pill.Limit - PodGap - Slack;
        var line = Line(map, badge, beside ? room - pods.Whole : pill.Limit);
        if (line is null) return Row(pods, pill.Limit);
        if (beside && Width(line) + pods.Least > room) (side, beside, line) = (HudSide.Below, false, Line(map, badge, pill.Limit)!);
        var row = Row(pods, beside ? room - Width(line) : pill.Limit);
        line.VerticalAlignment = row.VerticalAlignment = VerticalAlignment.Center;
        (pill.MapPart, pill.PodsPart) = (line, row);
        var first = side is HudSide.Above or HudSide.Left;
        line.Margin = side switch
        {
            HudSide.Above => new Thickness(0, 0, 0, UnderGap),
            HudSide.Left => new Thickness(0, 0, PodGap, 0),
            HudSide.Right => new Thickness(PodGap, 0, 0, 0),
            _ => new Thickness(0, UnderGap, 0, 0),
        };
        return new StackPanel
        {
            Orientation = beside ? Orientation.Horizontal : Orientation.Vertical, FlowDirection = FlowDirection.LeftToRight,
            Children = { first ? line : row, first ? row : line },
        };
    }

    // The room the pods and a line beside them leave for the layout's rounding of both, only where the pill rounds its layout.
    double Slack => pill.UseLayoutRounding ? 2 : 0;

    // The line with the map and the difficulty badge (on the start card the map alone). It stays inside <limit>: the map trims, down to its
    // least, when the line is too wide.
    static FrameworkElement? Line(string? map, DifficultyBadge? badge, double limit)
    {
        var items = new List<FrameworkElement>();
        TextBlock? mapText = null;
        if (map is not null)
        {
            mapText = ClassicSkin.Text(map.ToUpper(Strings.Current.Culture), Art.SignFont, 12, FontWeights.Normal, MapInk, true);
            // Language text flows as the language does; set outright (the harness found the TextFlow reference left this one left to right).
            mapText.FlowDirection = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            mapText.TextWrapping = TextWrapping.NoWrap;
            mapText.TextTrimming = TextTrimming.CharacterEllipsis;
            items.Add(mapText);
        }
        if (badge is not null) items.Add(StripSkin.Badge(badge));
        if (items.Count == 0) return null;
        if (mapText is not null)
        {
            var others = items.Where(i => !ReferenceEquals(i, mapText)).Sum(Width) + UnderItemGap * (items.Count - 1);
            mapText.MaxWidth = Math.Max(MapLeast, limit - others);
        }
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center };
        for (var i = 0; i < items.Count; i++)
        {
            items[i].VerticalAlignment = VerticalAlignment.Center;
            items[i].Margin = new Thickness(i == 0 ? 0 : UnderItemGap, 0, 0, 0);
            row.Children.Add(items[i]);
        }
        return row;
    }

    // ---- pods ----

    // The pod's width with every cell (the title too) at its natural width, the cells measured as they are drawn.
    static double PlanWidth(Plan plan)
    {
        var cells = plan.Present;
        return plan.Left + plan.Right + CellGap * Math.Max(0, cells.Count - 1) + cells.Sum(Width);
    }

    static double Width(FrameworkElement cell)
    {
        cell.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return cell.DesiredSize.Width;
    }

    // A pod of <height>: its ground, the cells in a row (the title taking the room the others leave), the 1 DIP rim over it.
    static Grid MakePod(Plan plan, TextBlock? title, double maxWidth, double height)
    {
        var cells = plan.Present;
        var row = ClassicSkin.Cells(CellGap, title is null ? -1 : cells.IndexOf(title), cells.ToArray());
        row.Margin = new Thickness(plan.Left, 0, plan.Right, 0);
        var pod = new Grid { Height = height, MaxWidth = maxWidth, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        pod.Children.Add(new Border { Background = PodBack, CornerRadius = new CornerRadius(height / 2) });
        pod.Children.Add(row);
        pod.Children.Add(new Border { BorderBrush = PodRim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(height / 2), IsHitTestVisible = false });
        return pod;
    }

    // ---- parts ----

    TextBlock Title(string text)
    {
        var block = ClassicSkin.Text(text, Art.TitleFont, 14, FontWeights.Normal, Brushes.White, true);
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        block.TextWrapping = TextWrapping.NoWrap;
        pill.TitleBlock = block;
        return block;
    }

    // The grade in the island's amber, then the score, the XP and the level it reached; data, left to right in every language.
    static IEnumerable<FrameworkElement> Result(IslandInfo info, TrialResult result)
    {
        yield return ClassicSkin.Data(result.Grade, Art.TitleFont, 17, FontWeights.Normal, Amber);
        yield return ClassicSkin.Data(IslandInfo.ScoreText(result.Score), Art.MonoFont, 14, FontWeights.Bold, Brushes.White);
        if (IslandGain.Xp(info, Art.MonoFont, 14, FontWeights.Bold) is { } xp) yield return xp;
        if (IslandGain.Level(info) is { } level) yield return level;
    }
}
