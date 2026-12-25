using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// How the candidate card arranges itself: <see cref="Column"/>, a framed card of its own whose two codes are stacked with
/// each seed under its code (design 5, and design 7 beside a code that leaves it room); <see cref="Row"/>, no frame (it
/// sits in a panel the layout draws) and each seed beside its code (design 6's bottom panel); <see cref="Wide"/>, framed,
/// each seed beside its code and the one code's stamp beside the code (design 7's bottom row, under a Decoder code that
/// needs the paper's whole width).
/// </summary>
public enum CandidateShape { Column, Row, Wide }

/// <summary>
/// The piece candidates card of a seedless run (spec 2026-12-18-piece-candidates-design.md, "Card"): the header
/// <c>N ADAY</c>, then by count: none fits (<see cref="WindowText.CandidatesNone"/>); the one code with the green
/// BULUNDU stamp and its end screen's REF; two or three codes, each with its seed, and the hint line; more than three the
/// hint line only. The codes and seeds are data and read left to right in every language: the parts the player entered
/// are drawn in the text colour, the parts only the archive gives in amber. A Broadcast card that lists no code also shows
/// the pieces as the three slots (the entry hides its slots under the card). <see cref="CodeSection"/> fills it
/// (<see cref="Show"/>); a layout places it and gives it its width (<see cref="FrameworkElement.Width"/>) and
/// <see cref="Shape"/>. Codes never wrap: a code wider than the card is drawn smaller. Glass: the tiles' glass card instead of
/// the art, the Glass inks and the stamp pill, at Dark's sizes.
/// </summary>
public sealed class CandidateCard : UserControl, ILookable, ILanguageAware
{
    static readonly Brush DarkBase = SpacedText.Hex("#0E0F13");
    static readonly Brush DarkMuted = SpacedText.Hex("#B3FFFFFF");
    static readonly Brush DarkFaint = SpacedText.Hex("#40FFFFFF");
    static readonly Brush StampLabelInk = SpacedText.Hex("#0D0E12");
    static ImageBrush? stampMask;

    readonly Grid root = new();
    // The blackveil art has ragged, partly transparent edges: a solid base under its inner area keeps the page from
    // showing through behind the text.
    readonly Rectangle darkBase = new() { Margin = new Thickness(8, 7, 8, 7), Fill = DarkBase };
    readonly Image art = new() { Stretch = Stretch.Fill };
    // The frame of the looks without art (<see cref="DrawFrame"/>).
    readonly Border frame = new();
    readonly StackPanel body = new() { VerticalAlignment = VerticalAlignment.Center };
    string trialId = "";
    string? draft;
    CandidateSet? candidates;
    bool amberKeys;
    CandidateShape shape = CandidateShape.Column;

    public CandidateCard()
    {
        SnapsToDevicePixels = true;
        root.Children.Add(darkBase);
        root.Children.Add(art);
        root.Children.Add(frame);
        root.Children.Add(body);
        Content = root;
        Rebuild();
    }

    /// <summary>The look the card is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>Dark (designs 5 and 6), ink on paper (design 7) or Glass (Modern). Keeps what the card shows.</summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        Rebuild();
    }

    /// <summary>The card's arrangement (<see cref="CandidateShape"/>); <see cref="CodeSection"/> puts back
    /// <see cref="CandidateShape.Column"/> before every Arrange.</summary>
    public CandidateShape Shape
    {
        get => shape;
        set
        {
            if (shape == value) return;
            shape = value;
            Rebuild();
        }
    }

    /// <summary>The candidates shown (null: none given yet).</summary>
    public CandidateSet? Candidates => candidates;

    /// <summary>Re-texts the card in the active language; what it shows stays.</summary>
    public void ApplyLanguage() => Rebuild();

    /// <summary>
    /// Shows <paramref name="set"/> for the pieces in <paramref name="draftText"/> (the input's <see cref="ICodeInput.Draft"/>)
    /// of <paramref name="trial"/>. <paramref name="amberPieces"/>: the Broadcast panel shows amber rings, so the hint of two
    /// or three codes points at them (<see cref="WindowText.CandidatesPickAmber"/>).
    /// </summary>
    public void Show(string trial, string? draftText, CandidateSet set, bool amberPieces)
    {
        trialId = trial;
        draft = draftText;
        candidates = set;
        amberKeys = amberPieces;
        Rebuild();
    }

    bool Paper => Look == CodeLook.Paper;

    Brush TextInk => LookTokens.Pick(Look, Brushes.White, PaperInk.Ink, GlassInk.Ink);

    Brush SoftInk => LookTokens.Pick(Look, DarkMuted, PaperInk.Soft, GlassInk.Soft);

    Brush AmberInk => LookTokens.Pick(Look, PuzzleKeypad.Amber, PaperInk.Amber, GlassInk.Amber);

    // The single candidate's code. Glass's digits run wider: four Decoder stations at 23 would be fitted to under 0.65.
    double SingleSize => LookTokens.Pick(Look, 23, 25, 22);

    void Rebuild()
    {
        var framed = shape != CandidateShape.Row;
        darkBase.Visibility = framed && Look == CodeLook.Dark ? Visibility.Visible : Visibility.Collapsed;
        art.Visibility = darkBase.Visibility;
        // The plate's art is asked for only when the card draws it, and a collapsed image would still hold it under Glass.
        if (art.Visibility == Visibility.Visible && candidates is not null) art.Source = Art.Image(ArtNames.BlackveilMedium);
        else if (Look == CodeLook.Glass) art.Source = null;
        frame.Visibility = framed && Look != CodeLook.Dark ? Visibility.Visible : Visibility.Collapsed;
        DrawFrame();
        body.Margin = framed ? new Thickness(16, 13, 16, 15) : new Thickness(0);
        body.Children.Clear();
        if (candidates is not { } set) return;

        body.Children.Add(Header(set.Count));
        var broadcast = PuzzleCatalog.For(trialId) == PuzzleFormat.Broadcast;
        switch (set.Count)
        {
            case 0:
                if (broadcast) body.Children.Add(Fit(Slots(), new Thickness(0, 2, 0, 0)));
                body.Children.Add(Note(WindowText.CandidatesNone, SoftInk, 14, FontWeights.Normal, new Thickness(0, 6, 0, 0)));
                break;
            case 1 when shape == CandidateShape.Wide:
            {
                // The stamp beside the code and its REF line: the wide card is short.
                var single = set.Candidates[0];
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
                text.Children.Add(Fit(CodeLine(single, SingleSize), new Thickness(0)));
                text.Children.Add(SeedLine(single));
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                line.Children.Add(FoundStamp());
                line.Children.Add(text);
                body.Children.Add(Fit(line, new Thickness(0, 2, 0, 0)));
                break;
            }
            case 1:
            {
                var single = set.Candidates[0];
                body.Children.Add(FoundStamp());
                body.Children.Add(Fit(CodeLine(single, SingleSize), new Thickness(0, 4, 0, 0)));
                body.Children.Add(SeedLine(single));
                break;
            }
            case 2 or 3:
                // Two codes stack each seed under its code; three (and the row and wide shapes) put the seed beside it, so
                // the card keeps its height.
                var beside = shape != CandidateShape.Column || set.Count == 3;
                for (var i = 0; i < set.Count; i++) body.Children.Add(Candidate(set.Candidates[i], beside, i == 0));
                body.Children.Add(Hint(broadcast && amberKeys ? WindowText.CandidatesPickAmber : WindowText.CandidatesMore));
                break;
            default:
                if (broadcast) body.Children.Add(Fit(Slots(), new Thickness(0, 2, 0, 0)));
                body.Children.Add(Hint(WindowText.CandidatesMore));
                break;
        }
    }

    // Paper: the ink frame. Glass: the tiles' glass card (their radius, edge and the line inside the top edge), laid under the body
    // so the card's padding stays Dark's.
    void DrawFrame()
    {
        var glass = Look == CodeLook.Glass;
        frame.Background = glass ? GlassInk.Plate : null;
        frame.BorderBrush = glass ? GlassInk.PlateEdge : PaperInk.Line;
        frame.BorderThickness = new Thickness(glass ? 1 : 2);
        frame.CornerRadius = new CornerRadius(glass ? GlassInk.PlateRadius : 3);
        if (!glass) frame.Child = null;
        else if (frame.Child is null)
        {
            var top = new Border { BorderThickness = new Thickness(0, 1, 0, 0), CornerRadius = new CornerRadius(GlassInk.PlateRadius - 1) };
            top.SetResourceReference(Border.BorderBrushProperty, "GlassTopLine");
            frame.Child = top;
        }
    }

    // N ADAY in spaced title letters, upper case in the UI culture; drawn smaller when it is wider than the card.
    FrameworkElement Header(int count)
    {
        var letters = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        SpacedText.Fill(letters, WindowText.Candidates(count).ToUpper(Strings.Current.Culture), 15, TextInk, "TitleFont", FontWeights.Normal, 4);
        return Fit(letters, new Thickness(0, 0, 0, 6));
    }

    // One candidate: its code and its seed label (#n), stacked or side by side.
    FrameworkElement Candidate(CodeCandidate entry, bool beside, bool first)
    {
        var code = CodeLine(entry, Paper ? (beside ? 19 : 22) : (beside ? 17 : 20));
        var seed = new TextBlock
        {
            Text = entry.HasSeed ? entry.CompactLabel : WindowText.NoSeed, FontSize = Paper ? 14 : 13, Foreground = SoftInk,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // A seed label is data and reads left to right; "seed yok" is language text and flows as the language does.
        if (entry.HasSeed) seed.FlowDirection = FlowDirection.LeftToRight;
        else seed.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        seed.SetResourceReference(TextBlock.FontFamilyProperty, Paper ? "MonoFont" : "UiFont");
        FrameworkElement shown;
        if (beside)
        {
            // Only the code is drawn smaller when the line is wider than the card; the seed beside it keeps its size.
            seed.Margin = new Thickness(12, 0, 0, 0);
            var line = new Grid { HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, first ? 2 : 7, 0, 0) };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.Children.Add(Fit(code, new Thickness(0)));
            Grid.SetColumn(seed, 1);
            line.Children.Add(seed);
            shown = line;
        }
        else
        {
            seed.HorizontalAlignment = HorizontalAlignment.Center;
            seed.Margin = new Thickness(0, 1, 0, 0);
            var stack = new StackPanel();
            stack.Children.Add(Fit(code, new Thickness(0)));
            stack.Children.Add(seed);
            stack.Margin = new Thickness(0, first ? 2 : 9, 0, 0);
            shown = stack;
        }
        AutomationProperties.SetName(shown, CodeCandidates.Short(trialId, entry.Code) + " " + (entry.HasSeed ? entry.CompactLabel : WindowText.NoSeed));
        return shown;
    }

    FrameworkElement CodeLine(CodeCandidate entry, double size) => CodeLine(trialId, draft, entry.Code, size, Look);

    /// <summary>
    /// The code as the card writes it (<see cref="CodeCandidates.Short"/>): the parts the player entered in the text colour, the rest amber.
    /// Beguile is its four symbol icons, an amber bar under each symbol only the archive gives. A Decoder part whose symbol is
    /// picked at its station has the symbol's icon before its digits (a fixed station's symbol goes without saying). The island
    /// draws its candidate rows with the same method.
    /// </summary>
    public static FrameworkElement CodeLine(string trialId, string? draft, string code, double size, CodeLook look)
    {
        var paper = look == CodeLook.Paper;
        var textInk = LookTokens.Pick(look, Brushes.White, PaperInk.Ink, GlassInk.Ink);
        var amberInk = LookTokens.Pick(look, PuzzleKeypad.Amber, PaperInk.Amber, GlassInk.Amber);
        var format = PuzzleCatalog.For(trialId);
        if (format == PuzzleFormat.Beguile && BeguileCode.TryParse(code, out var symbols))
        {
            var given = CodeDraft.TryParseBeguile(draft, out var picked) ? picked : new string?[4];
            var icons = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center };
            var icon = Math.Round(size * 1.3);
            for (var i = 0; i < symbols.Length; i++)
            {
                var cell = new StackPanel { Margin = new Thickness(i == 0 ? 0 : 6, 0, 0, 0) };
                cell.Children.Add(SymbolStrip.Build(new[] { symbols[i] }, icon, 0, paper));
                cell.Children.Add(new Rectangle
                {
                    Height = 3, RadiusX = 1.5, RadiusY = 1.5, Margin = new Thickness(3, 3, 3, 0),
                    Fill = given[i] is null ? amberInk : Brushes.Transparent,
                });
                icons.Children.Add(cell);
            }
            return icons;
        }
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center };
        var groups = Groups(trialId, draft, format, code);
        for (var g = 0; g < groups.Count; g++)
        {
            var (symbol, parts) = groups[g];
            var text = CodeText(size, look);
            foreach (var (part, given) in parts) text.Inlines.Add(new Run(part) { Foreground = given ? textInk : amberInk });
            FrameworkElement shown = text;
            var gap = size * 0.5;
            if (symbol is not null && DecoderIcon(symbol, Math.Round(size * 0.9), paper) is { } icon)
            {
                // The icon marks the group's start, so the gap before it is a little narrower: four parts stay readable.
                icon.Margin = new Thickness(0, 0, Math.Round(size * 0.1), 0);
                var group = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
                group.Children.Add(icon);
                group.Children.Add(text);
                shown = group;
                gap = size * 0.4;
            }
            shown.Margin = new Thickness(g == 0 ? 0 : gap, 0, 0, 0);
            row.Children.Add(shown);
        }
        return row;
    }

    // A Decoder symbol as the entry draws it: the bundled art on dark, as ink on paper; null when the art is missing.
    static FrameworkElement? DecoderIcon(string symbol, double size, bool paper)
    {
        var art = ArtNames.DecoderSymbol(symbol);
        FrameworkElement icon;
        if (paper)
        {
            if (SymbolInk.MaskArt(art) is not { } mask) return null;
            icon = new Rectangle { Width = size, Height = size, Fill = PaperInk.Ink, OpacityMask = mask };
        }
        else
        {
            if (Art.Image(art) is not { } source) return null;
            var image = new Image { Width = size, Height = size, Source = source, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            icon = image;
        }
        icon.VerticalAlignment = VerticalAlignment.Center;
        var name = WindowText.DecoderSymbol(symbol);
        icon.ToolTip = name;
        AutomationProperties.SetName(icon, name);
        return icon;
    }

    // The code's groups of parts, each part with whether the player entered it: a Broadcast pair (letter, number), the
    // murder digits, a Decoder part's digits (with the part's symbol when it is picked at its station, else null). A code
    // that does not parse is one plain group.
    static List<(string? Symbol, List<(string Part, bool Given)> Parts)> Groups(string trialId, string? draft, PuzzleFormat format, string code)
    {
        var groups = new List<(string?, List<(string, bool)>)>();
        switch (format)
        {
            case PuzzleFormat.Broadcast when BroadcastCode.TryParse(code, out var pairs):
            {
                var letters = new HashSet<char>();
                var numbers = new HashSet<int>();
                if (CodeDraft.TryParseBroadcast(draft, out var slots))
                    foreach (var slot in slots)
                    {
                        if (slot.Letter is { } l) letters.Add(l);
                        if (slot.Number is { } n) numbers.Add(n);
                    }
                foreach (var pair in pairs)
                    groups.Add((null, new List<(string, bool)>
                    {
                        (pair.Letter.ToString(), letters.Contains(pair.Letter)),
                        (pair.Number.ToString("00", System.Globalization.CultureInfo.InvariantCulture), numbers.Contains(pair.Number)),
                    }));
                break;
            }
            case PuzzleFormat.Murder when MurderCode.TryParse(code, out var digits):
            {
                var given = CodeDraft.TryParseMurder(draft, out var typed) ? typed : new int?[3];
                groups.Add((null, Enumerable.Range(0, 3).Select(i => (digits[i].ToString(System.Globalization.CultureInfo.InvariantCulture), given[i] is not null)).ToList()));
                break;
            }
            case PuzzleFormat.Decoder when DecoderCode.TryParse(trialId, code, out var value):
            {
                var boxes = CodeDraft.TryParseDecoder(trialId, draft, out var parsed) ? parsed : Array.Empty<DecoderBoxDraft>();
                // The box that holds each part: the box of its symbol, or the box without a symbol whose digits the
                // matching gives that part (a typed digit is the player's, wherever the symbol is still to pick).
                var held = CodeCandidates.DecoderBoxes(trialId, draft, code);
                var trial = DecoderCode.For(trialId)!;
                // The parts in display order; `held` is indexed by the code's own part order.
                var partIndex = new Dictionary<string, int>(StringComparer.Ordinal);
                for (var i = 0; i < value.Parts.Count; i++) partIndex[value.Parts[i].Symbol] = i;
                foreach (var part in DecoderCode.DisplayParts(trial, value.Parts))
                {
                    var p = partIndex[part.Symbol];
                    var box = held?[p] is { } b ? boxes[b] : null;
                    groups.Add((DecoderCode.IsPick(trial, part.Symbol) ? part.Symbol : null,
                        Enumerable.Range(0, 3).Select(i => (part.Digits[i].ToString(), box is not null && box.Digits[i] is not null)).ToList()));
                }
                break;
            }
            default:
                groups.Add((null, new List<(string, bool)> { (code, true) }));
                break;
        }
        return groups;
    }
    // The Broadcast pieces as the entry's three slots: found letters and numbers in the pressed red, missing ones as ?.
    FrameworkElement Slots()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center };
        var slots = CodeDraft.TryParseBroadcast(draft, out var parsed) ? parsed : Array.Empty<BroadcastSlot>();
        var found = LookTokens.Pick(Look, BroadcastPanel.Red, PaperInk.Red, GlassInk.Red);
        var missing = LookTokens.Pick(Look, DarkFaint, PaperInk.Faint, GlassInk.Faint);
        for (var i = 0; i < 3; i++)
        {
            var slot = i < slots.Length ? slots[i] : default;
            var text = CodeText(Paper ? 22 : 20, Look);
            text.Margin = new Thickness(i == 0 ? 0 : 12, 0, 0, 0);
            text.Inlines.Add(slot.Letter is { } letter ? new Run(letter.ToString()) { Foreground = found } : new Run("?") { Foreground = missing });
            text.Inlines.Add(slot.Number is { } number
                ? new Run(number.ToString("00", System.Globalization.CultureInfo.InvariantCulture)) { Foreground = found }
                : new Run("??") { Foreground = missing });
            row.Children.Add(text);
        }
        return row;
    }

    // A code's text in the code font: the mono font in bold on dark, the typewriter font on paper (as the entry's slots), Glass's
    // digits in ink.
    static TextBlock CodeText(double size, CodeLook look)
    {
        var paper = look == CodeLook.Paper;
        var text = new TextBlock { FontSize = size, FontWeight = paper ? FontWeights.Normal : FontWeights.Bold, FlowDirection = FlowDirection.LeftToRight };
        if (look == CodeLook.Glass)
        {
            GlassInk.Digits(text);
            text.Foreground = GlassInk.Ink;
        }
        else text.SetResourceReference(TextBlock.FontFamilyProperty, paper ? "TitleFont" : "MonoFont");
        return text;
    }

    // Bitişte REF #n, the label in the text colour: what the end screen shows for that seed.
    // The single candidate's seed line: its REF, or "seed yok" for a code the archive holds only seedless.
    FrameworkElement SeedLine(CodeCandidate single) =>
        single.HasSeed ? RefLine(single.SeedLabel) : Note(WindowText.NoSeed, SoftInk, 13.5, FontWeights.Normal, new Thickness(0, 4, 0, 0));

    FrameworkElement RefLine(string label)
    {
        var line = WindowText.CandidatesRef(label);
        var text = Note("", SoftInk, 13.5, FontWeights.Normal, new Thickness(0, 4, 0, 0));
        var at = line.IndexOf(label, StringComparison.Ordinal);
        if (at < 0) text.Text = line;
        else
        {
            text.Inlines.Add(new Run(line[..at]));
            if (Strings.Current.RightToLeft)
            {
                // The label is data: it keeps its left to right order inside the right to left sentence.
                var data = new TextBlock { Text = label, Foreground = TextInk, FontWeight = FontWeights.Bold, FontSize = 13.5, FlowDirection = FlowDirection.LeftToRight };
                data.SetResourceReference(TextBlock.FontFamilyProperty, Paper ? "MonoFont" : "UiFont");
                text.Inlines.Add(new InlineUIContainer(data) { BaselineAlignment = BaselineAlignment.Center });
            }
            else text.Inlines.Add(new Run(label) { Foreground = TextInk, FontWeight = FontWeights.Bold });
            text.Inlines.Add(new Run(line[(at + label.Length)..]));
        }
        return text;
    }

    // The amber hint line under the codes.
    FrameworkElement Hint(string text) => Note(text, AmberInk, 13.5, FontWeights.SemiBold, new Thickness(0, 9, 0, 0));

    // Language text: centred, wrapping, flowing as the language does.
    TextBlock Note(string text, Brush ink, double size, FontWeight weight, Thickness margin)
    {
        var note = new TextBlock
        {
            Text = text, Foreground = ink, FontSize = size, FontWeight = weight, Margin = margin,
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
        };
        note.SetResourceReference(TextBlock.FontFamilyProperty, Paper ? "MonoFont" : "UiFont");
        note.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        return note;
    }

    // The green BULUNDU stamp: the KAYITLI stamp's ink (the Ok brush) and label (CodeSection), smaller. Glass: its pill.
    FrameworkElement FoundStamp()
    {
        if (Look == CodeLook.Glass) return CodeStamp.GlassPill(new TextBlock { Text = WindowText.CandidatesFound.ToUpper(Strings.Current.Culture) });
        var ink = new Rectangle { Width = 64, HorizontalAlignment = HorizontalAlignment.Center };
        ink.SetResourceReference(Rectangle.FillProperty, "Ok");
        if (StampMask() is { } mask) ink.OpacityMask = mask;
        else ink.Visibility = Visibility.Collapsed;
        var text = new TextBlock { Text = WindowText.CandidatesFound.ToUpper(Strings.Current.Culture), FontSize = 12, Foreground = StampLabelInk };
        text.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
        text.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        var label = new Border
        {
            CornerRadius = new CornerRadius(2), Padding = new Thickness(6, 2, 6, 1),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = text,
        };
        label.SetResourceReference(Border.BackgroundProperty, "Ok");
        // The ink ring is 64 px; a long word's label may reach past it, as a stamp's band does, up to 96 px.
        var stamp = new Grid
        {
            Width = 96, Height = 64, HorizontalAlignment = HorizontalAlignment.Center, Opacity = Paper ? 0.85 : 0.92,
            RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-12), IsHitTestVisible = false,
        };
        stamp.Children.Add(ink);
        stamp.Children.Add(new Viewbox
        {
            Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = label,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        });
        return stamp;
    }

    // The stamp art as a mask, made once (null without the art: a solid green square would be worse than no ink).
    static ImageBrush? StampMask()
    {
        if (stampMask is null && ArtBrush.Fill(ArtNames.LevekupStamp, ArtWidths.Stamp) is ImageBrush stampBrush)
        {
            stampMask = new ImageBrush(stampBrush.ImageSource) { Stretch = Stretch.Uniform };
            stampMask.Freeze();
        }
        return stampMask;
    }

    // Draws <element> smaller when it is wider than the card (never larger), centred.
    static Viewbox Fit(UIElement element, Thickness margin) => new()
    {
        Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = element,
        HorizontalAlignment = HorizontalAlignment.Center, Margin = margin,
    };
}
