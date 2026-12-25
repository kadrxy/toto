using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The pages the rail's items open (the rail draws Live, Stats, Notes and Extra from the top, Settings at the bottom).</summary>
public enum ShellTab { Live, Stats, Settings, Notes, Extra }

/// <summary>
/// The content of the window: a rail down the left side with one icon item per page (Canlı durum, İstatistik, Notlar, an extra
/// one that stays hidden until <see cref="SetExtraTab"/> gives it a label, and Ayarlar at the bottom; each item's label is its
/// tooltip and its accessible name), the title bar with the caption buttons over the page area, and one page in it. It is
/// 1184 x 720 (the 64 px rail and the 1120 px page area); maximized, the window gives it the work area's size over the frame's
/// scale, so the page area is at least 1120 x 684 and may be larger in both directions, and under Otomatik draws the chrome
/// smaller in it (<see cref="UseChrome"/>, a narrower rail column and a shorter title row), so the chrome keeps Otomatik's step
/// while the page is fitted to the screen (<see cref="ShellFrame.Maximized"/>, <see cref="ShellFit"/>). In a theme with ambient light
/// (the theme's ShellAmbient: Modern) the photo of the trial Canlı durum shows, or a red glow, lights the whole shell from behind
/// (<see cref="Ambient"/>, <see cref="UseAmbient"/>).
/// </summary>
public partial class ShellView : UserControl
{
    // Buttons and other clickable parts take PointerCursor, disabled buttons IdleCursor. Both live in this view's own
    // resources (the shell's cursor set), never in a theme: the theme is the application's, shared with the overlays.
    const string PointerCursorKey = "PointerCursor";
    const string IdleCursorKey = "IdleCursor";
    // The flow of language text (the theme's text styles, SpacedText's whole runs and code-built labels read it): right to
    // left in Arabic. XAML spells the same key as {DynamicResource TextFlow}.
    internal const string TextFlowKey = "TextFlow";

    // The update and consent bars' gap under the title row at design size.
    const double BarGap = 4;

    // The two caption glyphs of the middle button: a square (maximize) and two squares (restore).
    static readonly Geometry MaximizeShape = Frozen(Geometry.Parse("M0.5,0.5 L9.5,0.5 L9.5,9.5 L0.5,9.5 Z"));
    static readonly Geometry RestoreShape = Frozen(Geometry.Parse("M0.5,2.5 L7.5,2.5 L7.5,9.5 L0.5,9.5 Z M2.5,2.5 L2.5,0.5 L9.5,0.5 L9.5,7.5 L7.5,7.5"));

    CursorSet? cursors;
    bool pressedShown;
    bool locked;
    bool maximized;
    // The theme the shell was built in has ambient light (its ShellAmbient), read once.
    readonly bool ambientTheme;

    public event Action? MinimizeRequested;
    public event Action? MaximizeRequested;
    public event Action? CloseRequested;
    /// <summary>Raised when Notlar is shown after another page (the online part fetches the server notes then).</summary>
    public event Action? NotesOpened;
    /// <summary>Raised when another page than the shown one was opened (Ayarlar's own pages: <see cref="SettingsView.PageOpened"/>).</summary>
    public event Action? PageOpened;

    public LiveView Live => LiveHost;
    public StatsView Stats => StatsHost;
    public SettingsView Settings => SettingsHost;
    public NotesView Notes => NotesHost;
    public UpdateBar Update => UpdateHost;
    public ConsentBar Consent => ConsentHost;
    public AccessView Access => AccessHost;

    /// <summary>The ambient light behind the shell (shown only in a theme with ShellAmbient, while <see cref="UseAmbient"/> leaves it on).</summary>
    public AmbientLayer Ambient => AmbientHost;

    /// <summary>
    /// Ayarlar &gt; Tasarım's Ambiyans ışığı: shows the ambient light (true) or the plain window colour (false), in a theme with ambient
    /// light; in another theme nothing changes.
    /// </summary>
    public void UseAmbient(bool on)
    {
        if (ambientTheme) AmbientHost.Enabled = on;
    }

    /// <summary>True while the ambient light shows.</summary>
    public bool AmbientShown => AmbientHost.Visibility == Visibility.Visible;

    public ShellView()
    {
        InitializeComponent();
        AppMark.Source = AppLogo.Mark;
        // The page art only in a theme that draws it (Outlast); without it the pages lie on the shell's own background.
        if (TryFindResource("ShellPageArt") is true) PageImage.Source = Art.Image(ArtNames.PageBackground);
        else Backdrop.Visibility = Visibility.Collapsed;
        // The ambient light only in a theme that has it (Modern): the glow until Canlı durum shows a trial, then that trial's photo,
        // faded in while animations are on and the shell's window is the active one, else at once (the game in front, a hidden window; in
        // the render harness, which has no active window, too).
        ambientTheme = TryFindResource("ShellAmbient") is true;
        AmbientHost.Enabled = ambientTheme;
        AmbientHost.Show(null, false);
        LiveHost.PhotoChanged += () => AmbientHost.Show(LiveHost.Photo, Motion.Animates && IsVisible && Window.GetWindow(this) is { IsActive: true });
        TabLive.Tag = Art.Image(ArtNames.ObjectiveTv);
        TabStats.Tag = Art.Image(ArtNames.ObjectifTargetPractice);
        TabSettings.Tag = Art.Image(ArtNames.CustoCellPoster);
        TabNotes.Tag = Art.Image(ArtNames.Copy);
        // The rail's own symbols: the Outlast rail draws them where an item has no art, the Modern rail in place of the art
        // (the extra item's comes with SetExtraTab).
        RailGlyphs.SetFigure(TabLive, RailGlyphs.Live);
        RailGlyphs.SetFigure(TabStats, RailGlyphs.Stats);
        RailGlyphs.SetFigure(TabSettings, RailGlyphs.Settings);
        RailGlyphs.SetFigure(TabNotes, RailGlyphs.Notes);
        // A saved right-to-left language starts right to left; the views built above read the resource when drawn.
        ApplyShellText();
        // ButtonBase takes Enter and Space in its own class handler and marks them handled, so the item's handler listens to
        // handled keys too (opening the shown page again changes nothing).
        foreach (var item in RailItems) item.AddHandler(KeyDownEvent, new KeyEventHandler(OnRailKey), true);
        // The end of a press on any button of the shell: its mouse capture goes (also when a part on the way handled it).
        AddHandler(Mouse.LostMouseCaptureEvent, new MouseEventHandler(OnButtonLostMouseCapture), true);
        // One bar slot (review S2d-r2 I1): the update bar first, a due consent bar waits behind it.
        UpdateHost.SlotChanged += () => ConsentHost.Hold(UpdateHost.Visibility == Visibility.Visible);
        // The page art's box follows the page area's width (the backdrop is the page area's width: the shell's less the
        // rail's column, which changes with the chrome).
        Backdrop.SizeChanged += (_, _) => FitBackdrop();
        ShowCursor(null);
        PreviewMouseDown += OnCursorPress;
        PreviewMouseUp += OnCursorRelease;
        LostMouseCapture += OnCursorRelease;
        // A button released outside the window sends no mouse-up here: the next move inside puts the normal hand back.
        PreviewMouseMove += OnCursorRelease;
    }

    /// <summary>
    /// Re-texts the whole view in the active language at once: the text flow, the rail items' labels, the caption buttons'
    /// accessible names, Canlı durum (typed code, Düzelt and an error line survive), İstatistik, Ayarlar and Notlar. The extra item's label
    /// and page are the caller's: it sets them again with <see cref="SetExtraTab"/>.
    /// </summary>
    public void ApplyLanguage()
    {
        ApplyShellText();
        Live.ApplyLanguage();
        StatsHost.ApplyLanguage();
        Settings.ApplyLanguage();
        NotesHost.ApplyLanguage();
        UpdateHost.ApplyLanguage();
        ConsentHost.ApplyLanguage();
        AccessHost.ApplyLanguage();
    }

    // The shell's own texts and the text flow. Only text flows right to left: the rail, its items' order, the title bar,
    // the caption buttons and every grid keep their places (the view's own FlowDirection is never set).
    void ApplyShellText()
    {
        Resources[TextFlowKey] = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        UseLabel(TabLive, WindowText.TabLive);
        UseLabel(TabStats, WindowText.TabStats);
        UseLabel(TabNotes, WindowText.TabNotes);
        UseLabel(TabSettings, WindowText.TabSettings);
        AutomationProperties.SetName(MinimizeButton, WindowText.Minimize);
        AutomationProperties.SetName(MaximizeButton, maximized ? WindowText.Restore : WindowText.Maximize);
        AutomationProperties.SetName(CloseButton, WindowText.Close);
    }

    // A rail item shows no text: its label is its tooltip and its accessible name.
    static void UseLabel(FrameworkElement item, string label)
    {
        item.ToolTip = label;
        AutomationProperties.SetName(item, label);
    }

    /// <summary>Draws the middle caption button for the window state: a square (Tam ekran) or two squares (Önceki boyut).</summary>
    public void ShowMaximized(bool on)
    {
        maximized = on;
        MaximizeGlyph.Data = on ? RestoreShape : MaximizeShape;
        AutomationProperties.SetName(MaximizeButton, on ? WindowText.Restore : WindowText.Maximize);
    }

    /// <summary>
    /// Draws the chrome (the rail, the title bar, the update bar and the consent bar) at <paramref name="factor"/> of its
    /// design size, the bars and the title bar over the page area's full width: maximized under Otomatik the window scales the
    /// shell up and passes <see cref="MaximizedFrame.ChromeFactor"/>, so the chrome keeps Otomatik's step on screen. The rail's
    /// column and the title row shrink with it; the page art keeps its offset to the page row (it still starts 36 px above it).
    /// 1 (or anything not in 0..1) is the design itself: the normal window and a maximized window at a fixed percent.
    /// <paramref name="maximized"/>: the window scales the shell to its work area (layout rounding off, see below).
    /// </summary>
    public void UseChrome(double factor, bool maximized)
    {
        var k = factor is > 0 and < 1 ? factor : 1;
        // Maximized the window scales the shell, whose design size is the work area over the frame's scale and seldom a whole
        // number: layout rounding works in the shell's own units at the screen's DPI, so it cannot land on device pixels there
        // and only moves the frame (the shell's own size, so the scaled shell would miss the area's edges by a fraction, and the
        // centred page) by up to a design pixel. Off while maximized, so the shell meets the area's edges exactly; the chrome
        // rounds inside itself (the rail's and the title bar's parts and the bars' roots set it, one unit is one DIP there under
        // Otomatik; never the rail, the title bar or the hosts themselves, whose places are in shell units). The property only
        // inherits and invalidates nothing, so a change lays the whole tree out and draws it again once: a part laid out while
        // maximized must not keep its unrounded place in the normal window.
        var round = !maximized;
        if (UseLayoutRounding != round)
        {
            UseLayoutRounding = round;
            Relayout(this);
        }
        TitleRow.Height = new GridLength(ShellFrame.TitleRow(k));
        RailColumn.Width = new GridLength(ShellFrame.RailWidth * k);
        Backdrop.Margin = new Thickness(0, ShellFrame.ArtTop(k), 0, 0);
        UpdateHost.Margin = new Thickness(0, BarGap * k, 0, 0);
        ConsentHost.Margin = new Thickness(0, BarGap * k, 0, 0);
        foreach (var part in new FrameworkElement[] { Rail, TitleBar, UpdateHost, ConsentHost })
        {
            if (k == 1) part.ClearValue(LayoutTransformProperty);
            else part.LayoutTransform = Frozen(new ScaleTransform(k, k));
        }
    }

    // Measures and draws <node> and every element under it again (a part whose size does not change is not laid out again
    // by its parent's new layout alone), and makes every Border drop the pens it draws its edges with (DropPens).
    static void Relayout(DependencyObject node)
    {
        if (node is UIElement element)
        {
            element.InvalidateMeasure();
            element.InvalidateVisual();
        }
        if (node is Border border) DropPens(border);
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) Relayout(VisualTreeHelper.GetChild(node, i));
    }

    // A Border with even edges makes the pens it draws them with at its first draw, their thickness rounded or not by that draw's layout
    // rounding, and keeps them until its BorderThickness or BorderBrush changes: a Modern glass card first drawn while maximized (1 DIP
    // edges) kept them in the normal window, where rounding draws 1.333 at 150 % (RESTORE-GATE). Its BorderThickness is changed and its
    // own value put back (a local value, or none: its style's or template's), which drops the pens. A bound thickness (an expression) is
    // left alone: it could not be set back.
    static void DropPens(Border border)
    {
        var own = border.ReadLocalValue(Border.BorderThicknessProperty);
        if (own is Expression) return;
        var thickness = border.BorderThickness;
        border.BorderThickness = new Thickness(thickness.Left + 1, thickness.Top, thickness.Right, thickness.Bottom);
        if (own == DependencyProperty.UnsetValue) border.ClearValue(Border.BorderThicknessProperty);
        else border.SetValue(Border.BorderThicknessProperty, own);
    }

    // The page art in the box the page area's width gives it (LayoutArt.BoxFor, ShellFrame.ArtBoxFor; the live feedback of
    // 2026-12-24, ruling L21): up to the width the art has at 720 high, 720 high and centred, cut at its sides (the normal window:
    // 1280 x 720 in the 1120 page area); wider, the page area's width at the art's aspect, so it reaches both sides and grows down
    // with it. The backdrop is as tall as the box, so the shade over it spans the box; below it the shell's Bg (the shade's last
    // stop) goes on. No fade anywhere.
    void FitBackdrop()
    {
        var box = LayoutArt.BoxFor(Backdrop.ActualWidth, PageImage.Source);
        PageImage.Width = box.Width;
        PageImage.Height = box.Height;
        Backdrop.Height = box.Height;
    }

    static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    /// <summary>Shows the game's hand cursor across the view (text boxes keep their I-beam), or the Windows cursors for null.</summary>
    public void UseCursors(CursorSet? set)
    {
        cursors = set;
        pressedShown = false;
        ShowCursor(set?.Normal);
        Mouse.UpdateCursor();
    }

    /// <summary>Shows a page at once, with no bar growth (the render harness uses it).</summary>
    public void ShowTab(ShellTab tab) => Show(tab, false);

    /// <summary>
    /// A key on a rail item (each item's key handler calls it): Enter or Space on an enabled, shown item opens its page and
    /// gives true; any other key, or an item that is disabled (locked) or hidden, gives false and changes nothing. When the
    /// page it opens is Canlı durum, the keyboard goes back to the window, where Canlı durum takes its keys (the next Enter
    /// saves the typed code, not this item again); the other pages keep the keyboard on their item.
    /// </summary>
    public bool HandleRailKey(ShellTab item, Key key)
    {
        if (key is not (Key.Enter or Key.Space)) return false;
        var button = ItemOf(item);
        if (!button.IsEnabled || button.Visibility != Visibility.Visible) return false;
        Show(item, true);
        if (LiveHost.Visibility == Visibility.Visible) ReturnKeyboard();
        return true;
    }

    // The rail's items from the top down (Ayarlar last, at the bottom).
    RadioButton[] RailItems => new[] { TabLive, TabStats, TabNotes, TabExtra, TabSettings };

    UIElement HostOf(ShellTab tab) => tab switch
    {
        ShellTab.Stats => StatsHost,
        ShellTab.Settings => SettingsHost,
        ShellTab.Notes => NotesHost,
        ShellTab.Extra => ExtraHost,
        _ => LiveHost,
    };

    RadioButton ItemOf(ShellTab tab) => tab switch
    {
        ShellTab.Stats => TabStats,
        ShellTab.Settings => TabSettings,
        ShellTab.Notes => TabNotes,
        ShellTab.Extra => TabExtra,
        _ => TabLive,
    };

    ShellTab TabOf(RadioButton item) =>
        item == TabStats ? ShellTab.Stats : item == TabSettings ? ShellTab.Settings : item == TabNotes ? ShellTab.Notes
        : item == TabExtra ? ShellTab.Extra : ShellTab.Live;

    void OnRailKey(object sender, KeyEventArgs e)
    {
        if (sender is RadioButton item && HandleRailKey(TabOf(item), e.Key)) e.Handled = true;
    }

    // A mouse press focuses the button it lands on (ButtonBase does). The window's key path leaves Enter and Space to a
    // focused button outside the live view (LiveView.LeavesKey), so when a press on the shell's chrome ends the keyboard goes
    // back to the window: after a click on a rail item, on İndir or on the consent bar (both stay shown after a press), Enter
    // saves the typed code instead of pressing that button again.
    void OnButtonLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (e.OriginalSource is ButtonBase { IsKeyboardFocused: true } button
            && ReturnsKeyboardAfterPress(button, InputManager.Current.MostRecentInputDevice is KeyboardDevice))
            ReturnKeyboard();
    }

    /// <summary>
    /// True when the end of a press on <paramref name="button"/>, which has the keyboard, gives it back to the window: a
    /// button of the shell's chrome (the rail's items, the title bar's, the update and consent bars'), the only buttons that
    /// show together with Canlı durum, pressed with the mouse. A button inside the pages keeps it: Canlı durum's own, and
    /// every other page's, the extra page's and the access view's, which are hidden whenever Canlı durum shows and keep their
    /// own keys (Düzen's arrows, Veriler's list keys, the access view's Esc). A Space press (<paramref name="byKeyboard"/>: it
    /// captures the mouse too) keeps it as well; a keyboard user who moved to a button with Tab keeps it there.
    /// </summary>
    public bool ReturnsKeyboardAfterPress(ButtonBase button, bool byKeyboard) => !byKeyboard && !Pages.IsAncestorOf(button);

    /// <summary>How many times the shell gave the keyboard back to the window (the render harness reads it: offscreen there is no window).</summary>
    public int KeyboardReturns { get; private set; }

    void ReturnKeyboard()
    {
        KeyboardReturns++;
        if (Window.GetWindow(this) is { } window) Keyboard.Focus(window);
    }

    /// <summary>True while the window is locked behind the access view.</summary>
    public bool IsLocked => locked;

    /// <summary>
    /// Locks the window behind the access view showing <paramref name="state"/> (it covers the page area): every rail item is
    /// disabled and no page is shown (the log keeps being read underneath). Locked already: only the view's state changes.
    /// </summary>
    public void Lock(AccessState state)
    {
        AccessHost.Show(state);
        if (locked) return;
        locked = true;
        // The pages go: a capture on Kısayollar ends (no key reaches a hidden page).
        SettingsHost.Keys.Cancel();
        AccessHost.Visibility = Visibility.Visible;
        foreach (var item in RailItems) item.IsEnabled = false;
        LiveHost.Visibility = Visibility.Collapsed;
        StatsHost.Visibility = Visibility.Collapsed;
        SettingsHost.Visibility = Visibility.Collapsed;
        NotesHost.Visibility = Visibility.Collapsed;
        ExtraHost.Visibility = Visibility.Collapsed;
    }

    /// <summary>Opens a locked window: the access view goes, the rail items work again and Canlı durum shows. Open already: nothing changes.</summary>
    public void Unlock()
    {
        if (!locked) return;
        locked = false;
        AccessHost.StopMotion();
        AccessHost.Visibility = Visibility.Collapsed;
        foreach (var item in RailItems) item.IsEnabled = true;
        Show(ShellTab.Live, false);
    }

    /// <summary>
    /// Gives the shell its one extra rail item, right after Notlar: <paramref name="label"/> (its tooltip and its accessible
    /// name), an optional <paramref name="icon"/> (null draws the fallback symbol, <see cref="RailGlyphs.Extra"/>) and the
    /// <paramref name="page"/> it opens. A null or blank label hides the item and drops the page; if the item was shown, the
    /// window goes to Canlı durum. Without a page the item opens Canlı durum (<see cref="ShellTab.Extra"/> has nothing to
    /// show). The item is disabled while the window is locked.
    /// </summary>
    public void SetExtraTab(string? label, ImageSource? icon, UIElement? page)
    {
        var wasShown = TabExtra.IsChecked == true;
        var named = !string.IsNullOrWhiteSpace(label);
        extraTab = named ? (label, icon, page) : (null, null, null);
        TabExtra.ToolTip = named ? label : null;
        AutomationProperties.SetName(TabExtra, named ? label : string.Empty);
        TabExtra.Tag = named ? icon : null;
        RailGlyphs.SetFigure(TabExtra, named && icon is null ? RailGlyphs.Extra : null);
        TabExtra.Visibility = named ? Visibility.Visible : Visibility.Collapsed;
        TabExtra.IsEnabled = !locked;
        ExtraHost.Content = named ? page : null;
        if (wasShown && ExtraHost.Content is null)
        {
            // Nothing to show any more: back to Canlı durum (a locked window shows no page, so only the mark moves).
            if (locked) TabLive.IsChecked = true;
            else Show(ShellTab.Live, false);
        }
    }

    /// <summary>
    /// What <see cref="SetExtraTab"/> last gave the extra item: its label, icon and page, or three nulls while the item is hidden (a
    /// theme switch moves it to the new shell, <see cref="ShellSetup.Carry"/>).
    /// </summary>
    public (string? Label, ImageSource? Icon, UIElement? Page) ExtraTab => extraTab;

    (string? Label, ImageSource? Icon, UIElement? Page) extraTab;

    /// <summary>
    /// Lets the shell go when a new one takes its place (a theme switch, <see cref="ShellSetup.Rebuild"/>): Canlı durum, İstatistik and
    /// Veriler stop following the shared store and drafts and the window's keys, and the access view's waiting dot stops, so nothing
    /// that outlives the shell keeps it alive. Each step runs although an earlier one throws (<see cref="Steps.RunEach"/>): the first
    /// failure's reason, or null. The shell is not used again.
    /// </summary>
    public string? Release() => Steps.RunEach(LiveHost.Release, StatsHost.Release, SettingsHost.Release, AccessHost.StopMotion);

    void Show(ShellTab tab, bool user)
    {
        var statsWasShown = StatsHost.Visibility == Visibility.Visible;
        var notesWasShown = NotesHost.Visibility == Visibility.Visible;
        if (tab == ShellTab.Extra && ExtraHost.Content is null) tab = ShellTab.Live;
        // By the pages, not by the rail: a click has checked its item already.
        var another = HostOf(tab).Visibility != Visibility.Visible;
        // Another tab ends a capture on Ayarlar > Kısayollar.
        if (tab != ShellTab.Settings) SettingsHost.Keys.Cancel();
        TabLive.IsChecked = tab == ShellTab.Live;
        TabStats.IsChecked = tab == ShellTab.Stats;
        TabSettings.IsChecked = tab == ShellTab.Settings;
        TabNotes.IsChecked = tab == ShellTab.Notes;
        TabExtra.IsChecked = tab == ShellTab.Extra;
        LiveHost.Visibility = tab == ShellTab.Live ? Visibility.Visible : Visibility.Collapsed;
        StatsHost.Visibility = tab == ShellTab.Stats ? Visibility.Visible : Visibility.Collapsed;
        SettingsHost.Visibility = tab == ShellTab.Settings ? Visibility.Visible : Visibility.Collapsed;
        NotesHost.Visibility = tab == ShellTab.Notes ? Visibility.Visible : Visibility.Collapsed;
        ExtraHost.Visibility = tab == ShellTab.Extra ? Visibility.Visible : Visibility.Collapsed;
        // The page reads the store each time it is shown after another page and opens at the top; a user pick also
        // grows the bars. A re-click on the shown page leaves it alone.
        if (tab == ShellTab.Stats && !statsWasShown) {
            StatsHost.Refresh(user && Motion.Animates);
            StatsHost.ScrollToTop();
        }
        // Notlar asks for the server notes each time it is shown after another page (the online part keeps them fresh).
        if (tab == ShellTab.Notes && !notesWasShown) NotesOpened?.Invoke();
        // Ayarlar opening on Tasarım draws the design miniatures when they are due (SettingsView asks for them when Tasarım is picked later).
        if (tab == ShellTab.Settings && SettingsHost.Page == SettingsPage.Design) SettingsHost.Design.EnsureCards();
        if (another) PageOpened?.Invoke();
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
    void OnTabNotes(object sender, RoutedEventArgs e) => Show(ShellTab.Notes, true);
    void OnTabExtra(object sender, RoutedEventArgs e) => Show(ShellTab.Extra, true);
    void OnMinimize(object sender, RoutedEventArgs e) => MinimizeRequested?.Invoke();
    void OnMaximize(object sender, RoutedEventArgs e) => MaximizeRequested?.Invoke();
    void OnClose(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();
}
