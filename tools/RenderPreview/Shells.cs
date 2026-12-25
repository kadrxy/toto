using System.Windows;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// The harness's shells, built the way the app builds its own: the theme in the application's resources first (every view
// reads its StaticResources there), then the shell, then the fonts in the shell's resources. A check that needs the app's own build and
// binding (MemoryChecks, SHELL-SETUP) calls ShellSetup.Build with NullPicks and PreviewBind instead.

/// <summary>The application the harness's views need and the shells it draws.</summary>
static class Shells
{
    /// <summary>
    /// Readies an STA thread of the harness: a plain <see cref="Application"/> (made when there is none; the app has its own)
    /// with the Outlast theme installed, so a view built outside <see cref="New"/> reads today's values.
    /// </summary>
    public static void Start()
    {
        if (Application.Current is null) _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        AppThemes.Install(Application.Current!.Resources, AppTheme.Outlast);
    }

    /// <summary>
    /// A new shell in <paramref name="theme"/> with the UI font <paramref name="font"/>: installs the theme in the application's
    /// resources, builds the shell and puts the theme's fonts for that face in its resources (<see cref="ShellFonts.Apply"/>, as the
    /// app does). The application's resources keep the theme installed last: a view built outside a shell after this reads
    /// <paramref name="theme"/> until another shell is built in another theme.
    /// </summary>
    public static ShellView New(AppTheme theme = AppTheme.Outlast, FontChoice font = FontChoice.Inter)
    {
        var app = Application.Current
            ?? throw new InvalidOperationException("Shells.New needs the harness's Application: call Shells.Start on this thread first.");
        AppThemes.Install(app.Resources, theme);
        var shell = new ShellView();
        ShellFonts.Apply(shell.Resources, theme, font);
        return shell;
    }

    /// <summary>
    /// Lets the finished shells go: runs everything the dispatcher still holds for them. A shell's access view posts its focus move at
    /// Input priority and WPF its own clean-up at ContextIdle, but the harness pumps only down to Loaded while it draws, so without this
    /// every shell stays in the queue (about 2 MB each, 4.8 GB in one --live run). Call it when a scene or a check is done with its shell,
    /// never between a build and its reading.
    /// </summary>
    public static void LetGo() => Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.SystemIdle, () => { });

    /// <summary>
    /// Picks for <see cref="ShellSetup.Build"/> that apply and save nothing: each returns null (a save that worked), the game area is
    /// 1920 x 1080, the Kısayollar probe is a fresh <see cref="FakeHotkeys"/> (never a real hotkey), a pause does nothing, the background
    /// switch builds no tray icon, the startup switch touches no Run value and the ambient switch saves nothing.
    /// </summary>
    public static ShellPicks NullPicks { get; } = new(
        Design: _ => null,
        IslandDesign: _ => null,
        Language: _ => null,
        Cursor: _ => null,
        Island: _ => null,
        LayoutArea: () => (1920, 1080),
        Places: (_, _) => null,
        Panel: _ => null,
        Theme: _ => null,
        Scale: _ => null,
        Font: _ => null,
        IslandSize: _ => null,
        PanelShape: _ => null,
        Keys: _ => null,
        KeyProbe: () => new FakeHotkeys(),
        PauseKeys: _ => { },
        Background: _ => null,
        Startup: _ => null,
        Ambient: _ => null,
        Rivals: _ => null,
        RivalPlace: _ => null,
        RivalSize: _ => null);

    /// <summary>
    /// Binds <paramref name="shell"/> to the data as App.StartWindow's --preview branch does (its BindData): Canlı durum on the store and
    /// the drafts, the vote row ungated (a vote only changes the store), İstatistik and Veriler on the store (no broken file, not locked,
    /// owned by a window that is never shown).
    /// </summary>
    public static void PreviewBind(ShellView shell, AnswerStore store, DraftStore drafts)
    {
        shell.Live.Bind(store, drafts);
        shell.Live.UseVotes(() => true, (trial, seed, _, pressed) => store.ApplyVote(trial, seed, pressed));
        shell.Stats.Bind(store);
        shell.Settings.Bind(store, null, false, new Window(), drafts);
    }
}
