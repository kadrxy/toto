using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// How the code inputs and displays draw themselves: the stage 1 dark look, ink on paper (design 7), or Glass (the Modern theme's
/// code area). A part that does not draw Glass yet draws Dark for it.
/// </summary>
public enum CodeLook { Dark, Paper, Glass }

/// <summary>A code input or display that can be drawn in either look. Changing the look keeps its state.</summary>
public interface ILookable
{
    void SetLook(CodeLook look);
}

/// <summary>
/// How much room a design's code area gives a code that has its own arrangement per design (Win the Truth): Wide, the
/// page's width (designs 5 and 7: rows), or Narrow, design 6's page side (columns, the entry restacked).
/// </summary>
public enum CodeShape { Wide, Narrow }

/// <summary>A code input or display that arranges itself for the code area's shape. Changing the shape keeps its state.</summary>
public interface IShapeable
{
    void SetShape(CodeShape shape);
}

/// <summary>
/// A code input or display with texts of its own (a hint, accessible names, tooltips). A language switch re-texts it
/// in place: what is typed or shown, the active slot and focus all stay.
/// </summary>
public interface ILanguageAware
{
    void ApplyLanguage();
}

/// <summary>
/// One design of the Canlı durum tab. <see cref="View"/> is a fixed 1120 × 684 area (the page under the title bar)
/// that paints its own page background. The live view shows exactly one layout and tells it what to show; the
/// layout never reads the log, the store or the keys itself.
/// </summary>
public interface ILiveLayout
{
    /// <summary>The 1120 × 684 element the live view puts under the title bar.</summary>
    FrameworkElement View { get; }

    /// <summary>The design's code area. The live view hands it to the single <see cref="CodeSection"/>.</summary>
    ICodeLayout Code { get; }

    /// <summary>
    /// Shows a scene text (lobby, menu, game closed...) and hides the trial view. With <paramref name="last"/> set, the
    /// last trial's strip sits directly under the text in the design's style, holding <paramref name="open"/>; with
    /// null the strip and the button are left out and the scene looks exactly as it did before the strip existed.
    /// </summary>
    /// <param name="open">The live view's <c>Son imtihanı gör</c> button, lent like a code part (see the
    /// remarks on <see cref="ShowTrial"/>).</param>
    void ShowScene(string text, LastTrialLine? last, Button open);

    /// <summary>
    /// Shows the trial view with this card (called again whenever a value changes, e.g. the time). With
    /// <paramref name="back"/> set (the last trial view), the tag <c>Son imtihan</c> and that <c>Geri</c> button sit
    /// at the page's top-left in the design's style; with null they are left out. With <paramref name="refEntry"/> set (a
    /// seedless run that takes a REF number) the seed row shows it in place of the seed text (the seed's short label and the
    /// candidates count stay, stepping aside while the field is open: <see cref="RefEntry.IsOpenOn"/>); with null the seed
    /// row is as it was.
    /// </summary>
    /// <remarks>
    /// The two buttons and the REF entry belong to the live view. Before it passes one, it has taken it out of its old parent and put
    /// back its design 5 look, so a layout places it and may restyle it exactly as it may a code part's button
    /// (see <see cref="CodeParts"/>), but never changes its Content, IsEnabled, Visibility or Focusable (always off).
    /// A layout that no longer shows a button (null, or the other view) hides its own container for it.
    /// </remarks>
    void ShowTrial(TrialCard card, string? logDifficulty, Button? back, FrameworkElement? refEntry);

    /// <summary>Shows neither a scene nor a trial.</summary>
    void ShowNothing();

    bool ShowsTrial { get; }

    bool ShowsScene { get; }

    /// <summary>
    /// Shows (true) or hides (false) the layout's own page background; it keeps its room either way. The live view hides
    /// it wherever the live page is not exactly the layout's size: while the layout is scaled down under a bar (a smaller copy of
    /// the page would leave strips of another background beside it) and in a larger live page (a maximized window, where the
    /// 1120 x 684 page would show as a box); <see cref="CreateFullPage"/> or the shell's page art stands in for it.
    /// </summary>
    void ShowPage(bool shown);

    /// <summary>
    /// A new copy of the layout's page background that the live view draws unscaled behind the layout over the whole live page
    /// while the layout's own page is hidden (<see cref="ShowPage"/>), so the page reads as one surface edge to edge: design 7's
    /// desk; null where nothing has to stand in: designs 5 and 6 (and design 7 without its grain art), whose page is the shell's
    /// page art, and Modern, which has no page of its own.
    /// </summary>
    FrameworkElement? CreateFullPage();

    /// <summary>
    /// The room, in the layout's own units, between its box and the page's left edge while it is scaled down under a bar
    /// in a page no wider than the layout (the normal window); 0 otherwise (no bar, or a wider, maximized page, where the
    /// layout floats). A design whose part runs to the page's left edge (design 6's info column) paints that far.
    /// </summary>
    void ReachLeft(double width);
}

/// <summary>
/// The code area of one design: it places the <see cref="CodeParts"/> that <see cref="CodeSection"/> owns.
/// <para>
/// <see cref="CodeSection"/> calls <see cref="Arrange"/> after every state change (a new trial or seed, Known ⇄ Entry,
/// Düzelt, a save) and when the design is switched. Before each call it has already detached every part from its
/// old parent, set the parts' Visibility for the state and reset every part to its stage 1 (design 5) look; see
/// <see cref="CodeParts"/> for what a layout may change.
/// </para>
/// </summary>
public interface ICodeLayout
{
    /// <summary>The look the inputs and displays get in this design.</summary>
    CodeLook Look { get; }

    /// <summary>The shape the inputs and displays get in this design (<see cref="IShapeable"/>).</summary>
    CodeShape Shape { get; }

    /// <summary>
    /// Puts the parts this design uses into its own panels and leaves the rest out. Every call must fully define
    /// the layout's hosts (a host that held the previous Display or Input is set to the current one or cleared) and
    /// the visibility of the layout's own containers for <paramref name="known"/>.
    /// </summary>
    /// <param name="known">True: the saved code is shown (Known). False: the entry is open (Entry). In Known the display can still be a
    /// <see cref="RawCodeDisplay"/> when the stored code does not parse in the trial's format (a Soon trial's read-only code always is).</param>
    /// <param name="noCode">True: the no-code panel replaces the whole code area (<see cref="PuzzleCatalog.ShowsPanel(string, string?, AnswerTable)"/>
    /// for the shown run); only <see cref="CodeParts.NoCode"/> shows and <paramref name="known"/> means nothing.</param>
    void Arrange(CodeParts parts, bool known, bool noCode);
}

/// <summary>
/// The visual parts of the code section. <see cref="CodeSection"/> owns them, keeps their content and state, and
/// lends them to the active <see cref="ICodeLayout"/>.
/// <para>
/// A layout must not change a part's Visibility, IsEnabled, Text or Content (that is state), nor anything inside
/// <see cref="Header"/>, <see cref="Stamp"/>, <see cref="Votes"/> or the buttons' content; inside <see cref="Source"/>
/// only <see cref="OwnLine"/>'s text look, alignments and Min/Max sizes. It may change, and <see cref="CodeSection"/>
/// resets before every Arrange:
/// on every part including Display and Input: Width, Height, Margin, the alignments, LayoutTransform,
/// RenderTransform(Origin), Opacity, Effect, and the attached Grid / Canvas / DockPanel / ZIndex values;
/// on the fixed parts also Min/MaxWidth and Min/MaxHeight;
/// on the TextBlocks: Style, Foreground, Background, the font properties, TextAlignment, TextWrapping,
/// TextTrimming, Padding, LineHeight;
/// on the buttons: Style, Template, Background, Foreground, BorderBrush, BorderThickness, Padding, the font
/// properties, the content alignments and Cursor (the label inherits Foreground and the fonts from its button).
/// </para>
/// <para>
/// Display and Input get their look from <see cref="ILookable.SetLook"/> (the layout's <see cref="ICodeLayout.Look"/>)
/// and their shape from <see cref="IShapeable.SetShape"/> (<see cref="ICodeLayout.Shape"/>), never from the layout.
/// A design that wants another header or stamp draws its own and leaves the part out.
/// </para>
/// </summary>
public sealed class CodeParts
{
    internal CodeParts(FrameworkElement header, TextBlock subtitle, FrameworkElement stamp, FrameworkElement source, TextBlock ownLine,
        PlayerBadge badge, VoteRow votes, Button editButton, Button saveButton, Button clearButton, TextBlock errorLine, NoCodePanel noCode,
        CandidateCard candidates)
    {
        NoCode = noCode;
        Candidates = candidates;
        Header = header;
        Subtitle = subtitle;
        Stamp = stamp;
        Source = source;
        OwnLine = ownLine;
        Badge = badge;
        Votes = votes;
        EditButton = editButton;
        SaveButton = saveButton;
        ClearButton = clearButton;
        ErrorLine = errorLine;
    }

    /// <summary>The ŞİFRE header (<see cref="CodeHeader"/>: the 250 × 56 plate with spaced title-font letters, a small label in the
    /// Glass look). Always visible.</summary>
    public FrameworkElement Header { get; }

    /// <summary>
    /// <c>Seed {label} için tablonda var</c> (Known), <c>… için henüz kayıt yok</c> (Entry), or without a seed in the
    /// log <c>Bu imtihan için notların</c> (<see cref="WindowText.PosterNotes"/>, the notepad). Always visible;
    /// design 5 leaves it out.
    /// </summary>
    public TextBlock Subtitle { get; }

    /// <summary>The green KAYITLI stamp (<see cref="CodeStamp"/>: 116 × 116, tilted; a pill in the Glass look). Visible in Known only.</summary>
    public FrameworkElement Stamp { get; }

    /// <summary>
    /// The saved code in Known (<see cref="MurderDisplay"/>, <see cref="BroadcastDisplay"/>, <see cref="BeguileDisplay"/>,
    /// <see cref="TruthDisplay"/>, <see cref="DecoderDisplay"/>, or <see cref="RawCodeDisplay"/> for a stored code that does not
    /// parse in the trial's format), null in Entry. A new instance for every Known state.
    /// A <see cref="BroadcastDisplay"/> has a side column in the entry slots' place that a layout may fill with parts
    /// (<see cref="BroadcastDisplay.SetSide"/>); <see cref="CodeSection"/> empties it before every Arrange.
    /// </summary>
    public UIElement? Display { get; internal set; }

    /// <summary>
    /// The entry control in Entry (<see cref="MurderInput"/>, <see cref="BroadcastInput"/>, <see cref="BeguileInput"/>,
    /// <see cref="TruthInput"/> or <see cref="DecoderInput"/>), null in Known. Kept across design switches, so a
    /// half-typed code survives.
    /// </summary>
    public UIElement? Input { get; internal set; }

    /// <summary>
    /// The source line under the saved code (spec B): <see cref="Badge"/> then <see cref="OwnLine"/>, one part a layout
    /// places (the text fills the width it is given). A layout keeps it within its room (review R4): in a row with
    /// <see cref="Votes"/> and <see cref="EditButton"/> through <see cref="SideBySide"/>, in a narrow column with a line
    /// cap (<see cref="CapLines"/>). Visible in Known only.
    /// </summary>
    public FrameworkElement Source { get; }

    /// <summary>
    /// The source line's text, inside <see cref="Source"/>: <c>Senin kaydın · …</c> (own record), <c>Ekleyen: {name}</c>
    /// (a community code a player added) or <c>Topluluk arşivi</c>. Trimmed with an ellipsis when cut; for an adder the
    /// whole line is its tooltip. A layout restyles it (its text look, alignments and Min/Max sizes) but never places it:
    /// it places <see cref="Source"/>. In right-to-left text a layout that gives <see cref="Source"/> a wide room aligns
    /// it left, so the text stays next to the badge (review R1).
    /// </summary>
    public TextBlock OwnLine { get; }

    /// <summary>The adding player's avatar badge before the text, inside <see cref="Source"/>; shown only for a code a player
    /// added. A layout never touches it.</summary>
    public PlayerBadge Badge { get; }

    /// <summary>
    /// The vote row (<see cref="VoteRow"/>, spec B): visible in Known only, under a community code the server sent
    /// metadata for, while the online gate is open and for a real seed. It takes its look from
    /// <see cref="ILookable.SetLook"/>; a layout places it (design 5 in the own-entry row or the broadcast column's room,
    /// design 6 under the source line in the bottom card, design 7 between the source line and Düzelt).
    /// </summary>
    public VoteRow Votes { get; }

    /// <summary>Düzelt. Visible in Known only.</summary>
    public Button EditButton { get; }

    /// <summary>
    /// Kaydet; disabled until the code is complete. Visible in a seeded Entry, and in a seedless one only while its code is complete. A layout may
    /// read its Visibility to set the Temizle spacing (CodeLayout5, 6 and 7 do), never change it.
    /// </summary>
    public Button SaveButton { get; }

    /// <summary>Temizle. Visible in Entry only.</summary>
    public Button ClearButton { get; }

    /// <summary><c>Kaydedilemedi: …</c> in red. Visible in Entry, and only after a failed save until the input changes.</summary>
    public TextBlock ErrorLine { get; }

    /// <summary>
    /// The piece candidates card (<see cref="CandidateCard"/>, spec 2026-12-18-piece-candidates): visible only in the notepad
    /// (no seed in the log) of a trial the archive narrows (<see cref="CodeCandidates.Supports"/>). A layout places it in the
    /// column that holds Temizle, above it, and may set its <see cref="CandidateCard.Shape"/> (put back to
    /// <see cref="CandidateShape.Column"/> before every Arrange) besides the placement and the Min/Max sizes; it takes its look
    /// from <see cref="ILookable.SetLook"/>. A layout may read its Visibility to make room for it, never change it.
    /// </summary>
    public CandidateCard Candidates { get; }

    /// <summary>
    /// The no-code panel (<see cref="NoCodePanel"/>, 600 x 132): visible only for a trial without a code
    /// (<see cref="PuzzleFormat.None"/>) or whose code design is pending (<see cref="PuzzleFormat.Soon"/>, unless it shows a stored code
    /// read-only), while every other part is hidden. Not a fixed part: a layout places it only when <see cref="ICodeLayout.Arrange"/> is
    /// called with <c>noCode</c> true, and it takes its look from <see cref="ILookable.SetLook"/>.
    /// </summary>
    public NoCodePanel NoCode { get; }

    /// <summary>The fixed parts (everything except Display, Input and NoCode; <see cref="OwnLine"/> and <see cref="Badge"/>
    /// live inside <see cref="Source"/>).</summary>
    public IEnumerable<FrameworkElement> Fixed =>
        new FrameworkElement[] { Header, Subtitle, Stamp, Source, Votes, EditButton, SaveButton, ClearButton, ErrorLine, Candidates };

    /// <summary>
    /// The Known row of a design that sets <see cref="Source"/>, <see cref="Votes"/> and <see cref="EditButton"/> side by
    /// side: an empty grid (columns 0, 1 and 2 for the three parts, which keep their margins), never wider than
    /// <paramref name="maxWidth"/> and otherwise as wide as its content. The source line gets what the other two leave,
    /// so a long adder's name ends in an ellipsis instead of pushing Düzelt out of the design (review R4).
    /// </summary>
    public static Grid SideBySide(double maxWidth)
    {
        var row = new Grid { MaxWidth = maxWidth };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        return row;
    }

    /// <summary>Caps a wrapping text part at <paramref name="lines"/> lines of its font (set the font first): the last line
    /// shown ends in an ellipsis when the text is longer (review R4).</summary>
    public static void CapLines(TextBlock text, int lines) =>
        text.MaxHeight = Math.Ceiling(text.FontSize * text.FontFamily.LineSpacing * (lines + 0.5));

    /// <summary>Takes <paramref name="element"/> out of whatever panel, decorator or content control holds it.</summary>
    public static void Detach(UIElement? element)
    {
        if (element is null) return;
        var parent = (element as FrameworkElement)?.Parent ?? VisualTreeHelper.GetParent(element);
        switch (parent)
        {
            case Panel panel:
                panel.Children.Remove(element);
                break;
            case Decorator decorator when ReferenceEquals(decorator.Child, element):
                decorator.Child = null;
                break;
            case ContentControl content when ReferenceEquals(content.Content, element):
                content.Content = null;
                break;
            case ContentPresenter presenter when ReferenceEquals(presenter.Content, element):
                presenter.Content = null;
                break;
            case null:
                break;
            default:
                throw new InvalidOperationException("CodeParts.Detach does not handle a parent of type " + parent.GetType().FullName + ".");
        }
    }
}

/// <summary>
/// The local values of one element's restylable properties, captured once and put back by <see cref="Restore"/>
/// before the element is handed to a layout again. The lists are what a layout may change (see <see cref="CodeParts"/>);
/// the code parts and the live view's last trial buttons share them, so both are reset the same way.
/// </summary>
internal sealed class PartLook
{
    public static readonly DependencyProperty[] Placement =
    {
        FrameworkElement.WidthProperty, FrameworkElement.HeightProperty, FrameworkElement.MarginProperty,
        FrameworkElement.HorizontalAlignmentProperty, FrameworkElement.VerticalAlignmentProperty,
        FrameworkElement.LayoutTransformProperty, UIElement.RenderTransformProperty, UIElement.RenderTransformOriginProperty,
        UIElement.OpacityProperty, UIElement.EffectProperty,
        Grid.RowProperty, Grid.ColumnProperty, Grid.RowSpanProperty, Grid.ColumnSpanProperty,
        Canvas.LeftProperty, Canvas.TopProperty, Canvas.RightProperty, Canvas.BottomProperty,
        DockPanel.DockProperty, Panel.ZIndexProperty,
    };

    public static readonly DependencyProperty[] Limits =
    {
        FrameworkElement.MinWidthProperty, FrameworkElement.MaxWidthProperty,
        FrameworkElement.MinHeightProperty, FrameworkElement.MaxHeightProperty,
    };

    public static readonly DependencyProperty[] TextLook =
    {
        FrameworkElement.StyleProperty, TextBlock.ForegroundProperty, TextBlock.BackgroundProperty,
        TextBlock.FontFamilyProperty, TextBlock.FontSizeProperty, TextBlock.FontWeightProperty,
        TextBlock.FontStyleProperty, TextBlock.FontStretchProperty, TextBlock.TextAlignmentProperty,
        TextBlock.TextWrappingProperty, TextBlock.TextTrimmingProperty, TextBlock.PaddingProperty,
        TextBlock.LineHeightProperty,
    };

    // FontFamily is not listed: the buttons hold it as a resource reference, which their owner sets again after Restore.
    public static readonly DependencyProperty[] ButtonLook =
    {
        FrameworkElement.StyleProperty, Control.TemplateProperty, Control.BackgroundProperty, Control.ForegroundProperty,
        Control.BorderBrushProperty, Control.BorderThicknessProperty, Control.PaddingProperty,
        Control.FontSizeProperty, Control.FontWeightProperty, Control.FontStyleProperty, Control.FontStretchProperty,
        Control.HorizontalContentAlignmentProperty, Control.VerticalContentAlignmentProperty,
        FrameworkElement.CursorProperty,
    };

    readonly FrameworkElement element;
    readonly (DependencyProperty Property, object Value)[] values;

    public PartLook(FrameworkElement element, params DependencyProperty[][] lists)
    {
        this.element = element;
        values = lists.SelectMany(list => list).Distinct()
            .Select(property => (property, element.ReadLocalValue(property)))
            .ToArray();
    }

    public void Restore()
    {
        foreach (var (property, value) in values)
        {
            var now = element.ReadLocalValue(property);
            if (value == DependencyProperty.UnsetValue)
            {
                if (now != DependencyProperty.UnsetValue) element.ClearValue(property);
            }
            else if (!Equals(now, value))
            {
                element.SetValue(property, value);
            }
        }
    }
}

/// <summary>Pieces several layouts share.</summary>
internal static class LayoutArt
{
    /// <summary>
    /// The page art's box (<see cref="ShellFrame.ArtBoxFor"/>) for <paramref name="art"/> in a page area <paramref name="width"/>
    /// design px wide: the rule the shell's backdrop draws it by.
    /// </summary>
    public static ArtBox BoxFor(double width, ImageSource? art) => art is BitmapSource bitmap
        ? ShellFrame.ArtBoxFor(width, bitmap.PixelWidth, bitmap.PixelHeight)
        : ShellFrame.ArtBoxFor(width, 0, 0);

    // The shade over the page art (ShellView.xaml's Backdrop has the same three stops): the art shows through at the top and is the
    // page colour from three quarters of its height down.
    static Brush Shade()
    {
        var shade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(0x33, 0x0D, 0x0E, 0x12), 0));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(0x99, 0x0D, 0x0E, 0x12), 0.4));
        shade.GradientStops.Add(new GradientStop(Color.FromRgb(0x0D, 0x0E, 0x12), 0.75));
        shade.Freeze();
        return shade;
    }

    /// <summary>
    /// The stage 1 page as it shows under the title bar: the shell's backdrop (ShellView.xaml's Backdrop, the page art and shade
    /// 1120 × 720: the page area right of the 64 px rail, from the top of the 1184 × 720 design), cut to the 1120 × 684 page below the
    /// 36 px title bar, so it lines up with the title bar's part. The image (1280 x 720 for the 1920 x 1080 art) is centred in its 1120
    /// box like ShellView's PageImage (ruling L30: with the default Stretch alignment WPF put the overflowing image at the left, 80 design
    /// px off), so the own page and the shell's art are one picture. A layout's own page; wherever the live page is
    /// not exactly its size it is hidden and the shell's art shows there. Keep in step with the page image and shade rectangle in
    /// ShellView.xaml (same art, same alignment, same gradient stops).
    /// </summary>
    public static FrameworkElement StagePage()
    {
        var backdrop = new Grid { Width = 1120, Height = 720, Background = SpacedText.Hex("#0D0E12") };
        backdrop.Children.Add(new Image
        {
            Source = Art.Image(ArtNames.PageBackground), Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center,
        });
        backdrop.Children.Add(new Rectangle { Fill = Shade() });
        Canvas.SetTop(backdrop, -36);

        var page = new Canvas
        {
            Width = 1120, Height = 684, ClipToBounds = true, IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
        };
        page.Children.Add(backdrop);
        return page;
    }
}
