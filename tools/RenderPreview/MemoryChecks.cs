using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// --memory <outlast|modern|switch|tray|ambient> [assetsDir]: the private memory one shell build costs, read as the difference of
// Process.PrivateMemorySize64 after a full GC before and after the build: the Outlast shell, the Modern shell, a Modern shell switched
// to Outlast and back (ShellSetup.Rebuild; the old shells must be gone), the Modern shell with the tray icon of background mode built
// (its icon and menu) but never shown: Show(visible: false), so nothing ever appears in the owner's notification area, or the Modern
// shell whose Canlı durum then shows a trial, so its photo lights the ambient (for information). It writes no file and creates no window.
// --memory window and --memory smooth read a real, cloaked window instead (WindowMemory).

/// <summary>The memory reading of a shell build.</summary>
static class MemoryChecks
{
    // Today's shell (the Outlast shell), in MB: the median of three readings (90.9, 90.9, 90.3 MB) taken on a Debug build on 2026-12-23
    // at commit 94766a2.
    internal const double BaselineMb = 90.9;

    /// <summary>Takes the reading and prints <c>MEMORY ok &lt;reading&gt; &lt;MB&gt; &lt;pct&gt;</c>; 0 = taken, 2 = unknown reading, 1 = an exception.</summary>
    public static int Run(string reading, string assets)
    {
        if (reading is not ("outlast" or "modern" or "switch" or "tray" or "ambient")) return 2;
        var exit = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var mb = Measure(reading, Path.GetFullPath(assets));
                var pct = BaselineMb > 0 ? (mb / BaselineMb * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%" : "n/a";
                Console.WriteLine("MEMORY ok " + reading + " " + mb.ToString("0.0", CultureInfo.InvariantCulture) + " " + pct);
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

    static double Measure(string reading, string assets)
    {
        // The application with the Outlast theme installed before the reading starts (ShellSetup.Build keeps it), and the fixed faces in
        // its resources, as App.StartWindow puts them there before it builds the shell.
        Shells.Start();
        Art.Folder = assets;
        Art.LocalesFolder = Path.Combine(RepoRoot(), "locales");
        UiLanguage.Use(Locales.Turkish);
        Art.Apply(Application.Current.Resources);
        // Warm-up: the first render loads WPF's rendering machinery, which is not the shell's cost.
        var warm = new Border { Width = 1, Height = 1, Background = Brushes.Black };
        warm.Measure(new Size(1, 1));
        warm.Arrange(new Rect(0, 0, 1, 1));
        new RenderTargetBitmap(1, 1, 96, 96, PixelFormats.Pbgra32).Render(warm);

        var before = Collect();
        var (shell, store) = reading switch
        {
            "modern" or "tray" => Build(AppTheme.Modern),
            "ambient" => Lit(),
            "switch" => Switched(),
            _ => Build(AppTheme.Outlast),
        };
        // The tray reading: the icon and its menu built as the switch builds them, kept hidden.
        var tray = reading == "tray" ? new TrayIcon(() => { }, () => { }, () => false, () => { }) : null;
        tray?.Show(visible: false);
        var after = Collect();
        tray?.Dispose();
        GC.KeepAlive(shell);
        GC.KeepAlive(store);
        return (after - before) / 1048576.0;
    }

    // What App.StartWindow's --preview branch builds, without the window, the island and the timer: the app's shell build
    // (ShellSetup.Build: the theme, the shell, its fonts, every settings row bound) with picks that save nothing, then the preview data
    // as its BindData binds it (Shells.PreviewBind).
    static (ShellView, AnswerStore) Build(AppTheme theme, DraftStore? drafts = null)
    {
        var shell = ShellSetup.Build(new AppSettings(DesignId.Design5, Theme: theme), Locales.Turkish, Shells.NullPicks);
        var store = PreviewData.CreateStore();
        store.SetCommunity(PreviewData.Community());
        Shells.PreviewBind(shell, store, drafts ?? PreviewData.CreateDrafts());
        RenderLobby(shell);
        LayOutAndRender(shell);
        shell.ShowTab(ShellTab.Settings);
        shell.Settings.ShowPage(SettingsPage.Design);
        LayOutAndRender(shell);
        return (shell, store);
    }

    // The Modern shell as Build makes it, then Canlı durum shows a trial (RES_MT01, a photo): its ambient image is made and drawn behind the
    // shell before the reading's second collection.
    static (ShellView, AnswerStore) Lit()
    {
        var (shell, store) = Build(AppTheme.Modern);
        var now = new DateTime(2026, 12, 23, 12, 0, 0);
        var trial = PreviewData.Cycle(now)[2];
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, trial), trial, PreviewData.Network, now);
        LayOutAndRender(shell);
        return (shell, store);
    }

    // The Modern shell as Build makes it, switched to Outlast and back to Modern through ShellSetup.Rebuild (the store and the drafts
    // shared, as the app shares them), each new shell rendered over the lobby and on Tasarım. The old shells must be collected.
    static (ShellView, AnswerStore) Switched()
    {
        var drafts = PreviewData.CreateDrafts();
        var (shell, store) = Build(AppTheme.Modern, drafts);
        shell = Rebuilt(shell, AppTheme.Outlast, store, drafts);
        shell = Rebuilt(shell, AppTheme.Modern, store, drafts);
        // What the dispatcher queued for the old shells runs before the reading's collection.
        shell.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.SystemIdle, () => { });
        return (shell, store);
    }

    // One switch in a frame of its own, so no local of the caller keeps the old shell.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static ShellView Rebuilt(ShellView old, AppTheme theme, AnswerStore store, DraftStore drafts)
    {
        var next = ShellSetup.Rebuild(old, new AppSettings(DesignId.Design5, Theme: theme), Locales.Turkish, Shells.NullPicks,
            s => Shells.PreviewBind(s, store, drafts));
        RenderLobby(next);
        LayOutAndRender(next);
        return next;
    }

    static void RenderLobby(ShellView shell)
    {
        var now = new DateTime(2026, 12, 23, 12, 0, 0);
        var state = PreviewData.At(now, TimeSpan.Zero);
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, now, PreviewData.Last(null));
    }

    static void LayOutAndRender(ShellView shell)
    {
        var size = new Size(ShellFrame.DesignWidth, ShellFrame.DesignHeight);
        shell.Measure(size);
        shell.Arrange(new Rect(size));
        shell.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(shell);
    }

    static long Collect()
    {
        GC.Collect(2, GCCollectionMode.Forced, true, true);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Forced, true, true);
        using var process = Process.GetCurrentProcess();
        return process.PrivateMemorySize64;
    }

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TrialsOverlay.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("TrialsOverlay.sln not found above " + AppContext.BaseDirectory);
    }
}
