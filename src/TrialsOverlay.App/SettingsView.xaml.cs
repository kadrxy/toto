using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The five pages of the Ayarlar tab, in the order of the segmented control.</summary>
public enum SettingsPage { Design, Layout, General, Keys, Data }

/// <summary>The two refusals the profile row shows under its field.</summary>
public enum ProfileProblem { Invalid, Offline }

/// <summary>
/// The Ayarlar tab: a title, a segmented control and one of five pages, Tasarım (the theme, the Outlast designs and the island design),
/// Düzen (where the island and the modifier panel sit), Genel (language and cursor), Kısayollar (the three system-wide shortcuts) and Veriler (the saved codes with import and delete). The pages do
/// the work; this is the frame.
/// </summary>
public partial class SettingsView : UserControl
{
    SettingsPage _page = SettingsPage.Design;

    public SettingsView()
    {
        InitializeComponent();
        SegDesign.Tag = PageGlyphs.Icon(ArtNames.CustoPlayerIcon, PageGlyphs.Palette);
        SegLayout.Tag = PageGlyphs.Icon(ArtNames.ObjectivePing, PageGlyphs.Dashboard);
        SegGeneral.Tag = PageGlyphs.Icon(ArtNames.ObjectifInteract, PageGlyphs.Sliders);
        SegKeys.Tag = RailGlyphs.Icon(RailGlyphs.Keyboard);
        SegData.Tag = PageGlyphs.Icon(ArtNames.TagInProgress, PageGlyphs.Database);
        // A size change of the picked tab (first layout, a language switch, a DPI change) re-places the fill at once.
        foreach (var tab in new[] { SegDesign, SegLayout, SegGeneral, SegKeys, SegData })
        {
            tab.SizeChanged += (_, _) => PlaceIndicator(false);
            tab.Loaded += (_, _) => PlaceIndicator(false);
        }
        // The view fills the page area (the page row right of the rail, less a bar above it): Düzen's screen grows with it.
        SizeChanged += (_, e) => LayoutPageView.SetPageArea(e.NewSize);
        ApplyLanguage();
        Show(SettingsPage.Design, false);
    }

    /// <summary>Sets every text of the tab from the active language, in the frame and on the five pages.</summary>
    public void ApplyLanguage()
    {
        Title.Text = WindowText.TabSettings;
        SegDesign.Content = WindowText.SectionDesign;
        SegLayout.Content = WindowText.SettingsLayout;
        SegGeneral.Content = WindowText.TabGeneral;
        SegKeys.Content = WindowText.SettingsKeys;
        SegData.Content = WindowText.SectionData;
        DesignPageView.ApplyLanguage();
        LayoutPageView.ApplyLanguage();
        GeneralPageView.ApplyLanguage();
        KeysPageView.ApplyLanguage();
        DataPageView.ApplyLanguage();
    }

    /// <summary>The Genel page's account row: a signed-in name shows it, null hides it.</summary>
    public void SetAccount(string? name) => GeneralPageView.SetAccount(name);

    /// <summary>The Genel page (the render harness reads its island card and switch).</summary>
    public GeneralPage General => GeneralPageView;

    /// <summary>Raised when another page of Ayarlar was opened.</summary>
    public event Action? PageOpened;

    /// <summary>Raised by the Çıkış yap button of the account row.</summary>
    public event Action? SignOutRequested
    {
        add => GeneralPageView.SignOutRequested += value;
        remove => GeneralPageView.SignOutRequested -= value;
    }

    /// <summary>Raised by Kaydet (or Enter) of the profile field with its text.</summary>
    public event Action<string>? ProfileSaveRequested
    {
        add => GeneralPageView.ProfileSaveRequested += value;
        remove => GeneralPageView.ProfileSaveRequested -= value;
    }

    /// <summary>Raised by Temizle of the profile field.</summary>
    public event Action? ProfileClearRequested
    {
        add => GeneralPageView.ProfileClearRequested += value;
        remove => GeneralPageView.ProfileClearRequested -= value;
    }

    /// <summary>The saved profile link goes in the field (null: empty) and the error is hidden.</summary>
    public void ShowProfile(string? link) => GeneralPageView.ShowProfile(link);

    /// <summary>The profile row's one-line error; null hides it.</summary>
    public void ShowProfileError(ProfileProblem? problem) => GeneralPageView.ShowProfileError(problem);

    /// <summary>Turns the profile row off while a save runs.</summary>
    public void SetProfileBusy(bool busy) => GeneralPageView.SetProfileBusy(busy);

    /// <summary>Shows one page at once (the segmented control follows).</summary>
    public void ShowPage(SettingsPage page) => Show(page, false);

    /// <summary>Shows a failed save on the result line under the action card (the render harness uses it for a long result).</summary>
    public void ShowSaveFailed(string reason) => DataPageView.ShowSaveFailed(reason);

    /// <summary>
    /// Hands the view the saved-codes store, the name of a broken data file (if any), whether saving is locked
    /// (the file could not be read; that message wins over the broken-file one), the owning window and the drafts
    /// (never listed; <c>Tümünü sil</c> clears them too).
    /// </summary>
    public void Bind(AnswerStore store, string? brokenName, bool locked, Window owner, DraftStore? drafts = null) =>
        DataPageView.Bind(store, brokenName, locked, owner, drafts);

    /// <summary>
    /// Binds the Tasarım page's window designs (in the Outlast theme one card per design with a picture of it, drawn the first time
    /// the page shows). <paramref name="pick"/> applies and saves a choice and returns an error text or null; an error is shown on the
    /// designs' heading line while the selection still moves.
    /// </summary>
    public void BindDesign(DesignId current, Func<DesignId, string?> pick) => DesignPageView.Bind(current, pick);

    /// <summary>
    /// Builds the island row of the Tasarım page: one card per floating-island design with a live miniature.
    /// <paramref name="pick"/> applies and saves a choice and returns an error text or null.
    /// </summary>
    public void BindIslandDesign(IslandDesign current, Func<IslandDesign, string?> pick) => DesignPageView.BindIsland(current, pick);

    /// <summary>The Tasarım page (the render harness reads its island cards).</summary>
    public DesignPage Design => DesignPageView;

    /// <summary>
    /// Builds the theme row at the top of the Tasarım page with <paramref name="current"/> (the theme this shell is built in) picked;
    /// <paramref name="pick"/> applies and saves a choice and returns an error text or null, shown on the theme row.
    /// </summary>
    public void BindTheme(AppTheme current, Func<AppTheme, string?> pick) => DesignPageView.BindTheme(current, pick);

    /// <summary>
    /// Sets the Tasarım page's Ambiyans ışığı switch (its card shows on a Modern shell only) to <paramref name="on"/> without calling
    /// <paramref name="pick"/>; a toggle calls <paramref name="pick"/>, which shows or takes away the light and saves it and returns a save
    /// error or null, shown under the card.
    /// </summary>
    public void BindAmbient(bool on, Func<bool, string?> pick) => DesignPageView.BindAmbient(on, pick);

    /// <summary>The page the segmented control shows.</summary>
    public SettingsPage Page => _page;

    /// <summary>
    /// Lets go of the shared data a page follows (Veriler's store subscription), for a shell that is being replaced (a theme switch):
    /// nothing outside the view keeps it alive afterwards. A capture on Kısayollar is cancelled first, so the island's keys never stay paused.
    /// </summary>
    public void Release()
    {
        KeysPageView.Cancel();
        DataPageView.Release();
    }

    /// <summary>
    /// Builds the Düzen page: the island and the modifier panel at their places on a miniature of the game screen (the aspect of
    /// <paramref name="area"/>, the game area in DIPs, read again whenever the page shows), the island in <paramref name="design"/>, and the
    /// panel's switch. <paramref name="placesPick"/> takes both places after a drop, an arrow key or Varsayılana dön, <paramref name="panelPick"/>
    /// the switch; each hands the change to the overlay, saves it and returns a save error or null, shown on the row under the screen.
    /// </summary>
    public void BindLayout(HudPlace island, HudPlace panel, bool panelOn, IslandDesign design, Func<(double Width, double Height)> area,
        Func<HudPlace, HudPlace, string?> placesPick, Func<bool, string?> panelPick) =>
        LayoutPageView.Bind(island, panel, panelOn, design, area, placesPick, panelPick);

    /// <summary>The island design pick: the Düzen page's island redraws in it.</summary>
    public void SetLayoutDesign(IslandDesign design) => LayoutPageView.SetDesign(design);

    /// <summary>The Düzen page (the render harness drags its blocks).</summary>
    public LayoutPage Layout => LayoutPageView;

    /// <summary>
    /// Builds the Genel page: the language grid, the two cursor cards and the Yüzen ada switch (<paramref name="island"/>: on).
    /// Each callback applies and saves a pick and returns a save error or null; the pick shows at once either way, and an
    /// error shows under its section.
    /// </summary>
    public void BindGeneral(string language, CursorChoice cursor, bool island, Func<string, string?> pickLanguage,
        Func<CursorChoice, string?> pickCursor, Func<bool, string?> pickIsland) =>
        GeneralPageView.Bind(language, cursor, island, pickLanguage, pickCursor, pickIsland);

    /// <summary>Builds the Genel page's interface size row with <paramref name="current"/> picked; <paramref name="pick"/> applies and saves a pick and returns a save error or null.</summary>
    public void BindScale(UiScale current, Func<UiScale, string?> pick) => GeneralPageView.BindScale(current, pick);

    /// <summary>Selects <paramref name="scale"/> in the interface size row without calling its pick (a shortcut changed it) and shows its save error, or hides the line for null.</summary>
    public void ShowScale(UiScale scale, string? error) => GeneralPageView.ShowScale(scale, error);

    /// <summary>
    /// Builds the Genel page's font row with <paramref name="current"/> picked; <paramref name="pick"/> applies and saves a pick and
    /// returns a save error or null.
    /// </summary>
    public void BindFont(FontChoice current, Func<FontChoice, string?> pick) => GeneralPageView.BindFont(current, pick);

    /// <summary>
    /// Builds the Kısayollar page on <paramref name="current"/>: <paramref name="pick"/> keeps, applies and saves new bindings and returns a
    /// save error or null (shown on the row), <paramref name="probe"/> gives the hotkeys a captured chord is tried on, <paramref name="pause"/>
    /// pauses the island's keys during a capture (true) and brings them back (false).
    /// </summary>
    public void BindKeys(KeyBindings current, Func<KeyBindings, string?> pick, Func<IHotkeys> probe, Action<bool> pause) =>
        KeysPageView.Bind(current, pick, probe, pause);

    /// <summary>The Kısayollar page (the window hands it the keys while it captures; the render harness drives it).</summary>
    public KeysPage Keys => KeysPageView;

    /// <summary>
    /// Hides every save-error line (Tasarım's theme, design, island and ambient lines among them): settings are saved whole, so a successful
    /// save also persisted any field whose own save had failed.
    /// </summary>
    public void ClearSaveErrors()
    {
        DesignPageView.ClearErrors();
        LayoutPageView.ShowError(null);
        GeneralPageView.ShowErrors(null, null, null);
        GeneralPageView.ShowPickErrors(null, null);
        GeneralPageView.ShowBackgroundError(null);
        GeneralPageView.ShowStartupError(null);
        KeysPageView.ClearSaveErrors();
    }

    void Show(SettingsPage page, bool slide)
    {
        // Another page ends a capture on Kısayollar.
        var another = page != _page;
        if (another) KeysPageView.Cancel();
        _page = page;
        SegDesign.IsChecked = page == SettingsPage.Design;
        SegLayout.IsChecked = page == SettingsPage.Layout;
        SegGeneral.IsChecked = page == SettingsPage.General;
        SegKeys.IsChecked = page == SettingsPage.Keys;
        SegData.IsChecked = page == SettingsPage.Data;
        DesignPageView.Visibility = page == SettingsPage.Design ? Visibility.Visible : Visibility.Collapsed;
        LayoutPageView.Visibility = page == SettingsPage.Layout ? Visibility.Visible : Visibility.Collapsed;
        GeneralPageView.Visibility = page == SettingsPage.General ? Visibility.Visible : Visibility.Collapsed;
        KeysPageView.Visibility = page == SettingsPage.Keys ? Visibility.Visible : Visibility.Collapsed;
        DataPageView.Visibility = page == SettingsPage.Data ? Visibility.Visible : Visibility.Collapsed;
        // Düzen centres its screen and controls in the whole page area; the other pages keep the 1000 px column (the title and the tab
        // strip keep their widths either way).
        var wide = page == SettingsPage.Layout;
        Column.Width = wide ? double.NaN : 1000;
        Column.HorizontalAlignment = wide ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
        PlaceIndicator(slide);
        // The design miniatures are drawn the first time Tasarım shows and after a change of language or font (ShellView asks for them
        // when it opens Ayarlar on Tasarım).
        if (page == SettingsPage.Design && Shown) DesignPageView.EnsureCards();
        if (another) PageOpened?.Invoke();
    }

    // Ayarlar is the shell's page: the view sits in the shell (which builds it collapsed, after this constructor ran) and is visible.
    bool Shown => Parent is not null && Visibility == Visibility.Visible;

    RadioButton PickedTab => _page switch
    {
        SettingsPage.Layout => SegLayout,
        SettingsPage.General => SegGeneral,
        SettingsPage.Keys => SegKeys,
        SettingsPage.Data => SegData,
        _ => SegDesign,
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

    void OnSegDesign(object sender, RoutedEventArgs e) => Show(SettingsPage.Design, true);
    void OnSegLayout(object sender, RoutedEventArgs e) => Show(SettingsPage.Layout, true);
    void OnSegGeneral(object sender, RoutedEventArgs e) => Show(SettingsPage.General, true);
    void OnSegKeys(object sender, RoutedEventArgs e) => Show(SettingsPage.Keys, true);
    void OnSegData(object sender, RoutedEventArgs e) => Show(SettingsPage.Data, true);

    /// <summary>
    /// Fills <paramref name="host"/> with a section label: upper case in the active culture (<c>DİL</c>, <c>İMLEÇ</c>),
    /// letter-spaced .14 em, in the colour and weight of the theme's <c>SectionLabelText</c>. WPF has no letter spacing, so a
    /// left-to-right script is one block per letter; a right-to-left script stays one block (spacing would break its joined letters).
    /// </summary>
    internal static void SetLabel(StackPanel host, string text)
    {
        var culture = Strings.Current.Culture;
        var upper = text.ToUpper(culture);
        if (culture.TextInfo.IsRightToLeft)
        {
            host.Children.Clear();
            // A left-to-right label left the host a row; in a column the one block spans it, so its text starts at the right.
            host.Orientation = Orientation.Vertical;
            host.Children.Add(new TextBlock { Text = upper, Style = (Style)host.FindResource("SectionLabelText"), FlowDirection = FlowDirection.RightToLeft });
            return;
        }
        var look = new TextBlock { Style = (Style)host.FindResource("SectionLabelText") };
        SpacedText.Fill(host, upper, 11, look.Foreground, "UiFont", look.FontWeight, 11 * 0.14);
    }
}
