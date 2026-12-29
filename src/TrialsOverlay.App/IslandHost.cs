using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Runs the pieces over the game (the floating island, the modifier panel, the level panel and the goal counter) beside the main window as one
/// <see cref="HudSetup"/> has them (Ayarlar > Düzen, <see cref="Use"/>): creates their click-through
/// <see cref="OverlayWindow"/>s while the setting is on, feeds the island <see cref="IslandView.For"/> and the panel
/// <see cref="ModifierPanelView.For"/> from the tick's facts, places both on the game's area by their
/// <see cref="HudPlace"/>s, and shows them only while the game is in front (<c>--preview</c>: also without the game). None takes
/// focus. The level panel (<see cref="LevelView.For"/> over İlerleme's <see cref="Progress"/>) shows with the same presence once the player entered a
/// level; the goal counter is a part of it, or has a window of its own (made when it is first needed). With that presence each piece also
/// follows its own <see cref="HudWhen"/> (always, in a trial, outside one, a while after a change, never: <see cref="HudMoment"/>); a piece that
/// goes while others stay fades out. The panel shows only while the island could (the same presence and area; each window is placed with its own DPI) and there are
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
    OverlayWindow? goalWindow;
    GoalPanel? goalPanel;
    IHotkeys? hotkeys;
    // The key manager for the island window's handle and the press handler: a HotkeyManager (RegisterHotKey) unless the harness gives a fake.
    readonly Func<IntPtr, Action<int>, IHotkeys> keysOn;
    IslandPresence? presence;
    readonly RedrawGate redraw;
    bool enabled;
    bool disposed;
    // Everything Düzen sets, its info row as the info key left it.
    HudSetup hud;
    // When each piece last said something else.
    readonly HudMoment islandMoment = new(), panelMoment = new(), levelMoment = new(), goalMoment = new();
    // What the panel draws now: it is drawn again only when its modifiers (their labels follow the language), the labels' direction,
    // its anchors, its shape, its names or the area it fits in (DIPs) change, never on a tick that changed none of them.
    (IReadOnlyList<IslandModifier> Modifiers, HudAnchor Horizontal, HudAnchor Vertical, bool RightToLeft, PanelShape Shape, bool Names, System.Windows.Size Room)? panelDrawn;
    // The same for the level panel and the goal counter on its own (their texts follow the language).
    (LevelView View, LevelDesign Design, int Size, LevelParts Parts, HudSide Goal, System.Windows.Size Room)? levelDrawn;
    (LevelGoal Goal, LevelDesign Design, int Size, System.Windows.Size Room)? goalDrawn;
    // The newest tick, kept for an immediate redraw between two ticks (the hide key, a pick).
    (TrialState State, NetworkInfo Network, LastTrial? Last, DateTime Now, bool ShowsStart, GameScene Scene)? tick;
    // The bound chords (Ayarlar > Kısayollar); the presence holds them.
    KeyBindings keys = KeyBindings.Default;
    // A chord is being captured on Ayarlar > Kısayollar: the presence holds no key meanwhile (also one made while it lasts).
    bool keysPaused;

    public IslandHost(Func<bool> gateOpen, bool preview, Func<ScreenRect> windowMonitorPx,
        HudSetup? hud = null, Func<bool, string?>? saveInfo = null, Func<IntPtr, Action<int>, IHotkeys>? keysOn = null)
    {
        this.keysOn = keysOn ?? ((hwnd, pressed) => new HotkeyManager(hwnd, pressed));
        this.hud = (hud ?? HudSetup.Default).Valid();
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
    /// The setting: on creates the windows (and builds the key manager on the island's handle), off releases every key first and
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
            pill = new IslandPill();
            window = new OverlayWindow(pill);
            hotkeys = keysOn(window.EnsureHwnd(), OnKey);
            modifierPanel = new ModifierPanel();
            panelWindow = new OverlayWindow(modifierPanel);
            // Made click-through now, like the island's: a window that cannot be is refused here, not at its first show.
            panelWindow.EnsureHwnd();
            levelPanel = new LevelPanel();
            levelWindow = new OverlayWindow(levelPanel);
            levelWindow.EnsureHwnd();
            Dress();
            presence = new IslandPresence(hotkeys, preview, hud.Island.Info, on =>
            {
                hud = hud with { Island = hud.Island with { Info = on } };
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

    /// <summary>Everything Düzen sets, whole: the pieces show, hide, move and are drawn as it has them at once, not on the next tick.</summary>
    public void Use(HudSetup setup)
    {
        hud = setup.Valid();
        if (presence is not null) presence.Info = hud.Island.Info;
        Dress();
        redraw.Draw();
    }

    // What the windows and their content take without a draw: the looks, the places and the opacities.
    void Dress()
    {
        if (window is null || pill is null || panelWindow is null || modifierPanel is null || levelWindow is null || levelPanel is null) return;
        pill.Design = hud.Island.Design;
        pill.MapSide = hud.Island.MapSide;
        (window.Place, pill.Opacity) = (hud.Island.Place, hud.Island.Opacity / 100.0);
        (panelWindow.Place, modifierPanel.Opacity) = (hud.Panel.Place, hud.Panel.Opacity / 100.0);
        (levelWindow.Place, levelPanel.Opacity) = (hud.Level.Place, hud.Level.Opacity / 100.0);
        if (goalWindow is not null && goalPanel is not null) (goalWindow.Place, goalPanel.Opacity) = (hud.Goal.Place, hud.Goal.Opacity / 100.0);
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

    public void ApplyLanguage()
    {
        pill?.ApplyLanguage();
        levelDrawn = null;
        goalDrawn = null;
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
            goalWindow?.HideOverlay();
            return;
        }

        var (className, bounds) = GameWindowProbe.Foreground();
        var (gameInFront, _, shown) = presence.Update(className, t.Scene, t.State, t.Last, t.Now);

        // A hidden island builds no model.
        var model = shown ? IslandView.For(new IslandInput(t.State, t.Network, t.Last, t.Now) { ShowsStart = t.ShowsStart, Info = presence.Info, LevelUp = LevelUp }) : null;
        var says = model;
        var inTrial = t.State.Active;
        // What the island says changes every second with its clock: that alone is no change.
        var islandShows = model is not null && (islandMoment.Shows(hud.Island.When, inTrial, says! with { Time = null }, t.Now) || Asked(model.Kind));
        presence.Drawn = islandShows ? model!.Kind : null;
        // The panel follows the island's presence (game in front, scene open, not hidden with the hide key), never its model or the info key.
        // OverlayVisibility.PanelShows is the one decision: the list is built first, then the rule says whether it shows.
        var modifiers = ModifierPanelView.For(t.State, t.Last);
        var panelShows = shown && OverlayVisibility.PanelShows(shown, panelMoment.Shows(hud.Panel.When, inTrial, ModifierPanelView.Says(t.State, t.Last), t.Now), modifiers.Count);
        var standing = shown && Progress is { } progress ? LevelView.For(progress, t.State, t.Last, LevelUp, true) : null;
        var levelShows = standing is not null
            && OverlayVisibility.LevelShows(shown, levelMoment.Shows(hud.Level.When, inTrial, (standing.Prestige, standing.Level, standing.Xp), t.Now), true);
        // On a side of the level panel the counter is a part of it, else a piece of its own that does not need the panel.
        var goal = standing?.Goal is { } left && goalMoment.Shows(hud.Goal.When, inTrial, left, t.Now) ? left : null;
        var goalShows = goal is not null && hud.Goal.IsFree;
        Hide(window, !islandShows);
        Hide(panelWindow, !panelShows);
        Hide(levelWindow, !levelShows);
        Hide(goalWindow, !goalShows);
        if (!islandShows && !panelShows && !levelShows && !goalShows) return;

        // The windows share the game's area (device pixels); each is placed with its own DPI: a window keeps the DPI of the monitor it
        // was last on (the panel's, hidden since its creation, may still be on another), and its Left/Top DIPs are turned into pixels with it.
        var area = AreaOf(gameInFront ? bounds : null);
        var scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
        LastAreaDip = (area.Width / scale, area.Height / scale);
        if (islandShows)
        {
            var factor = hud.Island.Factor;
            var cap = IslandFit.Cap(area.Width / scale, factor);
            // SetSize redraws the pill once for both, so it is called only when one of them moved.
            if (pill.Scale != factor || pill.Cap != cap) pill.SetSize(factor, cap);
            // A hidden pill snaps to the new state: it must not morph from whatever it last drew before it was hidden.
            pill.Show(hud.Island.Cut(model!), Motion.Animates && window.IsVisible);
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
            DrawLevel(levelPanel, standing! with { Goal = hud.Goal.IsFree ? null : goal }, new System.Windows.Size(area.Width / dpi, area.Height / dpi), levelWindow.IsVisible);
            levelWindow.ShowIn(area, dpi);
        }
        if (goalShows && GoalWindow() is { } own)
        {
            var dpi = VisualTreeHelper.GetDpi(own).DpiScaleX;
            DrawGoal(goalPanel!, goal!, new System.Windows.Size(area.Width / dpi, area.Height / dpi), own.IsVisible);
            own.ShowIn(area, dpi);
        }

        // Every piece goes at once with the game; one that goes by itself fades.
        void Hide(OverlayWindow? piece, bool hide)
        {
            if (!hide) return;
            if (shown) piece?.FadeOut();
            else piece?.HideOverlay();
        }
    }

    // What the player just asked for shows whatever Düzen says: the entry fields, and that the code was kept.
    static bool Asked(IslandKind kind) => false;

    // The goal counter's own window; null when it could not be made click-through (the counter then stays away).
    OverlayWindow? GoalWindow()
    {
        if (goalWindow is not null || goalPanel is not null) return goalWindow;
        goalPanel = new GoalPanel();
        var made = new OverlayWindow(goalPanel);
        try
        {
            made.EnsureHwnd();
        }
        catch (InvalidOperationException)
        {
            made.Close();
            return null;
        }
        goalWindow = made;
        Dress();
        return made;
    }

    // Drawn only on a change; a counter on screen that changed comes in.
    void DrawGoal(GoalPanel panel, LevelGoal goal, System.Windows.Size room, bool visible)
    {
        var next = (goal, hud.Level.Design, hud.Goal.Size, room);
        if (goalDrawn == next) return;
        var grow = visible && Motion.Animates && goalDrawn is { } before && before.Goal != goal;
        panel.Show(goal, hud.Level.Design, hud.Goal.Factor, room, grow);
        goalDrawn = next;
    }

    // Drawn only on a change; the yellow part grows when a gain comes in while the panel is on screen, not on a pick or a new area.
    void DrawLevel(LevelPanel panel, LevelView view, System.Windows.Size room, bool visible)
    {
        var next = (view, hud.Level.Design, hud.Level.Size, hud.Level.Parts, hud.Goal.Side, room);
        if (levelDrawn == next) return;
        var grow = visible && Motion.Animates && levelDrawn is { } before && (before.View.Level, before.View.Xp) != (view.Level, view.Xp);
        panel.Show(view, hud.Level.Design, hud.Level.Factor, room, grow, hud.Level.Parts, hud.Goal.Side);
        levelDrawn = next;
    }

    // The panel's lines hang from its anchors (a bottom panel stacks its rows in reverse, a right one its columns) in its shape, drawn
    // smaller when it would not fit <room>; drawn only on a change. A switch between two languages that name every modifier alike (an
    // English fallback) still redraws when the names' direction changes.
    void DrawPanel(ModifierPanel panel, IReadOnlyList<IslandModifier> modifiers, System.Windows.Size room)
    {
        var (horizontal, vertical, shape, names) = (hud.Panel.Place.Horizontal, hud.Panel.Place.Vertical, hud.Panel.Shape, hud.Panel.Names);
        var rightToLeft = Strings.Current.RightToLeft;
        if (panelDrawn is { } drawn && drawn.Horizontal == horizontal && drawn.Vertical == vertical && drawn.RightToLeft == rightToLeft
            && drawn.Shape == shape && drawn.Names == names && drawn.Room == room && drawn.Modifiers.SequenceEqual(modifiers)) return;
        panel.Show(modifiers, horizontal, vertical, shape, room, names);
        panelDrawn = (modifiers, horizontal, vertical, rightToLeft, shape, names, room);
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
        goalWindow?.HideOverlay();
        goalWindow?.Close();
        goalWindow = null;
        goalPanel = null;
        goalDrawn = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        enabled = false;
        Close();
        disposed = true;
    }
}
