using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// How the live page's parts draw themselves: the stage 1 dark look, ink on paper (design 7), or Glass (the Modern theme).
/// A part that does not draw Glass yet draws Dark for it.
/// </summary>
public enum LiveLook { Dark, Paper, Glass }


/// <summary>
/// One design of the Canlı durum tab. <see cref="View"/> is a fixed 1120 × 684 area (the page under the title bar)
/// that paints its own page background. The live view shows exactly one layout and tells it what to show; the
/// layout never reads the log, what is saved or the keys itself.
/// </summary>
public interface ILiveLayout
{
    /// <summary>The 1120 × 684 element the live view puts under the title bar.</summary>
    FrameworkElement View { get; }

    /// <summary>The look of the parts the live view lends this design.</summary>
    LiveLook Look { get; }

    /// <summary>The design's room for the note field, which the live view puts there.</summary>
    Decorator NoteHost { get; }

    /// <summary>
    /// Shows a scene text (lobby, menu, game closed...) and hides the trial view. With <paramref name="last"/> set, the
    /// last trial's strip sits directly under the text in the design's style, holding <paramref name="open"/>; with
    /// null the strip and the button are left out and the scene looks exactly as it did before the strip existed.
    /// </summary>
    /// <param name="open">The live view's <c>Son imtihanı gör</c> button, lent (see the remarks on <see cref="ShowTrial"/>).</param>
    void ShowScene(string text, LastTrialLine? last, Button open);

    /// <summary>
    /// Shows the trial view with this card (called again whenever a value changes, e.g. the time). With
    /// <paramref name="back"/> set (the last trial view), the tag <c>Son imtihan</c> and that <c>Geri</c> button sit
    /// at the page's top-left in the design's style; with null they are left out.
    /// </summary>
    /// <remarks>
    /// The two buttons belong to the live view. Before it passes one, it has taken it out of its old parent and put back its
    /// design 5 look, so a layout places it and may restyle it (what <see cref="PartLook"/> puts back), but never changes its
    /// Content, IsEnabled, Visibility or Focusable (always off). A layout that no longer shows a button (null, or the other
    /// view) hides its own container for it.
    /// </remarks>
    void ShowTrial(TrialCard card, string? logDifficulty, Button? back);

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
/// The local values of one element's restylable properties, captured once and put back by <see cref="Restore"/>
/// before the element is handed to a layout again. The lists are what a layout may change; every part the live view lends
/// shares them, so all are reset the same way.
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

    // FontFamily is not among them: the buttons hold it as a resource reference, which their owner sets again after Restore.
    public static readonly DependencyProperty[] ButtonLook =
    {
        FrameworkElement.StyleProperty, Control.TemplateProperty, Control.BackgroundProperty, Control.ForegroundProperty,
        Control.BorderBrushProperty, Control.BorderThicknessProperty, Control.PaddingProperty,
        Control.FontSizeProperty, Control.FontWeightProperty, Control.FontStyleProperty, Control.FontStretchProperty,
        Control.HorizontalContentAlignmentProperty, Control.VerticalContentAlignmentProperty,
        FrameworkElement.CursorProperty,
    };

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
                throw new InvalidOperationException("PartLook.Detach does not handle a parent of type " + parent.GetType().FullName + ".");
        }
    }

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
