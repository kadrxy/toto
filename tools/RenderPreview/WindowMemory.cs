using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// --memory window <modern|outlast> [assetsDir] [card] and --memory smooth <modern|outlast> [assetsDir]: the running app as a window
// stands it, read from this process. The shell fills a 2560 x 1440 device px window, borderless, a tool window, never activated and
// click-through, with 3 700 community codes in the store, the island and the panel in their two overlay windows and the tray icon built
// but never shown. The three windows are cloaked by the DWM before they are first shown (a cloak that fails ends the mode, so nothing
// is ever on the screen), and the cloak is read back after. Everything draws in software, as the app does. The app's own collections
// (IdleCollector: after the start, an opened page and Tasarım's miniatures, two seconds after a hide or a minimize) run here through its
// class, as after a trial's end: every moment is read as the app leaves it, and the harness collects nothing itself before the last one.
//
// window prints the figure Task Manager shows (the private working set) at each moment, with the decoded pictures the app holds and the
// managed heap (in use, of what it has committed), the largest pictures after every page (WINDOW-ART), then the gate: no moment over 100 MB, the mean
// of the usual moments at most 75 MB; exit 1 on BAD. The usual moments are read twice: soon after the change (<moment>-soon, for the most)
// and 16 seconds later, as the window then stays. With card it draws on the graphics card, for comparison: no gate, exit 0.
// Then WINDOW-COLLECT ok|BAD <theme> <case>, also exit 1 on BAD:
//   start: one collection after the window has stood for a second. miniatures: one by the end of settings-design under Outlast, at most one
//   under Modern (it has no miniatures; the page may have left enough).
//   page: three pages opened quickly are collected for once; page-again: the shown page asked for again, never; page-in-trial: a page
//   opened during a trial, once after its end.
//   hide, minimize: one collection for each of the two moments above.
//   garbage: 4 MB nobody holds are still there two seconds after they were let go, and gone after a hide.
//   back-soon: a window back within a second is not collected for. once: minimized, then hidden: one collection.
//   background-start: a window the start never showed is collected for once.
//   in-trial: hidden during a trial, none until the trial ended, then one.
// smooth prints the mean and the longest gap between two frames while the light changes, a tab switches and a page scrolls (no gate),
// from the last frame before the change on, so the frame that shows it is counted with all it cost. The mean of a tab switch or of the
// light holds the window's idle 16 ms frames too, so there the longest gap tells; in a scroll line every frame is a step, so its mean counts.

/// <summary>The memory and frame readings of a real, invisible window.</summary>
static class WindowMemory
{
    const double LimitMb = 100, UsualLimitMb = 75;
    const int WidthPx = 2560, HeightPx = 1440;
    const int CommunityCount = 3700;
    static readonly string[] UsualMoments = { "lobby", "trial", "back", "hidden", "minimized" };
    static readonly DateTime Now = new(2026, 12, 23, 12, 0, 0);

    /// <summary>0 = read (and within the gate), 1 = over the gate or an exception, 2 = unknown arguments.</summary>
    public static int Run(string[] args)
    {
        var card = args.Length > 2 && args[^1] == "card";
        if (card) args = args[..^1];
        if (args.Length is < 2 or > 3 || args[0] is not ("window" or "smooth") || args[1] is not ("modern" or "outlast")) return 2;
        if (card && args[0] != "window") return 2;
        var theme = args[1] == "modern" ? AppTheme.Modern : AppTheme.Outlast;
        var assets = Path.GetFullPath(args.Length > 2 ? args[2] : Path.Combine("publish", "assets"));
        var exit = 0;
        var thread = new Thread(() =>
        {
            try
            {
                if (!card) App.DrawInSoftware();
                using var stand = new Stand(theme, args[1], assets);
                if (args[0] == "window") exit = Read(stand, card);
                else Smooth(stand);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                exit = 1;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return exit;
    }

    // The moments in order, each after the message loop ran; the gate over them.
    static int Read(Stand stand, bool card)
    {
        var shell = stand.Shell;
        var collections = new Dictionary<string, int>();
        var readings = new List<(string Moment, double Mb)>();
        void At(string moment, double seconds)
        {
            Wait(seconds);
            var (workingSet, commit) = Memory();
            readings.Add((moment, workingSet));
            collections[moment] = stand.Collector.Collections;
            const double mb = 1024 * 1024;
            var pictures = Art.Loaded.Sum(image => (double)image.Width * image.Height * 4) / mb;
            var heap = GC.GetGCMemoryInfo();
            Console.WriteLine(Invariant($"WINDOW-MEMORY {stand.Name} {moment} {workingSet:0.0} MB (private {commit:0.0}, pictures {pictures:0.0}, managed {GC.GetTotalMemory(false) / mb:0.0} of {heap.TotalCommittedBytes / mb:0.0})"));
        }

        // A usual moment is one the player leaves the window in: read soon after the change, for the most the app takes, and again once
        // it has given back what the change left (IdleCollector: three wakes).
        void Usual(string moment, double seconds)
        {
            At(moment + "-soon", seconds);
            At(moment, 3 * IdleCollector.WakeDelay.TotalSeconds + 1);
        }

        Usual("lobby", 3);
        stand.ShowTrial();
        Usual("trial", 3);
        foreach (var tab in new[] { ShellTab.Stats, ShellTab.Notes })
        {
            shell.ShowTab(tab);
            At(tab.ToString().ToLowerInvariant(), 1.5);
        }
        shell.ShowTab(ShellTab.Settings);
        foreach (var page in Enum.GetValues<SettingsPage>())
        {
            shell.Settings.ShowPage(page);
            At("settings-" + page.ToString().ToLowerInvariant(), 1.5);
        }
        shell.ShowTab(ShellTab.Live);
        Usual("back", 3);
        Console.WriteLine("WINDOW-ART " + stand.Name + " " + string.Join(", ", Art.Loaded.Take(14).Select(image => Invariant($"{image.Name} {image.Width}x{image.Height} {image.Width * image.Height * 4 / 1048576.0:0.0} MB"))));
        // As the app hides it (App.StartWindow): minimized first.
        stand.Minimize();
        stand.Window.Hide();
        Usual("hidden", 4);
        stand.Window.Show();
        stand.Restore();
        Wait(1);
        stand.Minimize();
        Usual("minimized", 4);
        // Last, for information: the shown window without its garbage. The app collects for no shown window, so no usual moment may be
        // read after this one.
        stand.Restore();
        Wait(1);
        stand.Collector.Collect();
        At("collected", 3);

        var max = readings.Max(r => r.Mb);
        var usual = readings.Where(r => UsualMoments.Contains(r.Moment)).Average(r => r.Mb);
        var ok = max <= LimitMb && usual <= UsualLimitMb;
        var verdict = card ? "card" : ok ? "ok" : "BAD";
        Console.WriteLine(Invariant($"WINDOW-MEMORY {verdict} {stand.Name} max {max:0.0} MB usual {usual:0.0} MB"));
        if (card) return 0;
        return Collections(stand, collections) && ok ? 0 : 1;
    }

    // When the app collected: at the moments read (<at>: how often it had by then), then in the cases a reading does not show.
    static bool Collections(Stand stand, Dictionary<string, int> at)
    {
        var good = true;
        void Case(string name, bool holds, string found)
        {
            good &= holds;
            Console.WriteLine("WINDOW-COLLECT " + (holds ? "ok " : "BAD ") + stand.Name + " " + name + (holds ? "" : ": " + found));
        }
        void Count(string name, int expected, int found) => Case(name, found == expected, found + " collections, not " + expected);
        // How often it collects while <step> runs.
        int During(Action step)
        {
            var before = stand.Collector.Collections;
            step();
            return stand.Collector.Collections - before;
        }
        void Back()
        {
            stand.Window.Show();
            Wait(1);
        }
        var whole = IdleCollector.Delay.TotalSeconds + 1.5;

        // The start's garbage, once the window has stood for a second.
        Count("start", 1, at["lobby"]);
        // Tasarım is the first page of Ayarlar, so its miniatures are drawn between these two moments; the page's own collection is that one.
        var design = at["settings-design"] - at["notes"];
        Case("miniatures", design == 1 || (design == 0 && stand.Theme == AppTheme.Modern), design + " collections, not 1");
        Count("hide", 1, at["hidden"] - at["back"]);
        Count("minimize", 1, at["minimized"] - at["hidden"]);

        var garbage = Garbage();
        Wait(IdleCollector.Delay.TotalSeconds);
        var held = garbage.IsAlive;
        stand.Window.Hide();
        Wait(whole);
        Case("garbage", held && !garbage.IsAlive, held ? "the garbage is still there after the hide" : "the garbage went before the hide: nothing is proven");
        Back();

        Count("back-soon", 0, During(() =>
        {
            stand.Window.Hide();
            Wait(0.8);
            stand.Window.Show();
            Wait(whole);
        }));
        Count("once", 1, During(() =>
        {
            stand.Minimize();
            Wait(0.5);
            stand.Window.Hide();
            Wait(2 * whole);
        }));
        stand.Window.Show();
        stand.Restore();
        Wait(1);

        // A start into the background: its window was never shown.
        var unseen = CloakedWindow.Create(Brushes.Black);
        var started = new IdleCollector(unseen, () => false);
        started.Started();
        Wait(2 * whole);
        Count("background-start", 1, started.Collections);
        unseen.Close();

        // A page: once for the last of several opened quickly, never for one that left nothing, during a trial not before its end.
        var page = IdleCollector.PageDelay.TotalSeconds + 1;
        void Open(ShellTab tab)
        {
            stand.Shell.ShowTab(tab);
            Litter();
        }
        Count("page", 1, During(() =>
        {
            Open(ShellTab.Stats);
            Wait(0.4);
            Open(ShellTab.Notes);
            Wait(0.4);
            Open(ShellTab.Live);
            Wait(2 * page);
        }));
        Count("page-again", 0, During(() =>
        {
            stand.Shell.ShowTab(ShellTab.Live);
            Wait(page);
        }));
        stand.InTrial = true;
        var opened = During(() =>
        {
            Open(ShellTab.Notes);
            Wait(2 * page + whole);
        });
        stand.InTrial = false;
        var ended = During(() => Wait(3 * whole));
        Case("page-in-trial", opened == 0 && ended == 1, opened + " collections during the trial and " + ended + " after it, not 0 and 1");
        stand.Shell.ShowTab(ShellTab.Live);
        Wait(page);

        stand.InTrial = true;
        var during = During(() =>
        {
            stand.Window.Hide();
            Wait(2 * whole);
        });
        stand.InTrial = false;
        var after = During(() => Wait(3 * whole));
        Case("in-trial", during == 0 && after == 1, during + " collections during the trial and " + after + " after it, not 0 and 1");
        Back();
        return good;
    }

    // More than a page has to leave to be collected for.
    static void Litter() => GC.KeepAlive(new byte[IdleCollector.Worth]);

    // 4 MB nobody holds; in a frame of its own, so no local keeps them.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference Garbage()
    {
        var block = new byte[4 << 20];
        GC.KeepAlive(block);
        return new WeakReference(block);
    }

    static void Smooth(Stand stand)
    {
        var shell = stand.Shell;
        void Line(string what, double seconds, Action change) => Frames(stand.Name, what, seconds, change);
        Wait(2);
        // The light's change: from one trial's photo to another's, in a theme that has the light.
        if (shell.TryFindResource("ShellAmbient") is true)
        {
            stand.ShowTrial(4);
            var second = shell.Live.Photo;
            stand.ShowTrial();
            var first = shell.Live.Photo;
            Wait(1.5);
            Line("light", 0.55, () => shell.Ambient.Show(second, true));
            Wait(0.5);
            Line("light-back", 0.55, () => shell.Ambient.Show(first, true));
        }
        else stand.ShowTrial();
        Wait(1.5);
        foreach (var tab in new[] { ShellTab.Stats, ShellTab.Notes, ShellTab.Settings, ShellTab.Live })
        {
            Line("tab-" + tab.ToString().ToLowerInvariant(), 0.5, () => shell.ShowTab(tab));
            Wait(0.5);
        }
        foreach (var tab in new[] { ShellTab.Stats, ShellTab.Notes })
        {
            shell.ShowTab(tab);
            Wait(1);
            Scroll(stand, tab.ToString().ToLowerInvariant());
        }
        shell.ShowTab(ShellTab.Settings);
        foreach (var page in Enum.GetValues<SettingsPage>())
        {
            shell.Settings.ShowPage(page);
            Wait(1);
            Scroll(stand, "settings-" + page.ToString().ToLowerInvariant());
        }
    }

    // Scrolls the shown page down and up again for 1.5 s, one step a frame; a page with nothing to scroll prints nothing.
    static void Scroll(Stand stand, string page)
    {
        if (Scroller(stand.Shell) is not { } view) return;
        var frame = 0;
        EventHandler step = (_, _) => view.ScrollToVerticalOffset(view.ScrollableHeight * (0.5 - 0.5 * Math.Cos(frame++ / 12.0)));
        Frames(stand.Name, "scroll-" + page, 1.5, () => CompositionTarget.Rendering += step);
        CompositionTarget.Rendering -= step;
        view.ScrollToVerticalOffset(0);
    }

    static ScrollViewer? Scroller(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is UIElement { IsVisible: false }) continue;
            if (child is ScrollViewer { ScrollableHeight: >= 1 } view) return view;
            if (Scroller(child) is { } deeper) return deeper;
        }
        return null;
    }

    // The frames around <change>: from the last one before it to <seconds> after it, the mean and the longest gap between two rendering
    // times. In software a page can take longer than that to draw, so it waits (at most 10 s more) until two frames followed the change.
    static void Frames(string theme, string what, double seconds, Action change)
    {
        var times = new List<TimeSpan>();
        EventHandler note = (_, e) =>
        {
            var at = ((RenderingEventArgs)e).RenderingTime;
            if (times.Count == 0 || times[^1] != at) times.Add(at);
        };
        CompositionTarget.Rendering += note;
        Wait(0.2);
        var before = times.Count;
        change();
        Wait(seconds);
        for (var more = 0; times.Count < before + 2 && more < 100; more++) Wait(0.1);
        CompositionTarget.Rendering -= note;
        if (before == 0 || times.Count < before + 2) throw new InvalidOperationException(what + " was not drawn.");
        var shown = times.Skip(before - 1).ToList();
        var gaps = shown.Zip(shown.Skip(1), (a, b) => (b - a).TotalMilliseconds).ToList();
        Console.WriteLine(Invariant($"WINDOW-SMOOTH {theme} {what} {gaps.Average():0.0} {gaps.Max():0.0}"));
    }

    static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    static void Wait(double seconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(TimeSpan.FromSeconds(seconds), DispatcherPriority.Background, (_, _) => frame.Continue = false,
            Dispatcher.CurrentDispatcher);
        Dispatcher.PushFrame(frame);
        timer.Stop();
    }

    // The private working set (Task Manager's "Memory") and the private commit of this process, in MB.
    static (double WorkingSet, double Commit) Memory()
    {
        var counters = new MemoryCounters { Size = (uint)Marshal.SizeOf<MemoryCounters>() };
        if (!K32GetProcessMemoryInfo(-1, ref counters, counters.Size))
            throw new InvalidOperationException("The memory counters could not be read.");
        return (counters.PrivateWorkingSetSize / 1048576.0, counters.PrivateUsage / 1048576.0);
    }

    // PreviewData.Community's codes and contributors, filled up to the size of the real archive with its codes over further seeds. Every
    // text is a string of its own, as an answer read from the server has it.
    static CommunityCodes ManyCodes()
    {
        var sample = PreviewData.Community();
        var known = sample.Table.Entries.Select(e => (Entry: e, Meta: sample.MetaFor(e.Trial, e.Seed))).ToList();
        var more = Enumerable.Range(0, CommunityCount - known.Count).Select(i =>
        {
            var copied = known[i % known.Count].Entry;
            var entry = copied with { Trial = new string(copied.Trial.AsSpan()), Seed = Invariant($"{1_000_000 + i}"), Code = new string(copied.Code.AsSpan()) };
            var by = new PlayerCard(Invariant($"Player {i % 30}"), 5, 0, 23);
            return (Entry: entry, Meta: (CodeMeta?)new CodeMeta(by, i % 4, i % 3, CodeVote.None));
        });
        return CommunityCodes.Create("preview", known.Concat(more), sample.Contributors);
    }

    // What the running app holds: the window with the shell, the two overlay windows and the hidden tray icon.
    sealed class Stand : IDisposable
    {
        readonly IntPtr handle;
        readonly OverlayWindow island, panel;
        readonly TrayIcon tray;

        public Stand(AppTheme theme, string name, string assets)
        {
            Name = name;
            Theme = theme;
            Shells.Start();
            Art.Folder = assets;
            Art.LocalesFolder = Path.Combine(MemoryChecks.RepoRoot(), "locales");
            UiLanguage.Use(Locales.Turkish);
            Art.Apply(Application.Current.Resources);

            Shell = ShellSetup.Build(new AppSettings(DesignId.Design5, Theme: theme), Locales.Turkish, Shells.NullPicks);
            var store = PreviewData.CreateStore();
            store.SetCommunity(ManyCodes());
            Shells.PreviewBind(Shell, store, PreviewData.CreateDrafts());

            Window = CloakedWindow.Create((Brush)Application.Current.Resources["Bg"]);
            // As the app wires it (App.StartWindow).
            Collector = new IdleCollector(Window, () => InTrial);
            Collector.Follow(Shell);
            handle = new WindowInteropHelper(Window).Handle;
            var scale = VisualTreeHelper.GetDpi(Window).DpiScaleX;
            Window.Width = WidthPx / scale;
            Window.Height = HeightPx / scale;
            // Laid out as the maximized window lays it out: the frame's design size, scaled to meet the four edges.
            ShellFit.Maximize(Shell, ShellFrame.Maximized(new Edges(0, 0, 0, 0), Window.Width, Window.Height, UiScale.Auto));
            Window.Content = new Viewbox { Stretch = Stretch.Uniform, Child = Shell };
            var lobby = PreviewData.At(Now, TimeSpan.Zero);
            Shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, lobby), lobby, PreviewData.Network, Now, PreviewData.Last(null));
            CloakedWindow.Show(Window);

            var area = new ScreenRect(0, 0, WidthPx, HeightPx);
            var trial = Trial(2);
            var pill = new IslandPill();
            island = new OverlayWindow(pill) { Place = HudPlace.IslandDefault };
            CloakedWindow.Cloak(island.EnsureHwnd());
            pill.SetSize(1, IslandFit.Cap(WidthPx / scale, 1));
            pill.Show(IslandModels.Build(Shell.Live, store, new IslandTimers(), null, trial, PreviewData.Network, null, Now,
                IslandTimers.ShowsStart(trial)) ?? throw new InvalidOperationException("The trial gives the island no model."), false);
            island.ShowIn(area, scale);

            var modifiers = new ModifierPanel();
            panel = new OverlayWindow(modifiers) { Place = HudPlace.PanelDefault };
            CloakedWindow.Cloak(panel.EnsureHwnd());
            modifiers.Show(ModifierPanelView.For(trial, null), HudPlace.PanelDefault.Horizontal, HudPlace.PanelDefault.Vertical,
                PanelShape.Default, new Size(WidthPx / scale, HeightPx / scale));
            panel.ShowIn(area, scale);

            foreach (var window in new[] { handle, island.EnsureHwnd(), panel.EnsureHwnd() }) CloakedWindow.NeedCloaked(window);
            if (!GetWindowRect(handle, out var rect) || rect.Right - rect.Left != WidthPx || rect.Bottom - rect.Top != HeightPx)
                throw new InvalidOperationException($"The window is {rect.Right - rect.Left} x {rect.Bottom - rect.Top} px, not {WidthPx} x {HeightPx}.");

            tray = new TrayIcon(() => { }, () => { }, () => false, () => { });
            tray.Show(visible: false);
            Collector.Started();
            Console.WriteLine(Invariant($"WINDOW-STAND {name} {WidthPx}x{HeightPx} px at {scale:0.00}, 3 windows cloaked, {store.Table.Count} codes, {store.Contributors.Count} contributors"));
        }

        public string Name { get; }
        public AppTheme Theme { get; }
        public Window Window { get; }
        public ShellView Shell { get; }
        public IdleCollector Collector { get; }

        /// <summary>What the collector hears of a trial, whatever Canlı durum shows: the readings are those of a player between two trials.</summary>
        public bool InTrial { get; set; }

        /// <summary>Canlı durum shows the preview cycle's trial <paramref name="index"/> (2: Solve The Murder, with a photo).</summary>
        public void ShowTrial(int index = 2)
        {
            var trial = Trial(index);
            Shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, trial), trial, PreviewData.Network, Now);
        }

        // SW_SHOWMINNOACTIVE: minimized without handing the activation to another window.
        public void Minimize()
        {
            ShowWindow(handle, 7);
            if (!IsIconic(handle)) throw new InvalidOperationException("The window did not minimize.");
        }

        // SW_SHOWNOACTIVATE: the minimized window at its size again, without the activation; it stays cloaked.
        public void Restore()
        {
            ShowWindow(handle, 4);
            if (IsIconic(handle)) throw new InvalidOperationException("The window did not come back.");
            CloakedWindow.NeedCloaked(handle);
        }

        public void Dispose()
        {
            tray.Dispose();
            panel.Close();
            island.Close();
            Window.Close();
        }

        static TrialState Trial(int index) => PreviewData.Cycle(Now)[index];
    }

    // PROCESS_MEMORY_COUNTERS_EX2.
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryCounters
    {
        public uint Size, PageFaultCount;
        public nuint PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage, QuotaPeakNonPagedPoolUsage,
            QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage, PrivateUsage, PrivateWorkingSetSize;
        public ulong SharedCommitUsage;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WindowRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(nint process, ref MemoryCounters counters, uint size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out WindowRect rect);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
}
