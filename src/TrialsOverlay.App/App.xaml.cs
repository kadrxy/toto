using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

public partial class App : Application
{
    OverlayWindow? _overlay;
    DispatcherTimer? _timer;
    Mutex? _mutex;
    HotkeyManager? _hotkey;
    TrayIcon? _tray;
    // The online gate (spec "App behaviour"); null only in --preview, which stays offline and ungated.
    OnlineAccess? _online;
    bool _exiting;
    // Şimdi yeniden başlat started the new version: the mutex is not released but abandoned when this process ends, so
    // the new instance (waiting with --after-update) starts only once nothing of this one holds a file.
    bool _handOver;
    AppSettings _settings = AppSettings.Default;

    public bool UserHidden { get; set; }

    internal OverlayWindow Overlay => _overlay ?? throw new InvalidOperationException("The overlay is created in OnStartup.");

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
            _mutex.Dispose();
            _mutex = null;
            Shutdown();
            return;
        }
        // A staged update of this very version: its remaining files (server.txt, assets) move into the app folder before
        // fonts, art or strings load. Never in --preview or in a dev build.
        if (!preview && SelfUpdates) DataFolder.FinishUpdate(OwnVersion);
        // The language first, in every mode (read only; only the window saves picks), so a start failure is already in it.
        // No saved choice: the Windows UI language, else English.
        _settings = DataFolder.LoadSettings();
        UiLanguage.Use(_settings.Language ?? Locales.ForUiCulture(CultureInfo.CurrentUICulture.Name));

        try
        {
            // The gate is decided from the disk first (server.txt, the session and its 3-day grace); the server's answer follows.
            _online = preview ? null : new OnlineAccess();
            // --overlay with the gate not open starts the window instead, on the access view.
            if (e.Args.Contains("--overlay") && (_online is null || _online.IsOpen))
            {
                StartOverlay(preview);
            }
            else
            {
                StartWindow(preview);
            }
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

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

    // Overlay mode: the click-through overlay only.
    void StartOverlay(bool preview)
    {
        _overlay = new OverlayWindow();
        var hwnd = Overlay.EnsureHwnd();
        _hotkey = new HotkeyManager(hwnd, () => UserHidden = !UserHidden);
        _tray = new TrayIcon(_hotkey.Registered, () => UserHidden = !UserHidden, ExitApp);
        SessionEnding += (_, _) => Cleanup();

        if (preview)
        {
            StartPreview();
            return;
        }

        var monitor = new TrialMonitor(new LogTailer(LogPaths.Default()));
        // The session check sends the local player's profile id (spec D); it stays in memory.
        _online?.UseProfile(() => monitor.LocalPlayer?.ProfileId);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => Tick(monitor);
        _timer.Start();
        _online?.Start();
    }

    // The gate closed while the overlay ran: the overlay gives way to the window on the access view (the online state
    // carries over). Called only while the game is not in front, so the window never pops up over it.
    void SwitchToWindow()
    {
        _timer?.Stop();
        _timer = null;
        _hotkey?.Dispose();
        _hotkey = null;
        _tray?.Dispose();
        _tray = null;
        _overlay?.Close();
        _overlay = null;
        try
        {
            StartWindow(false);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    // Window mode (the default).
    void StartWindow(bool preview)
    {
        Art.Apply(Resources);
        // The saved cursor choice goes in at construction, so the game cursor is built only when it is the one shown.
        var window = new MainWindow(_settings.Cursor == CursorChoice.Game);
        window.Closed += (_, _) =>
        {
            Cleanup();
            Shutdown();
        };
        SessionEnding += (_, _) => Cleanup();

        // A save that works also persists any field whose own save failed, so no error line may stay up after it.
        string? SaveSettings()
        {
            var error = preview ? null : DataFolder.SaveSettings(_settings);
            if (error is null) window.Shell.Settings.ClearSaveErrors();
            return error;
        }

        // The settings were read at startup; only the normal window saves a pick (--preview never writes).
        window.Shell.Live.SetDesign(_settings.Design);
        window.Shell.Settings.BindDesign(_settings.Design, d =>
        {
            window.Shell.Live.SetDesign(d);
            // One settings object for every pick: saving with `with` keeps the fields this pick does not change.
            _settings = _settings with { Design = d };
            return SaveSettings();
        });
        var language = _settings.Language ?? Locales.ForUiCulture(CultureInfo.CurrentUICulture.Name);
        window.Shell.Settings.BindGeneral(language, _settings.Cursor,
            id =>
            {
                UiLanguage.Use(id);
                window.Shell.ApplyLanguage();
                _settings = _settings with { Language = id };
                return SaveSettings();
            },
            c =>
            {
                window.SetGameCursor(c == CursorChoice.Game);
                _settings = _settings with { Cursor = c };
                return SaveSettings();
            });

        if (preview)
        {
            var store = PreviewData.CreateStore();
            // Sample community codes with their metadata, the contributors and the owner (release 1.3.0): the source lines,
            // the badges, the vote rows, the İstatistik card and the credits page show them.
            store.SetCommunity(PreviewData.Community());
            // Drafts in memory only: they start empty and are never written.
            var drafts = PreviewData.CreateDrafts();
            window.Shell.Live.Bind(store, drafts);
            // Ungated and offline: a vote only changes the store.
            window.Shell.Live.UseVotes(() => true, (trial, seed, _, pressed) => store.ApplyVote(trial, seed, pressed));
            window.Shell.Stats.Bind(store);
            window.Shell.Settings.Bind(store, null, false, window, drafts);
            window.Shell.Credits.Bind(store);
            var started = DateTime.Now - TimeSpan.FromSeconds(192);
            var shown = DateTime.Now;
            // The lobby phase shows a last trial with no saved code, so it can be opened and saved from there.
            var last = PreviewData.Last("296296");
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += (_, _) =>
            {
                var now = DateTime.Now;
                var state = PreviewData.At(started, now - shown);
                window.Shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, now, last);
            };
            _timer.Start();
        }
        else
        {
            var (table, brokenName) = DataFolder.Load();
            var store = new AnswerStore(table, DataFolder.Save);
            // The drafts load next to the answers; a failed draft write is ignored (they stay in memory for the session).
            var drafts = new DraftStore(DataFolder.LoadDrafts(), DataFolder.SaveDrafts);
            window.Shell.Live.Bind(store, drafts);
            window.Shell.Stats.Bind(store);
            window.Shell.Settings.Bind(store, brokenName, DataFolder.IsLocked, window, drafts);
            // Emeği geçenler follows the store's contributors and owner (empty until the cache or a sync brings them).
            window.Shell.Credits.Bind(store);
            // New community codes while İstatistik is shown redraw it; the other pages read the store when they draw.
            store.Changed += () =>
            {
                if (window.Shell.Stats.IsVisible) window.Shell.Stats.Refresh(false);
            };
            // The gate locks the window (or opens it), loads the cached community codes and starts the session checks.
            if (_online is { } online)
            {
                // The vote row shows while the gate is open; a press goes to the server through the gate.
                window.Shell.Live.UseVotes(() => online.IsOpen, online.Vote);
                online.Attach(window.Shell, store);
                window.Shell.Update.RestartRequested += RestartNow;
                online.Start();
            }
            // The log is read while the window is locked too; the locked window shows none of it.
            var monitor = new TrialMonitor(new LogTailer(LogPaths.Default()));
            // The session check sends the local player's profile id (spec D); it stays in memory.
            _online?.UseProfile(() => monitor.LocalPlayer?.ProfileId);
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += (_, _) => WindowTick(monitor, window.Shell.Live);
            _timer.Start();
        }
        window.Show();
    }

    void WindowTick(TrialMonitor monitor, LiveView live)
    {
        try
        {
            monitor.Poll();
            live.Render(LiveScreen.For(monitor.LogFound, monitor.CaughtUp, monitor.Scene, monitor.State), monitor.State, monitor.Network,
                last: monitor.LastTrial);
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

    void StartPreview()
    {
        var state = new TrialState(true, "SMC_MT01", "Easy", "396396", DateTime.Now, null,
            ImmutableList.Create("BurningBarrelSecondaryObjective", "TrappedDoors", "ExitRush"));
        var network = new NetworkInfo("eu-central-1", 56);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) =>
        {
            if (UserHidden)
            {
                Overlay.HideOverlay();
                return;
            }
            Overlay.SetLines(OverlayText.Lines(state, network, DateTime.Now));
            Overlay.ShowAt(16, 12);
        };
        _timer.Start();
    }

    // Deferred so the tray menu finishes its own click before the tray icon is disposed.
    void ExitApp() => Dispatcher.BeginInvoke(() =>
    {
        Cleanup();
        Shutdown();
    });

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

    // Idempotent: runs from the tray's Exit, from a Windows logoff and from OnExit.
    void Cleanup()
    {
        if (_exiting) return;
        _exiting = true;
        _timer?.Stop();
        // A staged newer release goes in place on the way out (never in --preview, which has no OnlineAccess); the next
        // start runs it and moves its other files in (DataFolder.FinishUpdate).
        var staged = _online?.StagedUpdate;
        // Stops the session checks, any sign-in poll and any update download.
        _online?.Dispose();
        if (SelfUpdates && staged is { } version && version > OwnVersion) DataFolder.ApplyStagedExe(version);
        _tray?.Dispose();
        _hotkey?.Dispose();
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

    void Tick(TrialMonitor monitor)
    {
        if (_overlay is null) return;
        try
        {
            try
            {
                monitor.Poll();
            }
            finally
            {
                // The start's session check (first tick) and a new profile id go to the server now, even after a failed read.
                _online?.NoteProfile();
            }
            var (className, bounds) = GameWindowProbe.Foreground();
            // The gate closed while the overlay ran (a lost role, signed out by the server, offline past the grace):
            // nothing is drawn, and once the game is not in front the window takes over on the access view.
            if (_online is { IsOpen: false })
            {
                Overlay.HideOverlay();
                if (bounds is null) SwitchToWindow();
                return;
            }
            var state = monitor.State;
            if (bounds is { } b && OverlayVisibility.ShouldShow(state, className, UserHidden))
            {
                Overlay.SetLines(OverlayText.Lines(state, monitor.Network, DateTime.Now));
                var dpi = VisualTreeHelper.GetDpi(Overlay);
                Overlay.ShowAt(b.Left / dpi.DpiScaleX + 16, b.Top / dpi.DpiScaleY + 12);
            }
            else
            {
                Overlay.HideOverlay();
            }
        }
        catch (IOException)
        {
            // A transient read error must not kill the app; the next tick retries.
        }
    }
}
