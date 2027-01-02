using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Canlı durum tab: scene text (with the last trial's strip under it), or the trial card with what belongs to the trial
/// beside it (LiveView.Trial.cs), drawn by the active design's layout, or in a view built under the Modern theme by
/// <see cref="ModernLayout"/> whatever the design (the design id is kept for Outlast). The trial card is the live trial, or the
/// last trial when the player opened it from the strip. What to show is decided here, once for every layout.
/// </summary>
public partial class LiveView : UserControl
{
    readonly LastTrialButtons buttons;
    ILiveLayout layout;
    ILiveLayout? fullPage;     // the layout whose own page FullPageHost stands in for (UseFullPage)
    double leftRoom;           // the room left of the scaled layout in a page no wider than it (MeasureOverride), else 0
    Size room;                 // the live page's room at the last measure (a design switch reads it: Install)
    LiveContent? lastScene;
    LastTrialLine? lastLine;   // the strip shown with lastScene
    LastTrial? lineTrial;      // the last trial that strip describes
    TrialCard? lastCard;
    (TrialState State, NetworkInfo Network, DateTime Time)? cardInput; // what lastCard was built from, for a language switch
    string? lastDifficulty;
    bool backShown;            // the trial view shows the last trial (its Geri bar)
    LastTrial? viewing;        // the last trial view is open on this trial
    LiveContent? sceneNow;     // the newest scene input, for Geri
    LastTrial? lastNow;
    DateTime timeNow;
    MatchSummary? matchSummary; // the newest one given (ShowSummary), shown with its own trial's strip
    Window? keyWindow;
    bool listensToKeys = true;
    // Built under the Modern theme: ModernLayout draws every design (Ruling: read once, as DesignPage does; a theme switch builds a new
    // shell, and with it a new view).
    readonly bool modern;

    /// <summary>A view in the theme installed now (<see cref="AppThemes.Active"/>): its shell's, which installs its theme before it builds.</summary>
    public LiveView() : this(AppThemes.Active) { }

    /// <summary>
    /// A view drawn in <paramref name="theme"/>'s way: the shell's own, or Outlast for the Tasarım page's design miniatures, which exist
    /// only on an Outlast shell and draw their designs whatever theme a shell built later installed.
    /// </summary>
    internal LiveView(AppTheme theme)
    {
        modern = theme == AppTheme.Modern;
        InitializeComponent();
        buttons = new LastTrialButtons(this, OpenLastTrial, CloseLastTrial);
        layout = Install(CreateLayout(Design));
        Loaded += (_, _) => AttachKeys();
        Unloaded += (_, _) => DetachKeys();
    }

    /// <summary>The summary last given to <see cref="ShowSummary"/>, which a theme rebuild takes over.</summary>
    public MatchSummary? Summary => matchSummary;

    /// <summary>
    /// The last match's results (null: none). Modern's lobby shows them under the last trial's strip while they are that trial's; no
    /// Outlast layout draws them. Cheap to call every tick.
    /// </summary>
    public void ShowSummary(MatchSummary? summary)
    {
        matchSummary = summary;
        DrawSummary();
    }

    OnlineCounts? online;

    /// <summary>The counts last given to <see cref="ShowOnline"/>, which a theme rebuild takes over.</summary>
    public OnlineCounts? Online => online;

    /// <summary>
    /// The players on Steam and the users of the app (null: not known). Modern shows them under the scene text (lobby, menu, game
    /// closed), never in a trial; no Outlast layout draws them.
    /// </summary>
    public void ShowOnline(OnlineCounts? counts)
    {
        online = counts;
        (layout as ModernLayout)?.ShowOnline(online);
    }

    IReadOnlyList<string?>? plus;

    /// <summary>What <see cref="ShowPlus"/> last got, which a theme rebuild takes over.</summary>
    public IReadOnlyList<string?>? Plus => plus;

    /// <summary>
    /// The players with the TOTO+ badge under the scene text (a null name: not known yet), the player first; null for none. Drawn where
    /// <see cref="ShowOnline"/> is.
    /// </summary>
    public void ShowPlus(IReadOnlyList<string?>? names)
    {
        plus = names;
        (layout as ModernLayout)?.ShowPlus(plus);
    }

    void DrawSummary()
    {
        if (layout is not ModernLayout page) return;
        var shown = page.ShowsScene && lineTrial?.State.TrialId is { } trial
            && string.Equals(trial, matchSummary?.TrialId, StringComparison.OrdinalIgnoreCase);
        page.ShowSummary(shown ? matchSummary : null);
    }

    /// <summary>
    /// The photo of the card the layout shows while it shows a trial, the live one or the last trial view (<see cref="TrialCard.Photo"/>,
    /// null for a trial without one); null in a scene and with nothing shown. The shell's ambient light follows it.
    /// </summary>
    public string? Photo => layout.ShowsTrial ? lastCard?.Photo : null;

    /// <summary>
    /// Raised when <see cref="Photo"/> differs from the one last raised, and at the first check (a shell that took over another's light
    /// learns this view's own); checked after a render, a key and whenever the last trial view opens or closes.
    /// </summary>
    public event Action? PhotoChanged;

    /// <summary>True while a trial shows, the live one or the last trial view.</summary>
    public bool ShowsTrial => layout.ShowsTrial;

    /// <summary>Raised when <see cref="ShowsTrial"/> has changed.</summary>
    public event Action? TrialShown;

    string? raisedPhoto;
    bool photoRaised, raisedTrial;

    // Tells what follows this view when what it shows has changed.
    void CheckShown()
    {
        DrawSummary();
        var photo = Photo;
        if (!photoRaised || photo != raisedPhoto)
        {
            photoRaised = true;
            raisedPhoto = photo;
            PhotoChanged?.Invoke();
        }
        if (layout.ShowsTrial != raisedTrial)
        {
            raisedTrial = !raisedTrial;
            TrialShown?.Invoke();
        }
    }

    /// <summary>The scale the design's layout is drawn at: 1 when it fits the page, less under the bars (final review M3).</summary>
    public double LayoutScale => LayoutHost.LayoutTransform is ScaleTransform scale ? scale.ScaleX : 1;

    // The design's layout has a fixed size (1120 x 684, the page under the title bar). The update or consent bar above the
    // page leaves less: the layout then scales down to the room, uniformly and never up (LiveFit), and when it fits it is
    // drawn untouched (no transform), so every page without a bar keeps its pixels (final review M3, review S2d-r2 I1).
    // Scaled, only its content shrinks; scaled or in a larger live page, its page goes across the live page behind it (UseFullPage).
    protected override Size MeasureOverride(Size constraint)
    {
        room = constraint;
        var view = LayoutHost.Children.Count == 1 ? LayoutHost.Children[0] as FrameworkElement : null;
        var scale = view is null ? 1 : LiveFit.Scale(constraint.Width, constraint.Height, view.Width, view.Height);
        if (scale == 1)
        {
            if (LayoutHost.ReadLocalValue(LayoutTransformProperty) != DependencyProperty.UnsetValue) LayoutHost.ClearValue(LayoutTransformProperty);
        }
        else if (LayoutScale != scale)
        {
            LayoutHost.LayoutTransform = new ScaleTransform(scale, scale);
        }
        UseFullPage(PageGivesWay(view, scale) ? layout : null);
        // The scaled layout is centred: in a page no wider than it (the normal window) the room at each side, in its own
        // units, lets design 6's info column still reach the page's left edge. A wider (maximized) page keeps it floating.
        leftRoom = view is not null && scale < 1 && constraint.Width <= view.Width + 0.5
            ? Math.Max(0, (constraint.Width / scale - view.Width) / 2)
            : 0;
        layout.ReachLeft(leftRoom);
        return base.MeasureOverride(constraint);
    }

    // A scaled layout's own page would shrink with it and leave strips of the shell's page art at the page's edges (the
    // owner's report, 2026-12-08), and in a larger live page (maximized) its 1120 x 684 page would sit in it as a box (the live
    // feedback of 2026-12-24, ruling L21). So while <target> is the active layout and its page gives way (PageGivesWay), its own
    // page is hidden and the page is drawn behind it across the live page: its full page copy (design 7's desk), or none where
    // the shell's page art is the design's page (designs 5 and 6). Null: the live page is the layout's size (the normal window with no bar),
    // its own page shows and the host is empty.
    void UseFullPage(ILiveLayout? target)
    {
        if (ReferenceEquals(target, fullPage)) return;
        fullPage?.ShowPage(true);
        fullPage = target;
        FullPageHost.Child = target?.CreateFullPage();
        target?.ShowPage(false);
    }

    // Whether the layout <view>'s own page gives way to the full page: it is drawn scaled down under a bar, or the live page (the
    // room at the last measure) is wider or taller than it by more than half a pixel.
    bool PageGivesWay(FrameworkElement? view, double scale) =>
        view is not null && (scale < 1 || Free(room.Width, view.Width) || Free(room.Height, view.Height));

    // Whether a page <size> long leaves room beside it in a live page <length> long.
    static bool Free(double length, double size) => double.IsFinite(length) && double.IsFinite(size) && length > size + 0.5;

    /// <summary>The active design.</summary>
    public DesignId Design { get; private set; } = Designs.Default;

    /// <summary>False: the view never listens to the window's keys (the picker's miniatures). Default true.</summary>
    public bool ListensToKeys
    {
        get => listensToKeys;
        set
        {
            listensToKeys = value;
            if (!value) DetachKeys();
            else if (IsLoaded) AttachKeys();
        }
    }

    /// <summary>
    /// Switches to <paramref name="design"/> at once: the new layout shows the last card or scene text, and what belongs to the
    /// trial moves into it as it is, with what is typed there.
    /// An unknown value means the default design. Under Modern the design is only kept (Ruling: the id keeps Outlast's
    /// design): the one <see cref="ModernLayout"/> stays.
    /// </summary>
    public void SetDesign(DesignId design)
    {
        if (!Designs.All.Contains(design)) design = Designs.Default;
        if (design == Design) return;
        if (!modern) Replace(CreateLayout(design));
        Design = design;
    }

    /// <summary>
    /// Re-texts the view in the active language the way a design switch redraws it: what belongs to the trial and the last trial
    /// buttons are re-texted in place, the card and the strip are built again from what they were built from, and the
    /// active design's layout is created anew and shows them. What is typed stays.
    /// </summary>
    public void ApplyLanguage()
    {
        buttons.ApplyLanguage();
        note.ApplyLanguage();
        if (cardInput is { } input) lastCard = CardFor(input.State, input.Network, input.Time);
        // lineTrial is set exactly while lastLine describes it; the strip was built at timeNow.
        if (lineTrial is { } line) lastLine = LineOf(line, timeNow);
        Replace(CreateLayout(Design));
    }

    // Puts next in place of the active layout, showing what the active one shows (the scene text read afresh).
    void Replace(ILiveLayout next)
    {
        if (layout.ShowsTrial && lastCard is { } card) DrawTrial(next, card);
        else if (layout.ShowsScene && lastScene is { } scene) next.ShowScene(scene.Text ?? "", lastLine, buttons.Lend(buttons.Open, next.Look));
        else next.ShowNothing();
        layout = Install(next);
        DrawSummary();
        ShowOnline(online);
        ShowPlus(plus);
    }

    /// <summary>
    /// Cheap to call every tick. Scene text is redrawn only when it or the last trial's strip changes; the trial card
    /// only when a value changes (in practice the elapsed time); what belongs to the trial only when the run is a new one.
    /// <paramref name="last"/> is the last trial that stopped (null: none yet); it shows only with a scene text.
    /// </summary>
    public void Render(LiveContent content, TrialState? state = null, NetworkInfo? network = null, DateTime? now = null,
        LastTrial? last = null)
    {
        RenderView(content, state, network, now, last);
        CheckShown();
    }

    void RenderView(LiveContent content, TrialState? state, NetworkInfo? network, DateTime? now, LastTrial? last)
    {
        var time = now ?? DateTime.Now;
        EnsureKeyTarget();
        if (content.Kind == LiveKind.Trial && state is { Active: true, TrialId: not null } && Bound)
        {
            // A live trial always takes over, and its run is new even when its key equals the last trial's.
            if (viewing is not null)
            {
                viewing = null;
            }
            ShowCard(state, network ?? NetworkInfo.Unknown, time, back: false);
            ShowRun(state, content.RunKey);
            return;
        }

        // An unreadable poll changes nothing: whatever is shown (trial view or scene text) stays, with what is typed.
        var shown = layout.ShowsTrial || layout.ShowsScene;
        if (LiveScreen.HoldsView(shown, content.Kind)) return;

        sceneNow = content;
        lastNow = last;
        timeNow = time;
        // Scene changes never close the last trial view (only Geri or a live trial do).
        if (viewing is not null)
        {
            return;
        }
        RenderScene(content, last, time);
    }

    /// <summary>
    /// Opens the last trial view on the trial the strip shows: its frozen card with what belongs to it. What the strip's
    /// <c>Son imtihanı gör</c> button does.
    /// </summary>
    void OpenLastTrial()
    {
        if (viewing is not null || !layout.ShowsScene || !Bound) return;
        if (lineTrial is not { State.TrialId: not null } last) return;
        viewing = last;
        ShowCard(last.State, last.Network, timeNow, back: true);
        ShowLast(last.State);
        CheckShown();
    }

    /// <summary>Closes the last trial view and shows the newest scene text with its strip. What <c>Geri</c> does.</summary>
    void CloseLastTrial()
    {
        if (viewing is null) return;
        viewing = null;
        if (sceneNow is { } content) RenderScene(content, lastNow, timeNow);
        CheckShown();
    }

    void RenderScene(LiveContent content, LastTrial? last, DateTime now)
    {
        LeaveTrial();
        lastCard = null;
        cardInput = null;
        backShown = false;
        var line = content.Kind == LiveKind.SceneText && last is not null ? LineOf(last, now) : null;
        // The button opens the newest run even when its strip reads the same (the same trial again).
        lineTrial = line is null ? null : last;
        if (content == lastScene && line == lastLine && !layout.ShowsTrial) return;
        lastScene = content;
        lastLine = line;
        if (content.Kind == LiveKind.SceneText) layout.ShowScene(content.Text ?? "", line, buttons.Lend(buttons.Open, layout.Look));
        else layout.ShowNothing();
    }

    void ShowCard(TrialState state, NetworkInfo network, DateTime time, bool back)
    {
        var card = CardFor(state, network, time);
        lastScene = null;
        lastLine = null;
        lineTrial = null;
        cardInput = (state, network, time);
        if (card == lastCard && back == backShown && layout.ShowsTrial) return;
        lastCard = card;
        lastDifficulty = state.Difficulty;
        backShown = back;
        DrawTrial(layout, card);
    }

    ILiveLayout Install(ILiveLayout next)
    {
        LayoutHost.Children.Clear();
        LayoutHost.Children.Add(next.View);
        note.PlaceIn(next);
        // A design or language switch under a bar or in a larger live page keeps the scale (it is on LayoutHost) and may need no
        // new measure here; the new layout's page gives way in the room it is in.
        UseFullPage(PageGivesWay(next.View, LayoutScale) ? next : null);
        next.ReachLeft(LayoutScale < 1 ? leftRoom : 0);
        return next;
    }

    // The layout of <design>; under Modern the one ModernLayout, whatever the design.
    ILiveLayout CreateLayout(DesignId design) => modern ? new ModernLayout() : design switch
    {
        DesignId.Design6 => new Design6Layout(),
        DesignId.Design7 => new Design7Layout(),
        _ => new Design5Layout(),
    };

    // The view follows the window's keyboard while this tab is showing. The window is only listened to, never activated from here.
    void AttachKeys()
    {
        DetachKeys();
        if (!listensToKeys) return;
        keyWindow = Window.GetWindow(this);
        if (keyWindow is not null)
        {
            keyWindow.PreviewLostKeyboardFocus += OnWindowLostFocus;
        }
    }

    // Keyboard focus left the window's tree (the focused box collapsed, left the page or was taken out): the window keeps a key
    // target, or no key reaches it any more and the physical keyboard goes dead while the mouse still works.
    void OnWindowLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is not null || keyWindow is not { } window) return;
        window.Dispatcher.BeginInvoke(DispatcherPriority.Input, EnsureKeyTarget);
    }

    /// <summary>
    /// Puts the keyboard focus back on the window when the active window has no keyboard target (nothing focused). Never while
    /// the window is inactive (another app, a message box). Called from the focus loss and on every tick. True when it did.
    /// </summary>
    public bool EnsureKeyTarget()
    {
        if (!listensToKeys || keyWindow is not { IsActive: true } window || Keyboard.FocusedElement is not null) return false;
        Keyboard.Focus(window);
        return true;
    }

    void DetachKeys()
    {
        if (keyWindow is not null)
        {
            keyWindow.PreviewLostKeyboardFocus -= OnWindowLostFocus;
        }
        keyWindow = null;
    }
}
