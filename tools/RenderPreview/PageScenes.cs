using System.Windows;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// The page scenes Program's own scenes and the check classes share (Program imports them with `using static`): a local function of
// the top-level program cannot be called from another class, and a copy would let a check draw another page than the run does.

/// <summary>Scenes of the shell's pages, bound in memory (nothing is saved, no dialog opens).</summary>
static class PageScenes
{
    /// <summary>
    /// The theme a scene is drawn in: Modern for a name that ends in <c>-m</c> or holds <c>-m-</c> (a Modern scene, also with a language
    /// suffix after it), else Outlast.
    /// </summary>
    public static AppTheme ThemeOf(string scene) =>
        scene.EndsWith("-m", StringComparison.Ordinal) || scene.Contains("-m-", StringComparison.Ordinal) ? AppTheme.Modern : AppTheme.Outlast;

    /// <summary>The lobby scene with a last trial under it (the preview store: 978978 has the code 266, 296296 none).</summary>
    public static void Lobby(ShellView shell, LastTrial last, AnswerStore? store = null)
    {
        shell.Live.Bind(store ?? PreviewData.CreateStore());
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive), null, null, Clock.Now, last);
    }

    /// <summary>The lobby with a last trial and that trial's match summary under its strip.</summary>
    public static void LobbySummary(ShellView shell, MatchSummary summary)
    {
        Lobby(shell, PreviewData.Last("978978"));
        shell.Live.ShowSummary(summary);
    }

    /// <summary>Canlı durum showing <paramref name="state"/> over the preview store (or <paramref name="store"/>).</summary>
    public static void ShowTrial(ShellView shell, TrialState state, AnswerStore? store = null)
    {
        shell.Live.Bind(store ?? PreviewData.CreateStore());
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, Clock.Now);
    }

    /// <summary>
    /// Ayarlar on <paramref name="page"/>, every page bound as the app binds it (the interface size row on Otomatik, the font row on
    /// Inter, the theme cards on the theme installed last: the shell's, the ambient switch on as the setting's default and the shell's
    /// light are). In-memory store only: the save delegate returns null, nothing touches disk, no dialog is ever opened.
    /// </summary>
    public static void SettingsScene(ShellView shell, AnswerTable table, string? brokenName, bool locked, DesignId design = DesignId.Design5,
        SettingsPage page = SettingsPage.Design, Func<string, string?>? pickLanguage = null, AnswerTable? community = null, AnswerStore? use = null,
        bool island = false, Func<bool, string?>? pickIsland = null, IslandDesign islandDesign = IslandDesign.Classic,
        Func<IslandDesign, string?>? pickIslandDesign = null, Func<DesignId, string?>? pickDesign = null, Func<FontChoice, string?>? pickFont = null,
        Func<AppTheme, string?>? pickTheme = null)
    {
        shell.Settings.BindDesign(design, pickDesign ?? (_ => null));
        shell.Settings.BindIslandDesign(islandDesign, pickIslandDesign ?? (_ => null));
        shell.Settings.BindGeneral(Strings.Current.Language, CursorChoice.Game, island, pickLanguage ?? (_ => null), _ => null, pickIsland ?? (_ => null));
        shell.Settings.BindScale(UiScale.Auto, _ => null);
        shell.Settings.BindFont(FontChoice.Inter, pickFont ?? (_ => null));
        shell.Settings.BindTheme(AppThemes.Active, pickTheme ?? (_ => null));
        shell.Settings.BindAmbient(true, _ => null);
        var store = use ?? new AnswerStore(table, _ => null);
        shell.Settings.Bind(store, brokenName, locked, new Window());
        // After the bind, as a sync does: the page follows the store's Changed event.
        if (community != null) store.SetCommunity(community);
        shell.Settings.ShowPage(page);
        shell.ShowTab(ShellTab.Settings);
    }

    /// <summary>The Stats tab over an in-memory store.</summary>
    public static void StatsScene(ShellView shell, AnswerTable table)
    {
        shell.Stats.Bind(new AnswerStore(table, _ => null));
        shell.ShowTab(ShellTab.Stats);
    }

    /// <summary>Three saved codes on three trials (two with a difficulty), saved over two days.</summary>
    public static AnswerTable Sample()
    {
        var t = AnswerTable.Empty;
        var now = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
        t = t.Put(new AnswerEntry("DTS_MT01", "978978", "4 7 1 9", "Hard", now));
        t = t.Put(new AnswerEntry("AET_MT02", "123123", "8 2 6 0", null, now.AddHours(-5)));
        t = t.Put(new AnswerEntry("DTS_MT02", "5005", "3 3 9 1", "Normal", now.AddDays(-2)));
        return t;
    }
}
