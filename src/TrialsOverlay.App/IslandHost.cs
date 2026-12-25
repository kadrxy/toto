using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Runs the floating island, the modifier panel and the rival panel beside the main window: creates the first two's click-through
/// <see cref="OverlayWindow"/>s while the setting is on (the rival panel's only when a Hunt first needs it, closed when the match is over), feeds the island <see cref="IslandView.For"/> from the tick's facts and the window's read-only
/// <see cref="CodeSnapshot"/> and the panel <see cref="ModifierPanelView.For"/>, places both on the game's area by their
/// <see cref="HudPlace"/>s, and shows them only while the game is in front (<c>--preview</c>: also without the game). Neither takes
/// focus. The panel shows only while the island could (the same presence and area; each window is placed with its own DPI), its own switch is on and there are
/// modifiers to show; the info key, the island's model and quick entry do not touch it. The game is in front only while a game window is and
/// the log's scene is not closed (<see cref="IslandPresence"/> asks <see cref="OverlayVisibility.ShouldShow"/>); the hide key (which
/// hides both windows), the info key (the info row) and the quick key (F1 by default) are held only then, on the island window's handle, a press that arrives
/// after the game left the front is dropped, and every key is released when the island hides, the setting turns off, the gate closes
/// or the app ends. Public for the render harness, which drives the pause on a fake key manager (<c>keysOn</c>).
/// </summary>
public sealed class IslandHost : IDisposable
{
    LiveView live;
    readonly AnswerStore store;
    readonly Func<bool> gateOpen;
    readonly bool preview;
    readonly Func<ScreenRect> windowMonitorPx;
    readonly Func<bool, string?> saveInfo;
    readonly IslandTimers timers = new();

    OverlayWindow? window;
    IslandPill? pill;
    OverlayWindow? panelWindow;
    ModifierPanel? modifierPanel;
    // The third window: made when a Hunt first needs it, closed when the match is over (memory).
    OverlayWindow? rivalWindow;
    RivalPanel? rivalPanel;
    // The window could not be made click-through: there is no rival panel.
    bool rivalRefused;
    bool rivalsOn;
    HudPlace rivalPlace;
    int rivalSize;
    (RivalPanelModel Model, int Size, System.Windows.Size Room, bool RightToLeft)? rivalDrawn;
    IHotkeys? hotkeys;
    // The key manager for the island window's handle and the press handler: a HotkeyManager (RegisterHotKey) unless the harness gives a fake.
    readonly Func<IntPtr, Action<int>, IHotkeys> keysOn;
    IslandPresence? presence;
    readonly RedrawGate redraw;
    bool enabled;
    bool disposed;
    // The info row's setting: it follows the settings file at start and whatever the info key made of it since.
    bool info;
    // The pill's design (Ayarlar > Tasarım).
    IslandDesign design;
    // Where the two windows sit (Ayarlar > Düzen) and the panel's switch.
    HudPlace islandPlace;
    HudPlace panelPlace;
    bool panelOn;
    // The island's size step (Ayarlar > Düzen), in percent.
    int islandSize;
    // The panel's size step, how many modifiers sit in a line and which way it fills (Ayarlar > Düzen).
    PanelShape panelShape;
    // What the panel draws now: it is drawn again only when its modifiers (their labels follow the language), the labels' direction,
    // its anchors, its shape or the area it fits in (DIPs) change, never on a tick that changed none of them.
    (IReadOnlyList<IslandModifier> Modifiers, HudAnchor Horizontal, HudAnchor Vertical, bool RightToLeft, PanelShape Shape, System.Windows.Size Room)? panelDrawn;
    // The newest tick, kept for an immediate redraw (a snapshot change, a save, the hide key).
    (TrialState State, NetworkInfo Network, LastTrial? Last, DateTime Now, bool ShowsStart, GameScene Scene, MatchRoster Roster)? tick;
    // The three bound chords (Ayarlar > Kısayollar); the presence holds them.
    KeyBindings keys = KeyBindings.Default;
    // A chord is being captured on Ayarlar > Kısayollar: the presence holds no key meanwhile (also one made while it lasts).
    bool keysPaused;

    public IslandHost(LiveView live, AnswerStore store, Func<bool> gateOpen, bool preview, Func<ScreenRect> windowMonitorPx,
        bool info = false, Func<bool, string?>? saveInfo = null, IslandDesign design = IslandDesign.Classic,
        HudPlace? islandPlace = null, HudPlace? panelPlace = null, bool panel = true, int islandSize = HudSize.Default, PanelShape? panelShape = null,
        Func<IntPtr, Action<int>, IHotkeys>? keysOn = null, bool rivals = true, HudPlace? rivalPlace = null, int rivalSize = HudSize.Default)
    {
        rivalsOn = rivals;
        this.rivalPlace = Valid(rivalPlace, HudPlace.RivalDefault);
        this.rivalSize = rivalSize;
        this.keysOn = keysOn ?? ((hwnd, pressed) => new HotkeyManager(hwnd, pressed));
        this.islandSize = islandSize;
        this.panelShape = panelShape ?? PanelShape.Default;
        this.design = design;
        this.islandPlace = Valid(islandPlace, HudPlace.IslandDefault);
        this.panelPlace = Valid(panelPlace, HudPlace.PanelDefault);
        panelOn = panel;
        this.info = info;
        this.saveInfo = saveInfo ?? (_ => null);
        this.live = live;
        this.store = store;
        this.gateOpen = gateOpen;
        this.preview = preview;
        this.windowMonitorPx = windowMonitorPx;
        var dispatcher = Dispatcher.CurrentDispatcher;
        redraw = new RedrawGate(action => dispatcher.BeginInvoke(DispatcherPriority.Normal, action), Draw);
        live.SnapshotChanged += Redraw;
        live.CodeSaved += OnSaved;
    }

    /// <summary>Raised on every registered key press (--preview holds its sample cycle on it, as for a window key).</summary>
    public event Action? KeyPressed;

    /// <summary>The user hid the island with the hide key.</summary>
    public bool UserHidden => presence?.UserHidden ?? false;

    /// <summary>The game's area (DIPs) the overlay was last shown on in this run; null until it first shows.</summary>
    public (double Width, double Height)? LastAreaDip { get; private set; }

    /// <summary>
    /// The setting: on creates both windows (and builds the key manager on the island's handle), off releases every key first and
    /// closes them.
    /// </summary>
    public void SetEnabled(bool on)
    {
        if (disposed || on == enabled) return;
        enabled = on;
        if (!on)
        {
            Close();
            return;
        }
        try
        {
            pill = new IslandPill { Design = design };
            window = new OverlayWindow(pill) { Place = islandPlace };
            hotkeys = keysOn(window.EnsureHwnd(), OnKey);
            modifierPanel = new ModifierPanel();
            panelWindow = new OverlayWindow(modifierPanel) { Place = panelPlace };
            // Made click-through now, like the island's: a window that cannot be is refused here, not at its first show.
            panelWindow.EnsureHwnd();
            var quick = new QuickEntry(hotkeys, live);
            quick.Changed += Redraw;
            presence = new IslandPresence(hotkeys, quick, preview, info, on =>
            {
                info = on;
                return saveInfo(on);
            });
            presence.SetKeys(this.keys);
            presence.Paused = keysPaused;
        }
        catch (InvalidOperationException)
        {
            // A window could not be made click-through (OverlayWindow refuses to show then): there is no island and no panel.
            Close();
            enabled = false;
            return;
        }
        redraw.Draw();
    }

    /// <summary>The design pick: the pill draws the current model again at once.</summary>
    public void SetDesign(IslandDesign value)
    {
        design = value;
        if (pill is not null) pill.Design = value;
        redraw.Draw();
    }

    /// <summary>The layout pick: both windows move to their new places at once (a drop, a key press or the reset hands them over), not on the next tick.</summary>
    public void SetPlaces(HudPlace island, HudPlace panel)
    {
        islandPlace = Valid(island, HudPlace.IslandDefault);
        panelPlace = Valid(panel, HudPlace.PanelDefault);
        if (window is not null) window.Place = islandPlace;
        if (panelWindow is not null) panelWindow.Place = panelPlace;
        // The panel's lines follow its anchors: the draw redraws it when they changed.
        redraw.Draw();
    }

    /// <summary>The island's size pick: it is drawn at the new size on the next draw.</summary>
    public void SetIslandSize(int size)
    {
        islandSize = size;
        redraw.Draw();
    }

    /// <summary>The panel's switch: the panel shows or hides at once.</summary>
    public void SetPanel(bool on)
    {
        panelOn = on;
        redraw.Draw();
    }

    /// <summary>The panel's shape pick (size, per row, direction): it is drawn in the new shape on the next draw.</summary>
    public void SetPanelShape(PanelShape shape)
    {
        panelShape = shape;
        redraw.Draw();
    }

    /// <summary>The rival panel's switch: it shows or goes at once.</summary>
    public void SetRivals(bool on)
    {
        rivalsOn = on;
        redraw.Draw();
    }

    /// <summary>The rival panel's place (a drop, a key press or the reset): a shown window moves at once.</summary>
    public void SetRivalPlace(HudPlace place)
    {
        rivalPlace = Valid(place, HudPlace.RivalDefault);
        if (rivalWindow is not null) rivalWindow.Place = rivalPlace;
        redraw.Draw();
    }

    /// <summary>The rival panel's size pick: it is drawn at the new size on the next draw.</summary>
    public void SetRivalSize(int size)
    {
        rivalSize = size;
        redraw.Draw();
    }

    /// <summary>The three bound chords: held keys move to them at once (the presence), then the island draws again (the keycap's text).</summary>
    public void SetKeys(KeyBindings keys)
    {
        this.keys = keys.Normalized();
        presence?.SetKeys(this.keys);
        redraw.Draw();
    }

    /// <summary>
    /// A capture on Ayarlar &gt; Kısayollar starts (true: every key goes back at once and none is held while it lasts) or ends (false: the
    /// draw holds the keys again, with the chords the capture may have set). The same value again does nothing.
    /// </summary>
    public void PauseKeys(bool paused)
    {
        if (paused == keysPaused) return;
        keysPaused = paused;
        if (presence is not null) presence.Paused = paused;
        redraw.Draw();
    }

    /// <summary>
    /// Follows the window's new Canlı durum (a theme switch replaced the shell, <see cref="ShellSetup.Rebuild"/>): the island reads its
    /// snapshot and its saves from <paramref name="next"/>, quick entry moves with it (an open mode closes) and the island is drawn
    /// again on the newest tick. Its size, its panel's shape and its places stay.
    /// </summary>
    public void UseLive(LiveView next)
    {
        if (disposed || ReferenceEquals(live, next)) return;
        live.SnapshotChanged -= Redraw;
        live.CodeSaved -= OnSaved;
        live = next;
        next.SnapshotChanged += Redraw;
        next.CodeSaved += OnSaved;
        presence?.Quick.UseLive(next);
        Redraw();
    }

    // A place that is not valid (not finite, outside [0, 1]) takes its default: a bad layout value never breaks a window.
    static HudPlace Valid(HudPlace? place, HudPlace fallback) => place is { IsValid: true } ? place : fallback;

    public void ApplyLanguage()
    {
        pill?.ApplyLanguage();
        // The rival panel's head is text too, and two languages may share a direction.
        rivalDrawn = null;
        // The model's texts (and the panel's labels) were built in the old language: recompute now, not on the next tick.
        redraw.Draw();
    }

    /// <summary>One tick, after <see cref="LiveView.Render"/> with the same facts.</summary>
    public void Tick(TrialState state, NetworkInfo network, LastTrial? last, DateTime now, GameScene scene, MatchRoster roster)
    {
        // The start card is a pure rule of the state: the whole pre-start phase of a run.
        var showsStart = IslandTimers.ShowsStart(state);
        tick = (state, network, last, now, showsStart, scene, roster);
        redraw.Draw();
    }

    // A change between ticks only asks: the draw waits for the newest facts (a Render that ends a trial raises the snapshot before
    // the tick's own state arrives, and drawing then would show the old state with the new snapshot).
    void Redraw() => redraw.Request();

    void OnSaved(AnswerEntry entry)
    {
        timers.NoteSaved(entry, DateTime.Now);
        Redraw();
    }

    void OnKey(int id)
    {
        KeyPressed?.Invoke();
        if (presence is null) return;
        // The foreground is read now, not taken from the last tick: a key in the gap after the game left the front is dropped.
        // The tick's clock, not the system's: --preview runs on its own clock.
        var (className, _) = GameWindowProbe.Foreground();
        var result = presence.Press(id, tick?.Now ?? DateTime.Now, className, tick?.Scene ?? GameScene.Closed);
        if (result != PressResult.NotOurs) Redraw();
    }

    void Draw()
    {
        if (tick is not { } t) return;
        if (!enabled || window is null || pill is null || panelWindow is null || modifierPanel is null || hotkeys is null || presence is null || !gateOpen())
        {
            if (presence is not null) presence.Drawn = null;
            Release();
            window?.HideOverlay();
            panelWindow?.HideOverlay();
            CloseRivals();
            return;
        }

        var (className, bounds) = GameWindowProbe.Foreground();
        var (gameInFront, _, shown) = presence.Update(className, t.Scene, t.State, t.Last, t.Now);

        // The presence decided the keys first: quick entry's mode (or the quick key's keycap) is part of the model. A mode needs a code on
        // screen, so a null model never hides a mode that should stay. A hidden island builds no model: its fold clock waits.
        var model = IslandModels.Drawn(shown, live, store, timers, presence.Quick, t.State, t.Network, t.Last, t.Now, t.ShowsStart, presence.Info);
        presence.Drawn = model?.Kind;
        // The panel follows the island's presence (game in front, scene open, not hidden with the hide key), never its model or the info key.
        // OverlayVisibility.PanelShows is the one decision: the list is built first, then the rule says whether it shows.
        var modifiers = ModifierPanelView.For(t.State, t.Last);
        var panelShows = OverlayVisibility.PanelShows(shown, panelOn, modifiers.Count);
        // The match is over (or the switch is off): the window goes. Hidden for now (the game not in front, the hide key): it stays.
        var rivals = rivalsOn ? t.Roster.Rivals() : null;
        if (rivals is null) CloseRivals();
        var rivalsShow = OverlayVisibility.RivalsShow(shown, rivalsOn, rivals) && MakeRivals();
        if (model is null) window.HideOverlay();
        if (!panelShows) panelWindow.HideOverlay();
        if (!rivalsShow) rivalWindow?.HideOverlay();
        if (model is null && !panelShows && !rivalsShow) return;

        // Both windows share the game's area (device pixels); each is placed with its own DPI: a window keeps the DPI of the monitor it
        // was last on (the panel's, hidden since its creation, may still be on another), and its Left/Top DIPs are turned into pixels with it.
        var area = AreaOf(gameInFront ? bounds : null);
        var scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
        LastAreaDip = (area.Width / scale, area.Height / scale);
        if (model is not null)
        {
            var factor = HudSize.Factor(islandSize);
            var cap = IslandFit.Cap(area.Width / scale, factor);
            // SetSize redraws the pill once for both, so it is called only when one of them moved.
            if (pill.Scale != factor || pill.Cap != cap) pill.SetSize(factor, cap);
            // A hidden pill snaps to the new state: it must not morph from whatever it last drew before it was hidden.
            pill.Show(model, Motion.Animates && window.IsVisible);
            window.ShowIn(area, scale);
        }
        if (panelShows)
        {
            // The panel fits the game's area in its own window's DIPs.
            var dpi = VisualTreeHelper.GetDpi(panelWindow).DpiScaleX;
            DrawPanel(modifierPanel, modifiers, new System.Windows.Size(area.Width / dpi, area.Height / dpi));
            panelWindow.ShowIn(area, dpi);
        }
        if (rivalsShow)
        {
            var dpi = VisualTreeHelper.GetDpi(rivalWindow!).DpiScaleX;
            var room = new System.Windows.Size(area.Width / dpi, area.Height / dpi);
            var drawn = (Model: rivals!, Size: rivalSize, Room: room, RightToLeft: Strings.Current.RightToLeft);
            // Drawn only on a change, as the modifier panel is: the app draws in software.
            if (rivalDrawn != drawn)
            {
                rivalPanel!.Show(rivals!, rivalSize, room);
                rivalDrawn = drawn;
            }
            rivalWindow!.ShowIn(area, dpi);
        }
    }

    // The rival window, made at its first need. Like the others it must be click-through before it may show.
    bool MakeRivals()
    {
        if (rivalWindow is not null) return true;
        if (rivalRefused) return false;
        try
        {
            rivalPanel = new RivalPanel();
            rivalWindow = new OverlayWindow(rivalPanel) { Place = rivalPlace };
            rivalWindow.EnsureHwnd();
            return true;
        }
        catch (InvalidOperationException)
        {
            rivalRefused = true;
            CloseRivals();
            return false;
        }
    }

    void CloseRivals()
    {
        rivalWindow?.HideOverlay();
        rivalWindow?.Close();
        rivalWindow = null;
        rivalPanel = null;
        rivalDrawn = null;
    }

    // The panel's lines hang from its anchors (a bottom panel stacks its rows in reverse, a right one its columns) in its shape, drawn
    // smaller when it would not fit <room>; drawn only on a change. A switch between two languages that name every modifier alike (an
    // English fallback) still redraws when the names' direction changes.
    void DrawPanel(ModifierPanel panel, IReadOnlyList<IslandModifier> modifiers, System.Windows.Size room)
    {
        var (horizontal, vertical) = (panelPlace.Horizontal, panelPlace.Vertical);
        var rightToLeft = Strings.Current.RightToLeft;
        if (panelDrawn is { } drawn && drawn.Horizontal == horizontal && drawn.Vertical == vertical && drawn.RightToLeft == rightToLeft
            && drawn.Shape == panelShape && drawn.Room == room && drawn.Modifiers.SequenceEqual(modifiers)) return;
        panel.Show(modifiers, horizontal, vertical, panelShape, room);
        panelDrawn = (modifiers, horizontal, vertical, rightToLeft, panelShape, room);
    }

    // The game's rectangle clipped to its monitor; without the game (--preview) the main window's monitor.
    ScreenRect AreaOf(System.Windows.Rect? gamePx)
    {
        if (gamePx is not { } game) return IslandFit.Area(null, windowMonitorPx());
        var rectangle = new System.Drawing.Rectangle((int)game.Left, (int)game.Top, (int)game.Width, (int)game.Height);
        var monitor = System.Windows.Forms.Screen.FromRectangle(rectangle).Bounds;
        return IslandFit.Area(new ScreenRect(game.Left, game.Top, game.Right, game.Bottom),
            new ScreenRect(monitor.Left, monitor.Top, monitor.Right, monitor.Bottom));
    }

    // Every key this host holds goes back (the presence's, then whatever the manager still holds).
    void Release()
    {
        presence?.ReleaseAll();
        if (hotkeys is not HotkeyManager manager) return;
        foreach (var id in manager.Held.ToList()) manager.Unregister(id);
    }

    void Close()
    {
        Release();
        presence?.Quick.Dispose();
        presence = null;
        (hotkeys as IDisposable)?.Dispose();
        hotkeys = null;
        window?.HideOverlay();
        window?.Close();
        window = null;
        pill = null;
        panelWindow?.HideOverlay();
        panelWindow?.Close();
        panelWindow = null;
        modifierPanel = null;
        panelDrawn = null;
        CloseRivals();
    }

    public void Dispose()
    {
        if (disposed) return;
        enabled = false;
        Close();
        disposed = true;
        live.SnapshotChanged -= Redraw;
        live.CodeSaved -= OnSaved;
    }
}
