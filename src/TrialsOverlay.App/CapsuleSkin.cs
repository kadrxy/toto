using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Kapsül: up to three black 36 DIP pods in one row (symbols, the main pod, a data pod), centred together, and an optional line
/// under them (map and difficulty; on the start card the map and a small symbols pod). A pod with nothing to show is not drawn. The pods
/// draw their own ground, rim and corners, so the body is clear: it is only their bounding box (and the pill's 4 DIP of air above and
/// below), and the gaps between pods show the game. The rich, short-lived kinds (Found and Candidates expanded, Entry, RefEntry) draw
/// Klasik's content on Klasik's black pill (spec ruling), exactly as Şerit does.
/// </summary>
internal sealed class CapsuleSkin : IIslandSkin
{
    const double PodHeight = 36, PodGap = 7, UnderGap = 4, UnderItemGap = 6, CellGap = 8, TitleLeast = 48, CodeLeast = 48;
    const double MainLeft = 7, MainRight = 12, SidePad = 12, RoundPad = 7;
    const double SideCell = 18, SideGap = 4;
    const double RoundSlack = 0.5;
    const double MiniHeight = 26, MiniCell = 14, MiniGap = 5, MiniPad = 6;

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
        // The F1 keycap always comes last in the data pod (it is narrow): a result or a folded code never takes its place.
        if (StripSkin.KeyCap(m.OpenKey) is { } key) right.Add(key);
        var row = Row(null, info?.Modifiers, new Plan(main, MainLeft, MainRight), title, new Plan(right, SidePad, SidePad), line);
        return Stack(row, Under(info?.MapName, info?.Difficulty, null));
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
        var row = Row(photo, null, new Plan(main, MainLeft, MainRight), title, new Plan(right, SidePad, SidePad), null);
        return Stack(row, Under(m.MapName, null, m.Info?.Modifiers));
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
        var row = Row(null, info?.Modifiers, new Plan(main, MainLeft, MainRight), title, new Plan(right, SidePad, SidePad), null);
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
        return Stack(Row(null, null, new Plan(main, MainLeft, MainRight), null, null, line), null);
    }

    // ---- the row of pods ----

    // One pod's cells and its paddings; null cells are skipped (a pod with nothing to show is not drawn).
    sealed record Plan(List<FrameworkElement?> Cells, double Left, double Right)
    {
        public List<FrameworkElement> Present => Cells.OfType<FrameworkElement>().ToList();
    }

    // The pods in one row, centred: [photo or symbols] [main] [data]. The player reads the title before the symbols, so the room is given
    // up in this order under the cap: the symbols pod first (it gets what the title at its natural width and the data pod leave; it ends in
    // the "+N" cell when not every symbol fits, and is down to that cell alone at its least, which always stays), then a too-long one-line
    // code ends in an ellipsis (never below CodeLeast), and the title last. The row never passes the cap.
    FrameworkElement Row(FrameworkElement? photo, IReadOnlyList<IslandModifier>? modifiers, Plan main, TextBlock? title, Plan? right, TextBlock? line)
    {
        var limit = Math.Min(pill.Cap, IslandFit.WidthLimit);
        var rightPresent = right is { Present.Count: > 0 };
        var photoWidth = photo is null ? 0 : PodHeight;
        var pods = (photo is null ? 0 : 1) + 1 + (rightPresent ? 1 : 0);
        var mainWhole = PlanWidth(main, title, true);
        var rightWidth = rightPresent ? PlanWidth(right!, null, true) : 0;
        Grid? side = null;
        if (photo is null && modifiers is { Count: > 0 })
            side = SymbolPod(modifiers, limit - (mainWhole + rightWidth + PodGap * pods), SideCell, SideGap, PodHeight, RoundPad);
        var sideWidth = side is null ? 0 : Width(side);
        var count = pods + (side is null ? 0 : 1);
        if (line is not null)
        {
            // The title keeps its natural width while the code can still give: the code takes the excess, down to its least.
            var natural = Width(line);
            var excess = photoWidth + sideWidth + mainWhole + rightWidth + PodGap * (count - 1) - limit;
            line.TextWrapping = TextWrapping.NoWrap;
            line.TextTrimming = TextTrimming.CharacterEllipsis;
            // A code that does not fit gets exactly the room (a trimmed TextBlock reports only the width of the characters that fit).
            if (excess > 0) line.Width = Math.Max(Math.Min(CodeLeast, natural), natural - excess);
            pill.CodeLineBlock = line;
            rightWidth = rightPresent ? PlanWidth(right!, null, true) : 0;
        }
        var mainMax = limit - photoWidth - sideWidth - rightWidth - PodGap * (count - 1);
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center };
        void Add(FrameworkElement pod)
        {
            pod.Margin = new Thickness(row.Children.Count == 0 ? 0 : PodGap, 0, 0, 0);
            row.Children.Add(pod);
        }
        if (photo is not null) Add(photo);
        if (side is not null) Add(side);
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

    // The line under the pods: the map and the difficulty badge, or on the start card the map and a small symbols pod (height 26).
    // Everything stays inside the cap: the map keeps its width, the symbols drop for a "+N" (down to that cell alone), and the map trims
    // only if the line is still too wide.
    FrameworkElement? Under(string? map, DifficultyBadge? badge, IReadOnlyList<IslandModifier>? mini)
    {
        var limit = Math.Min(pill.Cap, IslandFit.WidthLimit);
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
        var used = items.Sum(Width) + UnderItemGap * Math.Max(0, items.Count - 1);
        if (mini is { Count: > 0 })
        {
            var pod = SymbolPod(mini, limit - used - (items.Count > 0 ? UnderItemGap : 0), MiniCell, MiniGap, MiniHeight, MiniPad);
            if (pod is not null) items.Add(pod);
        }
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

    // The pod's width with the title at its natural width, or at its least (TitleLeast, or its own width when shorter); the cells
    // measured as they are drawn.
    static double PlanWidth(Plan plan, TextBlock? title, bool whole)
    {
        var cells = plan.Present;
        var total = plan.Left + plan.Right + CellGap * Math.Max(0, cells.Count - 1);
        foreach (var cell in cells) total += ReferenceEquals(cell, title) && !whole ? Math.Min(TitleLeast, Width(cell)) : Width(cell);
        return total;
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
        return Shell(row, PodHeight, maxWidth);
    }

    static Grid Shell(FrameworkElement content, double height, double maxWidth)
    {
        var pod = new Grid { Height = height, MaxWidth = maxWidth, FlowDirection = FlowDirection.LeftToRight };
        pod.Children.Add(new Border { Background = PodBack, CornerRadius = new CornerRadius(height / 2) });
        pod.Children.Add(content);
        pod.Children.Add(new Border { BorderBrush = PodRim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(height / 2), IsHitTestVisible = false });
        return pod;
    }

    // The modifiers as bare symbols in a pod, in log order; when they do not all fit in <room> (the pod's own width), the last cell is the
    // "+N" for the ones left out (as wide as its text needs, see SymbolCell.Plus). Its least is the "+N" cell alone (all symbols hidden),
    // drawn even when <room> is smaller. Null only for no modifiers.
    static Grid? SymbolPod(IReadOnlyList<IslandModifier> modifiers, double room, double cell, double gap, double height, double pad)
    {
        var count = modifiers.Count;
        if (count == 0) return null;
        var available = room - 2 * pad;
        FrameworkElement? plus = null;
        var shown = count;
        for (; shown > 0; shown--)
        {
            plus = shown < count ? SymbolCell.Plus(count - shown, cell, false, CellShape.Bare) : null;
            // Each gap is charged half a device pixel more (RoundSlack): the layout rounds a 5 DIP margin up to a whole pixel at 150 %, and a
            // pod that fills the cap would otherwise pass it by a few DIP.
            var gaps = shown - 1 + (plus is null ? 0 : 1);
            if (shown * cell + gaps * (gap + RoundSlack) + (plus is null ? 0 : plus.Width) <= available + 0.001) break;
        }
        if (shown == 0) plus = SymbolCell.Plus(count, cell, false, CellShape.Bare);
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(pad, 0, pad, 0),
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
        };
        for (var i = 0; i < shown; i++) row.Children.Add(Spaced(SymbolCell.Create(modifiers[i], cell, cell, false, CellShape.Bare), i, gap));
        if (plus is not null) row.Children.Add(Spaced(plus, shown, gap));
        // A pod is never narrower than it is high (the "+N" cell alone would leave a pill squeezed to 32 DIP).
        var pod = Shell(row, height, double.PositiveInfinity);
        pod.MinWidth = height;
        return pod;
    }

    static FrameworkElement Spaced(FrameworkElement cell, int index, double gap)
    {
        cell.Margin = new Thickness(index == 0 ? 0 : gap, 0, 0, 0);
        return cell;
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
