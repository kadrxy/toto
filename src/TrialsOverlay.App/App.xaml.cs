using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

public partial class App : Application
{
    DispatcherTimer? _timer;
    Mutex? _mutex;
    // The window (null until StartWindow builds it, right after the shell): the settings picks reach it here.
    MainWindow? _window;
    // The floating island beside the window (null until StartWindow builds it).
    IslandHost? _island;
    // Ayarlar > Kısayollar's probe (null until the first capture): see KeyProbe.
    HotkeyManager? _probe;
    // The online gate (spec "App behaviour"); null only in --preview, which stays offline and ungated.
    OnlineAccess? _online;
    // Binds a new shell to the window's store and drafts (StartWindow sets it): a theme switch binds the shell it builds with it.
    Action<ShellView>? _bindData;
    // A theme pick waits for the click to end before the shell is replaced; more picks before that make one switch to the last one.
    bool _themeSwitchQueued;
    string? _themeError;
    bool _exiting;
    // Background mode: the tray icon while the switch is on, the show request a later second start sends, and the two closes that end the
    // app whatever the switch says (Windows signing out, Çık in the tray).
    TrayIcon? _tray;
    ShowSignal? _showSignal;
    bool _sessionEnding, _quitting;
    // Şimdi yeniden başlat started the new version: the mutex is not released but abandoned when this process ends, so
    // the new instance (waiting with --after-update) starts only once nothing of this one holds a file.
    bool _handOver;
    AppSettings _settings = AppSettings.Default;

    /// <summary>The app's own version (the assembly version the release build stamps).</summary>
    internal static AppVersion OwnVersion { get; } = AppVersion.From(typeof(App).Assembly.GetName().Version);

    /// <summary>Whether this build updates itself: a stamped release, never the unstamped 1.0.0 of a dev build
    /// (<see cref="OnlineFlow.SelfUpdates"/>).</summary>
    internal static bool SelfUpdates { get; } = OnlineFlow.SelfUpdates(OwnVersion);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // No dialog on purpose: a message box mid-trial would take focus from the game.
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            Cleanup();
            Shutdown(1);
        };
        var preview = e.Args.Contains("--preview");
        _mutex = new Mutex(true, @"Local\TrialsOverlay", out bool createdNew);
        // Started by Şimdi yeniden başlat: the instance that started this one is still closing.
        if (!createdNew && e.Args.Contains("--after-update")) createdNew = WaitForMutex(_mutex);
        if (!createdNew)
        {
            // A plain second start brings the running window up; a start by Windows at sign-in, a restart and --preview only exit.
            if (!preview && !e.Args.Contains("--after-update") && !e.Args.Contains(StartupCommand.Argument)) ShowSignal.Send();
            _mutex.Dispose();
            _mutex = null;
            Shutdown();
            return;
        }
        // A second start's show request; null when the event cannot be had (the app runs on without it and a second start only exits).
        _showSignal = ShowSignal.TryCreate();
        // A staged update of this very version: its remaining files (server.txt, assets) move into the app folder before
        // fonts, art or strings load. Never in --preview or in a dev build.
        if (!preview && SelfUpdates) DataFolder.FinishUpdate(OwnVersion);
        // The language first, in every mode (read only; only the window saves picks), so a start failure is already in it.
        // No saved choice: the Windows UI language, else English.
        _settings = DataFolder.LoadSettings();
        UiLanguage.Use(Language);
        // Before the first window, the overlays' included.
        DrawInSoftware();

        try
        {
            // The gate is decided from the disk first (server.txt, the session and its 3-day grace); the server's answer follows.
            _online = preview ? null : new OnlineAccess();
            StartWindow(preview, e.Args.Contains(StartupCommand.Argument));
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    /// <summary>The whole process draws in software, the overlays included: the graphics driver alone costs more memory than the
    /// app may take (spec 2026-12-23 ui redesign, section 12).</summary>
    public static void DrawInSoftware() => RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

    // Waits in short steps (250 ms, 10 s in all) for the closing instance to release the mutex. True once this instance
    // owns it; an instance that ended without releasing it also leaves it to this one.
    static bool WaitForMutex(Mutex mutex)
    {
        for (var i = 0; i < 40; i++)
        {
            try
            {
                if (mutex.WaitOne(TimeSpan.FromMilliseconds(250))) return true;
            }
            catch (AbandonedMutexException)
            {
                return true;
            }
        }
        return false;
    }

    // A start that failed: a message, then exit.
    void Fail(Exception ex)
    {
        Cleanup();
        System.Windows.MessageBox.Show(WindowText.StartFailed(ex.Message), WindowText.WindowTitle, MessageBoxButton.OK, MessageBoxImage.Error,
            MessageBoxResult.OK, UiLanguage.BoxOptions);
        Shutdown(1);
    }

    // The window, with the floating island beside it while the setting is on, and the tray icon while background mode is on. A start by
    // Windows at sign-in (tray: the --tray argument) with background mode on leaves the window hidden behind the icon, unless the access
    // gate starts closed: the window shows on its access view (the sign-in, offline or no-server text; --preview has no gate).
    void StartWindow(bool preview, bool tray)
    {
        // The fixed faces for what lives outside the shell (tooltips, popups); the shell gets the theme and its fonts from ShellSetup.Build.
        Art.Apply(Resources);
        var shell = ShellSetup.Build(_settings, Language, Picks(preview));
        // The saved cursor choice goes in at construction, so the game cursor is built only when it is the one shown.
        var window = _window = new MainWindow(shell, _settings.Cursor == CursorChoice.Game, _settings.Scale);
        // A close hides the window while background mode is on, unless Windows signs out, Çık in the tray asked for it or the app is
        // already ending. Only a visible window (minimized counts) is hidden: the user cannot close a hidden one, so a close that reaches
        // it comes from Application.Shutdown (which closes every window until none is left and would ask forever), taskkill or the
        // Restart Manager, and it must close.
        window.CloseIntercept = () =>
        {
            if (!window.IsVisible || CloseAction.For(_settings.Background, _sessionEnding, _quitting || _exiting) != CloseOutcome.Hide) return false;
            // Minimized first: a hidden window keeps its drawing buffer (14 MB at 2560 x 1440), a minimized one lets it go. ShowMain restores it.
            window.WindowState = WindowState.Minimized;
            window.Hide();
            _tray?.NoteHidden();
            return true;
        };
        window.Closed += (_, _) =>
        {
            Cleanup();
            Shutdown();
        };
        SessionEnding += (_, _) =>
        {
            // Windows signs out: the close that follows exits whatever the switch says.
            _sessionEnding = true;
            Cleanup();
        };
        // Ctrl with plus, minus or 0 (or with the wheel) steps the interface size and moves the Genel row's selection; maximized under
        // Otomatik a step goes by what the chrome and the page are drawn at.
        window.ScaleShortcutPressed += shortcut =>
        {
            if (UiScales.Next(_settings.Scale, window.WorkHeightDip, shortcut, window.MaximizedScales) is not { } next) return;
            window.UseScale(next);
            _settings = _settings with { Scale = next };
            window.Shell.Settings.ShowScale(next, SaveAndClear(preview));
        };

        // The saved codes and the drafts: in memory in --preview (nothing is ever written), else the data folder's.
        AnswerStore store;
        DraftStore drafts;
        string? brokenName = null;
        if (preview)
        {
            store = PreviewData.CreateStore();
            // Sample community codes with their metadata, the contributors (release 1.3.0): the source lines,
            // the badges, the vote rows and the İstatistik card show them.
            store.SetCommunity(PreviewData.Community());
            // Drafts in memory only: they start empty and are never written.
            drafts = PreviewData.CreateDrafts();
        }
        else
        {
            (var table, brokenName) = DataFolder.Load();
            store = new AnswerStore(table, DataFolder.Save);
            // The drafts load next to the answers; a failed draft write is ignored (they stay in memory for the session).
            drafts = new DraftStore(DataFolder.LoadDrafts(), DataFolder.SaveDrafts);
        }

        // The garbage of the start, of the opened pages and of a window that was left is given back, never during a trial (set below, with
        // the trials' source).
        Func<bool> inTrial = () => false;
        var collector = new IdleCollector(window, () => inTrial());

        // A shell's data: Canlı durum, İstatistik and Veriler on the store and the drafts, and the vote row: ungated and offline in
        // --preview (a vote only changes the store), else shown while the gate is open and the session is a contributor, a press going
        // to the server through the gate.
        void BindData(ShellView target)
        {
            target.Live.Bind(store, drafts);
            if (preview) target.Live.UseVotes(() => true, (trial, seed, _, pressed) => store.ApplyVote(trial, seed, pressed));
            else if (_online is { } votes) target.Live.UseVotes(() => votes.ShowsVotes, votes.Vote);
            target.Stats.Bind(store);
            target.Settings.Bind(store, brokenName, !preview && DataFolder.IsLocked, window, drafts);
            collector.Follow(target);
        }
        BindData(window.Shell);
        _bindData = BindData;

        // The island and the modifier panel run beside the window while the setting is on: only with the access gate open (--preview
        // has none), on the game's monitor (--preview without the game: the window's), each where the settings place it.
        IslandHost MakeIsland() => new(window.Shell.Live, store, () => _online is null || _online.IsOpen, preview, () =>
        {
            var bounds = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle).Bounds;
            return new ScreenRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        }, _settings.IslandInfo, on =>
        {
            // the info key toggled the info row: one settings object, saved like every other pick.
            _settings = _settings with { IslandInfo = on };
            return SaveAndClear(preview);
        }, _settings.IslandDesign, _settings.IslandAt, _settings.PanelAt, _settings.Panel,
            _settings.IslandSize, PanelShape.Of(_settings),
            rivals: _settings.Rivals, rivalPlace: _settings.RivalAt, rivalSize: _settings.RivalSize);

        if (preview)
        {
            var started = DateTime.Now - TimeSpan.FromSeconds(192);
            // The cycle stands still for a minute after a key or a click in the window (the handlers never mark the event
            // handled), so a half-typed code or an open REF field is not reset by the next sample trial.
            var clock = new PreviewClock(DateTime.Now);
            inTrial = () => PreviewData.At(started, clock.Elapsed(DateTime.Now)).Active;
            window.PreviewKeyDown += (_, _) => clock.Hold(DateTime.Now);
            window.PreviewMouseDown += (_, _) => clock.Hold(DateTime.Now);
            // The last trial has no seed, so its view shows the seedless notepad, its save and the optional REF.
            var last = PreviewData.Last(null);
            // A made-up match of that trial, under its strip in the Modern lobby.
            window.Shell.Live.ShowSummary(PreviewData.Summary());
            _island = MakeIsland();
            _island.SetKeys(_settings.BoundKeys);
            _island.SetEnabled(_settings.Island);
            // A quick-entry hotkey holds the sample cycle like a key in the window, so the cycle cannot close the entry being tested.
            _island.KeyPressed += () => clock.Hold(DateTime.Now);
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += (_, _) =>
            {
                var now = DateTime.Now;
                var state = PreviewData.At(started, clock.Elapsed(now));
                window.Shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, now, last);
                _island.Tick(state, PreviewData.Network, last, now, GameScene.Lobby, state.Active ? PreviewData.Match() : MatchRoster.Empty);
            };
            _timer.Start();
        }
        else
        {
            // İstatistik follows the store itself while it is the shown page (StatsView.Bind); the other pages read the store when they draw.
            // The gate locks the window (or opens it), loads the cached community codes and starts the session checks.
            if (_online is { } online)
            {
                online.Attach(window.Shell, store);
                window.Shell.Update.RestartRequested += RestartNow;
                online.Start();
            }
            // The log is read while the window is locked too; the locked window shows none of it.
            var monitor = new TrialMonitor(new LogTailer(LogPaths.Default()));
            inTrial = () => monitor.State.Active;
            // The session check sends the local player's profile id (spec D); it stays in memory.
            _online?.UseProfile(() => monitor.LocalPlayer?.ProfileId);
            // Start with Windows on: the Run value is written again, so a moved exe starts from where it is now (an error waits for the
            // next start). With the switch off a start never touches it.
            if (_settings.StartWithWindows && Environment.ProcessPath is { } exe) StartupEntry.Apply(true, exe);
            _island = MakeIsland();
            _island.SetKeys(_settings.BoundKeys);
            _island.SetEnabled(_settings.Island);
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += (_, _) => WindowTick(monitor, window.Shell.Live);
            _timer.Start();
        }
        // A second start's show request, taken on the tick (no thread waits on the event).
        _timer!.Tick += (_, _) =>
        {
            if (_showSignal?.Taken() == true) ShowMain();
        };
        if (_settings.Background) ShowTray();
        if (!(tray && _settings.Background && _online is not { IsOpen: false })) window.Show();
        collector.Started();
    }

    // The window back from the background (the tray's Aç, a click on the icon, a second start): shown, and restored when it was minimized.
    void ShowMain()
    {
        if (_window is not { } window) return;
        window.Show();
        if (window.WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(window);
    }

    // Çık in the tray: the close that follows ends the app whatever the switch says. It runs after the menu's click returned, so the app
    // may already be ending (Çık clicked twice, or as Windows signs out): Cleanup has run and the window is closing or closed.
    void Quit()
    {
        if (_exiting) return;
        _quitting = true;
        _window?.Close();
    }

    // Background mode on (the switch, or saved on at start): the tray icon, built once.
    void ShowTray()
    {
        _tray ??= new TrayIcon(ShowMain, Quit, () => _online?.StagedUpdate is not null, RestartNow);
        _tray.Show();
    }

    // Background mode off: the icon goes and nothing of it stays.
    void DropTray()
    {
        _tray?.Dispose();
        _tray = null;
    }

    // The language the shell shows: the saved choice, else the Windows UI language (English when there is no such locale).
    string Language => _settings.Language ?? Locales.ForUiCulture(CultureInfo.CurrentUICulture.Name);

    // Ayarlar > Tasarım > Tema, after the click: the window shows a new shell built in the theme (the process never restarts). It is
    // bound to the same store and drafts, takes over the lock, the extra item and the bars (ShellSetup.Rebuild), and the online part,
    // the island and quick entry follow it; a failed save shows on its theme row. Two picks before this runs (Modern, then back to
    // Outlast) end on the theme already shown: nothing is rebuilt then, so typed text and an open Düzelt stay. A switch that fails
    // leaves the old shell in place (ShellSetup.TryRebuild puts its theme back in the resources and its card picked), the settings
    // go back to the theme on screen and are saved so, and the reason shows on the theme row (a failed save of that shows instead).
    // After a rebuild that worked, the window, the online part and the island take the new shell each on its own (Steps.RunEach): a
    // throw in one skips none of the others and never reaches the dispatcher's handler, and its reason shows on the theme row of
    // the shell the window shows.
    void SwitchTheme(bool preview)
    {
        _themeSwitchQueued = false;
        if (_exiting || _window is not { } window || _bindData is not { } bindData) return;
        if (_settings.Theme == AppThemes.Active)
        {
            window.Shell.Settings.Design.ShowThemeError(_themeError);
            return;
        }
        var next = ShellSetup.TryRebuild(window.Shell, _settings, Language, Picks(preview), bindData, out var failure);
        if (next is null)
        {
            _settings = _settings with { Theme = AppThemes.Active };
            _themeError = SaveSettings(preview) ?? failure;
            window.Shell.Settings.Design.ShowThemeError(_themeError);
            return;
        }
        var failed = Steps.RunEach(() => window.UseShell(next), () => _online?.UseShell(next), () => _island?.UseLive(next.Live));
        if (!preview) next.Update.RestartRequested += RestartNow;
        window.Shell.Settings.Design.ShowThemeError(failed ?? _themeError);
    }

    // The settings to disk; --preview never writes. The save error or null.
    string? SaveSettings(bool preview) => preview ? null : DataFolder.SaveSettings(_settings);

    // A save outside the settings rows (a scale shortcut, the info key): one that works also persisted any field whose own save had
    // failed, so no error line may stay up after it (ShellSetup does this for the rows' picks).
    string? SaveAndClear(bool preview)
    {
        var error = SaveSettings(preview);
        if (error is null) _window?.Shell.Settings.ClearSaveErrors();
        return error;
    }

    // The app's side of each settings pick (the shell's own part runs first, ShellSetup.Build): the window, the island and the panel take
    // it, the one settings object keeps it (`with` keeps the fields a pick does not change) and it is saved (--preview writes nothing).
    // The shell is built before the window, so the picks reach the window through _window.
    ShellPicks Picks(bool preview) => new(
        Design: design =>
        {
            _settings = _settings with { Design = design };
            return SaveSettings(preview);
        },
        IslandDesign: design =>
        {
            // The overlay's pill redraws at once, as the Düzen tab's island did.
            _island?.SetDesign(design);
            return Keep(IslandDesignPick.Apply(_settings, design, preview, DataFolder.SaveSettings));
        },
        Language: id =>
        {
            _island?.ApplyLanguage();
            _tray?.Refresh();
            _settings = _settings with { Language = id };
            return SaveSettings(preview);
        },
        Cursor: cursor =>
        {
            _window?.SetGameCursor(cursor == CursorChoice.Game);
            _settings = _settings with { Cursor = cursor };
            return SaveSettings(preview);
        },
        Island: on =>
        {
            _island?.SetEnabled(on);
            _settings = _settings with { Island = on };
            return SaveSettings(preview);
        },
        LayoutArea: LayoutArea,
        // Ayarlar > Düzen: a drop, an arrow key or Varsayılana dön moves both overlay windows at once and saves both places; the switch
        // shows or hides the panel.
        Places: (island, panel) =>
        {
            _island?.SetPlaces(island, panel);
            return Keep(LayoutPick.Places(_settings, island, panel, preview, DataFolder.SaveSettings));
        },
        Panel: on =>
        {
            _island?.SetPanel(on);
            return Keep(LayoutPick.Panel(_settings, on, preview, DataFolder.SaveSettings));
        },
        // Ayarlar > Tasarım > Tema: kept and saved now; the shell is replaced once the click is done (SwitchTheme), and a failed save
        // shows on the new shell's theme row, so the old shell shows no error.
        Theme: theme =>
        {
            _settings = _settings with { Theme = theme };
            _themeError = SaveSettings(preview);
            if (!_themeSwitchQueued && _window is { } window)
            {
                _themeSwitchQueued = true;
                window.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() => SwitchTheme(preview)));
            }
            return null;
        },
        // Ayarlar > Genel > Arayüz boyutu: the window takes the new size at once.
        Scale: scale =>
        {
            _window?.UseScale(scale);
            _settings = _settings with { Scale = scale };
            return SaveSettings(preview);
        },
        Font: font =>
        {
            _settings = _settings with { Font = font };
            return SaveSettings(preview);
        },
        // The rival panel: its switch, place and size.
        Rivals: on =>
        {
            _island?.SetRivals(on);
            return Keep(LayoutPick.Rivals(_settings, on, preview, DataFolder.SaveSettings));
        },
        RivalPlace: place =>
        {
            _island?.SetRivalPlace(place);
            return Keep(LayoutPick.RivalPlace(_settings, place, preview, DataFolder.SaveSettings));
        },
        RivalSize: size =>
        {
            _island?.SetRivalSize(size);
            return Keep(LayoutPick.RivalSize(_settings, size, preview, DataFolder.SaveSettings));
        },
        // The island's size, the panel's size, per row and direction: the overlay draws them at once.
        IslandSize: size =>
        {
            _island?.SetIslandSize(size);
            return Keep(LayoutPick.IslandSize(_settings, size, preview, DataFolder.SaveSettings));
        },
        PanelShape: shape =>
        {
            _island?.SetPanelShape(shape);
            return Keep(LayoutPick.Shape(_settings, shape, preview, DataFolder.SaveSettings));
        },
        // Ayarlar > Kısayollar: the island holds the new chords (when the capture's pause ends), the settings keep and save them.
        Keys: keys =>
        {
            _island?.SetKeys(keys);
            return Keep(KeysPick.Apply(_settings, keys, preview, DataFolder.SaveSettings));
        },
        KeyProbe: KeyProbe,
        PauseKeys: on => _island?.PauseKeys(on),
        // Ayarlar > Genel > Kapatınca arka planda çalışsın: kept and saved; the tray icon shows while it is on and goes when it is off.
        Background: on =>
        {
            var (next, error) = SwitchPick.Background(_settings, on, preview, DataFolder.SaveSettings);
            _settings = next;
            if (on) ShowTray();
            else DropTray();
            return error;
        },
        // Ayarlar > Genel > Windows açılınca başlasın: kept and saved, then the Run value written or removed, only after a save that worked
        // and never in --preview (SwitchPick.Startup); the save error shows first, else the Run value's. A failed Run write keeps the saved
        // setting; the next start retries it.
        Startup: on =>
        {
            var (next, error) = SwitchPick.Startup(_settings, on, preview, DataFolder.SaveSettings, value => Environment.ProcessPath is { } exe ? StartupEntry.Apply(value, exe) : null);
            _settings = next;
            return error;
        },
        // Ayarlar > Tasarım > Ambiyans ışığı: the shell has shown or taken away its light; kept and saved.
        Ambient: on =>
        {
            _settings = _settings with { Ambient = on };
            return SaveSettings(preview);
        });

    // The probe a captured chord is tried on: a manager on the main window's handle that only registers a chord and lets it go at once,
    // made at the first capture (the island's own manager exists only while the island is on) and disposed in Cleanup.
    IHotkeys KeyProbe() => _probe ??= new HotkeyManager(
        new WindowInteropHelper(_window ?? throw new InvalidOperationException("A chord is captured only in the window.")).EnsureHandle(), _ => { });

    // A pick's new settings kept; its save error passed on.
    string? Keep((AppSettings Settings, string? Error) picked)
    {
        _settings = picked.Settings;
        return picked.Error;
    }

    // The game area in DIPs whose aspect the Düzen miniature takes: the one the overlay last used, else the window's monitor's. Before the
    // window exists (the shell is built first) there is none: the page draws a 16:9 screen until it shows, when it reads the area again.
    (double Width, double Height) LayoutArea()
    {
        if (_island?.LastAreaDip is { } seen) return seen;
        if (_window is not { } window) return (0, 0);
        var bounds = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle).Bounds;
        var dpi = VisualTreeHelper.GetDpi(window);
        return (bounds.Width / dpi.DpiScaleX, bounds.Height / dpi.DpiScaleY);
    }

    void WindowTick(TrialMonitor monitor, LiveView live)
    {
        try
        {
            monitor.Poll();
            var now = DateTime.Now;
            live.Render(LiveScreen.For(monitor.LogFound, monitor.CaughtUp, monitor.Scene, monitor.State), monitor.State, monitor.Network,
                now, monitor.LastTrial);
            live.ShowSummary(monitor.Summary);
            _island?.Tick(monitor.State, monitor.Network, monitor.LastTrial, now, monitor.Scene.ForIsland(monitor.LogFound, monitor.CaughtUp), monitor.Roster);
        }
        catch (IOException)
        {
            // A transient read error must not kill the app; the next tick retries.
        }
        finally
        {
            // The start's session check (first tick) and a profile id the log names for the first time (or a new one) go
            // to the server now (spec D), even when this read failed.
            _online?.NoteProfile();
        }
    }

    // Şimdi yeniden başlat: the staged exe goes in place, the new version starts (with --after-update it waits for this
    // one) and this one closes, handing the mutex over by ending (see _handOver). A failed apply leaves the İndir bar; a
    // failed start keeps this version running (the new exe is in place and runs at the next start).
    void RestartNow()
    {
        if (!SelfUpdates || _online is not { } online || !online.ApplyForRestart() || !Relauncher.Start()) return;
        _handOver = true;
        Cleanup();
        Shutdown();
    }

    // Idempotent: runs from the window closing, from a Windows logoff and from OnExit.
    void Cleanup()
    {
        if (_exiting) return;
        _exiting = true;
        _timer?.Stop();
        // The island first: its keys go back before anything else closes; then the tray icon (nothing stays in the notification area) and
        // the Kısayollar probe's hook.
        _island?.Dispose();
        _tray?.Dispose();
        _tray = null;
        _probe?.Dispose();
        // A staged newer release goes in place on the way out (never in --preview, which has no OnlineAccess); the next
        // start runs it and moves its other files in (DataFolder.FinishUpdate).
        var staged = _online?.StagedUpdate;
        // Stops the session checks, any sign-in poll and any update download.
        _online?.Dispose();
        if (SelfUpdates && staged is { } version && version > OwnVersion) DataFolder.ApplyStagedExe(version);
        // The show request before the mutex: the next instance makes its own.
        _showSignal?.Dispose();
        _showSignal = null;
        // On the restart path the mutex stays owned and its handle stays open (the field keeps it alive): closing the
        // only handle would delete the named mutex and let the new instance start at once. The handle closes when this
        // process ends, which abandons the mutex; the waiting instance takes that as owned (WaitForMutex).
        if (_mutex != null && !_handOver)
        {
            _mutex.ReleaseMutex();
            _mutex.Dispose();
            _mutex = null;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Cleanup();
        base.OnExit(e);
    }
}
