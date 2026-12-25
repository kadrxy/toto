using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The three pages of the Notlar tab, in the order of the segmented control.</summary>
public enum NotesPage { Updates, Roadmap, Murkoff }

/// <summary>
/// The Notlar tab (spec goal 8): a title, a segmented control and one of three pages, Güncellemeler (the bundled release notes,
/// <see cref="Art.ReleaseNotes"/>), Yakında (the roadmap) and Murkoff notları (what Red Barrels staff said about the app), the last
/// two from the server (<see cref="ShowServer"/>). Turkish shows the Turkish texts, every other language the English ones, else the
/// Turkish. The note texts and the dates stay left to right (data); the app's own texts follow the language.
/// </summary>
public partial class NotesView : UserControl
{
    // A user pick lets the new page rise a few pixels into place; instant when the system turns client-area animation off.
    static readonly Duration PageIn = new(TimeSpan.FromMilliseconds(220));
    const double PageRise = 8;

    NotesPage _page = NotesPage.Updates;
    // What ShowServer last drew (_serverShown: it has drawn at all; null notes: the offline line).
    NoteList? _server;
    bool _serverShown;

    public NotesView()
    {
        InitializeComponent();
        SegUpdates.Tag = PageGlyphs.Icon(ArtNames.ObjectiveCheckmark, PageGlyphs.Bundled("list-checks"));
        SegRoadmap.Tag = PageGlyphs.Icon(ArtNames.ItemTimeExtender, PageGlyphs.Hourglass);
        SegMurkoff.Tag = PageGlyphs.Icon(ArtNames.Group, PageGlyphs.FileText);
        // A size change of the picked tab (first layout, a language switch, a DPI change) re-places the fill at once.
        foreach (var tab in new[] { SegUpdates, SegRoadmap, SegMurkoff })
        {
            tab.SizeChanged += (_, _) => PlaceIndicator(false);
            tab.Loaded += (_, _) => PlaceIndicator(false);
        }
        UpdatesPageView.Show(Art.ReleaseNotes());
        ApplyLanguage();
        Show(NotesPage.Updates, false);
    }

    /// <summary>The page shown now.</summary>
    public NotesPage Page => _page;

    /// <summary>Shows one page at once (the segmented control follows).</summary>
    public void ShowPage(NotesPage page) => Show(page, false);

    /// <summary>Güncellemeler shows these releases (the view starts with <see cref="Art.ReleaseNotes"/>; the render harness gives its own).</summary>
    public void ShowUpdates(IReadOnlyList<ReleaseNote> releases) => UpdatesPageView.Show(releases);

    /// <summary>
    /// Yakında and Murkoff notları show the server's notes; null (the server could not be reached) shows the offline line on both, an
    /// empty kind the empty line. Until the first call both pages are blank (Murkoff notları keeps its disclaimer).
    /// </summary>
    public void ShowServer(NoteList? notes)
    {
        // The same answer again (the session check forces a fetch every 5 minutes) changes nothing: no rebuild, no repaint.
        if (_serverShown && (notes is null ? _server is null : notes.SameAs(_server))) return;
        _serverShown = true;
        _server = notes;
        RoadmapPageView.Show(notes?.Roadmap);
        MurkoffPageView.Show(notes?.Murkoff);
    }

    /// <summary>Sets every text of the tab from the active language: the title, the control and the three pages (rebuilt).</summary>
    public void ApplyLanguage()
    {
        Title.Text = WindowText.TabNotes;
        SegUpdates.Content = WindowText.NotesUpdates;
        SegRoadmap.Content = WindowText.NotesRoadmap;
        SegMurkoff.Content = WindowText.NotesMurkoff;
        AutomationProperties.SetName(SegUpdates, WindowText.NotesUpdates);
        AutomationProperties.SetName(SegRoadmap, WindowText.NotesRoadmap);
        AutomationProperties.SetName(SegMurkoff, WindowText.NotesMurkoff);
        UpdatesPageView.ApplyLanguage();
        RoadmapPageView.ApplyLanguage();
        MurkoffPageView.ApplyLanguage();
    }

    /// <summary>Scrolls the shown page to its end (the render harness uses it for the long notes).</summary>
    public void ScrollToEnd()
    {
        UpdateLayout();
        var scroll = Scroller(_page).Scroll;
        scroll.ScrollToEnd();
        scroll.UpdateLayout();
    }

    /// <summary>The scroll area of <paramref name="page"/> (the render harness reads where it scrolled to).</summary>
    public ScrollViewer ScrollArea(NotesPage page) => Scroller(page).Scroll;

    INotesPage Scroller(NotesPage page) => page switch
    {
        NotesPage.Roadmap => RoadmapPageView,
        NotesPage.Murkoff => MurkoffPageView,
        _ => UpdatesPageView,
    };

    void Show(NotesPage page, bool user)
    {
        var changed = page != _page;
        _page = page;
        SegUpdates.IsChecked = page == NotesPage.Updates;
        SegRoadmap.IsChecked = page == NotesPage.Roadmap;
        SegMurkoff.IsChecked = page == NotesPage.Murkoff;
        UpdatesPageView.Visibility = page == NotesPage.Updates ? Visibility.Visible : Visibility.Collapsed;
        RoadmapPageView.Visibility = page == NotesPage.Roadmap ? Visibility.Visible : Visibility.Collapsed;
        MurkoffPageView.Visibility = page == NotesPage.Murkoff ? Visibility.Visible : Visibility.Collapsed;
        PlaceIndicator(user);
        if (user && changed) Enter((FrameworkElement)Scroller(page));
    }

    // The picked page rises from a few pixels lower over 220 ms (eased out); nothing moves when animation is off. It does not fade:
    // in software drawing a half-clear page needs a surface as large as the page on every frame.
    static void Enter(FrameworkElement page)
    {
        if (!Motion.Animates) return;
        if (page.RenderTransform is not TranslateTransform rise)
        {
            rise = new TranslateTransform();
            page.RenderTransform = rise;
        }
        rise.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(PageRise, 0, PageIn) { EasingFunction = Motion.OutCurve });
    }

    RadioButton PickedTab => _page switch
    {
        NotesPage.Roadmap => SegRoadmap,
        NotesPage.Murkoff => SegMurkoff,
        _ => SegUpdates,
    };

    // A user pick slides the fill under the new tab; a re-layout puts it there at once.
    void PlaceIndicator(bool slide)
    {
        var tab = PickedTab;
        if (tab.ActualWidth <= 0 || !tab.IsDescendantOf(SegHost)) return;
        double x = tab.TransformToAncestor(SegHost).Transform(new Point(0, 0)).X;
        SegIndicator.Visibility = Visibility.Visible;
        if (slide) Motion.SlideTo(SegIndicator, x, tab.ActualWidth);
        else Motion.Place(SegIndicator, x, tab.ActualWidth);
    }

    void OnSegUpdates(object sender, RoutedEventArgs e) => Show(NotesPage.Updates, true);
    void OnSegRoadmap(object sender, RoutedEventArgs e) => Show(NotesPage.Roadmap, true);
    void OnSegMurkoff(object sender, RoutedEventArgs e) => Show(NotesPage.Murkoff, true);

    // --- Shared by the three pages ---

    /// <summary>
    /// Modern: <paramref name="column"/>, centred in <paramref name="scroll"/>, stays under the title when the scroll bar shows. The bar
    /// takes its width from the room the column is centred in, which would move the column left by half of it, so the column gives that
    /// width back as its left margin and the bar lies over the page's right margin. Where the theme draws art nothing changes.
    /// </summary>
    internal static void KeepColumn(ScrollViewer scroll, FrameworkElement column)
    {
        if (PageGlyphs.DrawsArt) return;
        scroll.ScrollChanged += (_, _) =>
        {
            var bar = scroll.ComputedVerticalScrollBarVisibility == Visibility.Visible ? scroll.ActualWidth - scroll.ViewportWidth : 0;
            var margin = column.Margin;
            if (margin.Left != bar) column.Margin = new Thickness(bar, margin.Top, margin.Right, margin.Bottom);
        };
    }

    /// <summary>True when the notes show their Turkish texts: the language in use is Turkish (a missing Turkish file shows the
    /// compiled English, and then the English notes).</summary>
    internal static bool ShowsTurkish => Strings.Current.Culture.Name == Locales.Turkish;

    /// <summary>A date as the language writes it (<see cref="Locales.ShortDate"/>: its culture's short date, no direction marks).</summary>
    internal static string DateText(DateOnly date) => Locales.ShortDate(date, Strings.Current.Culture);

    /// <summary>A date as the language writes it, on one line, left to right like all data (Veriler's dates too).</summary>
    internal static TextBlock DateBlock(DateOnly date, string font, double size, Brush ink, string id)
    {
        var block = NoteText(DateText(date), font, size, ink, id);
        block.TextWrapping = TextWrapping.NoWrap;
        return block;
    }

    /// <summary>A text block of the app's own words in the active language: it flows as the language does.</summary>
    internal static TextBlock AppText(string text, double size, Brush ink, string id)
    {
        var block = new TextBlock { Text = text, FontSize = size, Foreground = ink, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        block.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
        AutomationProperties.SetAutomationId(block, id);
        return block;
    }

    /// <summary>A text block of note content (Turkish or English, a version, a date): always left to right.</summary>
    internal static TextBlock NoteText(string text, string font, double size, Brush ink, string id)
    {
        var block = new TextBlock { Text = text, FontSize = size, Foreground = ink, TextWrapping = TextWrapping.Wrap, FlowDirection = FlowDirection.LeftToRight };
        block.SetResourceReference(TextBlock.FontFamilyProperty, font);
        AutomationProperties.SetAutomationId(block, id);
        return block;
    }

    /// <summary>
    /// The one line a page shows in place of its notes (empty or offline): the page's icon, faint, over the text, centred.
    /// </summary>
    internal static FrameworkElement StateLine(string text, ImageSource? icon)
    {
        var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 46, 0, 0) };
        if (icon is not null)
            panel.Children.Add(new Image { Source = icon, Width = 40, Height = 40, Opacity = 0.28, Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Center });
        var line = AppText(text, 14, InkScale.Active.At(0xB3), "notes-state");
        line.TextAlignment = TextAlignment.Center;
        line.HorizontalAlignment = HorizontalAlignment.Center;
        line.MaxWidth = 700;
        panel.Children.Add(line);
        return panel;
    }

    /// <summary>
    /// A note card (the theme's NoteCard), the <paramref name="newest"/> release's with the theme's edge for it. Where the theme draws
    /// art it has a soft drop under it (no effect: a page may hold many).
    /// </summary>
    internal static FrameworkElement Card(UIElement content, Thickness padding, bool newest = false)
    {
        var box = new PageCard { Padding = padding, Child = content };
        box.SetResourceReference(StyleProperty, "NoteCard");
        if (newest) box.SetResourceReference(Border.BorderBrushProperty, "NewestRim");
        // Modern has no drop, so the card is the box alone (a long page stays a small tree).
        if (!PageGlyphs.DrawsArt) return box;
        var shade = new Border();
        shade.SetResourceReference(StyleProperty, "NoteShade");
        var card = new Grid();
        card.Children.Add(shade);
        card.Children.Add(box);
        return card;
    }

    /// <summary>White at <paramref name="alpha"/>, frozen: lines and washes, the same in both themes (text takes <see cref="InkScale"/>).</summary>
    internal static Brush Ink(byte alpha) => Frozen(new SolidColorBrush(Color.FromArgb(alpha, 0xFF, 0xFF, 0xFF)));

    internal static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}

/// <summary>What <see cref="NotesView"/> needs of each page: its scroll area.</summary>
internal interface INotesPage
{
    ScrollViewer Scroll { get; }
}
