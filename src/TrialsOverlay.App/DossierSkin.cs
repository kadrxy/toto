using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Dosya: a sheet of paper (a torn bottom edge, two faint stains, a strip of tape, turned half a degree, with a shadow) in the look of the
/// game's own evaluation sheet: the trial and its map as a header, an ink stamp for the outcome, the symbols as paper boxes and a table of
/// ruled cells (time, code, candidates; or grade, time, score). The body is clear: it is the extent, which holds the tape, the turn and the
/// shadow's whole reach, so nothing of the drawing falls outside what the pill reports. The rich, short-lived kinds (Found and Candidates
/// expanded, Entry, RefEntry) draw Klasik's content on Klasik's black pill (spec ruling), as Şerit and Kapsül do.
/// </summary>
internal sealed class DossierSkin : IIslandSkin
{
    const double MinSheet = 360, RowGap = 8, Turn = -0.5;
    // What the extent holds around the sheet: the shadow's reach (blur 18, 6 down) and the tape (6 above) on each side, and a little for the turn.
    const double SideRoom = 18, TopRoom = 12, BottomRoom = 24, TurnSlack = 3;
    const double ShadowBlur = 18, ShadowDepth = 6;
    const double TapeWidth = 70, TapeHeight = 14, TapeRise = 6;
    const double BoxSize = 30, BoxGlyph = 20, BoxGap = 4, MiniSize = 26, MiniGlyph = 17;
    const double PhotoWidth = 104, PhotoHeight = 66, PhotoBorder = 4, PhotoGap = 12;
    const double RuleWidth = 1.5;

    static readonly Brush Paper = SpacedText.Hex("#E8E4DC");
    static readonly Brush Ink = SpacedText.Hex("#232220");
    static readonly Brush Second = SpacedText.Hex("#555555");
    static readonly Brush Red = SpacedText.Hex("#C62828");
    static readonly Brush Green = SpacedText.Hex("#2E7D32");
    static readonly Brush BoxFill = SpacedText.Hex("#40FFFFFF");
    static readonly Brush TapeFill = SpacedText.Hex("#D9E6DEC8");
    static readonly Brush PencilInk = SpacedText.Hex("#8C464646");
    static readonly Brush PhotoEdge = SpacedText.Hex("#F6F3EC");
    static readonly Color StainRed = Color.FromArgb(0x1A, 0xC8, 0x3C, 0x3C);
    static readonly Color StainGrey = Color.FromArgb(0x1F, 0x78, 0x6E, 0x64);

    static readonly Thickness SheetPadding = new(12, 10, 12, 12);
    static readonly Thickness StartPadding = new(14, 12, 14, 14);

    readonly IslandPill pill;
    readonly ClassicSkin classic;

    public DossierSkin(IslandPill pill)
    {
        this.pill = pill;
        classic = new ClassicSkin(pill);
    }

    // The sheet carries its own shape: the body is clear and is only the extent.
    public Brush Back => Brushes.Transparent;

    public Brush Rim => Brushes.Transparent;

    public double Radius(double height) => 0;

    // The sheet is the shape; a morph must not cut its torn edge or its shadow with the moving rectangle.
    public bool ClipsBody => false;

    double Limit => Math.Min(pill.Cap, IslandFit.WidthLimit);

    // The widest the sheet may be: the cap less the room around it.
    double Room => Limit - 2 * SideRoom - TurnSlack;

    public FrameworkElement Build(IslandModel m)
    {
        if (m.Kind is IslandKind.Found or IslandKind.Candidates or IslandKind.Entry or IslandKind.RefEntry) return classic.Framed(m);
        pill.TitleBlock = null;
        pill.CodeLineBlock = null;
        pill.FieldTrimmed = false;
        var sheet = m.Kind switch
        {
            IslandKind.Start => Start(m),
            IslandKind.Saved => Saved(m),
            IslandKind.Lobby => Lobby(m),
            _ => Compact(m),
        };
        // The padded border is the pill's content root; the stage is its one child, the rotated frame sits in the stage.
        var stage = new Grid();
        stage.Children.Add(Framed(sheet));
        return new Border { Padding = new Thickness(0, IslandPill.VerticalPadding, 0, IslandPill.VerticalPadding), Child = stage };
    }

    // ---- the kinds ----

    // Running: the time, the folded code ("—" when none), the candidate count (with the chip). Ended: grade, time (when the run had a clock)
    // and score with a result, else the time alone; then the code the run found, if any (Klasik shows it by the result chip).
    Grid Compact(IslandModel m)
    {
        var info = m.Info;
        // A run ends for the sheet when it is not live and the model says how it ended (an outcome, a result) or when it has a time: a run that
        // joined in progress has no clock and no time, and its end screen still shows the grade and the score.
        var ended = !m.Live && (m.Outcome != TrialOutcome.None || info?.Result is not null || m.Time is not null);
        var cells = new List<Cell>();
        if (ended)
        {
            if (info?.Result is { } result) cells.Add(GradeCell(result.Grade));
            if (m.Time is { } endTime) cells.Add(TimeCell(endTime));
            if (info?.Result is { } scored) cells.Add(ValueCell("score", WindowText.IslandSheetScore, IslandInfo.ScoreText(scored.Score), 33));
            if (m.Symbols is { Count: > 0 } || m.CodeText is not null) cells.Add(CodeCell(m));
        }
        else
        {
            if (m.Time is { } time) cells.Add(TimeCell(time));
            cells.Add(CodeCell(m));
            if (m.Chip is { } chip) cells.Add(ValueCell("candidates", WindowText.IslandSheetCandidates, Count(chip), 16));
        }
        var inner = Room - SheetPadding.Left - SheetPadding.Right;
        var header = Header(null, m.Title, SubLine(info?.MapName, info?.Difficulty?.Label), Marks(m, null), inner);
        return Sheet(Column(header, Row(cells, info?.Modifiers, inner)), SheetPadding);
    }

    // The trial's photo on the left, taped like a snapshot; the title, the map with the difficulty as a small stamp and the symbols on
    // its right. No table.
    Grid Start(IslandModel m)
    {
        var photo = Photo(m.Photo);
        var title = Title(m.Title);
        // The room right of the photo: the title is the one text that gives way to it.
        var inner = Room - StartPadding.Left - StartPadding.Right - (PhotoWidth + 2 * PhotoBorder) - PhotoGap;
        FitTo(title, inner);
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(title);
        var sub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        if (m.MapName is { } map) sub.Children.Add(Language(map.ToUpper(Strings.Current.Culture), 12, FontWeights.Normal, Second));
        if (m.Difficulty is { } badge)
            sub.Children.Add(Spaced(DifficultyStamp(badge), sub.Children.Count == 0 ? 0 : 8));
        if (sub.Children.Count > 0) stack.Children.Add(sub);
        if (Boxes(m.Info?.Modifiers, MiniSize, MiniGlyph, inner) is { } boxes)
        {
            boxes.Margin = new Thickness(0, 6, 0, 0);
            stack.Children.Add(boxes);
        }
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stack.Margin = new Thickness(PhotoGap, 0, 0, 0);
        Grid.SetColumn(stack, 1);
        grid.Children.Add(photo);
        grid.Children.Add(stack);
        return Sheet(grid, StartPadding);
    }

    // The last trial: a small "last trial" label above the title; the table (time, and grade and score with a result); the saved chip as a stamp.
    Grid Lobby(IslandModel m)
    {
        var info = m.Info;
        var cells = new List<Cell>();
        if (info?.Result is { } result)
        {
            cells.Add(GradeCell(result.Grade));
            if (m.Time is { } t) cells.Add(TimeCell(t));
            cells.Add(ValueCell("score", WindowText.IslandSheetScore, IslandInfo.ScoreText(result.Score), 33));
        }
        else if (m.Time is { } time) cells.Add(TimeCell(time));
        var above = Language(WindowText.IslandSheetLast, 9, FontWeights.Bold, Second);
        var inner = Room - SheetPadding.Left - SheetPadding.Right;
        var header = Header(above, m.Title, SubLine(info?.MapName, info?.Difficulty?.Label), Marks(m, m.SavedChip), inner);
        return Sheet(Column(header, Row(cells, info?.Modifiers, inner)), SheetPadding);
    }

    // The saved card: the heading, the code (the one text that may trim) and, for a seedless entry, a stamp. Every column is as wide as its
    // content; the code is capped to what the others leave, so it never ends in an ellipsis that has room to spare.
    Grid Saved(IslandModel m)
    {
        var grid = new Grid();
        var parts = new List<FrameworkElement>();
        var heading = Language(m.Heading ?? "", 13, FontWeights.Bold, Green);
        parts.Add(heading);
        TextBlock? code = null;
        if (m.Symbols is { Count: > 0 } symbols) parts.Add(SymbolStrip.Build(symbols, 20, 3, true));
        else if (m.CodeText is { } text)
        {
            code = ClassicSkin.Data(text, Art.MonoFont, 15, FontWeights.Bold, Ink);
            code.TextWrapping = TextWrapping.NoWrap;
            code.TextTrimming = TextTrimming.CharacterEllipsis;
            code.HorizontalAlignment = HorizontalAlignment.Left;
            parts.Add(code);
        }
        if (m.NoSeedChip is { } chip) parts.Add(Stamp(chip, Green, 10));
        var others = parts.Where(p => !ReferenceEquals(p, code)).Sum(Width) + 10 * (parts.Count - 1);
        if (code is not null)
        {
            FitTo(code, Room - SheetPadding.Left - SheetPadding.Right - others);
            pill.CodeLineBlock = code;
        }
        for (var i = 0; i < parts.Count; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            parts[i].Margin = new Thickness(i == 0 ? 0 : 10, 0, 0, 0);
            parts[i].VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(parts[i], i);
            grid.Children.Add(parts[i]);
        }
        return Sheet(grid, SheetPadding);
    }

    // ---- the sheet ----

    // The paper: ink-coloured text on #E8E4DC with its stains, the torn bottom edge as the clip, its width the content's (at least 360)
    // under the cap. The ground and the clip follow the size the layout gives it.
    Grid Sheet(FrameworkElement content, Thickness padding)
    {
        var sheet = new Grid { MinWidth = MinSheet, MaxWidth = Math.Max(MinSheet, Room) };
        AutomationProperties.SetAutomationId(sheet, "dossier-sheet");
        var ground = new Rectangle { Fill = Paper, IsHitTestVisible = false };
        var stainRed = new Rectangle { IsHitTestVisible = false };
        var stainGrey = new Rectangle { IsHitTestVisible = false };
        sheet.Children.Add(ground);
        sheet.Children.Add(stainRed);
        sheet.Children.Add(stainGrey);
        sheet.Children.Add(new Border { Padding = padding, Child = content });
        sheet.SizeChanged += (_, e) =>
        {
            sheet.Clip = TornEdge(e.NewSize.Width, e.NewSize.Height);
            stainRed.Fill = Stain(StainRed, 0.12, 0.30, 0.40, e.NewSize);
            stainGrey.Fill = Stain(StainGrey, 0.90, 0.80, 0.45, e.NewSize);
        };
        return sheet;
    }

    // The sheet with its shadow, the tape over its top edge, all turned half a degree. The turn is a render transform inside a frame that takes the turned
    // bounding box (TurnedFrame) and the frame's margins hold the shadow's reach, so the extent the pill reports contains the whole drawing.
    static FrameworkElement Framed(Grid sheet)
    {
        var shadowed = new Grid
        {
            Effect = new DropShadowEffect
            {
                Color = Colors.Black, Opacity = 0x8C / 255.0, BlurRadius = ShadowBlur, ShadowDepth = ShadowDepth, Direction = 270,
                RenderingBias = RenderingBias.Performance,
            },
        };
        shadowed.Children.Add(sheet);
        var tape = new Rectangle
        {
            Width = TapeWidth, Height = TapeHeight, Fill = TapeFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -TapeRise, 0, 0), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(1), IsHitTestVisible = false,
        };
        AutomationProperties.SetAutomationId(tape, "dossier-tape");
        var frame = new Grid { Margin = new Thickness(SideRoom, TopRoom, SideRoom, BottomRoom) };
        frame.Children.Add(shadowed);
        frame.Children.Add(tape);
        frame.RenderTransformOrigin = new Point(0.5, 0.5);
        frame.RenderTransform = new RotateTransform(Turn);
        return new TurnedFrame(Turn) { Child = frame };
    }

    /// <summary>
    /// Takes the room a child turned by a small angle needs (the bounding box of the turned rectangle), whatever room it is measured in:
    /// a layout transform would fit the child to the available height as well and size the pill differently from the window's room.
    /// The child keeps its own size, centred; its render transform does the turning.
    /// </summary>
    sealed class TurnedFrame : Decorator
    {
        readonly double sin, cos;

        public TurnedFrame(double degrees)
        {
            var radians = degrees * Math.PI / 180;
            (sin, cos) = (Math.Abs(Math.Sin(radians)), Math.Cos(radians));
        }

        protected override Size MeasureOverride(Size available)
        {
            if (Child is null) return default;
            Child.Measure(new Size(available.Width, double.PositiveInfinity));
            var c = Child.DesiredSize;
            return new Size(c.Width * cos + c.Height * sin, c.Height * cos + c.Width * sin);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Child is null) return finalSize;
            var c = Child.DesiredSize;
            Child.Arrange(new Rect((finalSize.Width - c.Width) / 2, (finalSize.Height - c.Height) / 2, c.Width, c.Height));
            return finalSize;
        }
    }

    // The bottom edge's zigzag (about 3 % of the height deep) as the mockup's clip: x as a share of the width, the low points at the full
    // height, the high points at 97 %.
    static Geometry TornEdge(double width, double height)
    {
        var edge = new (double X, double Y)[]
        {
            (1, 0.96), (0.96, 1), (0.92, 0.97), (0.87, 1), (0.81, 0.97), (0.75, 1), (0.69, 0.97), (0.62, 1), (0.55, 0.97), (0.48, 1),
            (0.41, 0.97), (0.34, 1), (0.27, 0.97), (0.20, 1), (0.13, 0.97), (0.07, 1), (0, 0.97),
        };
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(0, 0), true, true);
            context.LineTo(new Point(width, 0), true, false);
            foreach (var (x, y) in edge) context.LineTo(new Point(width * x, height * y), true, false);
        }
        geometry.Freeze();
        return geometry;
    }

    // A round stain (CSS: a circle at x, y of the sheet that fades out at `reach` of the way to the farthest corner).
    static Brush Stain(Color color, double x, double y, double reach, Size size)
    {
        var (cx, cy) = (size.Width * x, size.Height * y);
        var far = Math.Max(Math.Max(Distance(cx, cy), Distance(size.Width - cx, cy)), Math.Max(Distance(cx, size.Height - cy), Distance(size.Width - cx, size.Height - cy)));
        var brush = new RadialGradientBrush(color, Color.FromArgb(0, color.R, color.G, color.B))
        {
            MappingMode = BrushMappingMode.Absolute, Center = new Point(cx, cy), GradientOrigin = new Point(cx, cy), RadiusX = far * reach, RadiusY = far * reach,
        };
        brush.Freeze();
        return brush;
    }

    static double Distance(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);

    // ---- header ----

    // The header: the title (upper case, the one text that trims) over the map and difficulty; the marks (stamps, keycap) at the right. The
    // columns are as wide as their content and the title is capped to what the marks leave (no star column: a star column the layout
    // rounds down by a device pixel would put an ellipsis on a title that has room).
    Grid Header(FrameworkElement? above, string title, string? sub, FrameworkElement? marks, double inner)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        AutomationProperties.SetAutomationId(grid, "dossier-header");
        var column = new StackPanel();
        if (above is not null) column.Children.Add(above);
        var block = Title(title);
        column.Children.Add(block);
        if (sub is not null) column.Children.Add(Language(sub, 12, FontWeights.Normal, Second));
        grid.Children.Add(column);
        var marksWidth = 0.0;
        if (marks is not null)
        {
            marks.Margin = new Thickness(10, 2, 0, 0);
            marks.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(marks, 2);
            grid.Children.Add(marks);
            marksWidth = Width(marks);
        }
        FitTo(block, inner - marksWidth);
        return grid;
    }

    // Gives a text that may trim exactly <room> when it does not fit (a trimmed TextBlock would report only the width of the characters
    // that fit, which leaves the sheet a glyph or two short of the cap); a text that fits is left alone.
    static void FitTo(TextBlock block, double room)
    {
        if (Width(block) > room) block.Width = Math.Max(0, room);
    }

    TextBlock Title(string text)
    {
        var block = ClassicSkin.Text(text.ToUpper(Strings.Current.Culture), Art.MonoFont, 15, FontWeights.Bold, Ink, true);
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        block.TextWrapping = TextWrapping.NoWrap;
        block.HorizontalAlignment = HorizontalAlignment.Left;
        AutomationProperties.SetAutomationId(block, "dossier-title");
        pill.TitleBlock = block;
        return block;
    }

    // "MAP – DIFFICULTY", or either alone; null when there is neither.
    static string? SubLine(string? map, string? difficulty)
    {
        var parts = new[] { map?.ToUpper(Strings.Current.Culture), difficulty }.Where(p => !string.IsNullOrEmpty(p)).ToArray();
        return parts.Length == 0 ? null : string.Join(" – ", parts);
    }

    // The outcome's stamp (TAMAMLANDI or BAŞARISIZ; none while the run is on), the lobby's saved chip as a small green stamp, the F1 keycap.
    static FrameworkElement? Marks(IslandModel m, string? saved)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        void Add(FrameworkElement part) => row.Children.Add(Spaced(part, row.Children.Count == 0 ? 0 : 8));
        if (saved is not null) Add(Stamp(saved, Green, 10, "dossier-saved"));
        if (m.Outcome == TrialOutcome.Success) Add(Stamp(WindowText.IslandSheetDone, Red, 10, "dossier-stamp"));
        else if (m.Outcome == TrialOutcome.Fail) Add(Stamp(WindowText.IslandSheetFailed, Red, 10, "dossier-stamp"));
        if (m.OpenKey is { } key) Add(KeyCap(key));
        return row.Children.Count == 0 ? null : row;
    }

    // An ink stamp: bold mono capitals in a 1.5 DIP frame, turned four degrees. Language text.
    static Border Stamp(string text, Brush ink, double size, string id = "dossier-chip")
    {
        var stamp = new Border
        {
            BorderBrush = ink, BorderThickness = new Thickness(RuleWidth), Padding = new Thickness(4, 0, 4, 0), HorizontalAlignment = HorizontalAlignment.Right,
            RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-4), IsHitTestVisible = false,
            Child = ClassicSkin.Text(text, Art.MonoFont, size, FontWeights.Bold, ink, true),
        };
        AutomationProperties.SetAutomationId(stamp, id);
        return stamp;
    }

    // The start card's difficulty: a stamp in the badge's colour, darkened to read on paper.
    static Border DifficultyStamp(DifficultyBadge badge)
    {
        var stamp = Stamp(badge.Label, Darkened(badge.Color), 11, "dossier-difficulty");
        stamp.HorizontalAlignment = HorizontalAlignment.Left;
        return stamp;
    }

    static Brush Darkened(string hex)
    {
        var c = (SolidColorBrush)SpacedText.Hex(hex);
        var brush = new SolidColorBrush(Color.FromRgb((byte)(c.Color.R * 0.58), (byte)(c.Color.G * 0.58), (byte)(c.Color.B * 0.58)));
        brush.Freeze();
        return brush;
    }

    // The key that opens quick entry, as a keycap in ink.
    static FrameworkElement KeyCap(string name) => new Border
    {
        BorderBrush = Ink, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 1, 4, 1),
        Child = ClassicSkin.Data(name, Art.UiFont, 10, FontWeights.Bold, Ink),
    };

    // ---- the row: symbol boxes and the table ----

    sealed record Cell(string Key, string Label, FrameworkElement Value, double Weight, TextBlock? Code = null);

    static Cell TimeCell(string time) =>
        ValueCell("time", WindowText.IslandSheetTime, time, 33);

    static Cell ValueCell(string key, string label, string value, double weight) =>
        new(key, label, ClassicSkin.Data(value, Art.TitleFont, 17, FontWeights.Normal, Ink), weight);

    // The grade in red ink with a pencil ellipse around it (turned twelve degrees).
    static Cell GradeCell(string grade)
    {
        var text = ClassicSkin.Data(grade, Art.TitleFont, 21, FontWeights.Normal, Red);
        var holder = new Grid { Margin = new Thickness(9, 4, 9, 4), HorizontalAlignment = HorizontalAlignment.Center };
        holder.Children.Add(new Ellipse
        {
            Margin = new Thickness(-9, -6, -9, -6), Stroke = PencilInk, StrokeThickness = 1.2, RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform(-12), IsHitTestVisible = false,
        });
        AutomationProperties.SetAutomationId(holder.Children[0], "dossier-pencil");
        holder.Children.Add(text);
        return new Cell("grade", WindowText.IslandSheetGrade, holder, 33);
    }

    // The folded code (text, or the Beguile symbols), "—" when there is none.
    static Cell CodeCell(IslandModel m)
    {
        if (m.Symbols is { Count: > 0 } symbols)
            return new Cell("code", WindowText.IslandSheetCode, SymbolStrip.Build(symbols, 16, 3, true), 58);
        var code = ClassicSkin.Data(m.CodeText ?? "—", Art.MonoFont, 12, FontWeights.Bold, Ink);
        code.TextWrapping = TextWrapping.NoWrap;
        return new Cell("code", WindowText.IslandSheetCode, code, 58, m.CodeText is null ? null : code);
    }

    // The number of the candidate chip ("5 aday" gives 5); the chip's own text when it holds no digits.
    static string Count(string chip)
    {
        var start = chip.IndexOfAny("0123456789".ToCharArray());
        if (start < 0) return chip;
        var end = start;
        while (end < chip.Length && char.IsAsciiDigit(chip[end])) end++;
        return chip[start..end];
    }

    // The row under the header: the symbol boxes (when the info is on), then the table filling the rest. The room goes to the table
    // first at its natural width; the boxes take what is left (they drop to a "+N" box when not all fit), and only then the code ends
    // in an ellipsis. Null when there is neither.
    FrameworkElement? Row(List<Cell> cells, IReadOnlyList<IslandModifier>? modifiers, double inner)
    {
        var borders = cells.Select(CellBorder).ToList();
        for (var i = 1; i < borders.Count; i++) borders[i].Margin = new Thickness(-RuleWidth, 0, 0, 0);
        // A cell's width is read before the code is trimmed: an element measured outside a layout pass keeps its cached size when a child changes.
        var minimums = borders.Select(Width).ToList();
        var table = minimums.Sum();
        var gap = table > 0 ? RowGap : 0;
        var boxes = Boxes(modifiers, BoxSize, BoxGlyph, inner - table - gap);
        // Two DIP of slack: the layout rounds each star column up to a device pixel, which would push the row past the cap.
        var trimmed = 0.0;
        var excess = (boxes is null ? 0 : Width(boxes) + gap) + table - inner + 2;
        if (excess > 0 && cells.FirstOrDefault(c => c.Code is not null)?.Code is { } code)
        {
            code.TextTrimming = TextTrimming.CharacterEllipsis;
            var natural = Width(code);
            code.Width = Math.Max(24, natural - excess);
            trimmed = natural - code.Width;
            pill.CodeLineBlock = code;
        }
        if (boxes is null && borders.Count == 0) return null;
        var row = new Grid { FlowDirection = FlowDirection.LeftToRight };
        AutomationProperties.SetAutomationId(row, "dossier-row");
        if (boxes is not null)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            boxes.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(boxes);
        }
        if (borders.Count > 0)
        {
            var grid = new Grid { Margin = new Thickness(boxes is null ? 0 : RowGap, 0, 0, 0) };
            AutomationProperties.SetAutomationId(grid, "dossier-table");
            for (var i = 0; i < borders.Count; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cells[i].Weight, GridUnitType.Star), MinWidth = minimums[i] - (cells[i].Code is not null ? trimmed : 0) });
                Grid.SetColumn(borders[i], i);
                grid.Children.Add(borders[i]);
            }
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(grid, row.ColumnDefinitions.Count - 1);
            row.Children.Add(grid);
        }
        return row;
    }

    // One ruled cell: the label (bold mono, small) on top, the value centred (both ways) in the room under it; the row stretches every
    // cell to the tallest (the grade's), so the others' values must not hug their caption.
    static Border CellBorder(Cell cell)
    {
        var stack = new Grid();
        stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var label = ClassicSkin.Text(cell.Label, Art.MonoFont, 8, FontWeights.Bold, Ink, true);
        label.HorizontalAlignment = HorizontalAlignment.Left;
        stack.Children.Add(label);
        cell.Value.HorizontalAlignment = HorizontalAlignment.Center;
        cell.Value.VerticalAlignment = VerticalAlignment.Center;
        if (cell.Key != "grade") cell.Value.Margin = new Thickness(0, 2, 0, 2);
        Grid.SetRow(cell.Value, 1);
        stack.Children.Add(cell.Value);
        var border = new Border { BorderBrush = Ink, BorderThickness = new Thickness(RuleWidth), Padding = new Thickness(6, 1, 6, 3), Child = stack };
        AutomationProperties.SetAutomationId(border, "dossier-cell-" + cell.Key);
        return border;
    }

    // The symbols as paper boxes in log order (an ink frame, a pale fill, the glyph in its paper tint), at most what fits <room>; when
    // not all fit the last box is a "+N" for the ones left out. At least one box (the "+N") is always drawn. Null for no modifiers.
    static StackPanel? Boxes(IReadOnlyList<IslandModifier>? modifiers, double size, double glyph, double room)
    {
        if (modifiers is not { Count: > 0 }) return null;
        var capacity = Math.Max(1, (int)Math.Floor((room + BoxGap) / (size + BoxGap)));
        var shown = modifiers.Count > capacity ? capacity - 1 : modifiers.Count;
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        for (var i = 0; i < shown; i++)
            row.Children.Add(Boxed(SymbolCell.Create(modifiers[i], size - 2 * RuleWidth, glyph, true, CellShape.Bare), i, size));
        if (shown < modifiers.Count)
            row.Children.Add(Boxed(SymbolCell.Plus(modifiers.Count - shown, size - 2 * RuleWidth, true, CellShape.Bare), shown, size));
        return row;
    }

    static FrameworkElement Boxed(FrameworkElement symbol, int index, double size)
    {
        var box = new Border
        {
            Width = size, Height = size, BorderBrush = Ink, BorderThickness = new Thickness(RuleWidth), Background = BoxFill,
            Margin = new Thickness(index == 0 ? 0 : BoxGap, 0, 0, 0), Child = symbol,
        };
        AutomationProperties.SetName(box, AutomationProperties.GetName(symbol));
        AutomationProperties.SetAutomationId(box, "dossier-box");
        return box;
    }

    // ---- parts ----

    static FrameworkElement Column(Grid header, FrameworkElement? row)
    {
        var column = new StackPanel();
        column.Children.Add(header);
        if (row is not null)
        {
            row.Margin = new Thickness(0, RowGap, 0, 0);
            column.Children.Add(row);
        }
        return column;
    }

    // The trial's photo like a snapshot: a 4 DIP pale edge, turned two degrees, a small shadow.
    static FrameworkElement Photo(string? art)
    {
        var photo = new Border
        {
            BorderBrush = PhotoEdge, BorderThickness = new Thickness(PhotoBorder), VerticalAlignment = VerticalAlignment.Center,
            RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-2),
            Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0x59 / 255.0, BlurRadius = 3, ShadowDepth = 1, Direction = 270, RenderingBias = RenderingBias.Performance },
            Child = new Rectangle { Width = PhotoWidth, Height = PhotoHeight, Fill = ClassicSkin.PhotoFill(art) },
        };
        AutomationProperties.SetAutomationId(photo, "dossier-photo");
        return photo;
    }

    // Language text in ink (it flows as the language does) at the given mono size.
    static TextBlock Language(string text, double size, FontWeight weight, Brush ink)
    {
        var block = ClassicSkin.Text(text, Art.MonoFont, size, weight, ink, true);
        block.TextWrapping = TextWrapping.NoWrap;
        block.HorizontalAlignment = HorizontalAlignment.Left;
        return block;
    }

    static FrameworkElement Spaced(FrameworkElement part, double left)
    {
        part.Margin = new Thickness(left, part.Margin.Top, 0, 0);
        return part;
    }

    static double Width(FrameworkElement part)
    {
        part.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return part.DesiredSize.Width;
    }
}
