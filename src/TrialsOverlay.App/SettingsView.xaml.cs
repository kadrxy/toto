using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The three pages of the Ayarlar tab, in the order of the segmented control.</summary>
public enum SettingsPage { Design, General, Data }

/// <summary>
/// The Ayarlar tab: a plate, a segmented control and one of three pages, Tasarım (the design picker), Genel (language
/// and cursor) and Veriler (the saved codes with export, import and delete). The pages do the work; this is the frame.
/// </summary>
public partial class SettingsView : UserControl
{
    SettingsPage _page = SettingsPage.Design;

    public SettingsView()
    {
        InitializeComponent();
        PlateImage.Source = Art.Image(ArtNames.BlackveilMedium);
        SegDesign.Tag = Art.Image(ArtNames.CustoPlayerIcon);
        SegGeneral.Tag = Art.Image(ArtNames.ObjectifInteract);
        SegData.Tag = Art.Image(ArtNames.TagInProgress);
        // A size change of the picked tab (first layout, a language switch, a DPI change) re-places the fill at once.
        foreach (var tab in new[] { SegDesign, SegGeneral, SegData })
        {
            tab.SizeChanged += (_, _) => PlaceIndicator(false);
            tab.Loaded += (_, _) => PlaceIndicator(false);
        }
        ApplyLanguage();
        Show(SettingsPage.Design, false);
    }

    /// <summary>Sets every text of the tab from the active language, in the frame and on the three pages.</summary>
    public void ApplyLanguage()
    {
        PlateTitle.Text = WindowText.TabSettings;
        SegDesign.Content = WindowText.SectionDesign;
        SegGeneral.Content = WindowText.TabGeneral;
        SegData.Content = WindowText.SectionData;
        DesignPageView.ApplyLanguage();
        GeneralPageView.ApplyLanguage();
        DataPageView.ApplyLanguage();
    }

    /// <summary>The Genel page's account row: a signed-in name shows it, null hides it.</summary>
    public void SetAccount(string? name) => GeneralPageView.SetAccount(name);

    /// <summary>The Genel page (the render harness reads its island card and switch).</summary>
    public GeneralPage General => GeneralPageView;

    /// <summary>Raised by the Çıkış yap button of the account row.</summary>
    public event Action? SignOutRequested
    {
        add => GeneralPageView.SignOutRequested += value;
        remove => GeneralPageView.SignOutRequested -= value;
    }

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
    /// Builds the Tasarım page: one card per design with a live miniature. <paramref name="pick"/> applies and saves a
    /// choice and returns an error text or null; an error is shown under the cards while the selection still moves.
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
    /// Builds the Genel page: the language grid, the two cursor cards and the Yüzen ada switch (<paramref name="island"/>: on).
    /// Each callback applies and saves a pick and returns a save error or null; the pick shows at once either way, and an
    /// error shows under its section.
    /// </summary>
    public void BindGeneral(string language, CursorChoice cursor, bool island, Func<string, string?> pickLanguage,
        Func<CursorChoice, string?> pickCursor, Func<bool, string?> pickIsland) =>
        GeneralPageView.Bind(language, cursor, island, pickLanguage, pickCursor, pickIsland);

    /// <summary>Hides every save-error line: settings are saved whole, so a successful save also persisted any field whose own save had failed.</summary>
    public void ClearSaveErrors()
    {
        DesignPageView.ClearErrors();
        GeneralPageView.ShowErrors(null, null, null);
    }

    void Show(SettingsPage page, bool slide)
    {
        _page = page;
        SegDesign.IsChecked = page == SettingsPage.Design;
        SegGeneral.IsChecked = page == SettingsPage.General;
        SegData.IsChecked = page == SettingsPage.Data;
        DesignPageView.Visibility = page == SettingsPage.Design ? Visibility.Visible : Visibility.Collapsed;
        GeneralPageView.Visibility = page == SettingsPage.General ? Visibility.Visible : Visibility.Collapsed;
        DataPageView.Visibility = page == SettingsPage.Data ? Visibility.Visible : Visibility.Collapsed;
        PlaceIndicator(slide);
    }

    RadioButton PickedTab => _page switch
    {
        SettingsPage.General => SegGeneral,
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
    void OnSegGeneral(object sender, RoutedEventArgs e) => Show(SettingsPage.General, true);
    void OnSegData(object sender, RoutedEventArgs e) => Show(SettingsPage.Data, true);

    /// <summary>
    /// Fills <paramref name="host"/> with a section label: upper case in the active culture (<c>DİL</c>, <c>İMLEÇ</c>),
    /// letter-spaced .14 em. WPF has no letter spacing, so a left-to-right script is one block per letter; a
    /// right-to-left script stays one block (spacing would break its joined letters).
    /// </summary>
    internal static void SetLabel(StackPanel host, string text)
    {
        var culture = Strings.Current.Culture;
        var upper = text.ToUpper(culture);
        if (culture.TextInfo.IsRightToLeft)
        {
            host.Children.Clear();
            host.Children.Add(new TextBlock { Text = upper, Style = (Style)host.FindResource("SectionLabelText"), FlowDirection = FlowDirection.RightToLeft });
            return;
        }
        SpacedText.Fill(host, upper, 11, SpacedText.Hex("#9EFFFFFF"), "UiFont", FontWeights.Bold, 11 * 0.14);
    }
}
