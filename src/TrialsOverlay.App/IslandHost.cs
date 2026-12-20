using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Runs the floating island beside the main window: creates the click-through <see cref="OverlayWindow"/> while the setting is on,
/// feeds it <see cref="IslandView.For"/> from the tick's facts and the window's read-only <see cref="CodeSnapshot"/>, places it on
/// the game's monitor, and shows it only while the game is in front (<c>--preview</c>: also without the game). It never takes
/// focus. The game is in front only while a game window is and the log's scene is not closed (<see cref="IslandPresence"/> asks
/// <see cref="OverlayVisibility.ShouldShow"/>); Ctrl+Shift+H, F2 (the info row) and quick entry's F1 are held only then, a press that arrives after the game
/// left the front is dropped, and every key is released when the island hides, the setting turns off, the gate closes or the app ends.
/// </summary>
internal sealed class IslandHost : IDisposable
{
    readonly LiveView live;
    readonly AnswerStore store;
    readonly Func<bool> gateOpen;
    readonly bool preview;
    readonly Func<ScreenRect> windowMonitorPx;
    readonly Func<bool, string?> saveInfo;
    readonly IslandTimers timers = new();

    OverlayWindow? window;
    HotkeyManager? hotkeys;
    IslandPresence? presence;
    readonly RedrawGate redraw;
    bool enabled;
    bool disposed;
    // The info row's setting (F2); it follows the setting file at start and whatever F2 made of it since.
    bool info;
    // The pill's design (Ayarlar > Tasarım).
    IslandDesign design;
    // The newest tick, kept for an immediate redraw (a snapshot change, a save, the hide key).
    (TrialState State, NetworkInfo Network, LastTrial? Last, DateTime Now, bool ShowsStart, GameScene Scene)? tick;

    public IslandHost(LiveView live, AnswerStore store, Func<bool> gateOpen, bool preview, Func<ScreenRect> windowMonitorPx,
        bool info = false, Func<bool, string?>? saveInfo = null, IslandDesign design = IslandDesign.Classic)
    {
        this.design = design;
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

    /// <summary>The user hid the island with Ctrl+Shift+H.</summary>
    public bool UserHidden => presence?.UserHidden ?? false;

    /// <summary>The setting: on creates the window (and builds the key manager on its handle), off releases every key first and closes it.</summary>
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
            window = new OverlayWindow();
            window.Island.Design = design;
            hotkeys = new HotkeyManager(window.EnsureHwnd(), OnKey);
            var quick = new QuickEntry(hotkeys, live);
            quick.Changed += Redraw;
            presence = new IslandPresence(hotkeys, quick, preview, info, on =>
            {
                info = on;
                return saveInfo(on);
            });
        }
        catch (InvalidOperationException)
        {
            // The window could not be made click-through (OverlayWindow refuses to show then): there is no island.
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
        if (window is not null) window.Island.Design = value;
        redraw.Draw();
    }

    public void ApplyLanguage()
    {
        window?.Island.ApplyLanguage();
        // The model's texts were built in the old language: recompute now, not on the next tick.
        redraw.Draw();
    }

    /// <summary>One tick, after <see cref="LiveView.Render"/> with the same facts.</summary>
    public void Tick(TrialState state, NetworkInfo network, LastTrial? last, DateTime now, GameScene scene)
    {
        // The start card is a pure rule of the state: the whole pre-start phase of a run.
        var showsStart = IslandTimers.ShowsStart(state);
        tick = (state, network, last, now, showsStart, scene);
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
        if (!enabled || window is null || hotkeys is null || presence is null || !gateOpen())
        {
            if (presence is not null) presence.Drawn = null;
            Release();
            window?.HideOverlay();
            return;
        }

        var (className, bounds) = GameWindowProbe.Foreground();
        var (gameInFront, present, shown) = presence.Update(className, t.Scene, t.State, t.Last, t.Now);

        // The presence decided the keys first: quick entry's mode (or the F1 keycap) is part of the model. A mode needs a code on
        // screen, so a null model never hides a mode that should stay. A hidden island builds no model: its fold clock waits.
        var model = IslandModels.Drawn(shown, live, store, timers, presence.Quick, t.State, t.Network, t.Last, t.Now, t.ShowsStart, presence.Info);
        presence.Drawn = model?.Kind;
        if (model is null)
        {
            window.HideOverlay();
            return;
        }

        var area = AreaOf(gameInFront ? bounds : null);
        var scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
        var cap = IslandFit.MaxWidth(area.Width / scale);
        // The setter redraws the pill, so it is set only when the cap moved.
        if (window.Island.Cap != cap) window.Island.Cap = cap;
        // A hidden pill snaps to the new state: it must not morph from whatever it last drew before it was hidden.
        window.Island.Show(model, Motion.Animates && window.IsVisible);
        window.ShowIn(area, scale);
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
        if (hotkeys is null) return;
        foreach (var id in hotkeys.Held.ToList()) hotkeys.Unregister(id);
    }

    void Close()
    {
        Release();
        presence?.Quick.Dispose();
        presence = null;
        hotkeys?.Dispose();
        hotkeys = null;
        window?.HideOverlay();
        window?.Close();
        window = null;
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
