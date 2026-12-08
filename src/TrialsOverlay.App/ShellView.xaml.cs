using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The tabs of the title bar, in order.</summary>
public enum ShellTab { Live, Stats, Settings, Credits }

/// <summary>
/// The 720-high content of the window: title bar with the four tabs, and one page below it. It is 1120 wide; maximized,
/// the window makes it as wide as the work area's aspect (<see cref="ShellFrame.WideWidth"/>).
/// </summary>
public partial class ShellView : UserControl
{
    // Buttons and other clickable parts take PointerCursor, disabled buttons IdleCursor. Both live in this view's own
    // resources, never in Theme.xaml: each view merges its own copy of Theme, which would shadow them.
    const string PointerCursorKey = "PointerCursor";
    const string IdleCursorKey = "IdleCursor";
    // The flow of language text (Theme's text styles, SpacedText's whole runs and code-built labels read it): right to
    // left in Arabic. XAML spells the same key as {DynamicResource TextFlow}.
    internal const string TextFlowKey = "TextFlow";

    // The two caption glyphs of the middle button: a square (maximize) and two squares (restore).
    static readonly Geometry MaximizeShape = Frozen(Geometry.Parse("M0.5,0.5 L9.5,0.5 L9.5,9.5 L0.5,9.5 Z"));
    static readonly Geometry RestoreShape = Frozen(Geometry.Parse("M0.5,2.5 L7.5,2.5 L7.5,9.5 L0.5,9.5 Z M2.5,2.5 L2.5,0.5 L9.5,0.5 L9.5,7.5 L7.5,7.5"));

    CursorSet? cursors;
    bool pressedShown;
    bool locked;
    bool maximized;

    public event Action? MinimizeRequested;
    public event Action? MaximizeRequested;
    public event Action? CloseRequested;

    public LiveView Live => LiveHost;
    public StatsView Stats => StatsHost;
    public SettingsView Settings => SettingsHost;
    public UpdateBar Update => UpdateHost;
    public ConsentBar Consent => ConsentHost;
    public AccessView Access => AccessHost;
    public CreditsView Credits => CreditsHost;

    public ShellView()
    {
        InitializeComponent();
        AppMark.Source = AppLogo.Mark;
        PageImage.Source = Art.Image(ArtNames.PageBackground);
        TabLive.Tag = Art.Image(ArtNames.ObjectiveTv);
        TabStats.Tag = Art.Image(ArtNames.ObjectifTargetPractice);
        TabSettings.Tag = Art.Image(ArtNames.CustoCellPoster);
        TabCredits.Tag = Art.Image(ArtNames.CluesmallHeart);
        // A saved right-to-left language starts right to left; the views built above read the resource when drawn.
        ApplyShellText();
        // A size change of the picked tab (first layout, a language switch, a DPI change) re-places the line at once.
        foreach (var tab in new[] { TabLive, TabStats, TabSettings, TabCredits }) {
            tab.SizeChanged += (_, _) => PlaceLine(false);
            tab.Loaded += (_, _) => PlaceLine(false);
        }
        // One bar slot (review S2d-r2 I1): the update bar first, a due consent bar waits behind it.
        UpdateHost.SlotChanged += () => ConsentHost.Hold(UpdateHost.Visibility == Visibility.Visible);
        // The page art keeps its 1120 size on a wider shell; Emeği geçenler scrolls it away with the page.
        SizeChanged += (_, _) => FitBackdrop();
        CreditsHost.Scrolled += offset =>
        {
            if (CreditsHost.Visibility == Visibility.Visible) BackdropShift.Y = -offset;
        };
        ShowCursor(null);
        PreviewMouseDown += OnCursorPress;
        PreviewMouseUp += OnCursorRelease;
        LostMouseCapture += OnCursorRelease;
        // A button released outside the window sends no mouse-up here: the next move inside puts the normal hand back.
        PreviewMouseMove += OnCursorRelease;
    }

    /// <summary>
    /// Re-texts the whole view in the active language at once: the text flow, the tab names, the caption buttons'
    /// accessible names, Canlı durum (typed code, Düzelt and an error line survive), İstatistik, Ayarlar and Emeği geçenler.
    /// </summary>
    public void ApplyLanguage()
    {
        ApplyShellText();
        Live.ApplyLanguage();
        StatsHost.ApplyLanguage();
        Settings.ApplyLanguage();
        CreditsHost.ApplyLanguage();
        UpdateHost.ApplyLanguage();
        ConsentHost.ApplyLanguage();
        AccessHost.ApplyLanguage();
    }

    // The shell's own texts and the text flow. Only text flows right to left: the title bar, the tabs' order, the
    // caption buttons and every grid keep their places (the view's own FlowDirection is never set).
    void ApplyShellText()
    {
        Resources[TextFlowKey] = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        TabLive.Content = WindowText.TabLive;
        TabStats.Content = WindowText.TabStats;
        TabSettings.Content = WindowText.TabSettings;
        TabCredits.Content = WindowText.TabCredits;
        AutomationProperties.SetName(MinimizeButton, WindowText.Minimize);
        AutomationProperties.SetName(MaximizeButton, maximized ? WindowText.Restore : WindowText.Maximize);
        AutomationProperties.SetName(CloseButton, WindowText.Close);
    }

    /// <summary>Draws the middle caption button for the window state: a square (Tam ekran) or two squares (Önceki boyut).</summary>
    public void ShowMaximized(bool on)
    {
        maximized = on;
        MaximizeGlyph.Data = on ? RestoreShape : MaximizeShape;
        AutomationProperties.SetName(MaximizeButton, on ? WindowText.Restore : WindowText.Maximize);
    }

    // The page art fills the shell up to the width it has at 1120 x 720 (its own aspect at 720 high), centred; wider than
    // that, its two outer 80 px fade into the page colour, outside the 1120 middle where the live design draws its copy.
    void FitBackdrop()
    {
        if (PageImage.Source is not BitmapSource art || art.PixelHeight <= 0) return;
        var natural = ShellFrame.DesignHeight * art.PixelWidth / art.PixelHeight;
        PageImage.MaxWidth = Math.Max(ShellFrame.DesignWidth, natural);
        var fade = (natural - ShellFrame.DesignWidth) / 2 / natural;
        PageImage.OpacityMask = ActualWidth > natural + 0.5 && fade > 0 ? EdgeFade(fade) : null;
    }

    static Brush EdgeFade(double fade)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
        brush.GradientStops.Add(new GradientStop(Colors.Black, fade));
        brush.GradientStops.Add(new GradientStop(Colors.Black, 1 - fade));
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        brush.Freeze();
        return brush;
    }

    static Geometry Frozen(Geometry geometry)
    {
        geometry.Freeze();
        return geometry;
    }

    /// <summary>Shows the game's hand cursor across the view (text boxes keep their I-beam), or the Windows cursors for null.</summary>
    public void UseCursors(CursorSet? set)
    {
        cursors = set;
        pressedShown = false;
        ShowCursor(set?.Normal);
        Mouse.UpdateCursor();
    }

    /// <summary>Shows a tab at once, with no bar slide and no bar growth (the render harness uses it).</summary>
    public void ShowTab(ShellTab tab) => Show(tab, false);

    /// <summary>True while the window is locked behind the access view.</summary>
    public bool IsLocked => locked;

    /// <summary>
    /// Locks the window behind the access view showing <paramref name="state"/>: every tab is disabled and no page is
    /// shown (the log keeps being read underneath). Locked already: only the view's state changes.
    /// </summary>
    public void Lock(AccessState state)
    {
        AccessHost.Show(state);
        if (locked) return;
        locked = true;
        AccessHost.Visibility = Visibility.Visible;
        foreach (var tab in new[] { TabLive, TabStats, TabSettings, TabCredits }) tab.IsEnabled = false;
        LiveHost.Visibility = Visibility.Collapsed;
        StatsHost.Visibility = Visibility.Collapsed;
        SettingsHost.Visibility = Visibility.Collapsed;
        CreditsHost.Visibility = Visibility.Collapsed;
        BackdropShift.Y = 0;
        PlaceLine(false);
    }

    /// <summary>Opens a locked window: the access view goes, the tabs work again and Canlı durum shows. Open already: nothing changes.</summary>
    public void Unlock()
    {
        if (!locked) return;
        locked = false;
        AccessHost.StopMotion();
        AccessHost.Visibility = Visibility.Collapsed;
        foreach (var tab in new[] { TabLive, TabStats, TabSettings, TabCredits }) tab.IsEnabled = true;
        Show(ShellTab.Live, false);
    }

    void Show(ShellTab tab, bool user)
    {
        var statsWasShown = StatsHost.Visibility == Visibility.Visible;
        var creditsWasShown = CreditsHost.Visibility == Visibility.Visible;
        TabLive.IsChecked = tab == ShellTab.Live;
        TabStats.IsChecked = tab == ShellTab.Stats;
        TabSettings.IsChecked = tab == ShellTab.Settings;
        TabCredits.IsChecked = tab == ShellTab.Credits;
        LiveHost.Visibility = tab == ShellTab.Live ? Visibility.Visible : Visibility.Collapsed;
        StatsHost.Visibility = tab == ShellTab.Stats ? Visibility.Visible : Visibility.Collapsed;
        SettingsHost.Visibility = tab == ShellTab.Settings ? Visibility.Visible : Visibility.Collapsed;
        CreditsHost.Visibility = tab == ShellTab.Credits ? Visibility.Visible : Visibility.Collapsed;
        // The page reads the store each time it is shown after another page and opens at the top; a user pick also
        // grows the bars. A re-click on the shown page leaves it alone.
        if (tab == ShellTab.Stats && !statsWasShown) {
            StatsHost.Refresh(user && Motion.Animates);
            StatsHost.ScrollToTop();
        }
        // Emeği geçenler also opens at the top, and a user's click gives it the keys; only while it shows does the page
        // art follow its scroll.
        if (tab == ShellTab.Credits && !creditsWasShown) CreditsHost.ScrollToTop();
        if (tab == ShellTab.Credits && user) CreditsHost.FocusPage();
        BackdropShift.Y = tab == ShellTab.Credits && creditsWasShown ? -CreditsHost.Offset : 0;
        PlaceLine(user);
    }

    RadioButton PickedTab =>
        TabStats.IsChecked == true ? TabStats : TabSettings.IsChecked == true ? TabSettings : TabCredits.IsChecked == true ? TabCredits : TabLive;

    // The line sits 10 px inside the picked tab on each side. A user pick slides it; a re-layout puts it there at once.
    // A locked window shows no page, so no tab is marked.
    void PlaceLine(bool slide)
    {
        if (locked)
        {
            PickLine.Visibility = Visibility.Hidden;
            return;
        }
        var tab = PickedTab;
        if (tab.ActualWidth <= 0) return;
        double x = tab.TransformToAncestor(TabHost).Transform(new Point(0, 0)).X + 10;
        double width = Math.Max(0, tab.ActualWidth - 20);
        PickLine.Visibility = Visibility.Visible;
        if (slide) Motion.SlideTo(PickLine, x, width);
        else Motion.Place(PickLine, x, width);
    }

    // The view, its clickable parts and its disabled buttons all show the given cursor; null restores the Windows ones.
    void ShowCursor(Cursor? cursor)
    {
        Cursor = cursor;
        Resources[PointerCursorKey] = cursor ?? Cursors.Hand;
        Resources[IdleCursorKey] = cursor ?? Cursors.Arrow;
    }

    void OnCursorPress(object sender, MouseButtonEventArgs e)
    {
        if (cursors is null || pressedShown) return;
        pressedShown = true;
        ShowCursor(cursors.Pressed);
        Mouse.UpdateCursor();
    }

    void OnCursorRelease(object sender, MouseEventArgs e)
    {
        if (!pressedShown || AnyButtonHeld(e)) return;
        pressedShown = false;
        ShowCursor(cursors?.Normal);
        Mouse.UpdateCursor();
    }

    static bool AnyButtonHeld(MouseEventArgs e) =>
        e.LeftButton == MouseButtonState.Pressed || e.RightButton == MouseButtonState.Pressed
        || e.MiddleButton == MouseButtonState.Pressed || e.XButton1 == MouseButtonState.Pressed
        || e.XButton2 == MouseButtonState.Pressed;

    void OnTabLive(object sender, RoutedEventArgs e) => Show(ShellTab.Live, true);
    void OnTabStats(object sender, RoutedEventArgs e) => Show(ShellTab.Stats, true);
    void OnTabSettings(object sender, RoutedEventArgs e) => Show(ShellTab.Settings, true);
    void OnTabCredits(object sender, RoutedEventArgs e) => Show(ShellTab.Credits, true);
    void OnMinimize(object sender, RoutedEventArgs e) => MinimizeRequested?.Invoke();
    void OnMaximize(object sender, RoutedEventArgs e) => MaximizeRequested?.Invoke();
    void OnClose(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();
}
