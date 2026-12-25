using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Kapsül: up to three black 36 DIP pods in one row (the start photo, the main pod, a data pod), centred together, and an optional
/// line under them (map and difficulty; on the start card the map). A pod with nothing to show is not drawn. The pods draw their own
/// ground, rim and corners, so the body is clear: it is only their bounding box (and the pill's 4 DIP of air above and below), and the
/// gaps between pods show the game. The rich, short-lived kinds (Found and Candidates expanded, Entry, RefEntry) draw Klasik's content
/// on Klasik's black pill (spec ruling), exactly as Şerit does.
/// </summary>
internal sealed class CapsuleSkin : IIslandSkin
{
    const double PodHeight = 36, PodGap = 7, UnderGap = 4, UnderItemGap = 6, CellGap = 8, TitleLeast = 48, CodeLeast = 48;
    const double MainLeft = 7, MainRight = 12, SidePad = 12;
    // The room a trimmed code leaves for the layout's rounding of the pods' cells (Row), only where the pill rounds its layout.
    const double RoundSlack = 2;

    static readonly Brush PodBack = SpacedText.Hex("#030303");
    static readonly Brush PodRim = SpacedText.Hex("#0FFFFFFF");
    static readonly Brush Amber = SpacedText.Hex("#F5A623");
    static readonly Brush AmberBack = SpacedText.Hex("#3A2908");
    static readonly Brush MapInk = SpacedText.Hex("#A9A9A9");
    static readonly Brush Faint = SpacedText.Hex("#99FFFFFF");
    static readonly Brush GreenInk = SpacedText.Hex("#7BD88A");
    static readonly Brush GreenBack = SpacedText.Hex("#297BD88A");

    readonly IslandPill pill;
    readonly ClassicSkin classic;

    public CapsuleSkin(IslandPill pill)
    {
        this.pill = pill;
        classic = new ClassicSkin(pill);
    }

    // The pods carry their own ground, rim and corners: the body is clear.
    public Brush Back => Brushes.Transparent;

    public Brush Rim => Brushes.Transparent;

    public double Radius(double height) => 0;

    // The pods are the shapes; the body is only the extent, so a morph never cuts a pod's round ends.
    public bool ClipsBody => false;

    public FrameworkElement Build(IslandModel m)
    {
        if (m.Kind is IslandKind.Found or IslandKind.Candidates or IslandKind.Entry or IslandKind.RefEntry) return classic.Framed(m);
        pill.TitleBlock = null;
        pill.CodeLineBlock = null;
        pill.FieldTrimmed = false;
        var content = m.Kind switch
        {
            IslandKind.Start => Start(m),
            IslandKind.Saved => Saved(m),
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
        TextBlock? line = null;
        if (m.Symbols is { Count: > 0 } symbols) right.Add(SymbolStrip.Build(symbols, 18, 3, false));
        else if (m.CodeText is { } text) right.Add(line = ClassicSkin.Data(text, Art.MonoFont, 13, FontWeights.Bold, Brushes.White));
        if (m.Chip is { } chip) right.Add(StripSkin.Chip(chip, Amber, AmberBack));
        if (info?.Result is { } result) right.AddRange(Result(result));
        // The quick key's keycap always comes last in the data pod (it is narrow): a result or a folded code never takes its place.
        if (StripSkin.KeyCap(m.OpenKey) is { } key) right.Add(key);
        var row = Row(null, new Plan(main, MainLeft, MainRight), title, new Plan(right, SidePad, SidePad), line);
        return Stack(row, Under(info?.MapName, info?.Difficulty));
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
        var row = Row(photo, new Plan(main, MainLeft, MainRight), title, new Plan(right, SidePad, SidePad), null);
        return Stack(row, Under(m.MapName, null));
    }

    FrameworkElement Lobby(IslandModel m)
    {
        var info = m.Info;
        var heading = ClassicSkin.Text(m.Heading ?? WindowText.LastTrialLabel, Art.UiFont, 11, FontWeights.Normal, Faint, true);
        var title = Title(m.Title);
        var main = new List<FrameworkElement?> { ClassicSkin.Logo(22), heading, title };
        var right = new List<FrameworkElement?>();
        if (m.Time is { } time) right.Add(StripSkin.TimeGroup(StripSkin.ClockGlyph(), 4, time));
        if (m.SavedChip is { } saved) right.Add(StripSkin.Chip(saved, GreenInk, GreenBack));
        if (info?.Result is { } result) right.AddRange(Result(result));
        if (StripSkin.KeyCap(m.OpenKey) is { } key) right.Add(key);
        var row = Row(null, new Plan(main, MainLeft, MainRight), title, new Plan(right, SidePad, SidePad), null);
        return Stack(row, null);
    }

    FrameworkElement Saved(IslandModel m)
    {
        var heading = ClassicSkin.Text(m.Heading ?? "", Art.UiFont, 13, FontWeights.Bold, GreenInk, true);
        var main = new List<FrameworkElement?> { StripSkin.CheckCircle(), heading };
        TextBlock? line = null;
        if (m.Symbols is { Count: > 0 } symbols) main.Add(SymbolStrip.Build(symbols, 18, 3, false));
        else if (m.CodeText is { } text) main.Add(line = ClassicSkin.Data(text, Art.MonoFont, 13, FontWeights.Bold, Brushes.White));
        if (m.NoSeedChip is { } chip) main.Add(StripSkin.Chip(chip, GreenInk, GreenBack));
        return Stack(Row(null, new Plan(main, MainLeft, MainRight), null, null, line), null);
    }

    // ---- the row of pods ----

    // One pod's cells and its paddings; null cells are skipped (a pod with nothing to show is not drawn).
    sealed record Plan(List<FrameworkElement?> Cells, double Left, double Right)
    {
        public List<FrameworkElement> Present => Cells.OfType<FrameworkElement>().ToList();
    }

    // The pods in one row, centred: [photo] [main] [data]. Under the cap the room is given up in this order: a too-long one-line code
    // first (an ellipsis, never below CodeLeast), the title last. The row never passes the cap.
    FrameworkElement Row(FrameworkElement? photo, Plan main, TextBlock? title, Plan? right, TextBlock? line)
    {
        var limit = pill.Limit;
        var rightPresent = right is { Present.Count: > 0 };
        var photoWidth = photo is null ? 0 : PodHeight;
        var count = (photo is null ? 0 : 1) + 1 + (rightPresent ? 1 : 0);
        var mainWhole = PlanWidth(main);
        var rightWidth = rightPresent ? PlanWidth(right!) : 0;
        if (line is not null)
        {
            // The title keeps its natural width while the code can still give: the code takes the excess, down to its least. The widths
            // above are measured on their own, unrounded; drawn, every cell rounds to a device pixel, and a main pod held at exactly its
            // unrounded width handed the title a tenth of a DIP too little at 100 %: an ellipsis while the code still had room to give.
            // The code gives RoundSlack more (Dosya's table keeps the same two DIP), but only where the pill rounds (at 100 %): drawn at
            // another size nothing rounds, and the code is held at exactly the room it has.
            var natural = Width(line);
            var excess = photoWidth + mainWhole + rightWidth + PodGap * (count - 1) - limit + (pill.UseLayoutRounding ? RoundSlack : 0);
            line.TextWrapping = TextWrapping.NoWrap;
            line.TextTrimming = TextTrimming.CharacterEllipsis;
            // A code that does not fit gets exactly the room (a trimmed TextBlock reports only the width of the characters that fit).
            if (excess > 0) line.Width = Math.Max(Math.Min(CodeLeast, natural), natural - excess);
            pill.CodeLineBlock = line;
            rightWidth = rightPresent ? PlanWidth(right!) : 0;
        }
        var mainMax = limit - photoWidth - rightWidth - PodGap * (count - 1);
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center };
        void Add(FrameworkElement pod)
        {
            pod.Margin = new Thickness(row.Children.Count == 0 ? 0 : PodGap, 0, 0, 0);
            row.Children.Add(pod);
        }
        if (photo is not null) Add(photo);
        Add(MakePod(main, title, Math.Max(TitleLeast, mainMax)));
        if (rightPresent) Add(MakePod(right!, null, double.PositiveInfinity));
        return row;
    }

    // The row of pods, and under it (4 DIP below) the optional line.
    static FrameworkElement Stack(FrameworkElement row, FrameworkElement? under)
    {
        var column = new StackPanel { FlowDirection = FlowDirection.LeftToRight };
        column.Children.Add(row);
        if (under is not null)
        {
            under.Margin = new Thickness(0, UnderGap, 0, 0);
            column.Children.Add(under);
        }
        return column;
    }

    // The line under the pods: the map and the difficulty badge (on the start card the map alone). It stays inside the cap: the map trims
    // when the line is too wide.
    FrameworkElement? Under(string? map, DifficultyBadge? badge)
    {
        var limit = pill.Limit;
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
            mapText.MaxWidth = Math.Max(0, limit - others);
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

    // A 36 DIP pod: its ground, the cells in a row (the title taking the room the others leave), the 1 DIP rim over it.
    static Grid MakePod(Plan plan, TextBlock? title, double maxWidth)
    {
        var cells = plan.Present;
        var row = ClassicSkin.Cells(CellGap, title is null ? -1 : cells.IndexOf(title), cells.ToArray());
        row.Margin = new Thickness(plan.Left, 0, plan.Right, 0);
        var pod = new Grid { Height = PodHeight, MaxWidth = maxWidth, FlowDirection = FlowDirection.LeftToRight };
        pod.Children.Add(new Border { Background = PodBack, CornerRadius = new CornerRadius(PodHeight / 2) });
        pod.Children.Add(row);
        pod.Children.Add(new Border { BorderBrush = PodRim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(PodHeight / 2), IsHitTestVisible = false });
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

    // The grade in the island's amber, then the score; data, left to right in every language.
    static IEnumerable<FrameworkElement> Result(TrialResult result)
    {
        yield return ClassicSkin.Data(result.Grade, Art.TitleFont, 17, FontWeights.Normal, Amber);
        yield return ClassicSkin.Data(IslandInfo.ScoreText(result.Score), Art.MonoFont, 14, FontWeights.Bold, Brushes.White);
    }
}
