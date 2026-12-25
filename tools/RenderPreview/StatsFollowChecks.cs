using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// The owner's live test, 2026-12-24 (İstatistik): "istatistikler sayfası güncellenmiyor sanırım ben ekledim ama gözükmüyor". On shells from
// ShellSetup.Build bound as the app binds them (Shells.PreviewBind) over a real AnswerStore, reading what the page shows (its total and the
// Win the Truth row's "n / 1000"):
// STATS-FOLLOW ok|BAD <name>-<theme>: a code saved on Canlı durum, then İstatistik opened from the rail; a save, a change and a removal while
// İstatistik is the shown page, also with the window hidden (the page is not IsVisible); the same after a theme rebuild, a language switch
// and a sign-in (new community codes); and an own seedless code is one code of its trial (the owner, 2026-12-24: "seed girilmese bile sen
// kaydet"), a community one without a seed is not counted. In both themes.
// With an <outDir>: the owner's picture stats-after-save (İstatistik after his seedless Win the Truth record was saved).

/// <summary>İstatistik's checks (live feedback 2026-12-24).</summary>
static class StatsFollowChecks
{
    const string Trial = "FPI_MT02";
    const string Round2 = "Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1";
    const string Round3 = "WallOfEyes.dumbbells.8 CarrotStorage.sleep.2 SpaceStation.washhands.7 Storm.cleaning.4";
    // The owner's record: Win the Truth with no seed, round 1 empty, rounds 2 and 3 complete.
    const string OwnersRecord = "4||" + Round2 + "|" + Round3;
    static readonly DateTimeOffset At = new(2026, 12, 24, 4, 0, 0, TimeSpan.Zero);

    /// <summary>Runs every STATS-FOLLOW check (and the owner's picture when <paramref name="outDir"/> is given); returns the BAD lines.</summary>
    public static int Run(string? outDir, string localesFolder)
    {
        var previousLocales = Art.LocalesFolder;
        var bad = 0;
        try
        {
            Art.LocalesFolder = localesFolder;
            foreach (var theme in new[] { AppTheme.Outlast, AppTheme.Modern })
            {
                var suffix = "-" + theme.ToString().ToLowerInvariant();
                var checks = new (string Name, Action Check)[]
                {
                    ("save-then-open", () => SaveThenOpen(theme)),
                    ("save-while-shown", () => SaveWhileShown(theme)),
                    ("after-rebuild", () => AfterRebuild(theme)),
                    ("after-language", () => AfterLanguage(theme)),
                    ("after-sign-in", () => AfterSignIn(theme)),
                    ("seedless-counts", () => SeedlessCounts(theme)),
                    ("community-seedless-not-counted", () => CommunitySeedless(theme)),
                };
                foreach (var (name, check) in checks) bad += Report(name + suffix, check);
            }
            if (outDir is { } picture) bad += Report("owner-picture", () => Picture(picture));
        }
        finally
        {
            Art.LocalesFolder = previousLocales;
            UiLanguage.Use(Locales.Turkish);
            Shells.Start();
        }
        return bad;
    }

    static int Report(string name, Action check)
    {
        string? problem = null;
        UiLanguage.Use(Locales.Turkish);
        try { check(); }
        catch (Exception e) { problem = e is InvalidOperationException ? e.Message : e.GetType().Name + ": " + e.Message; }
        Console.WriteLine("STATS-FOLLOW " + (problem is null ? "ok " : "BAD ") + name + (problem is null ? "" : " " + problem));
        return problem is null ? 0 : 1;
    }

    static void Need(bool ok, string message) => KeysChecks.Need(ok, message);

    static AppSettings Settings(AppTheme theme) => new(DesignId.Design5, Theme: theme);

    // A shell as the app builds and binds it, over a store whose saves work (in memory).
    static (ShellView Shell, AnswerStore Store, DraftStore Drafts) Built(AppTheme theme, AnswerTable? own = null)
    {
        var store = new AnswerStore(own ?? AnswerTable.Empty, _ => null);
        var drafts = PreviewData.CreateDrafts();
        var shell = ShellSetup.Build(Settings(theme), Strings.Current.Language, Shells.NullPicks);
        Shells.PreviewBind(shell, store, drafts);
        return (shell, store, drafts);
    }

    static AnswerEntry Code(string seed, string code = OwnersRecord) => new(Trial, seed, code, "Easy", At);

    // İstatistik opened the way the user opens it: Enter on its rail item (the item's own path, as a click).
    static void Open(ShellView shell)
    {
        Need(shell.HandleRailKey(ShellTab.Stats, Key.Enter), "the İstatistik item did not open");
        Need(shell.Stats.Visibility == Visibility.Visible, "İstatistik is not the shown page");
    }

    // The page's rows panel (one Border per trial row; StatsView.Refresh builds them anew on every redraw).
    static Panel RowsOf(StatsView page) => page.FindName("Rows") as Panel ?? throw new InvalidOperationException("İstatistik has no Rows");

    /// <summary>What İstatistik shows: the total and each row's trial name with its "n / 1000" text (TRUTH-ENTRY reads it too).</summary>
    internal static (string Total, Dictionary<string, string> Rows) Shown(StatsView page)
    {
        var total = (page.FindName("TotalNumber") as TextBlock ?? throw new InvalidOperationException("İstatistik has no TotalNumber")).Text;
        var rows = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in RowsOf(page).Children.OfType<Border>())
        {
            if (row.Child is not Grid grid) continue;
            var texts = grid.Children.OfType<TextBlock>().ToList();
            var name = texts.FirstOrDefault(t => Grid.GetColumn(t) == 1)?.Text;
            var count = texts.FirstOrDefault(t => Grid.GetColumn(t) == 3);
            if (name is not null && count is not null) rows[name] = string.Concat(count.Inlines.OfType<System.Windows.Documents.Run>().Select(r => r.Text));
        }
        return (total, rows);
    }

    // The page shows <total> codes and the Win the Truth row with <truth> codes (0: no row).
    static void Expect(ShellView shell, int total, int truth, string when)
    {
        var (shownTotal, rows) = Shown(shell.Stats);
        var name = TrialCatalog.TrialName(Trial);
        var count = rows.TryGetValue(name, out var text) ? text : null;
        var want = truth == 0 ? null : CodeStats.CountText(truth);
        Need(shownTotal == total.ToString(CultureInfo.InvariantCulture) && count == want,
            when + ": the page shows the total " + shownTotal + " and " + name + " " + (count ?? "with no row") + ", not " + total + " and " + (want ?? "no row"));
    }

    // A code saved on Canlı durum (the real code section: round 2 typed, Kaydet) while İstatistik is not shown, then İstatistik opened.
    static void SaveThenOpen(AppTheme theme)
    {
        var (shell, store, _) = Built(theme);
        var run = PreviewData.Trial(Trial, "Easy", "812812", Clock.Started) with { Players = 2 };
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
        var input = shell.Live.Code.Input as TruthInput ?? throw new InvalidOperationException("the run shows no Win the Truth entry");
        input.SelectRound(1);
        input.PickRoom("Library");
        input.PickSign("water");
        input.PickDigit(7);
        shell.Live.Code.TrySave();
        Need(store.Table.Find(Trial, "812812")?.Code == "2||Library.water.7|", "Kaydet saved " + store.Table.Find(Trial, "812812")?.Code);
        Open(shell);
        Expect(shell, 1, 1, "opened after the save");
    }

    // While İstatistik is the shown page (and, offscreen, not IsVisible: as with the window hidden to the tray or minimized), a save, a
    // change and a removal show at once; it is current the moment it is seen again. A change under the same (trial, seed) leaves the
    // numbers as they were, so that step reads the redraw itself (review Minor 2): the rows are built anew.
    static void SaveWhileShown(AppTheme theme)
    {
        var (shell, store, _) = Built(theme);
        Open(shell);
        Need(!shell.Stats.IsVisible, "the page is IsVisible offscreen: the hidden-window case is not what this check reads");
        Expect(shell, 0, 0, "empty");
        Need(store.Put(Code("812812")) is null, "the save failed");
        Expect(shell, 1, 1, "a save while it shows");
        Need(store.Put(Code("813813")) is null, "the second save failed");
        Expect(shell, 2, 2, "a second save while it shows");
        var rowBefore = RowsOf(shell.Stats).Children.OfType<Border>().FirstOrDefault() ?? throw new InvalidOperationException("İstatistik shows no row");
        Need(store.Put(Code("813813", "2||Library.water.7|")) is null, "the change failed");
        Expect(shell, 2, 2, "a change while it shows");
        Need(!ReferenceEquals(RowsOf(shell.Stats).Children.OfType<Border>().FirstOrDefault(), rowBefore), "a change while it shows: the page was not redrawn (the same row)");
        Need(store.Remove(Code("812812")) is null, "the removal failed");
        Expect(shell, 1, 1, "a removal while it shows");
    }

    // The theme switch's rebuild: the new shell follows the store (a save while another page shows, then opened; a save while it shows).
    static void AfterRebuild(AppTheme theme)
    {
        var (old, store, drafts) = Built(theme);
        Open(old);
        var other = theme == AppTheme.Outlast ? AppTheme.Modern : AppTheme.Outlast;
        var next = ShellSetup.Rebuild(old, Settings(other), Strings.Current.Language, Shells.NullPicks, s => Shells.PreviewBind(s, store, drafts));
        Need(store.Put(Code("812812")) is null, "the save failed");
        Open(next);
        Expect(next, 1, 1, "opened after a save, after the rebuild");
        Need(store.Put(Code("813813")) is null, "the second save failed");
        Expect(next, 2, 2, "a save while it shows, after the rebuild");
    }

    // A language switch re-texts the page; it still follows the store (the row's name in the new language).
    static void AfterLanguage(AppTheme theme)
    {
        var (shell, store, _) = Built(theme);
        Open(shell);
        UiLanguage.Use(Locales.English);
        shell.ApplyLanguage();
        Need(store.Put(Code("812812")) is null, "the save failed");
        Expect(shell, 1, 1, "a save while it shows, after a language switch");
    }

    // A sign-in brings the community codes (SetCommunity) while İstatistik shows; an own save after it counts too.
    static void AfterSignIn(AppTheme theme)
    {
        var (shell, store, _) = Built(theme);
        Open(shell);
        store.SetCommunity(AnswerTable.Empty.Put(Code("700700")).Put(new AnswerEntry("RES_MT01", "296296", "714", "Easy", At)));
        Expect(shell, 2, 1, "the community codes of a sign-in while it shows");
        Need(store.Put(Code("812812")) is null, "the save failed");
        Expect(shell, 3, 2, "an own save after the sign-in");
    }

    // The owner's record: saved with no seed. It is one Win the Truth code: the row shows 1, the total 1.
    static void SeedlessCounts(AppTheme theme)
    {
        var (shell, _, _) = Built(theme, AnswerTable.Empty.Put(Code("")));
        Open(shell);
        Expect(shell, 1, 1, "a seedless Win the Truth code");
        Need(!Shown(shell.Stats).Rows.ContainsKey(TrialCatalog.TrialName("RES_MT01")), "a trial without codes has a row");
    }

    // A community code without a seed names none of the trial's seeds: the page's total leaves it out (L28). An own one counts.
    static void CommunitySeedless(AppTheme theme)
    {
        var (shell, store, _) = Built(theme);
        Open(shell);
        store.SetCommunity(AnswerTable.Empty.Put(Code("")));
        Expect(shell, 0, 0, "a community sync with one seedless code");
        Need(store.Put(Code("", "2||Library.water.7|")) is null, "the save failed");
        Expect(shell, 1, 1, "an own seedless save after it");
    }

    // The owner's picture: a few codes, then his seedless Win the Truth record saved while Canlı durum shows, then İstatistik opened.
    static void Picture(string outDir)
    {
        var own = AnswerTable.Empty;
        foreach (var seed in new[] { "296296", "978978", "123123" }) own = own.Put(new AnswerEntry("RES_MT01", seed, "714", "Easy", At));
        own = own.Put(new AnswerEntry("TSR_MT01", "215215", "C01 I14 L25", "Normal", At));
        var (shell, store, _) = Built(AppTheme.Outlast, own);
        Need(store.Put(Code("")) is null, "the save failed");
        // Shown without the bars' growth (a picture of the grown page).
        shell.ShowTab(ShellTab.Stats);
        Expect(shell, 5, 1, "stats-after-save");
        KeysChecks.Save(shell, outDir, "stats-after-save");
    }
}
