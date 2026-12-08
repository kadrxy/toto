using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The sizes of one arrangement of Win the Truth entry cards; <see cref="For"/> picks the arrangement.</summary>
/// <param name="Width">NaN: as wide as its column (design 7's saved code shares the paper's width out).</param>
/// <param name="Padding">Inside the card, around the room name, the sign tile and the screen.</param>
/// <param name="Gap">Between the room name, the tile and the screen.</param>
/// <param name="RoomLines">The room name wraps to at most this many lines; 1 keeps it on one line, cut with an ellipsis.</param>
/// <param name="Spacing">Between two cards of a round: side by side, or one under the other in design 6's columns.</param>
internal sealed record TruthCardSize(double Width, double Height, Thickness Padding, double Gap, double RoomSize, double RoomLine,
    int RoomLines, double Tile, double ScreenWidth, double ScreenHeight, double DigitSize, double Spacing)
{
    /// <summary>The screen's rim: the CRT's, or the line of the paper's ink box.</summary>
    public double Rim { get; init; } = 3;

    /// <summary>Paper only: the card is an ink box (the entry); otherwise a dotted rule at its left (the saved code).</summary>
    public bool Boxed { get; init; }

    /// <summary>Design 5, four devices, the saved code (truth-known): 226 x 62, the room on two lines.</summary>
    public static readonly TruthCardSize Four = new(226, 62, new Thickness(13, 7, 8, 7), 9, 17, 19, 2, 48, 50, 46, 30, 10);

    /// <summary>Design 5, four devices, the entry (truth-entry): as <see cref="Four"/>, 244 wide.</summary>
    public static readonly TruthCardSize FourEntry = Four with { Width = 244 };

    /// <summary>Two devices, dark (truth-known-2p, truth-entry-2p): 300 wide, the room on one line, a larger tile and screen.</summary>
    public static readonly TruthCardSize Two = new(300, 62, new Thickness(16, 5, 9, 5), 12, 21, 24, 1, 50, 54, 48, 33, 12);

    /// <summary>Design 6, the saved code (truth-known-d6): 212 x 56 in a round's column, 6 apart.</summary>
    public static readonly TruthCardSize Column = new(212, 56, new Thickness(12, 6, 7, 6), 8, 16, 18, 2, 42, 46, 42, 27, 6);

    /// <summary>Design 6, the entry, four devices (truth-entry-d6): 166 x 54, the four in one row.</summary>
    public static readonly TruthCardSize Narrow = new(166, 54, new Thickness(10, 5, 6, 5), 6, 15, 17, 2, 38, 42, 38, 25, 10);

    /// <summary>Design 7, the saved code (truth-known-d7): ink on paper, as wide as the row shares out, 50 high.</summary>
    public static readonly TruthCardSize InkRow = new(double.NaN, 50, new Thickness(7, 0, 0, 0), 8, 14, 17, 2, 40, 44, 44, 30, 12);

    /// <summary>Design 7, the entry, four devices (truth-entry-d7): an ink box 200 x 50.</summary>
    public static readonly TruthCardSize InkBox = new(200, 50, new Thickness(12, 2, 10, 2), 8, 14, 17, 2, 36, 38, 38, 26, 12)
    {
        Rim = 2.5, Boxed = true,
    };

    /// <summary>Design 7, the entry, two devices: the ink box 300 wide, the room on one line.</summary>
    public static readonly TruthCardSize InkBoxTwo = InkBox with { Width = 300, RoomLines = 1 };

    /// <summary>The cards of a round in this look and shape: the saved code or the entry, two or four devices.</summary>
    public static TruthCardSize For(CodeLook look, CodeShape shape, bool entry, int devices)
    {
        var two = devices == 2;
        if (look == CodeLook.Paper) return !entry ? InkRow : two ? InkBoxTwo : InkBox;
        if (shape == CodeShape.Narrow) return !entry ? Column : two ? Two : Narrow;
        return two ? Two : entry ? FourEntry : Four;
    }
}

/// <summary>
/// One Win the Truth entry as the game's device shows it: the dark plate, the room name (white condensed letters,
/// wrapping like the device's ROOM screen), the sign tile and the digit on the murder machine's CRT glass. A missing
/// sign is an outlined empty tile, a missing digit a dim <c>?</c> on the glass (the active card's glass stays blank);
/// a card with no part at all shows only the dim <c>?</c>. The active card glows red. On paper it is ink: the room in
/// Courier Prime, the sign glued on, the digit in a hand-drawn box; the entry's cards are ink boxes (red with a caret
/// when active, dashed when empty), the saved code's have a dotted rule at their left and are tilted by hand. Room
/// names and digits are data: they read left to right in every language.
/// </summary>
internal sealed class TruthCard : Border
{
    static readonly Effect PlateShadow = new DropShadowEffect { Color = Colors.Black, Opacity = 0.7, BlurRadius = 15, ShadowDepth = 10, Direction = 270 }.Frozen();
    static readonly Brush RedRing = SpacedText.Hex("#55B3261E");
    static readonly DoubleCollection Dashes = new DoubleCollection { 3, 2 }.Frozen();
    static readonly DoubleCollection Dots = new DoubleCollection { 1, 1 }.Frozen();

    readonly RoomName room;
    readonly SignTile tile;
    readonly Border screen;
    readonly Rectangle scanLines;
    readonly TextBlock digitText;
    readonly Rectangle caret;
    readonly Grid row;
    readonly Border box;       // paper entry: the ink box round the card
    readonly Border ring;      // paper entry, active: a faint red ring outside the box
    readonly Rectangle dashed; // paper entry, nothing in it: the box drawn dashed
    readonly Line rule;        // paper saved code: the dotted rule at the card's left
    readonly Brush? darkPlate = ArtBrush.Fill(ArtNames.ListBackgroundDouble);
    readonly double paperTilt;
    TruthCardSize size;
    CodeLook look;
    string? roomKey;
    string? signKey;
    int? digit;
    bool active;

    /// <param name="paperTilt">The digit box's slight hand-drawn tilt on paper, in degrees; the sign tile leans the other way.</param>
    public TruthCard(TruthCardSize size, CodeLook look = CodeLook.Dark, double paperTilt = 0)
    {
        this.size = size;
        this.look = look;
        this.paperTilt = paperTilt;
        room = new RoomName { VerticalAlignment = VerticalAlignment.Center };
        tile = new SignTile { VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5) };
        Grid.SetColumn(tile, 1);

        digitText = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        caret = new Rectangle
        {
            Width = 3, RadiusX = 1.5, RadiusY = 1.5, Fill = PaperInk.Red,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        scanLines = new Rectangle { Fill = MurderMachine.ScanLines(), IsHitTestVisible = false };
        var glass = new Grid();
        glass.Children.Add(scanLines);
        glass.Children.Add(digitText);
        glass.Children.Add(caret);
        screen = new Border { VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5), Child = glass };
        Grid.SetColumn(screen, 2);

        row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(room);
        row.Children.Add(tile);
        row.Children.Add(screen);

        box = new Border { BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(3, 6, 4, 5) };
        ring = new Border
        {
            Margin = new Thickness(-1), BorderThickness = new Thickness(1), BorderBrush = RedRing,
            CornerRadius = new CornerRadius(4, 7, 5, 6), IsHitTestVisible = false,
        };
        dashed = new Rectangle { Stroke = PaperInk.Faint, StrokeThickness = 2, StrokeDashArray = Dashes, RadiusX = 4, RadiusY = 4 };
        rule = new Line
        {
            X1 = 1, X2 = 1, Y1 = 0, Stroke = PaperInk.Faint, StrokeThickness = 2, StrokeDashArray = Dots,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        var layers = new Grid();
        foreach (var part in new UIElement[] { ring, box, dashed, rule, row }) layers.Children.Add(part);
        Child = layers;
        ApplySize();
        Apply();
    }

    /// <summary>Resizes the card (another arrangement); what it shows stays.</summary>
    public void SetSize(TruthCardSize next)
    {
        size = next;
        ApplySize();
        Apply();
    }

    /// <summary>Draws the card dark or in ink on paper; what it shows stays.</summary>
    public void SetLook(CodeLook next)
    {
        look = next;
        Apply();
    }

    /// <summary>
    /// Shows an entry or a part of one: <paramref name="newRoom"/> a room key, <paramref name="newSign"/> a sign key,
    /// <paramref name="newDigit"/> 1-9; null is missing. <paramref name="newActive"/>: the entry's active slot (red glow).
    /// </summary>
    public void SetState(string? newRoom, string? newSign, int? newDigit, bool newActive)
    {
        roomKey = newRoom;
        signKey = newSign;
        digit = newDigit;
        active = newActive;
        Apply();
    }

    /// <summary>The accessible name and tooltip <c>{room} · {sign name} · {digit}</c> in the active language.</summary>
    public void ApplyLanguage()
    {
        var name = WindowText.TruthEntryName(roomKey, signKey, digit);
        AutomationProperties.SetName(this, name);
        ToolTip = name;
    }

    void ApplySize()
    {
        Width = size.Width;
        Height = size.Height;
        room.SetSize(size.RoomSize, size.RoomLine, size.RoomLines);
        tile.SetSize(size.Tile);
        tile.Margin = new Thickness(size.Gap, 0, 0, 0);
        screen.Width = size.ScreenWidth;
        screen.Height = size.ScreenHeight;
        screen.Margin = new Thickness(size.Gap, 0, 0, 0);
        screen.BorderThickness = new Thickness(size.Rim);
        digitText.FontSize = size.DigitSize;
        caret.Height = Math.Round(size.ScreenHeight * 0.63);
        rule.Y2 = size.Height;
    }

    // Everything the look decides is set here for both looks, so switching back and forth leaves nothing behind.
    void Apply()
    {
        var paper = look == CodeLook.Paper;
        var empty = roomKey is null && signKey is null && digit is null;
        room.Text = roomKey is null ? "" : TruthCode.Room(roomKey)?.Name ?? "";
        if (paper) room.SetInk(PaperInk.Ink, "MonoFont", FontWeights.Bold, 0);
        else room.SetInk(Brushes.White, "SignFont", FontWeights.SemiBold, 0.3);
        tile.SetLook(look);
        tile.Show(signKey);
        // Dark: a card with nothing in it has no tile at all (truth-partial); the active one shows the empty outline.
        // Paper: an empty tile is a dashed square (truth-entry-d7).
        tile.Visibility = !paper && empty && !active ? Visibility.Collapsed : Visibility.Visible;
        digitText.Text = digit is { } d ? d.ToString(System.Globalization.CultureInfo.InvariantCulture) : active ? "" : WindowText.MurderUnknown;
        if (paper) ApplyPaper(empty);
        else ApplyDark();
        ApplyLanguage();
    }

    void ApplyDark()
    {
        Background = darkPlate;
        Padding = size.Padding;
        row.Margin = new Thickness(0);
        Effect = active ? MurderMachine.GlowEffect : PlateShadow;
        foreach (var part in new UIElement[] { box, ring, dashed, rule, caret }) part.Visibility = Visibility.Collapsed;
        tile.RenderTransform = Transform.Identity;
        screen.Background = MurderMachine.Glass;
        screen.BorderBrush = MurderMachine.ScreenRim;
        screen.CornerRadius = new CornerRadius(10);
        screen.RenderTransform = Transform.Identity;
        screen.Opacity = digit is null && !active ? 0.55 : 1;
        scanLines.Visibility = Visibility.Visible;
        digitText.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        digitText.FontWeight = digit is null ? FontWeights.Bold : FontWeights.ExtraBold;
        digitText.Foreground = Brushes.White;
        digitText.Effect = MurderMachine.DigitShadow;
    }

    void ApplyPaper(bool empty)
    {
        Background = Brushes.Transparent;
        Padding = new Thickness(0);
        row.Margin = size.Padding;
        Effect = null;
        var boxed = size.Boxed;
        var missing = empty && !active;
        box.Visibility = boxed && !missing ? Visibility.Visible : Visibility.Collapsed;
        box.BorderBrush = active ? PaperInk.Red : PaperInk.Line;
        ring.Visibility = boxed && active ? Visibility.Visible : Visibility.Collapsed;
        dashed.Visibility = boxed && missing ? Visibility.Visible : Visibility.Collapsed;
        rule.Visibility = boxed ? Visibility.Collapsed : Visibility.Visible;
        caret.Visibility = active && digit is null ? Visibility.Visible : Visibility.Collapsed;
        tile.RenderTransform = new RotateTransform(-1.5 * paperTilt);
        screen.Background = Brushes.Transparent;
        screen.BorderBrush = active ? PaperInk.Red : digit is null ? PaperInk.Faint : PaperInk.Ink;
        screen.CornerRadius = boxed ? new CornerRadius(4, 6, 5, 5) : new CornerRadius(4, 7, 5, 6);
        screen.RenderTransform = new RotateTransform(paperTilt);
        screen.Opacity = 1;
        scanLines.Visibility = Visibility.Collapsed;
        digitText.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
        digitText.FontWeight = FontWeights.Normal;
        digitText.Foreground = digit is null ? PaperInk.Faint : PaperInk.Ink;
        digitText.Effect = null;
    }
}

/// <summary>
/// A room name set the way the mockups' CSS sets it: the given ink, font and letter spacing (the device's white
/// SemiBold <c>SignFont</c> with 0.3 px, or Courier Prime ink on paper), wrapped at spaces to at most the given lines
/// (the spacing counts, so a name breaks where the mockups break it), a name that needs more ending in an ellipsis on
/// the last line, and each line's glyphs centred in its line box with the leading split above and below (the baseline
/// where CSS puts it). WPF text has no letter spacing, so each character is drawn at its kerned position plus the
/// spacing before it. The names are the fixed room list (plain letters and spaces), data that reads left to right in
/// every language.
/// </summary>
internal sealed class RoomName : FrameworkElement
{
    const string Ellipsis = "…";

    readonly List<(FormattedText Glyph, Point At)> glyphs = new();
    string text = "";
    double fontSize = 17;
    double lineHeight = 19;
    int maxLines = 2;
    Brush ink = Brushes.White;
    string fontResource = "SignFont";
    FontWeight weight = FontWeights.SemiBold;
    double spacing = 0.3;
    double laidOutWidth = double.NaN;
    double widest;
    int lineCount;

    public RoomName()
    {
        FlowDirection = FlowDirection.LeftToRight;
        SetResourceReference(TextElement.FontFamilyProperty, fontResource);
    }

    public string Text
    {
        get => text;
        set
        {
            if (text == value) return;
            text = value;
            Relayout();
        }
    }

    /// <summary>The font size, the height of a line and the most lines (1: one line, cut with an ellipsis).</summary>
    public void SetSize(double size, double line, int lines)
    {
        fontSize = size;
        lineHeight = line;
        maxLines = Math.Max(1, lines);
        Relayout();
    }

    /// <summary>The ink, the font (a resource key), its weight and the letter spacing in device-independent pixels.</summary>
    public void SetInk(Brush foreground, string font, FontWeight fontWeight, double letterSpacing)
    {
        if (ReferenceEquals(ink, foreground) && font == fontResource && fontWeight == weight && letterSpacing.Equals(spacing)) return;
        ink = foreground;
        weight = fontWeight;
        spacing = letterSpacing;
        if (font != fontResource)
        {
            fontResource = font;
            SetResourceReference(TextElement.FontFamilyProperty, fontResource);
        }
        Relayout();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == TextElement.FontFamilyProperty) Relayout();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi) => Relayout();

    // As wide as the widest line measures (the spacing after its last character included), so a column sized to the
    // name gives it all the width it was wrapped in.
    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? double.MaxValue : availableSize.Width;
        Layout(width);
        return new Size(Math.Min(widest, width), lineCount * lineHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Layout(finalSize.Width);
        return finalSize;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        foreach (var (glyph, at) in glyphs) drawingContext.DrawText(glyph, at);
    }

    void Relayout()
    {
        laidOutWidth = double.NaN;
        InvalidateMeasure();
        InvalidateVisual();
    }

    void Layout(double width)
    {
        if (width.Equals(laidOutWidth)) return;
        laidOutWidth = width;
        glyphs.Clear();
        var lines = Lines(width);
        lineCount = lines.Count;
        widest = lines.Count == 0 ? 0 : lines.Max(LineWidth);
        for (var i = 0; i < lines.Count; i++) Place(lines[i], i * lineHeight);
    }

    // Greedy at spaces, as CSS wraps; past the last line, the last line ends in an ellipsis (line-clamp).
    List<string> Lines(double width)
    {
        var lines = new List<string>();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return lines;
        if (maxLines == 1)
        {
            lines.Add(LineWidth(text.Trim()) <= width ? text.Trim() : Clamp(text.Trim(), width));
            return lines;
        }
        var line = words[0];
        for (var i = 1; i < words.Length; i++)
        {
            var longer = line + " " + words[i];
            if (LineWidth(longer) <= width) line = longer;
            else
            {
                lines.Add(line);
                line = words[i];
            }
        }
        lines.Add(line);
        if (lines.Count <= maxLines) return lines;
        lines.RemoveRange(maxLines, lines.Count - maxLines);
        lines[^1] = Clamp(lines[^1], width);
        return lines;
    }

    // The line cut so that it and the ellipsis fit.
    string Clamp(string line, double width)
    {
        var kept = line;
        while (kept.Length > 0 && LineWidth(kept + Ellipsis) > width) kept = kept[..^1].TrimEnd();
        return kept + Ellipsis;
    }

    // A line's width as CSS measures it: the kerned text plus the spacing after every character.
    double LineWidth(string line) => Format(line).WidthIncludingTrailingWhitespace + spacing * line.Length;

    void Place(string line, double top)
    {
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == ' ') continue;
            var glyph = Format(line[i].ToString());
            // Where the character starts in the kerned line: the line up to and with it, less its own advance.
            var pen = Format(line[..(i + 1)]).WidthIncludingTrailingWhitespace - glyph.WidthIncludingTrailingWhitespace;
            glyphs.Add((glyph, new Point(pen + spacing * i, top + (lineHeight - glyph.Height) / 2)));
        }
    }

    FormattedText Format(string value) => new(
        value, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
        new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, weight, FontStretches.Normal),
        fontSize, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
}

/// <summary>
/// A Win the Truth sign as the device's SIGN screen shows it: the game's yellow sign image, square, zoomed 1.1x inside a
/// 2 px dark bezel (the bezel is drawn outside the tile's size). No sign: an empty tile with a faint outline. Marked (the
/// editor's picked sign): the bezel turns red and glows. On paper the sign is glued on: a thin ink edge and a soft
/// shadow; no sign is a dashed square, and marked is a red edge.
/// </summary>
internal sealed class SignTile : Grid
{
    static readonly Effect TileShadow = new DropShadowEffect { Color = Colors.Black, Opacity = 0.6, BlurRadius = 9, ShadowDepth = 3, Direction = 270 }.Frozen();
    /// <summary>The soft shadow of something glued on the paper (a sign tile, a round plaque).</summary>
    internal static readonly Effect GluedShadow = new DropShadowEffect { Color = Colors.Black, Opacity = 0.3, BlurRadius = 5, ShadowDepth = 2, Direction = 270 }.Frozen();
    static readonly Effect MarkGlow = new DropShadowEffect { Color = Color.FromRgb(0xEF, 0x44, 0x44), Opacity = 0.75, BlurRadius = 14, ShadowDepth = 0 }.Frozen();
    static readonly Brush Red = SpacedText.Hex("#EF4444");
    static readonly Brush EmptyFill = SpacedText.Hex("#08FFFFFF");
    static readonly Brush EmptyRim = SpacedText.Hex("#47FFFFFF");
    static readonly Brush GluedEdge = SpacedText.Hex("#CC1B1B1B");
    static readonly DoubleCollection Dashes = new DoubleCollection { 2, 2 }.Frozen();

    readonly Border bezel;
    readonly Border face;
    readonly Rectangle dashed;
    CodeLook look;
    string? sign;
    bool marked;

    public SignTile()
    {
        bezel = new Border { IsHitTestVisible = false };
        face = new Border();
        RenderOptions.SetBitmapScalingMode(face, BitmapScalingMode.HighQuality);
        dashed = new Rectangle { Stroke = PaperInk.Faint, StrokeThickness = 1.5, StrokeDashArray = Dashes, RadiusX = 2, RadiusY = 2 };
        Children.Add(bezel);
        Children.Add(face);
        Children.Add(dashed);
        Apply();
    }

    public void SetSize(double size)
    {
        Width = size;
        Height = size;
    }

    /// <summary>Draws the tile as the device's screen or glued on paper; the sign and the mark stay.</summary>
    public void SetLook(CodeLook newLook)
    {
        if (look == newLook) return;
        look = newLook;
        Apply();
    }

    /// <summary>Shows a sign key, or the empty outlined tile for null.</summary>
    public void Show(string? newSign)
    {
        sign = newSign;
        Apply();
    }

    public void SetMarked(bool newMarked)
    {
        marked = newMarked;
        Apply();
    }

    void Apply()
    {
        var paper = look == CodeLook.Paper;
        var image = sign is null ? null : Art.Image(ArtNames.TruthSign(sign));
        dashed.Visibility = paper && image is null ? Visibility.Visible : Visibility.Collapsed;
        face.CornerRadius = new CornerRadius(paper ? 2 : 5);
        if (image is null)
        {
            bezel.Visibility = marked ? Visibility.Visible : Visibility.Collapsed;
            bezel.Margin = new Thickness(-2);
            bezel.CornerRadius = new CornerRadius(paper ? 4 : 7);
            bezel.Background = paper ? PaperInk.Red : Red;
            face.Background = paper ? null : EmptyFill;
            face.BorderBrush = paper ? null : EmptyRim;
            face.BorderThickness = new Thickness(paper ? 0 : 1);
            Effect = marked && !paper ? MarkGlow : null;
            return;
        }
        // The sign's outer margin is cut, so the pictogram reads larger (zoomed 1.1x about the centre).
        const double shown = 1 / 1.1;
        var brush = new ImageBrush(image) { Stretch = Stretch.Fill, Viewbox = new Rect((1 - shown) / 2, (1 - shown) / 2, shown, shown) };
        brush.Freeze();
        bezel.Visibility = Visibility.Visible;
        bezel.Margin = new Thickness(paper && !marked ? -1.5 : -2);
        bezel.CornerRadius = new CornerRadius(paper ? 3.5 : 7);
        bezel.Background = marked ? (paper ? PaperInk.Red : Red) : (paper ? GluedEdge : MurderMachine.ScreenRim);
        face.Background = brush;
        face.BorderBrush = null;
        face.BorderThickness = new Thickness(0);
        Effect = marked ? (paper ? null : MarkGlow) : (paper ? GluedShadow : TileShadow);
    }
}
