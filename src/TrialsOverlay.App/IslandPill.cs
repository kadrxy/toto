using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The floating island's drawing (spec 2026-12-18-dynamic-island-design.md): a black pill, sized to its content and capped at
/// <see cref="Cap"/>, that draws one <see cref="IslandModel"/>. It is code-built. A change of the model's kind morphs the pill's
/// width and height in 300 ms (ease-out) while the old content fades out and the new one in; inside one kind the content is
/// redrawn in place and the size snaps. With the system's animations off, or when asked not to animate, every change is
/// instant. The pill draws only: it never takes focus and no part of it is clickable.
/// </summary>
public sealed class IslandPill : UserControl
{
    static readonly Brush Back = SpacedText.Hex("#050506");
    static readonly Brush Rim = SpacedText.Hex("#14FFFFFF");
    static readonly Brush Soft = SpacedText.Hex("#99FFFFFF");
    static readonly Brush Faint = SpacedText.Hex("#80FFFFFF");
    static readonly Brush Muted = SpacedText.Hex("#CCFFFFFF");
    static readonly Brush KeyInk = SpacedText.Hex("#B3FFFFFF");
    static readonly Brush Amber = SpacedText.Hex("#F5A524");
    static readonly Brush Red = SpacedText.Hex("#EF4444");
    static readonly Brush AmberBack = SpacedText.Hex("#24F5A524");
    static readonly Brush GreenInk = SpacedText.Hex("#7BD88A");
    static readonly Brush GreenBack = SpacedText.Hex("#297BD88A");
    static readonly Brush StampGreen = SpacedText.Hex("#3E9B4C");
    static readonly Brush StampRing = SpacedText.Hex("#5FBF6A");
    static readonly Brush TileInk = SpacedText.Hex("#14171C");
    static readonly Brush BadgeInk = SpacedText.Hex("#111111");
    static readonly Duration MorphTime = new(TimeSpan.FromMilliseconds(300));
    static readonly Duration FadeOut = new(TimeSpan.FromMilliseconds(110));
    static readonly Duration FadeIn = new(TimeSpan.FromMilliseconds(200));
    static readonly TimeSpan FadeInStart = TimeSpan.FromMilliseconds(100);

    readonly Border body = new()
    {
        Background = Back, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        SnapsToDevicePixels = true,
    };
    readonly Grid host = new();
    readonly Border rim = new() { BorderBrush = Rim, BorderThickness = new Thickness(1), IsHitTestVisible = false };
    FrameworkElement? current;
    Size size;
    int morphs;
    bool morphing;
    Size morphFrom;

    public IslandPill()
    {
        UseLayoutRounding = true;
        IsHitTestVisible = false;
        Focusable = false;
        host.Children.Add(rim);
        body.Child = host;
        body.SizeChanged += (_, e) =>
        {
            var radius = Math.Min(34, e.NewSize.Height / 2);
            body.CornerRadius = new CornerRadius(radius);
            rim.CornerRadius = new CornerRadius(radius);
            host.Clip = new RectangleGeometry(new Rect(0, 0, e.NewSize.Width, e.NewSize.Height), radius, radius);
        };
        Content = body;
        ApplyFlow();
    }

    /// <summary>The widest the body may grow (its <c>MaxWidth</c>), in DIPs; <see cref="IslandFit.MaxWidth"/> gives it.</summary>
    public double Cap
    {
        get => body.MaxWidth;
        set
        {
            body.MaxWidth = value > 0 ? value : double.PositiveInfinity;
            if (Model is not null) Redraw();
        }
    }

    /// <summary>What the pill draws now; null before the first <see cref="Show"/>.</summary>
    public IslandModel? Model { get; private set; }

    /// <summary>The black pill (the harness reads its size and place).</summary>
    public FrameworkElement Body => body;

    /// <summary>The title of the drawn content, the text that trims first (null when the content has none).</summary>
    public TextBlock? TitleBlock { get; private set; }

    /// <summary>
    /// The one-line code of the folded Compact or the Saved card (null in every other content): the only code that may trim, with
    /// an ellipsis, once the title is down to its least and the body would still pass the cap.
    /// </summary>
    public TextBlock? CodeLineBlock { get; private set; }

    /// <summary>
    /// The size the host window must have now: while a morph runs the larger of the old and the new body size in each
    /// direction, otherwise the body's size. Raised at a morph's start and end and on every in-place size change.
    /// </summary>
    public event Action<Size>? ExtentChanged;

    /// <summary>Re-texts the pill in the active language (the language's text flow) and draws <see cref="Model"/> again.</summary>
    public void ApplyLanguage()
    {
        ApplyFlow();
        if (Model is not null) Redraw();
    }

    void ApplyFlow() =>
        Resources[ShellView.TextFlowKey] = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    /// <summary>
    /// Draws <paramref name="model"/>. An equal model changes nothing. A different kind morphs when <paramref name="animate"/> and
    /// the system animates; anything else is drawn at once.
    /// </summary>
    public void Show(IslandModel model, bool animate)
    {
        if (Equals(model, Model)) return;
        var old = Model;
        Model = model;
        // A change inside the kind a morph is heading for updates its texts and keeps the morph running.
        if (morphing && old is not null && old.Kind == model.Kind)
        {
            Retarget(model);
            return;
        }
        if (animate && Motion.Animates && old is not null && old.Kind != model.Kind && current is not null) Morph(model);
        else Redraw();
    }

    // The width a typed text takes in the field's font (the same text the pill then draws).
    static double Measure(string text, double size)
    {
        var block = Data(text.TrimEnd(' ') + new string((char)0xA0, text.Length - text.TrimEnd(' ').Length), Art.MonoFont, size, FontWeights.Bold, Brushes.White);
        block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return block.DesiredSize.Width;
    }

    // The content in place, at its own size, with no morph under way.
    void Redraw()
    {
        EndMorph();
        if (Model is null) return;
        var next = Build(Model);
        host.Children.Remove(current);
        current = next;
        host.Children.Insert(0, next);
        Place(next);
        size = Measured(next);
        RaiseExtent(size);
    }

    void Morph(IslandModel model)
    {
        // A morph under way stops where it is: its size is where the next one starts.
        var from = body.ActualWidth > 0 ? new Size(body.ActualWidth, body.ActualHeight) : size;
        EndMorph();
        var old = current!;
        var next = Build(model);
        host.Children.Insert(0, next);
        Place(next);
        var to = Measured(next);
        var id = ++morphs;
        morphing = true;
        morphFrom = from;

        old.Width = from.Width;
        old.Height = from.Height;
        next.Width = to.Width;
        next.Height = to.Height;
        next.Opacity = 0;
        body.Width = from.Width;
        body.Height = from.Height;
        current = next;
        size = to;
        RaiseExtent(new Size(Math.Max(from.Width, to.Width), Math.Max(from.Height, to.Height)));

        RunBody(from, to, id);
        old.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, FadeOut));
        next.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, FadeIn) { BeginTime = FadeInStart });
    }

    // The body's size animation from <from> to <to>; the end of the latest one ends the morph.
    void RunBody(Size from, Size to, int id)
    {
        var curve = new CubicEase { EasingMode = EasingMode.EaseOut };
        body.BeginAnimation(WidthProperty, new DoubleAnimation(from.Width, to.Width, MorphTime) { EasingFunction = curve });
        var height = new DoubleAnimation(from.Height, to.Height, MorphTime) { EasingFunction = curve };
        height.Completed += (_, _) =>
        {
            if (id != morphs) return;
            EndMorph();
            RaiseExtent(size);
        };
        body.BeginAnimation(HeightProperty, height);
    }

    // The new content of a same-kind update during a morph: it takes the running content's place (and its fade state), and
    // the body heads for the new content's size from where it is now.
    void Retarget(IslandModel model)
    {
        var next = Build(model);
        var shown = current!.Opacity;
        host.Children.Remove(current);
        host.Children.Insert(0, next);
        Place(next);
        var to = Measured(next);
        next.Width = to.Width;
        next.Height = to.Height;
        next.Opacity = shown;
        next.BeginAnimation(OpacityProperty, new DoubleAnimation(shown, 1, FadeIn));
        current = next;
        if (to != size)
        {
            size = to;
            RunBody(new Size(body.ActualWidth, body.ActualHeight), to, ++morphs);
        }
        // The window never gets smaller than the body that is still drawn (its animated size now) or than the new target.
        var drawn = new Size(double.IsNaN(body.Width) ? body.ActualWidth : body.Width, double.IsNaN(body.Height) ? body.ActualHeight : body.Height);
        RaiseExtent(new Size(Math.Max(drawn.Width, to.Width), Math.Max(drawn.Height, to.Height)));
    }

    // Stops a morph where it stands: the animations go, the body is sized to its content again, the old content is gone.
    void EndMorph()
    {
        morphing = false;
        body.BeginAnimation(WidthProperty, null);
        body.BeginAnimation(HeightProperty, null);
        body.ClearValue(WidthProperty);
        body.ClearValue(HeightProperty);
        foreach (var child in host.Children.OfType<FrameworkElement>().ToList())
        {
            if (child == rim) continue;
            if (child != current) host.Children.Remove(child);
            else
            {
                child.BeginAnimation(OpacityProperty, null);
                child.ClearValue(OpacityProperty);
                child.ClearValue(WidthProperty);
                child.ClearValue(HeightProperty);
            }
        }
    }

    static void Place(FrameworkElement content)
    {
        content.HorizontalAlignment = HorizontalAlignment.Center;
        content.VerticalAlignment = VerticalAlignment.Center;
    }

    // The content's size under the cap: the size the body takes when it is sized to it.
    Size Measured(FrameworkElement content)
    {
        content.Measure(new Size(double.IsInfinity(Cap) ? double.PositiveInfinity : Cap, double.PositiveInfinity));
        return content.DesiredSize;
    }

    void RaiseExtent(Size extent) => ExtentChanged?.Invoke(extent);

    // ---- the eight kinds ----

    FrameworkElement Build(IslandModel m)
    {
        TitleBlock = null;
        CodeLineBlock = null;
        FieldTrimmed = false;
        return m.Kind switch
        {
            IslandKind.Start => Start(m),
            IslandKind.Found => Found(m),
            IslandKind.Candidates => CandidateList(m),
            IslandKind.Saved => Saved(m),
            IslandKind.Lobby => Lobby(m),
            IslandKind.Entry => Entry(m),
            IslandKind.RefEntry => RefEntry(m),
            _ => Compact(m),
        };
    }

    // A row of cells, the one at `star` taking the room the others leave (it trims); `gap` between the cells.
    static Grid Cells(double gap, int star, params FrameworkElement?[] cells)
    {
        var grid = new Grid { VerticalAlignment = VerticalAlignment.Center };
        var column = 0;
        foreach (var cell in cells)
        {
            if (cell is null) continue;
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = column == star ? new GridLength(1, GridUnitType.Star) : GridLength.Auto,
            });
            cell.VerticalAlignment = VerticalAlignment.Center;
            cell.Margin = new Thickness(column == 0 ? 0 : gap, 0, 0, 0);
            Grid.SetColumn(cell, column++);
            grid.Children.Add(cell);
        }
        return grid;
    }

    FrameworkElement Compact(IslandModel m)
    {
        var title = Title(m.Title, Art.TitleFont, 18, FontWeights.Normal, Brushes.White);
        var group = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        if (m.Live) group.Children.Add(LiveDot());
        if (m.Time is { } time)
        {
            group.Children.Add(ClockIcon());
            var text = Data(time, Art.UiFont, 16, FontWeights.Bold, Brushes.White);
            text.Margin = new Thickness(6, 0, 0, 0);
            group.Children.Add(text);
        }
        // A folded found code: the code on one line, as the Saved card draws it (the title trims first, then the code line).
        FrameworkElement? code = null;
        if (m.Symbols is { Count: > 0 } symbols) code = SymbolStrip.Build(symbols, 24, 4, false);
        else if (m.CodeText is { } codeText) code = Data(codeText, Art.MonoFont, 20, FontWeights.Bold, Brushes.White);
        var logo = Logo(30);
        var dot = group.Children.Count > 0 ? Dot() : null;
        var clock = group.Children.Count > 0 ? group : null;
        var chipCell = m.Chip is { } chip ? Chip(chip, Amber, AmberBack) : null;
        var keyCap = KeyCap(m.OpenKey);
        if (code is TextBlock line) FitCodeLine(line, title, 14, 9 + 18, logo, dot, clock, chipCell, keyCap);
        var cells = Cells(14, 1, logo, title, code, dot, clock, chipCell, keyCap);
        return new Border { Height = 46, Padding = new Thickness(9, 0, 18, 0), Child = cells };
    }

    FrameworkElement Start(IslandModel m)
    {
        var photo = new Rectangle { Width = 150, Height = 95, RadiusX = 12, RadiusY = 12, Fill = PhotoFill(m.Photo) };
        var column = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        column.Children.Add(Title(m.Title, Art.TitleFont, 28, FontWeights.Normal, Brushes.White));
        if (m.MapName is { } map)
        {
            var mapText = Text(map.ToUpper(Strings.Current.Culture), Art.SignFont, 12, FontWeights.SemiBold, Faint, true);
            mapText.Margin = new Thickness(0, 2, 0, 0);
            column.Children.Add(mapText);
        }
        if (m.Difficulty is { } badge)
        {
            var label = Text(badge.Label, Art.UiFont, 13, FontWeights.ExtraBold, BadgeInk, true);
            column.Children.Add(new Border
            {
                Background = SpacedText.Hex(badge.Color), CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0), Child = label,
            });
        }
        if (m.Region is { } region)
        {
            // The region is language text. The row sits on the side the label above it reads from; the texts inside stay left to right.
            var line = new StackPanel
            {
                Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 8, 0, 0),
                HorizontalAlignment = Strings.Current.RightToLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            };
            line.Children.Add(Text(region, Art.UiFont, 14, FontWeights.SemiBold, Muted, true));
            column.Children.Add(line);
        }
        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        if (m.Time is { } time) right.Children.Add(Data(time, Art.UiFont, 34, FontWeights.ExtraBold, Brushes.White));
        if (m.SeedLabel is { } seed)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            line.Children.Add(Text(WindowText.LabelSeed, Art.UiFont, 14, FontWeights.SemiBold, Faint, true));
            var value = Data(seed, Art.UiFont, 14, FontWeights.SemiBold, Brushes.White);
            value.Margin = new Thickness(6, 0, 0, 0);
            line.Children.Add(value);
            right.Children.Add(line);
        }
        var cells = Cells(20, 1, photo, column, right.Children.Count > 0 ? right : null);
        if (right.Children.Count > 0) right.Margin = new Thickness(30, 0, 0, 0);
        return new Border { Padding = new Thickness(22, 18, 22, 18), Child = cells };
    }

    FrameworkElement Found(IslandModel m)
    {
        var stack = new StackPanel();
        stack.Children.Add(Header(m));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0), FlowDirection = FlowDirection.LeftToRight };
        row.Children.Add(Stamp(m.Stamp ?? ""));
        var code = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
        code.Children.Add(Code(m));
        if (m.RefLine is { } refLine) code.Children.Add(Reference(refLine));
        row.Children.Add(code);
        stack.Children.Add(row);
        return new Border { Padding = new Thickness(22, 18, 22, 18), Child = stack };
    }

    FrameworkElement CandidateList(IslandModel m)
    {
        var stack = new StackPanel();
        stack.Children.Add(Header(m));
        var rows = new Grid { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
        rows.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        rows.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var list = m.Rows ?? Array.Empty<IslandRow>();
        for (var i = 0; i < list.Count; i++)
        {
            rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var code = CandidateCard.CodeLine(m.TrialId ?? "", m.Draft, list[i].Code, 22, CodeLook.Dark);
            code.HorizontalAlignment = HorizontalAlignment.Left;
            code.VerticalAlignment = VerticalAlignment.Center;
            code.Margin = new Thickness(0, i == 0 ? 0 : 7, 0, 0);
            Grid.SetRow(code, i);
            rows.Children.Add(code);
            var label = Text(list[i].Label, Art.UiFont, 14, FontWeights.SemiBold, Soft, list[i].LabelIsText);
            label.VerticalAlignment = VerticalAlignment.Center;
            label.Margin = new Thickness(18, i == 0 ? 0 : 7, 0, 0);
            Grid.SetRow(label, i);
            Grid.SetColumn(label, 1);
            rows.Children.Add(label);
        }
        stack.Children.Add(rows);
        if (m.Hint is { } hint)
        {
            var text = Text(hint, Art.MonoFont, 14, FontWeights.Bold, PuzzleKeypad.Amber, true);
            text.TextWrapping = TextWrapping.Wrap;
            text.Margin = new Thickness(0, 12, 0, 0);
            stack.Children.Add(text);
        }
        return new Border { Padding = new Thickness(22, 18, 22, 18), Child = stack };
    }

    // Quick entry's code state: Found's header, the typed pieces as slots (or the typed text and a caret), the candidates that
    // still fit, the one line under it.
    FrameworkElement Entry(IslandModel m)
    {
        var stack = new StackPanel();
        stack.Children.Add(Header(m));
        var code = m.Tiles is { Count: > 0 } ? Code(m) : TextField(m.CodeText ?? "", null, 28);
        code.HorizontalAlignment = HorizontalAlignment.Left;
        code.Margin = new Thickness(0, 12, 0, 0);
        stack.Children.Add(code);
        if (m.Rows is { Count: > 0 } list)
        {
            var rows = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
            for (var i = 0; i < list.Count; i++)
            {
                var line = CandidateCard.CodeLine(m.TrialId ?? "", m.Draft, list[i].Code, 22, CodeLook.Dark);
                line.VerticalAlignment = VerticalAlignment.Center;
                var label = Text(list[i].Label, Art.UiFont, 14, FontWeights.SemiBold, Soft, list[i].LabelIsText);
                label.VerticalAlignment = VerticalAlignment.Center;
                label.Margin = new Thickness(18, 0, 0, 0);
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, i == 0 ? 0 : 7, 0, 0) };
                row.Children.Add(line);
                row.Children.Add(label);
                rows.Children.Add(row);
            }
            stack.Children.Add(rows);
        }
        if (Notice(m) is { } notice) stack.Children.Add(notice);
        return new Border { Padding = new Thickness(22, 18, 22, 18), Child = stack };
    }

    // Quick entry's REF state in the lobby: the last trial, the typed digits in a field, the red line.
    FrameworkElement RefEntry(IslandModel m)
    {
        var heading = Text(m.Heading ?? "", Art.UiFont, 13, FontWeights.SemiBold, Soft, true);
        var title = Title(m.Title, Art.TitleFont, 18, FontWeights.Normal, Brushes.White);
        var stack = new StackPanel();
        stack.Children.Add(Cells(12, 2, Logo(24), heading, title,
            m.Time is { } time ? Data(time, Art.UiFont, 14, FontWeights.Bold, Brushes.White) : null));
        var field = TextField(m.RefText ?? "", WindowText.RefPlaceholder, 22, m.NoticeIsError);
        field.HorizontalAlignment = HorizontalAlignment.Left;
        field.Margin = new Thickness(0, 12, 0, 0);
        stack.Children.Add(field);
        if (Notice(m) is { } notice) stack.Children.Add(notice);
        return new Border { Padding = new Thickness(22, 16, 22, 16), Child = stack };
    }

    // The amber taken-keys line or the red REF line; it wraps under the cap.
    static TextBlock? Notice(IslandModel m)
    {
        if (m.Notice is not { } text) return null;
        var block = Text(text, Art.UiFont, 14, FontWeights.SemiBold, m.NoticeIsError ? Red : Amber, true);
        block.TextWrapping = TextWrapping.Wrap;
        block.Margin = new Thickness(0, 10, 0, 0);
        return block;
    }

    // A typed value in a box: the code font, a drawn caret after it; empty, the dimmed placeholder (language text) before the caret.
    // A long text shows its end (the caret is where the player types): it is cut from the start by measured width, with an ellipsis,
    // between text elements (never inside a surrogate pair), never at the caret. Trailing spaces are drawn (a no-break space),
    // because a TextBlock measures a plain one as nothing. The room is the cap less the pill's and the field's padding and the caret.
    const double FieldChrome = 22 * 2 + 14 * 2 + 3 + 4;

    /// <summary>True when the last drawn field cut its start (the harness reads it).</summary>
    public bool FieldTrimmed { get; private set; }

    FrameworkElement TextField(string text, string? placeholder, double size, bool error = false)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
        if (text.Length > 0)
        {
            var room = Math.Min(Cap, IslandFit.WidthLimit) - FieldChrome;
            var fit = TextFit.Tail(text, room, piece => Measure(piece, size));
            FieldTrimmed |= fit.Trimmed;
            var shown = fit.Text;
            var kept = shown.TrimEnd(' ');
            shown = kept + new string((char)0xA0, shown.Length - kept.Length);
            row.Children.Add(Data(shown, Art.MonoFont, size, FontWeights.Bold, Brushes.White));
        }
        row.Children.Add(new Rectangle { Width = 2, Height = size, Fill = Brushes.White, Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        if (text.Length == 0 && placeholder is not null)
        {
            var hint = Text(placeholder, Art.MonoFont, size * 0.8, FontWeights.Bold, Faint, true);
            hint.Margin = new Thickness(10, 0, 0, 0);
            hint.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(hint);
        }
        return new Border
        {
            MinWidth = 120, MinHeight = 46, CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 4, 14, 4),
            Background = SpacedText.Hex("#14FFFFFF"), BorderBrush = error ? Red : SpacedText.Hex("#33FFFFFF"), BorderThickness = new Thickness(1.5),
            Child = row,
        };
    }

    FrameworkElement Saved(IslandModel m)
    {
        var heading = Text(m.Heading ?? "", Art.UiFont, 16, FontWeights.Bold, Brushes.White, true);
        var title = Title(m.Title, Art.TitleFont, 16, FontWeights.Normal, Soft);
        FrameworkElement? code = null;
        if (m.Symbols is { Count: > 0 } symbols) code = SymbolStrip.Build(symbols, 24, 4, false);
        else if (m.CodeText is { } text) code = Data(text, Art.MonoFont, 20, FontWeights.Bold, Brushes.White);
        var check = CheckCircle();
        var chipCell = m.NoSeedChip is { } chip ? Chip(chip, GreenInk, GreenBack) : null;
        if (code is TextBlock line) FitCodeLine(line, title, 12, 11 + 18, check, heading, chipCell);
        var cells = Cells(12, 2, check, heading, title, code, chipCell);
        return new Border { Height = 52, Padding = new Thickness(11, 0, 18, 0), Child = cells };
    }

    // The least the trial's name keeps when a one-line code needs the room: a few letters and the ellipsis.
    const double TitleLeast = 48;

    // The one-line code of the folded Compact or the Saved card, in a row of cells with <gap> between them and <padding> around:
    // the title gives up its room first (down to TitleLeast, or its whole width when shorter); past that the code ends in an
    // ellipsis, so the body never passes the cap. The expanded Found card and the window show the code whole.
    void FitCodeLine(TextBlock line, TextBlock title, double gap, double padding, params FrameworkElement?[] others)
    {
        var infinite = new Size(double.PositiveInfinity, double.PositiveInfinity);
        title.Measure(infinite);
        var used = padding + Math.Min(TitleLeast, title.DesiredSize.Width);
        var cells = 2; // the title and the code
        foreach (var cell in others)
        {
            if (cell is null) continue;
            cell.Measure(infinite);
            used += cell.DesiredSize.Width;
            cells++;
        }
        used += gap * (cells - 1);
        line.TextWrapping = TextWrapping.NoWrap;
        line.TextTrimming = TextTrimming.CharacterEllipsis;
        line.MaxWidth = Math.Max(0, Math.Min(Cap, IslandFit.WidthLimit) - used);
        CodeLineBlock = line;
    }

    FrameworkElement Lobby(IslandModel m)
    {
        var heading = Text(m.Heading ?? "", Art.UiFont, 13, FontWeights.SemiBold, Soft, true);
        var title = Title(m.Title, Art.TitleFont, 16, FontWeights.Normal, Brushes.White);
        var cells = Cells(12, 2, Logo(24), heading, title,
            m.Time is { } time ? Data(time, Art.UiFont, 14, FontWeights.Bold, Brushes.White) : null,
            m.SavedChip is { } chip ? Chip(chip, GreenInk, GreenBack) : null,
            KeyCap(m.OpenKey));
        return new Border { Height = 40, Padding = new Thickness(9, 0, 18, 0), Child = cells };
    }

    // ---- parts ----

    // Language text: it flows as the language does (right to left in Arabic); the layout around it never moves.
    static TextBlock Text(string text, FontFamily font, double size, FontWeight weight, Brush ink, bool language)
    {
        var block = new TextBlock { Text = text, FontFamily = font, FontSize = size, FontWeight = weight, Foreground = ink };
        if (language) block.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        else block.FlowDirection = FlowDirection.LeftToRight;
        return block;
    }

    // Data (a time, a seed, a code) reads left to right in every language; times keep their digit width.
    static TextBlock Data(string text, FontFamily font, double size, FontWeight weight, Brush ink)
    {
        var block = Text(text, font, size, weight, ink, false);
        Typography.SetNumeralAlignment(block, FontNumeralAlignment.Tabular);
        return block;
    }

    // The trial's name: the one text that may end in an ellipsis. It takes what room the cells around it leave.
    TextBlock Title(string title, FontFamily font, double size, FontWeight weight, Brush ink)
    {
        var block = Text(title, font, size, weight, ink, true);
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        block.TextWrapping = TextWrapping.NoWrap;
        TitleBlock = block;
        return block;
    }

    FrameworkElement Header(IslandModel m)
    {
        var title = Title(m.Title, Art.TitleFont, 18, FontWeights.Normal, Brushes.White);
        return Cells(14, 0, title, m.Chip is { } chip ? Chip(chip, Amber, AmberBack) : null, KeyCap(m.OpenKey));
    }

    // The key that opens quick entry, drawn as a keycap (a key name, not an icon of its own).
    static FrameworkElement? KeyCap(string? name) => name is null ? null : new Border
    {
        Background = SpacedText.Hex("#1AFFFFFF"), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 1, 5, 1),
        Child = Data(name, Art.UiFont, 11, FontWeights.Bold, KeyInk),
    };

    static Border Chip(string text, Brush ink, Brush back)
    {
        var chip = new Border
        {
            Background = back, Padding = new Thickness(11, 5, 11, 5), Child = Text(text, Art.UiFont, 13, FontWeights.Bold, ink, true),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        chip.SizeChanged += (_, e) => chip.CornerRadius = new CornerRadius(e.NewSize.Height / 2);
        return chip;
    }

    static FrameworkElement Logo(double size) =>
        new Image { Source = AppLogo.Mark, Width = size, Height = size, Stretch = Stretch.Uniform };

    static FrameworkElement Dot() => new Ellipse { Width = 4, Height = 4, Fill = SpacedText.Hex("#4DFFFFFF") };

    // The red live dot with a soft halo (a radial gradient behind it, no effect).
    static FrameworkElement LiveDot()
    {
        var halo = new Ellipse
        {
            Width = 22, Height = 22, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Fill = new RadialGradientBrush(Color.FromArgb(0x66, 0xEF, 0x44, 0x44), Color.FromArgb(0, 0xEF, 0x44, 0x44)),
        };
        var dot = new Ellipse { Width = 8, Height = 8, Fill = SpacedText.Hex("#EF4444"), VerticalAlignment = VerticalAlignment.Center };
        var grid = new Grid { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        grid.Children.Add(halo);
        grid.Children.Add(dot);
        return grid;
    }

    // A clock drawn as geometry: a ring and two hands.
    static FrameworkElement ClockIcon()
    {
        var ink = SpacedText.Hex("#D9FFFFFF");
        var canvas = new Canvas { Width = 16, Height = 16 };
        canvas.Children.Add(new Ellipse { Width = 13, Height = 13, Stroke = ink, StrokeThickness = 1.6, Margin = new Thickness(1.5) });
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M8,4.6 L8,8 L10.4,9.4"), Stroke = ink, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        });
        canvas.VerticalAlignment = VerticalAlignment.Center;
        return canvas;
    }

    static FrameworkElement CheckCircle()
    {
        var grid = new Grid { Width = 30, Height = 30 };
        grid.Children.Add(new Ellipse { Fill = StampGreen });
        grid.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M9,15.5 L13.2,19.6 L21,10.6"), Stroke = Brushes.White, StrokeThickness = 2.6,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        });
        return grid;
    }

    static Brush PhotoFill(string? art) =>
        art is not null && Art.Image(art) is { } image
            ? new ImageBrush(image) { Stretch = Stretch.UniformToFill }
            : SpacedText.Hex("#1C1F24");

    // The green stamp: a dashed ring and the word on a band, both turned 12 degrees; a long word is drawn smaller to stay inside.
    static FrameworkElement Stamp(string word)
    {
        var grid = new Grid
        {
            Width = 96, Height = 96, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform(-12), IsHitTestVisible = false,
        };
        grid.Children.Add(new Ellipse
        {
            Margin = new Thickness(3), Stroke = StampRing, StrokeThickness = 3, StrokeDashArray = new DoubleCollection { 2.4, 1.6 },
        });
        var band = new Border
        {
            Background = StampGreen, CornerRadius = new CornerRadius(3), Padding = new Thickness(8, 3, 8, 3),
            Child = Text(word, Art.MonoFont, 15, FontWeights.Bold, Brushes.White, true),
        };
        grid.Children.Add(new Viewbox
        {
            Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = band, Margin = new Thickness(2, 0, 2, 0),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        });
        return grid;
    }

    // The code of Found: tiles with their labels, one text in the code font, or the Beguile symbols.
    static FrameworkElement Code(IslandModel m)
    {
        if (m.Tiles is { Count: > 0 } tiles)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
            for (var i = 0; i < tiles.Count; i++)
            {
                var column = new StackPanel { Margin = new Thickness(i == 0 ? 0 : 12, 0, 0, 0) };
                var empty = tiles[i].Text.All(c => c == '·');
                var face = Text(tiles[i].Text, Art.UiFont, tiles[i].Text.Length == 1 ? 42 : 30, FontWeights.ExtraBold, empty ? Faint : TileInk, false);
                face.HorizontalAlignment = HorizontalAlignment.Center;
                face.VerticalAlignment = VerticalAlignment.Center;
                column.Children.Add(new Border
                {
                    MinWidth = 62, MinHeight = 66, CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 0, 10, 0), Child = face,
                    Background = empty ? SpacedText.Hex("#1FFFFFFF") : new LinearGradientBrush(Color.FromRgb(0xC9, 0xD9, 0xE4), Color.FromRgb(0x93, 0xA9, 0xB8), 90),
                });
                if (tiles[i].Label is { } label)
                {
                    var tag = Text(label, Art.SignFont, 11, FontWeights.SemiBold, Soft, true);
                    tag.HorizontalAlignment = HorizontalAlignment.Center;
                    tag.Margin = new Thickness(0, 5, 0, 0);
                    column.Children.Add(tag);
                }
                row.Children.Add(column);
            }
            return row;
        }
        if (m.Symbols is { Count: > 0 } symbols) return SymbolStrip.Build(symbols, 40, 8, false);
        var text = Data(m.CodeText ?? "", Art.MonoFont, 28, FontWeights.Bold, Brushes.White);
        return text;
    }

    // "Bitişte REF #371 / #746": language text; in a right to left language the seed labels keep their left to right order.
    static FrameworkElement Reference(string line)
    {
        var text = Text("", Art.UiFont, 16, FontWeights.SemiBold, Muted, true);
        text.Margin = new Thickness(0, 10, 0, 0);
        var (start, length) = Strings.Current.RightToLeft ? Labels(line) : (0, 0);
        if (length == 0)
        {
            text.Text = line;
            return text;
        }
        text.Inlines.Add(new Run(line[..start]));
        var data = Text(line.Substring(start, length), Art.UiFont, 16, FontWeights.SemiBold, Brushes.White, false);
        text.Inlines.Add(new InlineUIContainer(data) { BaselineAlignment = BaselineAlignment.Center });
        text.Inlines.Add(new Run(line[(start + length)..]));
        return text;
    }

    // The seed labels in a REF line, as one span: "#371", "#371 +1" or "#371 / #746" (the first "#" and its digits, then any
    // " / #digits" or " +digits" that follow); (0, 0) when the line has none.
    static (int Start, int Length) Labels(string line)
    {
        var start = line.IndexOf('#');
        while (start >= 0 && !(start + 1 < line.Length && char.IsAsciiDigit(line[start + 1]))) start = line.IndexOf('#', start + 1);
        if (start < 0) return (0, 0);
        var end = Digits(line, start + 1);
        while (true)
        {
            var next = end;
            while (next < line.Length && line[next] == ' ') next++;
            if (next < line.Length && line[next] == '/')
            {
                var hash = next + 1;
                while (hash < line.Length && line[hash] == ' ') hash++;
                if (hash + 1 < line.Length && line[hash] == '#' && char.IsAsciiDigit(line[hash + 1])) { end = Digits(line, hash + 1); continue; }
            }
            else if (next + 1 < line.Length && line[next] == '+' && char.IsAsciiDigit(line[next + 1])) { end = Digits(line, next + 1); continue; }
            return (start, end - start);
        }
    }

    static int Digits(string line, int from)
    {
        while (from < line.Length && char.IsAsciiDigit(line[from])) from++;
        return from;
    }
}
