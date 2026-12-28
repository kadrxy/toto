using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Runs the floating island, the modifier panel and the level panel beside the main window: creates their click-through
/// <see cref="OverlayWindow"/>s while the setting is on, feeds the island <see cref="IslandView.For"/> and the panel
/// <see cref="ModifierPanelView.For"/> from the tick's facts, places both on the game's area by their
/// <see cref="HudPlace"/>s, and shows them only while the game is in front (<c>--preview</c>: also without the game). Neither takes
/// focus. The level panel (<see cref="LevelView.For"/> over İlerleme's <see cref="Progress"/>) shows with the same presence, while its own switch is on
/// and the player entered a level. The panel shows only while the island could (the same presence and area; each window is placed with its own DPI), its own switch is on and there are
/// modifiers to show; the info key and the island's model do not touch it. The game is in front only while a game window is and
/// the log's scene is not closed (<see cref="IslandPresence"/> asks <see cref="OverlayVisibility.ShouldShow"/>); the hide key (which
/// hides both windows) and the info key (the info row) are held only then, on the island window's handle, a press that arrives
/// after the game left the front is dropped, and every key is released when the island hides, the setting turns off, the gate closes
/// or the app ends. The key manager can be given (<c>keysOn</c>), so a test drives it on a fake one.
/// </summary>
public sealed class IslandHost : IDisposable
{
    readonly Func<bool> gateOpen;
    readonly bool preview;
    readonly Func<ScreenRect> windowMonitorPx;
    readonly Func<bool, string?> saveInfo;

    OverlayWindow? window;
    IslandPill? pill;
    OverlayWindow? panelWindow;
    ModifierPanel? modifierPanel;
    OverlayWindow? levelWindow;
    LevelPanel? levelPanel;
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
    // The level panel's switch, look, place and size (Ayarlar > Tasarım and Düzen), and what it draws now (texts follow the language).
    LevelSetup level;
    (LevelView View, LevelDesign Design, int Size, System.Windows.Size Room)? levelDrawn;
    // The newest tick, kept for an immediate redraw between two ticks (the hide key, a pick).
    (TrialState State, NetworkInfo Network, LastTrial? Last, DateTime Now, bool ShowsStart, GameScene Scene)? tick;
    // The bound chords (Ayarlar > Kısayollar); the presence holds them.
    KeyBindings keys = KeyBindings.Default;
    // A chord is being captured on Ayarlar > Kısayollar: the presence holds no key meanwhile (also one made while it lasts).
    bool keysPaused;

    public IslandHost(Func<bool> gateOpen, bool preview, Func<ScreenRect> windowMonitorPx,
        bool info = false, Func<bool, string?>? saveInfo = null, IslandDesign design = IslandDesign.Classic,
        HudPlace? islandPlace = null, HudPlace? panelPlace = null, bool panel = true, int islandSize = HudSize.Default, PanelShape? panelShape = null,
        Func<IntPtr, Action<int>, IHotkeys>? keysOn = null, LevelSetup? level = null)
    {
        this.keysOn = keysOn ?? ((hwnd, pressed) => new HotkeyManager(hwnd, pressed));
        this.islandSize = islandSize;
        this.panelShape = panelShape ?? PanelShape.Default;
        this.design = design;
        this.islandPlace = Valid(islandPlace, HudPlace.IslandDefault);
        this.panelPlace = Valid(panelPlace, HudPlace.PanelDefault);
        panelOn = panel;
        this.level = Valid(level ?? LevelSetup.Default);
        this.info = info;
        this.saveInfo = saveInfo ?? (_ => null);
        this.gateOpen = gateOpen;
        this.preview = preview;
        this.windowMonitorPx = windowMonitorPx;
        var dispatcher = Dispatcher.CurrentDispatcher;
        redraw = new RedrawGate(action => dispatcher.BeginInvoke(DispatcherPriority.Normal, action), Draw);
    }

    /// <summary>Raised on every registered key press (--preview holds its sample cycle on it, as for a window key).</summary>
    public event Action? KeyPressed;

    /// <summary>The user hid the island with the hide key.</summary>
    public bool UserHidden => presence?.UserHidden ?? false;

    /// <summary>The game's area (DIPs) the overlay was last shown on in this run; null until it first shows.</summary>
    public (double Width, double Height)? LastAreaDip { get; private set; }

    /// <summary>
    /// The setting: on creates the three windows (and builds the key manager on the island's handle), off releases every key first and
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
            levelPanel = new LevelPanel();
            levelWindow = new OverlayWindow(levelPanel) { Place = level.Place };
            levelWindow.EnsureHwnd();
            presence = new IslandPresence(hotkeys, preview, info, on =>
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

    /// <summary>The level panel's switch, look, place and size, all at once: a pick shows, hides, moves or redraws it now.</summary>
    public void SetLevel(LevelSetup setup)
    {
        level = Valid(setup);
        if (levelWindow is not null) levelWindow.Place = level.Place;
        redraw.Draw();
    }

    /// <summary>The bound chords: held keys move to them at once (the presence), then the island draws again.</summary>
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

    // A place that is not valid (not finite, outside [0, 1]) takes its default: a bad layout value never breaks a window.
    static HudPlace Valid(HudPlace? place, HudPlace fallback) => place is { IsValid: true } ? place : fallback;

    static LevelSetup Valid(LevelSetup setup) => setup with { Place = Valid(setup.Place, HudPlace.LevelDefault) };

    public void ApplyLanguage()
    {
        pill?.ApplyLanguage();
        levelDrawn = null;
        // The model's texts (and the panel's labels) were built in the old language: recompute now, not on the next tick.
        redraw.Draw();
    }

    /// <summary>The level the trial counted last reached (<see cref="ProgressStore.LevelUp"/>), drawn beside that trial's result.</summary>
    public (DateTime Run, int Level)? LevelUp { get; set; }

    /// <summary>İlerleme's state for the level panel; null: there is no panel.</summary>
    public ProgressState? Progress { get; set; }

    /// <summary>One tick, after the window was given the same facts.</summary>
    public void Tick(TrialState state, NetworkInfo network, LastTrial? last, DateTime now, GameScene scene)
    {
        // The start card is a pure rule of the state: the whole pre-start phase of a run.
        var showsStart = IslandTimers.ShowsStart(state);
        tick = (state, network, last, now, showsStart, scene);
        redraw.Draw();
    }

    // A change between ticks only asks: the draw waits for the newest facts.
    void Redraw() => redraw.Request();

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
        if (!enabled || window is null || pill is null || panelWindow is null || modifierPanel is null || levelWindow is null || levelPanel is null || hotkeys is null || presence is null || !gateOpen())
        {
            if (presence is not null) presence.Drawn = null;
            Release();
            window?.HideOverlay();
            panelWindow?.HideOverlay();
            levelWindow?.HideOverlay();
            return;
        }

        var (className, bounds) = GameWindowProbe.Foreground();
        var (gameInFront, _, shown) = presence.Update(className, t.Scene, t.State, t.Last, t.Now);

        // A hidden island builds no model.
        var model = shown ? IslandView.For(new IslandInput(t.State, t.Network, t.Last, t.Now) { ShowsStart = t.ShowsStart, Info = presence.Info, LevelUp = LevelUp }) : null;
        presence.Drawn = model?.Kind;
        // The panel follows the island's presence (game in front, scene open, not hidden with the hide key), never its model or the info key.
        // OverlayVisibility.PanelShows is the one decision: the list is built first, then the rule says whether it shows.
        var modifiers = ModifierPanelView.For(t.State, t.Last);
        var panelShows = OverlayVisibility.PanelShows(shown, panelOn, modifiers.Count);
        var standing = shown && level.On && Progress is { } progress ? LevelView.For(progress, t.State, t.Last, LevelUp) : null;
        var levelShows = OverlayVisibility.LevelShows(shown, level.On, standing is not null);
        if (model is null) window.HideOverlay();
        if (!panelShows) panelWindow.HideOverlay();
        if (!levelShows) levelWindow.HideOverlay();
        if (model is null && !panelShows && !levelShows) return;

        // The windows share the game's area (device pixels); each is placed with its own DPI: a window keeps the DPI of the monitor it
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
        if (levelShows)
        {
            var dpi = VisualTreeHelper.GetDpi(levelWindow).DpiScaleX;
            DrawLevel(levelPanel, standing!, new System.Windows.Size(area.Width / dpi, area.Height / dpi), levelWindow.IsVisible);
            levelWindow.ShowIn(area, dpi);
        }
    }

    // Drawn only on a change; the yellow part grows when a gain comes in while the panel is on screen, not on a pick or a new area.
    void DrawLevel(LevelPanel panel, LevelView view, System.Windows.Size room, bool visible)
    {
        var next = (view, level.Design, level.Size, room);
        if (levelDrawn == next) return;
        var grow = visible && Motion.Animates && levelDrawn is { } before && (before.View.Level, before.View.Xp) != (view.Level, view.Xp);
        panel.Show(view, level.Design, level.Factor, room, grow);
        levelDrawn = next;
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
    ScreenRect AreaOf(System.Windows.Rect? gamePx) =>
        gamePx is { } game ? GameWindowProbe.AreaOf(game) : IslandFit.Area(null, windowMonitorPx());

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
        levelWindow?.HideOverlay();
        levelWindow?.Close();
        levelWindow = null;
        levelPanel = null;
        levelDrawn = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        enabled = false;
        Close();
        disposed = true;
    }
}
