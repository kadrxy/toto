using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// The in-process theme switch (ShellSetup.Rebuild) and the Tasarım theme cards.
// SWITCH-GATE switch-theme-modern and switch-theme-outlast: a shell over the preview lobby with its last trial, the update bar and the
// extra item, switched to the theme through ShellSetup.Rebuild and the lobby rendered again, draws the same PNG bytes as the shell built
// in that theme with the same state, on Ayarlar > Tasarım (<name>.png against <name>-ref.png).
// THEME-SWITCH ok|BAD <name>: the old shell is collected once the switch is done (one store and one draft store shared), also when the
// window, never shown and without the keyboard, remembers a part of it as its focused one, a typed draft survives, the extra item, the lock, the update bar and the consent move to the new shell, the new shell opens on Tasarım, quick entry
// follows the new Canlı durum, the design miniatures are built only when Tasarım shows (and never under Modern), and the two theme
// cards in ten languages (their names, the pick, the theme row's error inside the page).
// Writes only the four gate pictures into the <outDir> it is given.

/// <summary>The theme switch's checks.</summary>
static class ThemeChecks
{
    const string SampleLabel = "Ekstra";
    const string Full = "disk dolu";

    /// <summary>Runs the two theme gates (SWITCH-GATE lines, counted by <see cref="GateDiffs"/>) and every THEME-SWITCH check; returns the number of BAD lines.</summary>
    public static int Run(string outDir, string localesFolder)
    {
        var bad = 0;
        var previousLocales = Art.LocalesFolder;
        try
        {
            Art.LocalesFolder = localesFolder;
            UiLanguage.Use(Locales.Turkish);
            // A gate that throws is one BAD line (as a check is); the other gate and every check still run.
            foreach (var (from, to) in new[] { (AppTheme.Outlast, AppTheme.Modern), (AppTheme.Modern, AppTheme.Outlast) })
                bad += Report("gate-switch-theme-" + to.ToString().ToLowerInvariant(), () => Gate(outDir, from, to));
            var checks = new List<(string Name, Action Check)>
            {
                ("old-shell-collected", OldShellCollected),
                ("remembered-focus-lets-go", RememberedFocusLetsGo),
                ("drafts-survive", DraftsSurvive),
                ("extra-item-moves", ExtraItemMoves),
                ("lock-carried", LockCarried),
                ("update-bar-carried", UpdateBarCarried),
                ("opens-on-design", OpensOnDesign),
                ("quick-entry-follows", QuickEntryFollows),
                ("design-cards-lazy", DesignCardsLazy),
                ("failed-switch-keeps-shell", FailedSwitchKeepsShell),
                ("failed-switch-lets-go", FailedSwitchLetsGo),
            };
            foreach (var language in Locales.All) checks.Add(("theme-cards-" + language, () => ThemeCards(language)));
            foreach (var (name, check) in checks)
            {
                UiLanguage.Use(Locales.Turkish);
                bad += Report(name, check);
            }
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
        try { check(); }
        catch (Exception e) { problem = e is InvalidOperationException ? e.Message : e.GetType().Name + ": " + e.Message; }
        Console.WriteLine("THEME-SWITCH " + (problem is null ? "ok " : "BAD ") + name + (problem is null ? "" : " " + problem));
        return problem is null ? 0 : 1;
    }

    // --- SWITCH-GATE ---

    // Built in <from>, switched to <to> through Rebuild, the lobby rendered again; against the shell built in <to> with the same state.
    static void Gate(string outDir, AppTheme from, AppTheme to)
    {
        var name = "switch-theme-" + to.ToString().ToLowerInvariant();
        var last = PreviewData.Last(null);
        var (store, drafts) = Data();
        var old = Built(from, store, drafts);
        Lobby(old, last);
        old.Update.Show("1.4.0");
        old.SetExtraTab(SampleLabel, Art.Image(ArtNames.Group), Page());
        LayOut(old);
        var switched = ShellSetup.Rebuild(old, Settings(to), Locales.Turkish, Shells.NullPicks, s => Shells.PreviewBind(s, store, drafts));
        Lobby(switched, last);
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), Png(switched));
        Console.WriteLine(name + ".png");

        var (refStore, refDrafts) = Data();
        var direct = Built(to, refStore, refDrafts);
        Lobby(direct, last);
        direct.Update.Show("1.4.0");
        direct.SetExtraTab(SampleLabel, Art.Image(ArtNames.Group), Page());
        direct.Settings.ShowPage(SettingsPage.Design);
        direct.ShowTab(ShellTab.Settings);
        File.WriteAllBytes(Path.Combine(outDir, name + "-ref.png"), Png(direct));
        Console.WriteLine(name + "-ref.png");
        var same = File.ReadAllBytes(Path.Combine(outDir, name + ".png")).AsSpan()
            .SequenceEqual(File.ReadAllBytes(Path.Combine(outDir, name + "-ref.png")));
        GateDiffs.Report(same, name);
    }

    // --- THEME-SWITCH ---

    // After a Rebuild that shares one store and one draft store, nothing keeps the old shell: it is collected once the dispatcher has
    // run what was queued and a full collection ran.
    static void OldShellCollected()
    {
        var (store, drafts) = Data();
        var (old, next) = SwitchAway(store, drafts);
        Need(Collected(old), "the old shell is still alive after the switch");
        GC.KeepAlive(next);
        GC.KeepAlive(store);
        GC.KeepAlive(drafts);
    }

    static bool Collected(WeakReference held)
    {
        Drain();
        for (var i = 0; i < 3 && held.IsAlive; i++)
        {
            GC.Collect(2, GCCollectionMode.Forced, true, true);
            GC.WaitForPendingFinalizers();
            Drain();
        }
        return !held.IsAlive;
    }

    // A window keeps its focused part (here the sign-in gate's consent box) while another window has the keyboard. After UseShell the
    // window remembers nothing of the old shell, which is collected while the window lives. Control: with the shell only swapped in the
    // Viewbox the window still remembers the box. The window is never shown and nothing takes the system's focus.
    static void RememberedFocusLetsGo()
    {
        var (swapped, _, _) = SwitchedWindow((holder, shell) => ((Viewbox)holder.FindName("Scaler")).Child = shell);
        try
        {
            Need(FocusManager.GetFocusedElement(swapped) is CheckBox, "control: a window whose shell is only swapped remembers no focused part");
        }
        finally
        {
            swapped.Close();
        }
        var (window, old, next) = SwitchedWindow((holder, shell) => holder.UseShell(shell));
        try
        {
            Need(ReferenceEquals(window.Shell, next), "the window does not hold the new shell");
            Need(FocusManager.GetFocusedElement(window) is null, "the window remembers a " + FocusManager.GetFocusedElement(window)?.GetType().Name);
            Need(Collected(old), "the old shell is still alive in a window that remembered its consent box");
        }
        finally
        {
            window.Close();
        }
        GC.KeepAlive(next);
    }

    // A window on a locked Outlast shell that remembers the consent box, the shell switched to Modern and put in the window by <use>; in a
    // frame of its own so no local keeps the old shell.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static (MainWindow Window, WeakReference Old, ShellView Next) SwitchedWindow(Action<MainWindow, ShellView> use)
    {
        var (store, drafts) = Data();
        var old = Built(AppTheme.Outlast, store, drafts);
        old.Lock(AccessState.Login);
        var window = new MainWindow(old, false, UiScale.Auto);
        FocusManager.SetFocusedElement(window, (CheckBox)old.Access.FindName("ConsentCheck"));
        Need(FocusManager.GetFocusedElement(window) is CheckBox && !old.IsKeyboardFocusWithin, "the window does not remember the consent box, or the shell has the keyboard");
        var next = ShellSetup.Rebuild(old, Settings(AppTheme.Modern), Locales.Turkish, Shells.NullPicks, s => Shells.PreviewBind(s, store, drafts));
        use(window, next);
        return (window, new WeakReference(old), next);
    }

    // The old shell is built, shown on a trial with a code typed, laid out and switched, in a frame of its own so no local keeps it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static (WeakReference Old, ShellView Next) SwitchAway(AnswerStore store, DraftStore drafts)
    {
        var old = Built(AppTheme.Outlast, store, drafts);
        var run = EntryRun();
        old.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
        old.Live.HandleQuickKey(Key.D2);
        old.ShowTab(ShellTab.Settings);
        LayOut(old);
        var next = ShellSetup.Rebuild(old, Settings(AppTheme.Modern), Locales.Turkish, Shells.NullPicks, s => Shells.PreviewBind(s, store, drafts));
        LayOut(next);
        return (new WeakReference(old), next);
    }

    // A murder run with no saved code and "26" typed (the entry's draft "26_": the third digit open): the new shell's Canlı durum shows the
    // same run with the same draft in its entry.
    static void DraftsSurvive()
    {
        const string Typed = "26_";
        var (store, drafts) = Data();
        var old = Built(AppTheme.Outlast, store, drafts);
        var run = EntryRun();
        old.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
        old.Live.HandleQuickKey(Key.D2);
        old.Live.HandleQuickKey(Key.D6);
        Need(old.Live.Snapshot?.Draft == Typed, "the old shell's entry holds " + Show(old.Live.Snapshot?.Draft) + ", not " + Typed);
        var next = Switch(old, AppTheme.Modern, store, drafts);
        next.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
        Need(next.Live.Snapshot is { Entry: true } snap && snap.Draft == Typed,
            "the new shell's entry holds " + Show(next.Live.Snapshot?.Draft) + " (entry " + next.Live.Snapshot?.Entry + "), not " + Typed);
    }

    // The extra item's page moves into the new shell's host with its label and icon; the old shell's item is hidden and holds nothing.
    static void ExtraItemMoves()
    {
        var (store, drafts) = Data();
        var old = Built(AppTheme.Outlast, store, drafts);
        var page = Page();
        var icon = Art.Image(ArtNames.Group);
        old.SetExtraTab(SampleLabel, icon, page);
        var next = Switch(old, AppTheme.Modern, store, drafts);
        Need(ReferenceEquals(LogicalTreeHelper.GetParent(page), next.FindName("ExtraHost")), "the page's parent is not the new shell's extra host");
        Need(next.ExtraTab.Label == SampleLabel && ReferenceEquals(next.ExtraTab.Icon, icon) && ReferenceEquals(next.ExtraTab.Page, page),
            "the new shell's extra item is (" + Show(next.ExtraTab.Label) + ", " + next.ExtraTab.Icon + ", " + next.ExtraTab.Page + ")");
        Need(((UIElement)next.FindName("TabExtra")).Visibility == Visibility.Visible, "the new shell's extra item is not shown");
        Need(((UIElement)old.FindName("TabExtra")).Visibility == Visibility.Collapsed, "the old shell's extra item still shows");
        Need(old.ExtraTab.Page is null && ((ContentControl)old.FindName("ExtraHost")).Content is null, "the old shell still holds the page");
    }

    // A shell locked behind the access view on Offline gives the new shell the lock and its state; the new shell shows no page.
    static void LockCarried()
    {
        var (store, drafts) = Data();
        var old = Built(AppTheme.Outlast, store, drafts);
        old.Lock(AccessState.Offline);
        var next = Switch(old, AppTheme.Modern, store, drafts);
        Need(next.IsLocked, "the new shell is not locked");
        Need(next.Access.State == AccessState.Offline, "the new shell's access view shows " + next.Access.State);
        Need(next.Access.Visibility == Visibility.Visible && next.Settings.Visibility != Visibility.Visible, "the new shell shows a page behind the lock");
    }

    // The update bar's release and step (Şimdi yeniden başlat for 1.4.0) and the consent being due move to the new shell.
    static void UpdateBarCarried()
    {
        var (store, drafts) = Data();
        var old = Built(AppTheme.Outlast, store, drafts);
        old.Update.ShowReady("1.4.0");
        old.Consent.ShowBar();
        var next = Switch(old, AppTheme.Modern, store, drafts);
        var texts = Texts(next.Update);
        Need(next.Update.Visibility == Visibility.Visible, "the new shell's update bar is hidden");
        Need(texts.Contains(WindowText.UpdateReady("1.4.0")) && texts.Contains(WindowText.UpdateRestart),
            "the new shell's update bar shows: " + string.Join(" | ", texts));
        Need(next.Consent.IsDue, "the consent is not due on the new shell");
    }

    // The new shell opens on Ayarlar > Tasarım.
    static void OpensOnDesign()
    {
        var (store, drafts) = Data();
        var old = Built(AppTheme.Outlast, store, drafts);
        old.Settings.ShowPage(SettingsPage.General);
        old.ShowTab(ShellTab.Stats);
        var next = Switch(old, AppTheme.Modern, store, drafts);
        Need(((RadioButton)next.FindName("TabSettings")).IsChecked == true && next.Settings.Visibility == Visibility.Visible,
            "Ayarlar is not the shown page");
        Need(next.Settings.Page == SettingsPage.Design, "Ayarlar shows " + next.Settings.Page);
    }

    // Quick entry on the old Canlı durum with its mode open: after UseLive no mode key is held, and a save on the old view does not close
    // the mode opened on the new one.
    static void QuickEntryFollows()
    {
        var (store, drafts) = Data();
        var old = Built(AppTheme.Outlast, store, drafts);
        var run = EntryRun();
        old.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
        var fake = new FakeHotkeys();
        var quick = new QuickEntry(fake, old.Live);
        quick.Update(true, run, null, Clock.Now);
        Need(quick.Press(IslandKeys.OpenId, Clock.Now, true) && quick.View is not null, "F1 did not open the mode on the old view");
        Need(!NoModeKeys(fake), "the open mode holds no key");
        var next = Switch(old, AppTheme.Modern, store, drafts);
        quick.UseLive(next.Live);
        Need(NoModeKeys(fake) && quick.View is null, "a mode key is still held after UseLive: " + Held(fake));
        next.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
        quick.Update(true, run, null, Clock.Now);
        Need(quick.Press(IslandKeys.OpenId, Clock.Now, true) && quick.View is not null, "F1 did not open the mode on the new view");
        foreach (var key in new[] { Key.D2, Key.D6, Key.D6, Key.Enter }) old.Live.HandleQuickKey(key);
        Need(store.Table.Find(run.TrialId!, run.Seed!) is not null, "the save on the old view did not reach the store");
        Need(!NoModeKeys(fake) && quick.View is not null, "a save on the old view closed the mode opened on the new one");
        quick.Dispose();
    }

    // The Outlast shell builds its three design miniatures only when Tasarım first shows (Ayarlar opening on it, or Tasarım picked while
    // Ayarlar shows); the Modern shell has no design row at all.
    static void DesignCardsLazy()
    {
        var (store, drafts) = Data();
        var outlast = Built(AppTheme.Outlast, store, drafts);
        LayOut(outlast);
        Need(outlast.Settings.Design.DesignCardButtons.Count == 0, "the Outlast shell has " + outlast.Settings.Design.DesignCardButtons.Count + " design cards before Tasarım shows");
        outlast.ShowTab(ShellTab.Settings);
        Need(outlast.Settings.Design.DesignCardButtons.Count == 3, "Ayarlar opening on Tasarım built " + outlast.Settings.Design.DesignCardButtons.Count + " design cards");
        Need(((UIElement)outlast.Settings.Design.FindName("OutlastRow")).Visibility == Visibility.Visible, "the Outlast shell hides its design row");

        var later = Built(AppTheme.Outlast, store, drafts);
        later.Settings.ShowPage(SettingsPage.Layout);
        later.ShowTab(ShellTab.Settings);
        Need(later.Settings.Design.DesignCardButtons.Count == 0, "Ayarlar opening on Düzen built " + later.Settings.Design.DesignCardButtons.Count + " design cards");
        later.Settings.ShowPage(SettingsPage.Design);
        Need(later.Settings.Design.DesignCardButtons.Count == 3, "Tasarım picked built " + later.Settings.Design.DesignCardButtons.Count + " design cards");

        var modern = Built(AppTheme.Modern, store, drafts);
        modern.ShowTab(ShellTab.Settings);
        LayOut(modern);
        Need(modern.Settings.Design.DesignCardButtons.Count == 0, "the Modern shell built " + modern.Settings.Design.DesignCardButtons.Count + " design cards");
        Need(((UIElement)modern.Settings.Design.FindName("OutlastRow")).Visibility == Visibility.Collapsed, "the Modern shell shows the design row");
    }

    // A Rebuild whose bindData throws (the seam that exists) while the click had already picked Modern on the old shell: TryRebuild gives no
    // new shell and the error, the old shell stays usable and shows its own theme picked again with the error on the theme row, and the
    // application's resources hold the old shell's theme again (Rebuild had installed the new one before the throw).
    static void FailedSwitchKeepsShell()
    {
        var (store, drafts) = Data();
        var picks = Shells.NullPicks with { Theme = _ => null };
        var old = ShellSetup.Build(Settings(AppTheme.Outlast), Strings.Current.Language, picks);
        Shells.PreviewBind(old, store, drafts);
        old.ShowTab(ShellTab.Settings);
        LayOut(old);
        var page = old.Settings.Design;
        Click(page.ThemeCardButtons[0]);
        Need(page.PickedTheme == AppTheme.Modern, "the click did not pick Modern on the old shell");
        var next = ShellSetup.TryRebuild(old, Settings(AppTheme.Modern), Strings.Current.Language, picks,
            _ => throw new InvalidOperationException(Full), out var error);
        Need(next is null, "TryRebuild gave a shell for a bindData that threw");
        Need(error == Full, "the failure reason is " + Show(error));
        Need(AppThemes.Active == AppTheme.Outlast, "the resources hold " + AppThemes.Active + ", not the old shell's Outlast");
        Need(page.PickedTheme == AppTheme.Outlast && page.PickedThemeCards.SequenceEqual(new[] { AppTheme.Outlast }),
            "the old shell shows " + string.Join(", ", page.PickedThemeCards) + " picked");
        page.ShowThemeError(error);
        LayOut(old);
        var line = (TextBlock)page.FindName("ThemeError");
        Need(line.Visibility == Visibility.Visible && line.Text == WindowText.SaveFailed(Full), "the theme row's error shows " + Show(line.Text));
        var again = Switch(old, AppTheme.Modern, store, drafts);
        Need(AppThemes.Active == AppTheme.Modern && again.Settings.Design.PickedTheme == AppTheme.Modern, "a later switch from the kept shell did not work");
    }

    // A switch that fails after the new shell was bound (bindData throws once bound) or while it takes over (a handler on the new update
    // bar throws in Carry, after the extra item moved): the discarded shell let go of the shared store (no subscriber left over), the old
    // shell keeps its extra item (label, icon, page in its host, item shown), is not released (its keys still listen) and still follows
    // the store and the drafts (a typed draft shows in its entry).
    static void FailedSwitchLetsGo()
    {
        foreach (var stage in new[] { "bind", "carry" })
        {
            var (store, drafts) = Data();
            var picks = Shells.NullPicks;
            var old = ShellSetup.Build(Settings(AppTheme.Outlast), Strings.Current.Language, picks);
            Shells.PreviewBind(old, store, drafts);
            var page = Page();
            var icon = Art.Image(ArtNames.Group);
            old.SetExtraTab(SampleLabel, icon, page);
            old.ShowTab(ShellTab.Settings);
            LayOut(old);
            var before = Subscribers(store);
            var next = ShellSetup.TryRebuild(old, Settings(AppTheme.Modern), Strings.Current.Language, picks, s =>
            {
                Shells.PreviewBind(s, store, drafts);
                if (stage == "bind") throw new InvalidOperationException(Full);
                s.Update.SlotChanged += () => throw new InvalidOperationException(Full);
            }, out var error);
            Need(next is null && error == Full, stage + ": TryRebuild gave " + (next is null ? "no shell" : "a shell") + " and " + Show(error));
            var after = Subscribers(store);
            Need(after == before, stage + ": the store has " + after + " subscribers after the failed switch, " + before + " before it");
            Need(old.ExtraTab.Label == SampleLabel && ReferenceEquals(old.ExtraTab.Icon, icon) && ReferenceEquals(old.ExtraTab.Page, page),
                stage + ": the old shell's extra item is (" + Show(old.ExtraTab.Label) + ", " + old.ExtraTab.Icon + ", " + old.ExtraTab.Page + ")");
            Need(ReferenceEquals(LogicalTreeHelper.GetParent(page), old.FindName("ExtraHost")) && ((UIElement)old.FindName("TabExtra")).Visibility == Visibility.Visible,
                stage + ": the old shell's extra item or its page is gone");
            Need(old.Live.ListensToKeys, stage + ": the old shell's Canlı durum was released");
            var run = EntryRun();
            old.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
            old.Live.HandleQuickKey(Key.D2);
            Need(old.Live.Snapshot?.Draft == "2__", stage + ": the old shell's entry holds " + Show(old.Live.Snapshot?.Draft));
        }
    }

    // The number of handlers on the store's two change events (read from the event's backing fields).
    static int Subscribers(AnswerStore store) => new[] { "_changed", "_communityChanged" }.Sum(name =>
        (typeof(AnswerStore).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            ?? throw new InvalidOperationException("AnswerStore has no field " + name)).GetValue(store) is Delegate d ? d.GetInvocationList().Length : 0);

    // In <language>: two theme cards named Modern and Outlast, the shell's theme picked, a click on the other one calls the pick once (a
    // second click on it nothing), and a save error shows on the theme row: on the cards' line, beside them, inside the page.
    static void ThemeCards(string language)
    {
        UiLanguage.Use(language);
        var calls = new List<AppTheme>();
        var picks = Shells.NullPicks with { Theme = t => { calls.Add(t); return null; } };
        var shell = ShellSetup.Build(Settings(AppTheme.Outlast), language, picks);
        shell.ShowTab(ShellTab.Settings);
        LayOut(shell);
        var page = shell.Settings.Design;
        var cards = page.ThemeCardButtons;
        Need(cards.Count == 2, cards.Count + " theme cards");
        var names = cards.Select(c => AutomationProperties.GetName(c)).ToList();
        Need(names[0] == WindowText.ThemeModern && names[1] == WindowText.ThemeOutlast, "the cards are named " + string.Join(", ", names));
        Need(page.PickedTheme == AppTheme.Outlast, "the picked card is " + page.PickedTheme);
        Need(page.PickedThemeCards.SequenceEqual(new[] { AppTheme.Outlast }), "the cards showing picked: " + string.Join(", ", page.PickedThemeCards));
        Click(cards[0]);
        Click(cards[0]);
        Need(calls.SequenceEqual(new[] { AppTheme.Modern }), "the pick saw: " + string.Join(", ", calls));
        Need(page.PickedTheme == AppTheme.Modern, "after the click the picked card is " + page.PickedTheme);
        Need(page.PickedThemeCards.SequenceEqual(new[] { AppTheme.Modern }), "after the click the cards showing picked: " + string.Join(", ", page.PickedThemeCards));
        page.ShowThemeError(Full);
        LayOut(shell);
        var error = (TextBlock)page.FindName("ThemeError");
        Need(error.Visibility == Visibility.Visible && error.Text == WindowText.SaveFailed(Full), "the theme row's error shows " + Show(error.Text));
        var row = BoxIn((FrameworkElement)page.FindName("ThemeCards"), page);
        var label = BoxIn((FrameworkElement)page.FindName("ThemeLabel"), page);
        var line = BoxIn(error, page);
        var inside = new Rect(0, 0, page.ActualWidth, page.ActualHeight);
        Need(line.Width > 0 && Contains(inside, line), "the error " + line + " leaves the page " + inside);
        Need(line.Top >= row.Top - 0.5 && line.Bottom <= row.Bottom + 0.5, "the error " + line + " is not on the cards' line " + row);
        Need(!Overlaps(line, row) && !Overlaps(line, label), "the error " + line + " covers the cards " + row + " or the heading " + label);
        page.ShowThemeError(null);
        Need(error.Visibility != Visibility.Visible, "ShowThemeError(null) left the error up");
    }

    // --- helpers ---

    static AppSettings Settings(AppTheme theme) => new(DesignId.Design5, Theme: theme);

    static (AnswerStore Store, DraftStore Drafts) Data()
    {
        var store = PreviewData.CreateStore();
        store.SetCommunity(PreviewData.Community());
        return (store, PreviewData.CreateDrafts());
    }

    // The app's build of a shell in <theme> (ShellSetup.Build, picks that save nothing), bound as --preview binds it.
    static ShellView Built(AppTheme theme, AnswerStore store, DraftStore drafts)
    {
        var shell = ShellSetup.Build(Settings(theme), Strings.Current.Language, Shells.NullPicks);
        Shells.PreviewBind(shell, store, drafts);
        return shell;
    }

    static ShellView Switch(ShellView old, AppTheme theme, AnswerStore store, DraftStore drafts)
    {
        LayOut(old);
        var next = ShellSetup.Rebuild(old, Settings(theme), Strings.Current.Language, Shells.NullPicks, s => Shells.PreviewBind(s, store, drafts));
        LayOut(next);
        return next;
    }

    // RES_MT01 Insane 412412: the preview store has no code for it, so Canlı durum shows the entry.
    static TrialState EntryRun() => PreviewData.Cycle(Clock.Started)[3];

    // The lobby with the last trial's strip over the shell's own store (bound by PreviewBind).
    static void Lobby(ShellView shell, LastTrial last) =>
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive), null, null, Clock.Now, last);

    static UIElement Page() => new Border
    {
        Background = Brushes.Transparent,
        Child = new TextBlock { Text = SampleLabel, Foreground = Brushes.White, FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    };

    static bool NoModeKeys(FakeHotkeys fake) => fake.Held.Keys.All(k => k < 0x100);

    static string Held(FakeHotkeys fake) => string.Join(",", fake.Held.Keys.OrderBy(k => k).Select(k => k.ToString("X")));

    static string Show(string? text) => text is null ? "nothing" : "\"" + text + "\"";

    // Every TextBlock's text and every button's string content under <node> (its logical tree).
    static List<string> Texts(DependencyObject node)
    {
        var found = new List<string>();
        void Walk(DependencyObject at)
        {
            if (at is TextBlock { Text.Length: > 0 } text) found.Add(text.Text);
            if (at is ContentControl { Content: string content }) found.Add(content);
            foreach (var child in LogicalTreeHelper.GetChildren(at).OfType<DependencyObject>()) Walk(child);
        }
        Walk(node);
        return found;
    }

    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    static Rect BoxIn(FrameworkElement part, Visual ancestor) =>
        part.TransformToAncestor(ancestor).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));

    static bool Contains(Rect outer, Rect inner) =>
        inner.Left >= outer.Left - 0.5 && inner.Top >= outer.Top - 0.5 && inner.Right <= outer.Right + 0.5 && inner.Bottom <= outer.Bottom + 0.5;

    static bool Overlaps(Rect a, Rect b) => a.Left < b.Right - 0.5 && b.Left < a.Right - 0.5 && a.Top < b.Bottom - 0.5 && b.Top < a.Bottom - 0.5;

    // Everything the dispatcher has queued runs (posted focus moves, redraws, layout).
    static void Drain() => Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.SystemIdle, () => { });

    static void LayOut(ShellView shell)
    {
        var size = new Size(ShellFrame.DesignWidth, ShellFrame.DesignHeight);
        shell.Measure(size);
        shell.Arrange(new Rect(size));
        shell.UpdateLayout();
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    }

    static byte[] Png(ShellView shell)
    {
        LayOut(shell);
        var size = new Size(ShellFrame.DesignWidth, ShellFrame.DesignHeight);
        var bmp = new RenderTargetBitmap((int)Math.Round(size.Width * 2), (int)Math.Round(size.Height * 2), 192, 192, PixelFormats.Pbgra32);
        bmp.Render(shell);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    static void Need(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
