using System.IO;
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

// Offscreen render harness: draws the window's views with fake states to PNG files, so views can be checked
// without launching the app. Usage: RenderPreview <outDir> [assetsDir]. It writes only inside <outDir>, never
// creates App, MainWindow or a timer, and never reads a log. Every scene is in Turkish from the repo's locales/
// folder, except the language scenes (-en, -zh, -ar, -de, -es, -ru: that language from the start) and the nolocale-*
// scenes (an empty locales folder inside <outDir>: the compiled English). The switch gates then draw a language switch
// and the same state drawn in the target language from the start, and print SWITCH-GATE same|DIFF <name>. The frame
// checks draw the maximized window on 16:9, 5:4 and portrait work areas and print FRAME-GATE ok|BAD <name>.
// RenderPreview --compare <dirA> <dirB> [fromRow] compares two such folders pixel by pixel and writes nothing.
// The design width of a maximized window on a 1920 x 1032 work area (1340) and on a 3440 x 1392 one (1779).
const double WideWidth = 720 * 1920 / 1032.0;
const double UltraWidth = 720 * 3440 / 1392.0;
const string Usage = "Usage: RenderPreview <outDir> [assetsDir] | RenderPreview --compare <dirA> <dirB> [fromRow] | RenderPreview --icon <path>";
if (args.Length < 1)
{
    Console.Error.WriteLine(Usage);
    return 2;
}
if (args[0] == "--compare")
{
    int fromRow = 0;
    if (args.Length is < 3 or > 4 || (args.Length == 4 && (!int.TryParse(args[3], out fromRow) || fromRow < 0)))
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }
    return Compare(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), fromRow);
}

if (args[0] == "--icon")
{
    if (args.Length != 2)
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }
    // Writes exactly one file: the exe icon (assets/app.ico). The logo is drawn with WPF, so it needs an STA thread.
    string iconPath = Path.GetFullPath(args[1]);
    int iconExit = 0;
    var iconThread = new Thread(() =>
    {
        try { File.WriteAllBytes(iconPath, AppLogo.Ico()); Console.WriteLine(iconPath); }
        catch (Exception e) { Console.Error.WriteLine(e); iconExit = 1; }
    });
    iconThread.SetApartmentState(ApartmentState.STA);
    iconThread.Start();
    iconThread.Join();
    return iconExit;
}

string outDir = Path.GetFullPath(args[0]);
string assets = Path.GetFullPath(args.Length > 1 ? args[1] : Path.Combine("publish", "assets"));
int exit = 0;

var thread = new Thread(() =>
{
    try
    {
        Directory.CreateDirectory(outDir);
        Art.Folder = assets;
        foreach (var logoSize in AppLogo.IconSizes) File.WriteAllBytes(Path.Combine(outDir, $"logo-{logoSize}.png"), AppLogo.Png(logoSize));
        var locales = Path.Combine(RepoRoot(), "locales");
        foreach (var (name, build) in Scenes()) Render(outDir, name, build, locales);
        foreach (var (name, language, build) in LanguageScenes()) Render(outDir, name, build, locales, language);
        SwitchGates(outDir, locales);
        FrameChecks(outDir, locales);
        TruthChecks(locales);
        SeedlessChecks(locales);
        DraftChecks(locales);
        BroadcastChecks(locales);
        DecoderChecks(locales);
        SourceChecks(locales);
        BarChecks(locales);
        DataKeysChecks(locales);
        EdgeChecks(locales);
        var codeBad = CodeChecks(locales);
        var noLocales = Path.Combine(outDir, "nolocale");
        Directory.CreateDirectory(noLocales);
        if (Directory.EnumerateFileSystemEntries(noLocales).Any())
            throw new InvalidOperationException(noLocales + " must be empty: the nolocale scenes show what the app does with no locale file.");
        foreach (var (name, build) in NoLocaleScenes()) Render(outDir, name, build, noLocales);
        // Back to Turkish from the repo's locales: the cursor and art steps below must not run in the compiled English.
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        CursorChecks(outDir);
        NewArtSheet(outDir);
        if (codeBad > 0) throw new InvalidOperationException("CODE-CHECK: " + codeBad + " BAD line(s) above.");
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

// One scene: the language first (the views read their strings when they are built), then a fresh shell.
static void Render(string outDir, string name, Action<ShellView> build, string localesFolder, string language = Locales.Turkish)
{
    Art.LocalesFolder = localesFolder;
    UiLanguage.Use(language);
    var shell = new ShellView();
    Art.Apply(shell.Resources);
    build(shell);
    Save(shell, Path.Combine(outDir, name + ".png"));
    Console.WriteLine(name + ".png");
}

// The folder holding TrialsOverlay.sln, walking up from the harness's own folder.
static string RepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TrialsOverlay.sln"))) dir = dir.Parent;
    return dir?.FullName ?? throw new DirectoryNotFoundException("TrialsOverlay.sln not found above " + AppContext.BaseDirectory);
}

// Turkish asked for, no locale file found: the compiled English, upper-cased with English rules (EDIT, never EDİT),
// with no raw key and no blank label.
static IEnumerable<(string Name, Action<ShellView> Build)> NoLocaleScenes()
{
    yield return ("nolocale-lobby", s => Lobby(s, PreviewData.Last("978978")));
    yield return ("nolocale-trial-known-murder", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[2]));
}

static IEnumerable<(string Name, Action<ShellView> Build)> Scenes()
{
    // Every live scene in design 5 (the stage 1 names) and again in designs 6 and 7 (-d6, -d7).
    foreach (var (name, build) in LiveScenes())
    {
        yield return (name, build);
        yield return (name + "-d6", s => { s.Live.SetDesign(DesignId.Design6); build(s); });
        yield return (name + "-d7", s => { s.Live.SetDesign(DesignId.Design7); build(s); });
    }
    // Win the Truth: the saved code (four devices, two, partly saved) and the entry half done; then designs 6 and 7.
    foreach (var scene in TruthScenes()) yield return scene;
    foreach (var scene in NoCodeScenes()) yield return scene;
    // A half-typed murder code in design 5, then a switch: the 4 must still be there in the new design.
    yield return ("switch-mid-entry-d6", s => SwitchMidEntry(s, DesignId.Design6));
    yield return ("switch-mid-entry-d7", s => SwitchMidEntry(s, DesignId.Design7));
    // Typed text and a failed save in design 5, then 6, 7 and back to 5: must match trial-entry-error.png exactly.
    yield return ("switch-back-d5", s =>
    {
        EntryWithError(s);
        s.Live.SetDesign(DesignId.Design6);
        s.Live.SetDesign(DesignId.Design7);
        s.Live.SetDesign(DesignId.Design5);
    });
    // The last trial under the scene text and its view, in every design.
    foreach (var (name, build) in LastTrialScenes())
    {
        yield return (name, build);
        yield return (name + "-d6", s => { s.Live.SetDesign(DesignId.Design6); build(s); });
        yield return (name + "-d7", s => { s.Live.SetDesign(DesignId.Design7); build(s); });
    }
    // Release 1.3.0 (spec B, D): the source line and the vote row under a known code in every design: the own record, a
    // community code with its adder's badge (the caller voted up, or not at all), the archive (voted down); the gate
    // closed; a press; and the last trial view.
    foreach (var (name, build) in SourceScenes())
    {
        yield return (name, build);
        yield return (name + "-d6", s => { s.Live.SetDesign(DesignId.Design6); build(s); });
        yield return (name + "-d7", s => { s.Live.SetDesign(DesignId.Design7); build(s); });
    }
    // No seed in the log: the run's notepad with 1 and 6 typed (no seed row, the notes subtitle, no Kaydet) in every
    // design, and the lobby strip of a seedless last trial (the title alone, no code line).
    yield return ("trial-seedless-murder", SeedlessMurder);
    yield return ("trial-seedless-murder-d6", s => { s.Live.SetDesign(DesignId.Design6); SeedlessMurder(s); });
    yield return ("trial-seedless-murder-d7", s => { s.Live.SetDesign(DesignId.Design7); SeedlessMurder(s); });
    yield return ("scene-lobby-seedless-last", s => Lobby(s, PreviewData.Last(null)));
    // Drafts: killer 1 and weapon 6 typed in the live run, the trial ends, and its last trial view opens from the strip
    // with the entry as it was left (the cursor on ROOM, Kaydet disabled); then the same for a seedless run's notepad.
    yield return ("last-entry-draft", s => LastDraft(s, PreviewData.Last("296296"), "last-entry-draft"));
    yield return ("last-entry-draft-d6", s => { s.Live.SetDesign(DesignId.Design6); LastDraft(s, PreviewData.Last("296296"), "last-entry-draft-d6"); });
    yield return ("last-entry-draft-d7", s => { s.Live.SetDesign(DesignId.Design7); LastDraft(s, PreviewData.Last("296296"), "last-entry-draft-d7"); });
    yield return ("last-notes-seedless", s => LastDraft(s, PreviewData.Last(null), "last-notes-seedless"));
    yield return ("last-notes-seedless-d6", s => { s.Live.SetDesign(DesignId.Design6); LastDraft(s, PreviewData.Last(null), "last-notes-seedless-d6"); });
    yield return ("last-notes-seedless-d7", s => { s.Live.SetDesign(DesignId.Design7); LastDraft(s, PreviewData.Last(null), "last-notes-seedless-d7"); });
    yield return ("lobby-last-none", s => Lobby(s, PreviewData.Last("296296")));
    // A code typed and saved in the last trial view, then Geri: the strip must read "Şifre: 123".
    yield return ("lobby-last-saved", s =>
    {
        Lobby(s, PreviewData.Last("296296"));
        Click(s, WindowText.ShowLastTrial);
        foreach (var key in new[] { Key.D1, Key.D2, Key.D3, Key.Enter }) TypeKey(s, key, "lobby-last-saved");
        Click(s, WindowText.Back);
    });
    // A digit typed in the last trial view, then a design switch: the 4 and the Geri bar must move along.
    yield return ("last-trial-switch-d7", s =>
    {
        Lobby(s, PreviewData.Last("296296"));
        Click(s, WindowText.ShowLastTrial);
        TypeKey(s, Key.D4, "last-trial-switch-d7");
        s.Live.SetDesign(DesignId.Design7);
    });
    // A digit typed in the last trial view, then a live trial with another key starts: live view, empty entry.
    yield return ("last-trial-takeover", s =>
    {
        var last = PreviewData.Last("296296");
        Lobby(s, last);
        Click(s, WindowText.ShowLastTrial);
        TypeKey(s, Key.D4, "last-trial-takeover");
        var live = PreviewData.Cycle(Clock.Started)[3];
        s.Live.Render(LiveScreen.For(true, true, GameScene.TrialLoading, live), live, PreviewData.Network, Clock.Now, last);
    });
    // A digit typed in the last trial view, then a scene change (MainMenu) and an unreadable poll (Empty): the view,
    // its frozen card and the 4 must all stay.
    yield return ("last-trial-scene-change", s =>
    {
        var last = PreviewData.Last("296296");
        Lobby(s, last);
        Click(s, WindowText.ShowLastTrial);
        TypeKey(s, Key.D4, "last-trial-scene-change");
        s.Live.Render(LiveScreen.For(true, true, GameScene.MainMenu, TrialState.Inactive), null, null, Clock.Now, last);
        s.Live.Render(LiveScreen.For(true, false, GameScene.MainMenu, TrialState.Inactive), null, null, Clock.Now, last);
        _ = FindButton(s, WindowText.Back) ?? throw new InvalidOperationException("last-trial-scene-change: the last trial view closed.");
    });
    // The save button with its hover look in design 5 and its press look in design 7 (Motion.Show, no animation).
    yield return ("trial-entry-murder-hover", s => MurderButton(s, "trial-entry-murder-hover", MotionState.Hover));
    yield return ("trial-entry-murder-pressed-d7", s =>
    {
        s.Live.SetDesign(DesignId.Design7);
        MurderButton(s, "trial-entry-murder-pressed-d7", MotionState.Pressed);
    });
    // A Beguile symbol key with its hover look in design 5 and its press look in design 7.
    yield return ("trial-entry-beguile-hover", s => BeguileKey(s, "trial-entry-beguile-hover", MotionState.Hover));
    yield return ("trial-entry-beguile-pressed-d7", s =>
    {
        s.Live.SetDesign(DesignId.Design7);
        BeguileKey(s, "trial-entry-beguile-pressed-d7", MotionState.Pressed);
    });
    yield return ("buttons", ButtonsSheet);
    // The Decoder's shared parts (task 4): the keypads and the stations on the live page's background, then on paper.
    yield return ("decoder-parts", s => DecoderParts(s, CodeLook.Dark));
    yield return ("decoder-parts-paper", s => DecoderParts(s, CodeLook.Paper));
    yield return ("credits", s => s.ShowTab(ShellTab.Credits));
    // The longest footers wrap to three lines; Render puts Turkish back before the next scene.
    yield return ("credits-de", s =>
    {
        UiLanguage.Use("de-DE");
        s.ApplyLanguage();
        s.ShowTab(ShellTab.Credits);
    });
    // Release 1.3.0, Emeği geçenler with contributors (spec E): 3, 30 and 100 people at the top, at the Katkı verenler
    // block (-list) and at the end, at 1120 and on a maximized 1920 x 1032 work area (-wide: 1340 design width; -ultra:
    // 3440 x 1392, 1779). "credits" above is the offline page (no contributors, no owner). With 1 or 2 people the
    // podium holds only those (2-1 centred, or #1 alone) and there is no ranked list.
    yield return ("credits-1-list", s => CreditsScene(s, 1, "list"));
    yield return ("credits-2-list", s => CreditsScene(s, 2, "list"));
    yield return ("credits-3", s => CreditsScene(s, 3));
    yield return ("credits-3-list", s => CreditsScene(s, 3, "list"));
    yield return ("credits-30", s => CreditsScene(s, 30));
    yield return ("credits-30-list", s => CreditsScene(s, 30, "list"));
    yield return ("credits-30-end", s => CreditsScene(s, 30, "end"));
    yield return ("credits-100-list", s => CreditsScene(s, 100, "list"));
    yield return ("credits-100-end", s => CreditsScene(s, 100, "end"));
    yield return ("credits-0-wide", s => CreditsScene(s, 0, width: WideWidth));
    yield return ("credits-3-wide-list", s => CreditsScene(s, 3, "list", WideWidth));
    yield return ("credits-30-wide", s => CreditsScene(s, 30, width: WideWidth));
    yield return ("credits-30-wide-list", s => CreditsScene(s, 30, "list", WideWidth));
    yield return ("credits-100-wide-end", s => CreditsScene(s, 100, "end", WideWidth));
    yield return ("credits-100-ultra-list", s => CreditsScene(s, 100, "list", UltraWidth));
    // The title bar normal (the middle caption button a square) and maximized (two squares) with the pages on the wide
    // shell: each keeps its content centred at 1120, the page art keeps its 1120 size (its edges fade).
    yield return ("shell-normal", s => s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive)));
    yield return ("shell-maximized", s => Maximized(s, () => s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive))));
    yield return ("shell-maximized-ultra", s => Maximized(s, () => s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive)), UltraWidth));
    yield return ("wide-trial-known-murder", s => Maximized(s, () => ShowTrial(s, PreviewData.Cycle(Clock.Started)[2])));
    yield return ("wide-trial-known-murder-d6", s => Maximized(s, () => { s.Live.SetDesign(DesignId.Design6); ShowTrial(s, PreviewData.Cycle(Clock.Started)[2]); }));
    yield return ("wide-trial-known-murder-d7", s => Maximized(s, () => { s.Live.SetDesign(DesignId.Design7); ShowTrial(s, PreviewData.Cycle(Clock.Started)[2]); }));
    yield return ("wide-stats", s => Maximized(s, () => StatsScene(s, StatsTable(("RES_MT01", 914), ("TSR_MT01", 916), ("CHJ_MT02", 882)))));
    yield return ("wide-settings", s => Maximized(s, () => SettingsScene(s, Sample(), null, false, page: SettingsPage.General)));
    yield return ("wide-access-locked", s => Maximized(s, () => { s.ShowTab(ShellTab.Settings); s.Lock(AccessState.Login); }));
    yield return ("wide-update-bar", s => Maximized(s, () =>
    {
        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        s.Update.ShowReady("1.3.0");
    }));
    // The Stats tab: five trials with entries, none, and every code trial with entries (scrolled to the last chips).
    yield return ("stats", s => StatsScene(s, StatsTable(("RES_MT01", 914), ("TSR_MT01", 916), ("CHJ_MT02", 882), ("FPI_MT01", 793), ("MHS_MT01", 11))));
    yield return ("stats-empty", s => StatsScene(s, AnswerTable.Empty));
    yield return ("stats-full", s =>
    {
        var counts = new List<(string, int)>();
        var codeTrials = TrialCatalog.Ids.Where(id => !PuzzleCatalog.ShowsPanel(PuzzleCatalog.For(id))).ToArray();
        for (var i = 0; i < codeTrials.Length; i++) counts.Add((codeTrials[i], i + 1));
        counts.Add(("XYZ_MT09", 1));
        counts.Add(("TSR_MT02", 1));
        StatsScene(s, StatsTable(counts.ToArray()));
        s.Stats.ScrollToEnd();
    });
    // Release 1.3.0: the Katkı verenler card under the coverage (the first ten of 30, three, none) after a codes sync,
    // scrolled to the end; then a sign-out empties the list and the card goes.
    yield return ("stats-contributors-10", s => StatsContributors(s, 30));
    yield return ("stats-contributors-3", s => StatsContributors(s, 3));
    yield return ("stats-contributors-0", s => StatsContributors(s, 0));
    yield return ("stats-contributors-signout", s => StatsContributors(s, 30).SetCommunity(CommunityCodes.Empty));
    // Emeği geçenler fed through the store (the codes sync's contributors and owner): must match credits-30; a sign-out
    // hides the block again: must match credits.
    yield return ("credits-store", s => CreditsStore(s, signOut: false));
    yield return ("credits-store-signout", s => CreditsStore(s, signOut: true));
    yield return ("settings-list", s => SettingsScene(s, Sample(), null, false, page: SettingsPage.Data));
    yield return ("settings-empty", s => SettingsScene(s, AnswerTable.Empty, null, false, page: SettingsPage.Data));
    yield return ("settings-broken", s => SettingsScene(s, AnswerTable.Empty, "answers.broken-20261206-143205.json", false, page: SettingsPage.Data));
    yield return ("settings-design", s => SettingsScene(s, Sample(), null, false, DesignId.Design6));
    yield return ("settings-list-codes", s => SettingsScene(s, CodeFormats.Table(), null, false, page: SettingsPage.Data));
    yield return ("settings-locked", s => SettingsScene(s, Sample(), null, true, page: SettingsPage.Data));
    // Genel: Turkce and the game cursor picked; then the same page after a language pick whose save failed.
    yield return ("settings-general", s => SettingsScene(s, Sample(), null, false, page: SettingsPage.General));
    yield return ("settings-general-error", s =>
    {
        SettingsScene(s, Sample(), null, false, page: SettingsPage.General, pickLanguage: _ => "disk dolu");
        Click(s, Locales.NativeName(Locales.English));
    });
    // Online access: the locked window in every state, the update bar over the live page, and Genel with an account row.
    foreach (var (name, state) in new[] { ("access-login", AccessState.Login), ("access-waiting", AccessState.Waiting), ("access-norole", AccessState.NoRole),
        ("access-offline", AccessState.Offline), ("access-expired", AccessState.Expired), ("access-noserver", AccessState.NoServer) })
        yield return (name, s => { s.Access.Visibility = Visibility.Visible; s.Access.Show(state); });
    // Release 1.3.0: the longer no-role and consent texts wrap inside the card (English, the longest languages, Arabic).
    foreach (var (suffix, language) in new[] { ("en", Locales.English), ("de", "de-DE"), ("ru", "ru-RU"), ("ar", "ar-SA") })
        foreach (var (name, state) in new[] { ("access-login", AccessState.Login), ("access-norole", AccessState.NoRole) })
            yield return (name + "-" + suffix, s =>
            {
                UiLanguage.Use(language);
                s.ApplyLanguage();
                s.Access.Visibility = Visibility.Visible;
                s.Access.Show(state);
            });
    yield return ("update-bar", s =>
    {
        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        s.Update.Show("1.1.0");
    });
    // Release 1.3.3: the update downloading by itself (no button), in Turkish and in the longest language.
    yield return ("update-downloading", s =>
    {
        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        s.Update.ShowDownloading("1.3.3");
    });
    yield return ("update-downloading-fr", s =>
    {
        UiLanguage.Use("fr-FR");
        s.ApplyLanguage();
        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        s.Update.ShowDownloading("1.3.3");
    });
    // Release 1.2.0: the update downloaded and staged (Şimdi yeniden başlat), in Turkish and in the longest language.
    yield return ("update-ready", s =>
    {
        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        s.Update.ShowReady("1.2.0");
    });
    yield return ("update-ready-fr", s =>
    {
        UiLanguage.Use("fr-FR");
        s.ApplyLanguage();
        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        s.Update.ShowReady("1.2.0");
    });
    // Release 1.3.0 (review I1): the consent bar for a 1.2.0 session over the live page; with the ready update bar up it
    // waits behind it (one bar slot, review S2d-r2 I1: consent-update-bars shows the update bar only); the long languages
    // wrap it onto two lines (language scenes).
    yield return ("consent-bar", ConsentBar);
    yield return ("consent-update-bars", s =>
    {
        ConsentBar(s);
        s.Update.ShowReady("1.3.0");
    });
    yield return ("consent-bar-trial", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[2]);
        s.Consent.ShowBar();
    });
    // Final review M3: the consent bar over a known code with its vote row, and over design 7's entry; the live layout
    // scales down to the room left under the bar (the German text takes two lines: language scenes).
    foreach (var (suffix, design) in new[] { ("", DesignId.Design5), ("-d6", DesignId.Design6), ("-d7", DesignId.Design7) })
        yield return ("consent-bar-known" + suffix, s => ConsentKnown(s, design));
    yield return ("consent-bar-entry-d7", s => ConsentEntry(s, DesignId.Design7));
    yield return ("settings-general-account", s =>
    {
        SettingsScene(s, Sample(), null, false, page: SettingsPage.General);
        s.Settings.SetAccount("Kadrxy");
    });
    // The gate as the app wires it: locked over a live page with Ayarlar picked (tabs dim, no page, no underline), a
    // state change while locked, and the same window opened again (Canlı durum, as scene-lobby draws it).
    yield return ("access-locked", s =>
    {
        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        s.ShowTab(ShellTab.Settings);
        s.Lock(AccessState.Login);
    });
    yield return ("access-locked-waiting", s =>
    {
        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        s.Lock(AccessState.Login);
        s.Lock(AccessState.Waiting);
    });
    yield return ("access-unlocked", s =>
    {
        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        s.ShowTab(ShellTab.Settings);
        s.Lock(AccessState.NoRole);
        s.Unlock();
    });
    // Veriler with community codes arriving after the page was bound: the count line at the end of the result row.
    yield return ("settings-list-community", s => SettingsScene(s, Sample(), null, false, page: SettingsPage.Data, community: CommunitySample()));
    yield return ("settings-list-community-result", s =>
    {
        SettingsScene(s, Many(40), null, false, page: SettingsPage.Data, community: CommunitySample());
        s.Settings.ShowSaveFailed("The process cannot access the file because it is being used by another process, so this long reason wraps.");
    });
    // Forty saved codes: the list scrolls inside its height, the action card and the result line stay in view.
    yield return ("settings-list-many", s => SettingsScene(s, Many(40), null, false, page: SettingsPage.Data));
    // A long, wrapped result line (a failed save) under the action card.
    yield return ("settings-list-many-result", s =>
    {
        SettingsScene(s, Many(40), null, false, page: SettingsPage.Data);
        s.Settings.ShowSaveFailed("The process cannot access the file because it is being used by another process, so this long reason wraps.");
    });
}

// Scenes drawn in another language from the start (the app started with that language saved): the live screen in all
// three designs, the Genel and Veriler pages and Emeği geçenler in English, Chinese and Arabic; and the trial view and
// the lobby strip in the languages whose labels were shortened to fit (German, Spanish, Russian).
static IEnumerable<(string Name, string Language, Action<ShellView> Build)> LanguageScenes()
{
    var scenes = Scenes().ToDictionary(scene => scene.Name, scene => scene.Build, StringComparer.Ordinal);
    // Release 1.3.0: Emeği geçenler with contributors and the maximized shell, in English and Arabic.
    string[] credits =
    {
        "credits-3", "credits-30", "credits-30-list", "credits-30-end", "credits-0-wide", "credits-30-wide",
        "credits-30-wide-list", "shell-maximized",
    };
    foreach (var (suffix, language) in new[] { ("en", Locales.English), ("ar", "ar-SA") })
        foreach (var name in credits) yield return (name + "-" + suffix, language, scenes[name]);
    // Release 1.3.0 (review I1): the consent bar in Arabic and in the long languages, alone and under the update bar.
    foreach (var (suffix, language) in new[] { ("ar", "ar-SA"), ("de", "de-DE"), ("fr", "fr-FR"), ("ru", "ru-RU"), ("en", Locales.English) })
    {
        yield return ("consent-bar-" + suffix, language, scenes["consent-bar"]);
        yield return ("consent-update-bars-" + suffix, language, scenes["consent-update-bars"]);
    }
    foreach (var name in new[] { "consent-bar-known", "consent-bar-known-d6", "consent-bar-known-d7", "consent-bar-entry-d7" })
        yield return (name + "-de", "de-DE", scenes[name]);
    // Under the German consent bar (two lines) the scaled layout's page still spans the live page edge to edge, no strips
    // at its sides (2026-12-08): every live state in every design, normal (bar-) and maximized (bar-wide-).
    foreach (var state in new[] { "lobby-last-known", "trial-known-murder", "trial-known-broadcast", "trial-entry-freetext", "trial-nocode" })
        foreach (var suffix in new[] { "", "-d6", "-d7" })
        {
            var build = scenes[state + suffix];
            yield return ("bar-" + state + suffix + "-de", "de-DE", s =>
            {
                build(s);
                s.Consent.ShowBar();
            });
            yield return ("bar-wide-" + state + suffix + "-de", "de-DE", s => Maximized(s, () =>
            {
                build(s);
                s.Consent.ShowBar();
            }));
        }
    // Release 1.3.0: the source line, the badge and the vote row in every design, and the İstatistik card, in English and
    // Arabic (the line's text flows right to left, the badge and the row stay left to right); the long languages too.
    string[] sources =
    {
        "source-murder-by-up", "source-murder-by-up-d6", "source-murder-by-up-d7", "source-broadcast-archive-down",
        "source-broadcast-archive-down-d6", "source-broadcast-archive-down-d7", "source-freetext-by-none", "source-freetext-by-none-d7",
        "source-murder-own", "last-source-broadcast-by-up", "stats-contributors-10",
        // Review R1, R4: a 64-character adder's name ends in an ellipsis inside every design; right to left in design 6.
        "source-murder-long-name", "source-murder-long-name-d6", "source-murder-long-name-d7", "source-broadcast-long-name-d6",
    };
    foreach (var (suffix, language) in new[] { ("en", Locales.English), ("ar", "ar-SA") })
        foreach (var name in sources) yield return (name + "-" + suffix, language, scenes[name]);
    string[] sourcesFit =
    {
        "source-murder-by-up", "source-murder-by-up-d6", "source-murder-by-up-d7", "source-broadcast-by-up",
        "source-murder-long-name-d7", "source-broadcast-long-name",
    };
    foreach (var (suffix, language) in new[] { ("de", "de-DE"), ("ru", "ru-RU") })
        foreach (var name in sourcesFit) yield return (name + "-" + suffix, language, scenes[name]);
    string[] wide =
    {
        "scene-lobby", "lobby-last-known", "trial-known-murder", "trial-known-murder-d6", "trial-known-murder-d7",
        "trial-entry-error", "trial-known-broadcast", "trial-known-broadcast-d6", "trial-known-broadcast-d7",
        "last-trial-broadcast", "settings-general", "settings-list", "credits",
        "trial-nocode", "lobby-last-nocode", "lobby-last-nocode-d7", "settings-list-community", "access-locked",
    };
    // The long languages: the murder rows and, for the floor labels (PLANTAS SUPERIORES), the Win the Truth entry.
    string[] fit =
    {
        "trial-known-murder", "trial-known-murder-d6", "trial-known-murder-d7", "lobby-last-known",
        "trial-entry-truth", "trial-entry-truth-d6", "trial-entry-truth-d7", "trial-known-broadcast",
        "trial-nocode", "trial-nocode-d6", "trial-nocode-d7", "lobby-last-nocode", "lobby-last-nocode-d6", "lobby-last-nocode-d7",
    };
    foreach (var (suffix, language) in new[] { ("en", Locales.English), ("zh", "zh-CN"), ("ar", "ar-SA") })
        foreach (var name in wide) yield return (name + "-" + suffix, language, scenes[name]);
    // The Decoder scenes (known and entry, three trials, three designs) in German (the longest labels) and Arabic.
    foreach (var (suffix, language) in new[] { ("de", "de-DE"), ("ar", "ar-SA") })
        foreach (var name in DecoderSceneNames()) yield return (name + "-" + suffix, language, scenes[name]);
    foreach (var (suffix, language) in new[] { ("de", "de-DE"), ("es", "es-ES"), ("ru", "ru-RU") })
        foreach (var name in fit) yield return (name + "-" + suffix, language, scenes[name]);
}

// Each gate draws <name>.png (built in Turkish, then switched like a pick in Genel does) and <name>-ref.png (the same
// steps, in the target language from the start). The two must be the same PNG bytes: a switch leaves nothing stale.
// The maximized window on work areas of three shapes, laid out as MainWindow does it: the shell (ShellFrame.Maximized's
// design width) in a Viewbox top-aligned in the area, with the caption area tinted red over it. FRAME-GATE ok: the shell
// starts at the top, is as wide as the area and the title bar's bottom edge is the caption area's bottom edge (I1: a
// 5:4 or portrait area must not push the title bar below the caption area).
static void FrameChecks(string outDir, string localesFolder)
{
    Art.LocalesFolder = localesFolder;
    UiLanguage.Use(Locales.Turkish);
    var areas = new[]
    {
        ("frame-maximized-16x9", 1920.0, 1032.0),
        ("frame-maximized-5x4", 1280.0, 984.0),
        ("frame-maximized-portrait", 1080.0, 1872.0),
    };
    foreach (var (name, width, height) in areas)
    {
        var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), width, height);
        var shell = new ShellView();
        Art.Apply(shell.Resources);
        shell.ShowMaximized(true);
        shell.Width = frame.DesignWidth;
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        var root = new Grid { Width = width, Height = height, Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x0E, 0x12)) };
        root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Child = shell });
        root.Children.Add(new System.Windows.Shapes.Rectangle
        {
            Height = frame.CaptionHeight, VerticalAlignment = VerticalAlignment.Top,
            Fill = new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0x30, 0x30)),
        });
        var size = new Size(width, height);
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        root.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
        var toRoot = shell.TransformToAncestor(root);
        var topLeft = toRoot.Transform(new Point(0, 0));
        var barBottom = toRoot.Transform(new Point(0, ShellFrame.CaptionHeight));
        var topRight = toRoot.Transform(new Point(frame.DesignWidth, 0));
        var ok = Math.Abs(topLeft.Y) < 0.5 && Math.Abs(barBottom.Y - frame.CaptionHeight) < 0.5
            && Math.Abs(topRight.X - topLeft.X - width) < 0.5;
        Console.WriteLine($"FRAME-GATE {(ok ? "ok" : "BAD")} {name} (bar bottom {barBottom.Y:0.##}, caption {frame.CaptionHeight:0.##})");
        var bmp = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = File.Create(Path.Combine(outDir, name + ".png"));
        encoder.Save(stream);
        Console.WriteLine(name + ".png");
    }
}

static void SwitchGates(string outDir, string localesFolder)
{
    foreach (var (name, switched, language, direct) in Gates())
    {
        Render(outDir, name, switched, localesFolder);
        Render(outDir, name + "-ref", direct, localesFolder, language);
        var same = File.ReadAllBytes(Path.Combine(outDir, name + ".png")).AsSpan()
            .SequenceEqual(File.ReadAllBytes(Path.Combine(outDir, name + "-ref.png")));
        Console.WriteLine("SWITCH-GATE " + (same ? "same" : "DIFF") + " " + name);
    }
}

static IEnumerable<(string Name, Action<ShellView> Switched, string Language, Action<ShellView> Direct)> Gates()
{
    // Typed text in a Düzelt entry and a failed save: the text, the entry and the error line survive, re-texted.
    yield return ("switch-lang-en", s =>
    {
        EditWithError(s);
        Switch(s, Locales.English);
    }, Locales.English, EditWithError);
    // Right to left and back: the lobby text and the last trial's strip come back exactly as they were.
    yield return ("switch-lang-ar-tr", s =>
    {
        Lobby(s, PreviewData.Last("978978"));
        Switch(s, "ar-SA");
        Switch(s, Locales.Turkish);
    }, Locales.Turkish, s => Lobby(s, PreviewData.Last("978978")));
    // A click on English in Genel, wired the way the app wires it (no save here).
    yield return ("switch-settings-en", s =>
    {
        SettingsScene(s, Sample(), null, false, page: SettingsPage.General, pickLanguage: id =>
        {
            Switch(s, id);
            return null;
        });
        Click(s, Locales.NativeName(Locales.English));
    }, Locales.English, s => SettingsScene(s, Sample(), null, false, page: SettingsPage.General));
    // The design cards' miniatures follow the language too.
    yield return ("switch-lang-design-en", s =>
    {
        SettingsScene(s, Sample(), null, false, DesignId.Design6);
        Switch(s, Locales.English);
    }, Locales.English, s => SettingsScene(s, Sample(), null, false, DesignId.Design6));
    // A Beguile entry half done (moon on monitor 1, monitor 2 active): the symbols and the active monitor stay.
    yield return ("switch-lang-beguile-en", s =>
    {
        BeguileMidEntry(s);
        Switch(s, Locales.English);
    }, Locales.English, BeguileMidEntry);
    // The Decoder entry half done (Eye 615, Skull 482, Spiral 20, the fourth box active): stations, keypad and draft re-text.
    yield return ("switch-decoder", s =>
    {
        DecoderMidEntry(s, 17);
        Switch(s, "ar-SA");
    }, "ar-SA", s => DecoderMidEntry(s, 17));
    // A Win the Truth entry half done: the entries, the picked room, the round labels and the floor labels follow.
    yield return ("switch-lang-truth-en", s =>
    {
        TruthMidEntry(s);
        Switch(s, Locales.English);
    }, Locales.English, TruthMidEntry);
    // The saved broadcast panel (spec A): the source line in its side column re-texts and wraps right to left in place.
    yield return ("switch-lang-broadcast-ar", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[4]);
        Switch(s, "ar-SA");
    }, "ar-SA", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[4]));
    // Release 1.3.0: the source line with the adder's badge and the vote row re-text in place; the archive line and its
    // row in design 6; the İstatistik card's counts.
    yield return ("switch-lang-source-ar", s =>
    {
        ShowSource(s, PreviewData.Cycle(Clock.Started)[2], Sources.ByUp);
        Switch(s, "ar-SA");
    }, "ar-SA", s => ShowSource(s, PreviewData.Cycle(Clock.Started)[2], Sources.ByUp));
    yield return ("switch-lang-source-d6-en", s =>
    {
        s.Live.SetDesign(DesignId.Design6);
        ShowSource(s, PreviewData.Cycle(Clock.Started)[4], Sources.ArchiveDown);
        Switch(s, Locales.English);
    }, Locales.English, s =>
    {
        s.Live.SetDesign(DesignId.Design6);
        ShowSource(s, PreviewData.Cycle(Clock.Started)[4], Sources.ArchiveDown);
    });
    yield return ("switch-lang-stats-ar", s =>
    {
        StatsContributors(s, 30);
        Switch(s, "ar-SA");
    }, "ar-SA", s => StatsContributors(s, 30));
    // Review I1: the consent bar and the update bar re-text in place (German wraps the consent text).
    yield return ("switch-lang-consent-de", s =>
    {
        ConsentBar(s);
        s.Update.ShowReady("1.3.0");
        Switch(s, "de-DE");
    }, "de-DE", s =>
    {
        ConsentBar(s);
        s.Update.ShowReady("1.3.0");
    });
    yield return ("switch-soon", s =>
    {
        ShowTrial(s, SoonState());
        Switch(s, "de-DE");
    }, "de-DE", s => ShowTrial(s, SoonState()));
    yield return ("switch-lang-consent-ar", s =>
    {
        ConsentBar(s);
        Switch(s, "ar-SA");
    }, "ar-SA", ConsentBar);
    // 2026-12-08: under a bar the scaled layout hides its own page and the live page draws the full page behind it. A
    // bar that goes gives back the page untouched (each design); a design switch and a language switch under the bar
    // move the full page to the new layout (design 7's desk comes and goes).
    foreach (var (suffix, design) in new[] { ("d5", DesignId.Design5), ("d6", DesignId.Design6), ("d7", DesignId.Design7) })
        yield return ("switch-bar-gone-" + suffix, s =>
        {
            KnownSource(s, design);
            s.Consent.ShowBar();
            LayOut(s);
            if (s.Live.LayoutScale == 1) throw new InvalidOperationException("switch-bar-gone-" + suffix + ": the layout is not scaled under the bar.");
            s.Consent.HideBar();
        }, Locales.Turkish, s => KnownSource(s, design));
    yield return ("switch-bar-design-d7", s =>
    {
        ConsentKnown(s, DesignId.Design5);
        LayOut(s);
        s.Live.SetDesign(DesignId.Design7);
    }, Locales.Turkish, s => ConsentKnown(s, DesignId.Design7));
    yield return ("switch-bar-design-d5", s =>
    {
        ConsentKnown(s, DesignId.Design7);
        LayOut(s);
        s.Live.SetDesign(DesignId.Design5);
    }, Locales.Turkish, s => ConsentKnown(s, DesignId.Design5));
    yield return ("switch-bar-lang-d7-de", s =>
    {
        ConsentKnown(s, DesignId.Design7);
        LayOut(s);
        Switch(s, "de-DE");
    }, "de-DE", s => ConsentKnown(s, DesignId.Design7));
}

// A community code with its adder and vote row (RES 978978) in <design>, no bar.
static void KnownSource(ShellView shell, DesignId design)
{
    shell.Live.SetDesign(design);
    ShowSource(shell, PreviewData.Cycle(Clock.Started)[2], Sources.ByUp);
}

// The consent bar over the lobby (the live page with no trial), as OnlineAccess shows it for a 1.2.0 session.
static void ConsentBar(ShellView shell)
{
    shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
    shell.Consent.ShowBar();
}

// The consent bar over a community code with its adder and vote row (RES 978978) in <design>.
static void ConsentKnown(ShellView shell, DesignId design, TrialState? state = null)
{
    shell.Live.SetDesign(design);
    ShowSource(shell, state ?? PreviewData.Cycle(Clock.Started)[2], Sources.ByUp);
    shell.Consent.ShowBar();
}

// The consent bar over the murder entry (Kaydet and Temizle) in <design>.
static void ConsentEntry(ShellView shell, DesignId design, TrialState? state = null)
{
    shell.Live.SetDesign(design);
    ShowTrial(shell, state ?? PreviewData.Cycle(Clock.Started)[3]);
    shell.Consent.ShowBar();
}

// One bar slot and the scaled live page (review S2d-r2 I1, final review M3): each check throws on a wrong state and prints
// one BAR-CHECK line.
static void BarChecks(string localesFolder)
{
    static void Expect(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    var checks = new List<(string Name, Action<ShellView> Check)>
    {
        // The update bar goes first; a due consent bar waits behind it and shows when it hides.
        ("one-slot", s =>
        {
            s.Consent.ShowBar();
            Expect(s.Consent.Visibility == Visibility.Visible, "one-slot: a due consent bar is hidden with no update bar.");
            s.Update.ShowReady("1.3.0");
            Expect(s.Update.Visibility == Visibility.Visible && s.Consent.Visibility == Visibility.Collapsed && s.Consent.IsDue,
                "one-slot: the consent bar shows next to the update bar.");
            s.Update.HideBar();
            Expect(s.Consent.Visibility == Visibility.Visible, "one-slot: the consent bar stays hidden after the update bar went.");
            s.Consent.HideBar();
            s.Update.Show("1.3.0");
            s.Consent.ShowBar();
            Expect(s.Consent.Visibility == Visibility.Collapsed, "one-slot: a consent bar due under the update bar shows.");
            s.Update.HideBar();
            s.Consent.HideBar();
            Expect(s.Consent.Visibility == Visibility.Collapsed && !s.Consent.IsDue, "one-slot: an accepted consent bar comes back.");
        }),
        // No bar: the layout is drawn as it is.
        ("no-bar-no-scale", s =>
        {
            foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
            {
                s.Live.SetDesign(design);
                ShowSource(s, PreviewData.Cycle(Clock.Started)[2], Sources.ByUp);
                LayOut(s);
                Expect(s.Live.LayoutScale == 1, "no-bar-no-scale: design " + design + " is scaled to " + s.Live.LayoutScale + " with no bar.");
            }
        }),
    };
    // German (the consent text on two lines), each design: the bottom row lies inside the window, the layout scaled down.
    foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
        checks.Add(("consent-room-known-" + design, s =>
        {
            Switch(s, "de-DE");
            ConsentKnown(s, design);
            LayOut(s);
            var parts = s.Live.Code.Parts;
            var scene = "consent-room-known " + design;
            Expect(s.Live.LayoutScale < 1, scene + ": the layout is not scaled under the bar.");
            Expect(parts.Votes.Visibility == Visibility.Visible, scene + ": no vote row.");
            ExpectInWindow(s, parts.Source, scene);
            ExpectInWindow(s, parts.Votes, scene);
            ExpectInWindow(s, parts.EditButton, scene);
        }));
    foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
        checks.Add(("consent-room-known-decoder-" + design, s =>
        {
            Switch(s, "de-DE");
            ConsentKnown(s, design, PreviewData.Cycle(Clock.Started)[14]);
            LayOut(s);
            var parts = s.Live.Code.Parts;
            var scene = "consent-room-known-decoder " + design;
            Expect(s.Live.LayoutScale < 1, scene + ": the layout is not scaled under the bar.");
            Expect(parts.Votes.Visibility == Visibility.Visible, scene + ": no vote row.");
            ExpectInWindow(s, parts.Source, scene);
            ExpectInWindow(s, parts.Votes, scene);
            ExpectInWindow(s, parts.EditButton, scene);
        }));
    checks.Add(("consent-room-entry-decoder-Design7", s =>
    {
        Switch(s, "de-DE");
        ConsentEntry(s, DesignId.Design7, PreviewData.Cycle(Clock.Started)[17]);
        LayOut(s);
        ExpectInWindow(s, s.Live.Code.Parts.SaveButton, "consent-room-entry-decoder Design7");
        ExpectInWindow(s, s.Live.Code.Parts.ClearButton, "consent-room-entry-decoder Design7");
    }));
    checks.Add(("consent-room-entry-Design7", s =>
    {
        Switch(s, "de-DE");
        ConsentEntry(s, DesignId.Design7);
        LayOut(s);
        var parts = s.Live.Code.Parts;
        ExpectInWindow(s, parts.SaveButton, "consent-room-entry Design7");
        ExpectInWindow(s, parts.ClearButton, "consent-room-entry Design7");
    }));
    RunChecks("BAR-CHECK", checks, localesFolder);
}

// The Veriler list's keys (task K): each check prints one DATA-KEYS ok|BAD line, and any BAD fails the run. The keys go
// through RowList.HandleKey (the path its KeyDown takes) and the delete through the same DeleteOne as the Delete key, with
// the confirm question answered here (no dialog opens). Offscreen nothing can hold keyboard focus, so a check reads the
// list's current row and proves its container is built, inside the view and named for screen readers.
static void DataKeysChecks(string localesFolder)
{
    static void Expect(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    // Veriler with <count> saved codes, laid out, every question answered yes.
    static (DataPage Page, RowList Rows) Open(ShellView s, int count)
    {
        SettingsScene(s, Many(count), null, false, page: SettingsPage.Data);
        LayOut(s);
        var page = FindLogical<DataPage>(s) ?? throw new InvalidOperationException("no Veriler page");
        var rows = FindLogical<RowList>(page) ?? throw new InvalidOperationException("no list on the Veriler page");
        page.Confirmer = _ => true;
        return (page, rows);
    }
    // Lets the focus a rebuild defers (to the dispatcher) run.
    static void Settle(ShellView s)
    {
        LayOut(s);
        s.Dispatcher.Invoke(DispatcherPriority.Background, () => { });
        LayOut(s);
    }
    static void Press(RowList rows, Key key) => Expect(rows.HandleKey(key), "the list did not take " + key + ".");
    // The current row is <index>; its container is built, lies inside the list's view and carries the row's name.
    static void ExpectRow(RowList rows, int index, string step)
    {
        Expect(rows.CurrentIndex == index, step + ": the current row is " + rows.CurrentIndex + ", not " + index + ".");
        var container = rows.ContainerAt(index) ?? throw new InvalidOperationException(step + ": row " + index + " is not built.");
        var box = container.TransformToAncestor(rows).TransformBounds(new Rect(0, 0, container.ActualWidth, container.ActualHeight));
        Expect(box.Top >= -0.5 && box.Bottom <= rows.ActualHeight + 0.5,
            step + ": row " + index + " at " + box + " is outside the view (" + rows.ActualHeight + " high).");
        Expect(AutomationProperties.GetName(container) == rows.Items[index].ToString(), step + ": row " + index + " has no automation name.");
    }
    var checks = new List<(string Name, Action<ShellView> Check)>
    {
        // The list is one Tab stop: the rows take focus, the list does not, the delete icons are never focused.
        ("one-tab-stop", s =>
        {
            var (_, rows) = Open(s, 200);
            Expect(KeyboardNavigation.GetTabNavigation(rows) == KeyboardNavigationMode.Once && !rows.Focusable, "the list is not one Tab stop.");
            var row = rows.ContainerAt(0) ?? throw new InvalidOperationException("row 0 is not built.");
            Expect(row.Focusable && row.IsTabStop, "a row cannot take focus.");
            var icons = Descendants(row).Concat(VisualDescendants(row)).OfType<Button>().ToList();
            Expect(icons.Count > 0 && icons.All(b => !b.Focusable && !b.IsTabStop), "a row's delete icon is a Tab stop.");
        }),
        // End reaches the last of 200 rows (built only on the way); deleting it focuses the new last row.
        ("end-then-delete-last", s =>
        {
            var (_, rows) = Open(s, 200);
            Press(rows, Key.End);
            ExpectRow(rows, 199, "End");
            Press(rows, Key.Delete);
            Settle(s);
            Expect(rows.Items.Count == 199, "the last row was not deleted.");
            ExpectRow(rows, 198, "after deleting the last row");
        }),
        ("home-page-line", s =>
        {
            var (_, rows) = Open(s, 200);
            Press(rows, Key.End);
            Press(rows, Key.Home);
            ExpectRow(rows, 0, "Home");
            Press(rows, Key.PageDown);
            var page = rows.CurrentIndex;
            Expect(page > 1, "Page Down moved " + page + " rows.");
            ExpectRow(rows, page, "Page Down");
            Press(rows, Key.Down);
            ExpectRow(rows, page + 1, "Down");
            Press(rows, Key.Up);
            ExpectRow(rows, page, "Up");
            Press(rows, Key.PageUp);
            ExpectRow(rows, 0, "Page Up");
            Press(rows, Key.Up);
            ExpectRow(rows, 0, "Up at the first row");
        }),
        // A row in the middle: the focus goes to the row now at its index (the one that was below it).
        ("delete-middle-keeps-index", s =>
        {
            var (_, rows) = Open(s, 200);
            Press(rows, Key.Home);
            for (var i = 0; i < 60; i++) Press(rows, Key.Down);
            var below = rows.Items[61].ToString();
            Press(rows, Key.Delete);
            Settle(s);
            Expect(rows.Items.Count == 199, "the row was not deleted.");
            ExpectRow(rows, 60, "after deleting row 60");
            Expect(rows.Items[60].ToString() == below, "the row now at 60 is " + rows.Items[60] + ", not " + below + ".");
        }),
        // A refused question deletes nothing; the row stays current.
        ("refused-keeps-row", s =>
        {
            var (page, rows) = Open(s, 20);
            page.Confirmer = _ => false;
            Press(rows, Key.Home);
            Press(rows, Key.Down);
            Press(rows, Key.Delete);
            Settle(s);
            Expect(rows.Items.Count == 20, "a refused delete removed a row.");
            ExpectRow(rows, 1, "after a refused delete");
        }),
        // The only row: the list is empty and no row is current (the focus goes to the import button in the app).
        ("delete-only-row", s =>
        {
            var (_, rows) = Open(s, 1);
            Press(rows, Key.Home);
            Press(rows, Key.Delete);
            Settle(s);
            Expect(rows.Items.Count == 0 && rows.CurrentIndex == -1, "the only row is still listed.");
            Expect(!rows.HandleKey(Key.Down) && !rows.HandleKey(Key.Delete), "an empty list took a key.");
        }),
        ("delete-all", s =>
        {
            var (page, rows) = Open(s, 200);
            var button = Descendants(page).OfType<Button>().First(b => Equals(b.Content, WindowText.DeleteAll));
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Settle(s);
            Expect(rows.Items.Count == 0, "Tümünü sil left rows.");
        }),
    };
    var bad = 0;
    foreach (var (name, check) in checks)
    {
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use(Locales.Turkish);
        var shell = new ShellView();
        Art.Apply(shell.Resources);
        try
        {
            check(shell);
            Console.WriteLine("DATA-KEYS ok " + name);
        }
        catch (InvalidOperationException e)
        {
            bad++;
            Console.WriteLine("DATA-KEYS BAD " + name + ": " + e.Message);
        }
    }
    if (bad > 0) throw new InvalidOperationException(bad + " DATA-KEYS check(s) failed.");
}

static IEnumerable<DependencyObject> VisualDescendants(DependencyObject node)
{
    for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
    {
        var child = VisualTreeHelper.GetChild(node, i);
        yield return child;
        foreach (var inner in VisualDescendants(child)) yield return inner;
    }
}

// Design 6's info column under the German consent bar (two lines) in the normal window, every trial state: the page's
// first three columns of pixels, from just under the bar to the bottom, are the column's dark art (every channel at most
// 13; the page art there is 18 or lighter) for at least 95 % of them, no strip of page art left of it (review KS 1). One
// EDGE-CHECK ok|BAD line each.
static void EdgeChecks(string localesFolder)
{
    foreach (var (name, index) in new[] { ("murder", 2), ("broadcast", 4), ("freetext-entry", 1), ("nocode", 11), ("decoder", 14) })
    {
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use("de-DE");
        var shell = new ShellView();
        Art.Apply(shell.Resources);
        shell.Live.SetDesign(DesignId.Design6);
        ShowTrial(shell, PreviewData.Cycle(Clock.Started)[index]);
        shell.Consent.ShowBar();
        LayOut(shell);
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
        var size = ShellSize(shell);
        var top = (int)Math.Ceiling(shell.Live.TransformToAncestor(shell).Transform(new Point(0, 0)).Y) + 1;
        var height = (int)size.Height - 1 - top;
        var bmp = new RenderTargetBitmap((int)Math.Round(size.Width), (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(shell);
        var pixels = new byte[3 * 4 * height];
        bmp.CopyPixels(new Int32Rect(0, top, 3, height), pixels, 3 * 4, 0);
        int dark = 0, count = pixels.Length / 4;
        for (var i = 0; i < pixels.Length; i += 4)
            if (pixels[i] <= 13 && pixels[i + 1] <= 13 && pixels[i + 2] <= 13) dark++;
        var ok = shell.Live.LayoutScale < 1 && count > 0 && dark >= count * 0.95;
        Console.WriteLine($"EDGE-CHECK {(ok ? "ok" : "BAD")} d6-{name} (dark {dark} of {count}, scale {shell.Live.LayoutScale:0.###})");
    }
}

// <part> is shown and lies fully inside the window (the shell).
static void ExpectInWindow(ShellView shell, FrameworkElement part, string scene)
{
    if (part.Visibility != Visibility.Visible || part.ActualWidth <= 0 || part.ActualHeight <= 0)
        throw new InvalidOperationException(scene + ": " + part.GetType().Name + " is not shown.");
    var box = part.TransformToAncestor(shell).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));
    if (box.Left < -0.5 || box.Top < -0.5 || box.Right > shell.ActualWidth + 0.5 || box.Bottom > shell.ActualHeight + 0.5)
        throw new InvalidOperationException(scene + ": " + part.GetType().Name + " at " + box + " leaves the window ("
            + shell.ActualWidth + " x " + shell.ActualHeight + ").");
}

// What a language pick does in the app: the table first, then every view re-texts.
static void Switch(ShellView shell, string language)
{
    UiLanguage.Use(language);
    shell.ApplyLanguage();
}

// The known free-text code opened with Düzelt, a different text typed, and a save that failed.
static void EditWithError(ShellView shell)
{
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[0], PreviewData.CreateStore(_ => "disk dolu"));
    shell.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    shell.Live.Code.Input!.Load("Taç 2, Ku");
    shell.Live.Code.TrySave();
    if (shell.Live.Code.Parts.ErrorLine.Visibility != Visibility.Visible)
        throw new InvalidOperationException("EditWithError: the failed save shows no error line.");
}

static IEnumerable<(string Name, Action<ShellView> Build)> LiveScenes()
{
    yield return ("scene-lobby", s => s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive)));
    yield return ("scene-closed", s => s.Live.Render(LiveScreen.For(false, true, GameScene.Closed, TrialState.Inactive)));
    yield return ("trial-known-freetext", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[0]));
    yield return ("trial-entry-freetext", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[1]));
    yield return ("trial-entry-error", EntryWithError);
    yield return ("trial-known-murder", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[2]));
    yield return ("trial-entry-murder", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[3]);
        s.Live.Code.Input!.HandleKey(Key.D4);
    });
    yield return ("trial-known-broadcast", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[4]);
        BroadcastPanelShown(s, "trial-known-broadcast");
    });
    yield return ("trial-entry-broadcast", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[5]));
    yield return ("trial-known-beguile", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[6]));
    yield return ("trial-entry-beguile", BeguileMidEntry);
    yield return ("trial-known-decoder-mhs", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[12]));
    yield return ("trial-entry-decoder-mhs", s => DecoderMidEntry(s, 13));
    yield return ("trial-known-decoder-chj2", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[14]));
    yield return ("trial-entry-decoder-chj2", s => DecoderMidEntry(s, 15));
    yield return ("trial-known-decoder-mh", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[16]));
    yield return ("trial-entry-decoder-mh", s => DecoderMidEntry(s, 17));
    yield return ("trial-entry-broadcast-numberfirst", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[5]);
        var input = (BroadcastInput)s.Live.Code.Input!;
        ClickKey(input, "14");
        ClickKey(input, "22");
        input.HandleKey(Key.K);
    });
}

static IEnumerable<string> DecoderSceneNames()
{
    foreach (var kind in new[] { "known", "entry" })
        foreach (var trial in new[] { "mhs", "chj2", "mh" })
            foreach (var suffix in new[] { "", "-d6", "-d7" })
                yield return "trial-" + kind + "-decoder-" + trial + suffix;
}

// CODE-CHECK: the 18 Decoder scenes in every language, each on a fresh shell. Prints one line per scene and language and
// returns the number of BAD lines (the caller throws after the whole run). Writes no PNG.
static int CodeChecks(string localesFolder)
{
    var scenes = Scenes().ToDictionary(scene => scene.Name, scene => scene.Build, StringComparer.Ordinal);
    var bad = 0;
    foreach (var name in DecoderSceneNames())
        foreach (var language in Locales.All)
        {
            Art.LocalesFolder = localesFolder;
            UiLanguage.Use(language);
            var shell = new ShellView();
            Art.Apply(shell.Resources);
            string? reason;
            try
            {
                scenes[name](shell);
                LayOut(shell);
                shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
                reason = CodeProblem(shell, name);
            }
            catch (Exception e)
            {
                reason = "threw " + e.GetType().Name + ": " + e.Message;
            }
            if (reason is null) Console.WriteLine("CODE-CHECK ok " + name + " " + language);
            else
            {
                bad++;
                Console.WriteLine("CODE-CHECK BAD " + name + " " + language + " " + reason);
            }
        }
    return bad;
}

// The first problem of the laid-out live page (parts outside it, interactive parts overlapping, keys too small, the stamp over
// ink), or null.
static string? CodeProblem(ShellView shell, string scene)
{
    var live = shell.Live;
    var all = new List<(FrameworkElement Part, Rect Box, string Role)>();
    void Add(FrameworkElement part, string role)
    {
        if (!Shown(part, live) || part.ActualWidth <= 0 || part.ActualHeight <= 0) return;
        all.Add((part, part.TransformToAncestor(live).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight)), role));
    }
    foreach (var element in VisualDescendants(live).OfType<FrameworkElement>())
        if (CodeRole.Of(element) is { } role) Add(element, role);
    var parts = live.Code.Parts;
    foreach (var (part, role) in new (FrameworkElement, string)[]
        { (parts.SaveButton, "save"), (parts.ClearButton, "clear"), (parts.EditButton, "edit"), (parts.Source, "source"), (parts.Votes, "votes"), (parts.Stamp, "stamp") })
        if (!all.Any(a => ReferenceEquals(a.Part, part))) Add(part, role);
    // A scene whose expected parts are missing is BAD (a dropped CodeRole tag must not let the rules below pass vacuously).
    var roles = all.Select(a => a.Role).ToHashSet();
    var missing = new List<string>();
    if (!roles.Contains(CodeRole.Ink)) missing.Add("Ink");
    if (scene.Contains("-entry-", StringComparison.Ordinal))
    {
        if (!roles.Contains(CodeRole.Key)) missing.Add("Key");
        if (!roles.Contains(CodeRole.Slot) && !roles.Contains(CodeRole.Box)) missing.Add("Slot or Box");
        foreach (var need in new[] { "save", "clear" }) if (!roles.Contains(need)) missing.Add(need);
    }
    else
        foreach (var need in new[] { "stamp", "edit" }) if (!roles.Contains(need)) missing.Add(need);
    if (missing.Count > 0) return "missing visible part(s): " + string.Join(", ", missing);
    var whole = new Rect(0, 0, live.ActualWidth, live.ActualHeight);
    foreach (var (part, box, role) in all)
        if (box.Left < -0.5 || box.Top < -0.5 || box.Right > whole.Right + 0.5 || box.Bottom > whole.Bottom + 0.5)
            return role + " " + part.GetType().Name + " at " + box + " lies outside the live page " + whole;
    var interactive = new HashSet<string> { CodeRole.Key, CodeRole.Slot, CodeRole.Box, "save", "clear", "edit", "votes" };
    var hit = all.Where(a => interactive.Contains(a.Role)).ToList();
    for (var i = 0; i < hit.Count; i++)
        for (var j = i + 1; j < hit.Count; j++)
        {
            var (a, b) = (hit[i], hit[j]);
            if (IsAncestor(a.Part, b.Part) || IsAncestor(b.Part, a.Part)) continue;
            var cut = Rect.Intersect(a.Box, b.Box);
            if (!cut.IsEmpty && cut.Width * cut.Height > 0.5)
                return a.Role + " " + AutomationProperties.GetName(a.Part) + " " + a.Box + " overlaps " + b.Role + " " + AutomationProperties.GetName(b.Part) + " " + b.Box;
        }
    foreach (var (part, box, role) in all)
        if ((role == CodeRole.Key || role == CodeRole.Slot) && (box.Width < 24 - 0.01 || box.Height < 24 - 0.01))
            return role + " " + AutomationProperties.GetName(part) + " is drawn " + box.Width.ToString("0.#") + " x " + box.Height.ToString("0.#") + ", under 24 x 24";
    var stamp = all.FirstOrDefault(a => ReferenceEquals(a.Part, parts.Stamp));
    if (stamp.Part is not null)
    {
        var map = stamp.Part.TransformToAncestor(live);
        var side = (map.Transform(new Point(stamp.Part.ActualWidth, 0)) - map.Transform(new Point(0, 0))).Length;
        var centre = new Point(stamp.Box.Left + stamp.Box.Width / 2, stamp.Box.Top + stamp.Box.Height / 2);
        var radius = 0.46 * side;
        foreach (var (part, box, role) in all.Where(a => a.Role == CodeRole.Ink))
        {
            var nearX = Math.Clamp(centre.X, box.Left, box.Right);
            var nearY = Math.Clamp(centre.Y, box.Top, box.Bottom);
            if ((nearX - centre.X) * (nearX - centre.X) + (nearY - centre.Y) * (nearY - centre.Y) < radius * radius)
                return "the stamp (centre " + centre + ", radius " + radius.ToString("0.#") + ") covers ink " + part.GetType().Name + " at " + box;
        }
    }
    return null;
}

// Shown on screen: Visible along the whole visual chain up to <root> (IsVisible is false for a shell with no window).
static bool Shown(FrameworkElement part, DependencyObject root)
{
    for (DependencyObject? at = part; at is not null; at = VisualTreeHelper.GetParent(at))
    {
        if (at is UIElement ui && ui.Visibility != Visibility.Visible) return false;
        if (ReferenceEquals(at, root)) return true;
    }
    return false;
}

static bool IsAncestor(DependencyObject ancestor, DependencyObject node)
{
    for (var at = VisualTreeHelper.GetParent(node); at is not null; at = VisualTreeHelper.GetParent(at))
        if (ReferenceEquals(at, ancestor)) return true;
    return false;
}

// Clicks the panel key whose accessibility name is <name> (the numbers have no keyboard key of their own).
static void ClickKey(DependencyObject root, string name)
{
    if (!FindAndClick(root, name)) throw new InvalidOperationException("ClickKey: no panel key named " + name);
}

static bool FindAndClick(DependencyObject root, string name)
{
    foreach (var child in LogicalTreeHelper.GetChildren(root))
    {
        if (child is not DependencyObject d) continue;
        if (d is UIElement el && AutomationProperties.GetName(el) == name)
        {
            el.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent, Source = el });
            return true;
        }
        if (FindAndClick(d, name)) return true;
    }
    return false;
}

// The Beguile entry with the moon picked: monitor 1 shows it, monitor 2 is the active one.
static void BeguileMidEntry(ShellView shell)
{
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[7]);
    var input = shell.Live.Code.Input as BeguileInput ?? throw new InvalidOperationException("BeguileMidEntry: the entry is not the Beguile input.");
    input.PickSymbol("moon");
}

// The Decoder entries of the Cycle (13, 15, 17) half done, through the code section's key path. Throws when the draft or the
// active box is not the expected one. <drafts> (the run's draft store) makes it a restore-capable shell.
static void DecoderMidEntry(ShellView shell, int index, DraftStore? drafts = null)
{
    var state = PreviewData.Cycle(Clock.Started)[index];
    if (drafts is null) ShowTrial(shell, state);
    else ShowTrialWith(shell, state, drafts);
    var input = shell.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("DecoderMidEntry: the entry is not the Decoder input.");
    string expected;
    int box;
    switch (index)
    {
        case 13:
            input.PickSymbol("Sun");
            input.SelectBox(0);
            DecoderDigits(shell, "12334");
            expected = "Triangle 123 · Skull 34_ · Sun ___";
            box = 1;
            break;
        case 15:
            DecoderDigits(shell, "139");
            input.SelectBox(0);
            DecoderDigits(shell, "73648");
            expected = "Skull 736 · Spiral 48_ · Triangle 139 · Star ___ · Sun ___";
            box = 1;
            break;
        case 17:
            DecoderDigits(shell, "615");
            input.PickSymbol("Skull");
            DecoderDigits(shell, "482");
            input.PickSymbol("Spiral");
            DecoderDigits(shell, "20");
            expected = "Eye 615 · Skull 482 · Spiral 20_ · _ ___";
            box = 2;
            break;
        default:
            throw new InvalidOperationException("DecoderMidEntry: no steps for state " + index + ".");
    }
    if (input.Draft != expected || input.ActiveBox != box)
        throw new InvalidOperationException("DecoderMidEntry " + index + ": the draft is " + input.Draft + " at box " + input.ActiveBox + ", not " + expected + " at box " + box + ".");
}

static void DecoderDigits(ShellView shell, string digits)
{
    foreach (var c in digits) TypeKey(shell, Key.D0 + (c - '0'), "DecoderMidEntry");
}

static IEnumerable<DecoderStation> DecoderStations(DependencyObject root)
{
    if (root is DecoderStation station) yield return station;
    foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        foreach (var found in DecoderStations(child)) yield return found;
}

// The state rendered again for the same run (the tick path: no new store, the section keeps its entry).
static void RenderAgain(ShellView shell, TrialState state) =>
    shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, Clock.Now);

// Decoder checks with no picture (the Review Focus items of the Decoder tasks): each throws on a wrong state and prints one
// DECODER-CHECK line.
static void DecoderChecks(string localesFolder)
{
    var at = new DateTimeOffset(2026, 12, 8, 9, 39, 11, TimeSpan.Zero);
    var cycle = PreviewData.Cycle(Clock.Started);
    var checks = new (string Name, Action<ShellView> Check)[]
    {
        // A stored code that does not parse shows as raw text, and Duzelt opens the Decoder entry empty.
        ("unparsed-shows-raw-edit-empty", s =>
        {
            var table = AnswerTable.Empty.Put(new AnswerEntry("MHS_MT01", "282282", "Triangle 43 · Skull 345 · Sun 574", "Normal", at));
            ShowTrial(s, cycle[12], new AnswerStore(table, _ => null));
            if (s.Live.Code.Parts.Display is not FreeTextDisplay)
                throw new InvalidOperationException("unparsed-shows-raw-edit-empty: Known is " + s.Live.Code.Parts.Display?.GetType().Name + ", not the raw text.");
            s.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("unparsed-shows-raw-edit-empty: Duzelt opened no Decoder entry.");
            if (input.Draft is not null || input.Code is not null)
                throw new InvalidOperationException("unparsed-shows-raw-edit-empty: the entry holds " + input.Draft + ", not nothing.");
        }),
        // Only the digits and Back are taken; the focus keys and letters are left to the window.
        ("keys-not-captured", s =>
        {
            ShowTrial(s, cycle[13]);
            foreach (var key in new[] { Key.Tab, Key.Left, Key.Right, Key.Up, Key.Down, Key.A })
                if (s.Live.Code.HandleKey(key)) throw new InvalidOperationException("keys-not-captured: " + key + " was taken.");
            var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("keys-not-captured: no Decoder entry.");
            if (input.Draft is not null) throw new InvalidOperationException("keys-not-captured: the draft is " + input.Draft + " after the keys.");
            TypeKey(s, Key.NumPad7, "keys-not-captured");
            if (input.Draft != "Triangle 7__ · Skull ___ · _ ___")
                throw new InvalidOperationException("keys-not-captured: NumPad7 gave " + input.Draft + ".");
        }),
        // Nine digits without the pick keep Kaydet off; the pick turns it on; a save shows the stored code.
        ("save-only-when-complete", s =>
        {
            var store = PreviewData.CreateStore();
            ShowTrial(s, cycle[13], store);
            DecoderDigits(s, "123456789");
            var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("save-only-when-complete: no Decoder entry.");
            if (s.Live.Code.Parts.SaveButton.IsEnabled) throw new InvalidOperationException("save-only-when-complete: Kaydet is enabled before the pick.");
            input.PickSymbol("Sun");
            if (!s.Live.Code.Parts.SaveButton.IsEnabled) throw new InvalidOperationException("save-only-when-complete: Kaydet is disabled after the pick.");
            s.Live.Code.TrySave();
            var code = store.Table.Find("MHS_MT01", "771771")?.Code;
            if (code != "Triangle 123 · Skull 456 · Sun 789") throw new InvalidOperationException("save-only-when-complete: stored " + code + ".");
            if (s.Live.Code.Parts.Display is not DecoderDisplay) throw new InvalidOperationException("save-only-when-complete: Known shows no Decoder display.");
        }),
        // The player count arriving later grows the boxes with the digits kept; a smaller count never shrinks them.
        ("mh-grows-never-shrinks", s =>
        {
            ShowTrial(s, cycle[17] with { Players = 2 });
            var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("mh-grows-never-shrinks: no Decoder entry.");
            if (input.Boxes != 3) throw new InvalidOperationException("mh-grows-never-shrinks: two players start with " + input.Boxes + " boxes.");
            DecoderDigits(s, "61");
            RenderAgain(s, cycle[17] with { Players = 4 });
            if (input.Boxes != 4 || input.Draft != "Eye 61_ · _ ___ · _ ___ · _ ___")
                throw new InvalidOperationException("mh-grows-never-shrinks: four players give " + input.Boxes + " boxes and " + input.Draft + ".");
            RenderAgain(s, cycle[17] with { Players = 2 });
            if (input.Boxes != 4) throw new InvalidOperationException("mh-grows-never-shrinks: two players shrank the boxes to " + input.Boxes + ".");
        }),
        // Duzelt of the stored four-part code in a two-player run keeps all four parts.
        ("edit-four-boxes-two-players", s =>
        {
            ShowTrial(s, cycle[16] with { Players = 2 });
            s.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("edit-four-boxes-two-players: no Decoder entry.");
            if (input.Boxes != 4 || input.Code != "Eye 615 · Skull 482 · Spiral 207 · Sun 931")
                throw new InvalidOperationException("edit-four-boxes-two-players: Duzelt gave " + input.Boxes + " boxes and " + input.Code + ".");
        }),
        ("accessible-names", s =>
        {
            ShowTrial(s, cycle[12]);
            var names = DecoderStations(s.Live.Code.Parts.Display!).Select(AutomationProperties.GetName).ToArray();
            if (!names.SequenceEqual(new[] { "Shipping Yard: 438", "Chem Co: 345", "Train Depot: 574" }))
                throw new InvalidOperationException("accessible-names: Known reads " + string.Join(" | ", names) + ".");
            ShowTrial(s, cycle[17]);
            var fourth = DecoderStations(s.Live.Code.Input as DependencyObject ?? throw new InvalidOperationException("accessible-names: no entry.")).ElementAt(3);
            if (AutomationProperties.GetName(fourth) != "?: ???")
                throw new InvalidOperationException("accessible-names: the fourth box reads " + AutomationProperties.GetName(fourth) + ".");
        }),
    };
    RunChecks("DECODER-CHECK", checks, localesFolder);
}

// A trial without a puzzle code: the no-code panel in each design (the Cycle state ORS_MT01).
static IEnumerable<(string Name, Action<ShellView> Build)> NoCodeScenes()
{
    yield return ("trial-nocode", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[11]));
    yield return ("trial-nocode-d6", s => { s.Live.SetDesign(DesignId.Design6); ShowTrial(s, PreviewData.Cycle(Clock.Started)[11]); });
    yield return ("trial-nocode-d7", s => { s.Live.SetDesign(DesignId.Design7); ShowTrial(s, PreviewData.Cycle(Clock.Started)[11]); });
    // The catalog trial with the longest name in the scene's language (Turkish: "Eski Sistemleri Ortadan Kaldırın", the
    // game's own names since 2026-12-08), in each design: the title wraps (5, 6) or shrinks (7) and stays inside.
    yield return ("trial-soon", s => ShowTrial(s, SoonState()));
    yield return ("trial-soon-d6", s => { s.Live.SetDesign(DesignId.Design6); ShowTrial(s, SoonState()); });
    yield return ("trial-soon-d7", s => { s.Live.SetDesign(DesignId.Design7); ShowTrial(s, SoonState()); });
    yield return ("trial-longest-title", s => ShowTrial(s, LongestTitle()));
    yield return ("trial-longest-title-d6", s => { s.Live.SetDesign(DesignId.Design6); ShowTrial(s, LongestTitle()); });
    yield return ("trial-longest-title-d7", s => { s.Live.SetDesign(DesignId.Design7); ShowTrial(s, LongestTitle()); });
}

// The Cycle state for SR_Trial (coming soon), found by id so a later state before it does not move it.
static TrialState SoonState() => PreviewData.Cycle(Clock.Started).Last(t => t.TrialId == "SR_Trial");

static TrialState LongestTitle() => PreviewData.Trial(
    TrialCatalog.Ids.OrderByDescending(id => TrialCatalog.TrialName(id).Length).ThenBy(id => id, StringComparer.Ordinal).First(),
    "Hard", "512512", Clock.Started);

static IEnumerable<(string Name, Action<ShellView> Build)> TruthScenes()
{
    yield return ("trial-known-truth", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[8]));
    // The preview store's two-device code (seed 809809) in a two-player run: wider cards, the block centred.
    yield return ("trial-known-truth-2p", s => ShowTrial(s, PreviewData.Trial("FPI_MT02", "Easy", "809809", Clock.Started) with { Players = 2 }));
    // Rounds 1 and 2 saved, round 3 four "?" cards (seed 808808).
    yield return ("trial-partial-truth", s => ShowTrial(s, PreviewData.Trial("FPI_MT02", "Easy", "808808", Clock.Started) with { Players = 4 }));
    yield return ("trial-entry-truth", TruthMidEntry);
    // Two players: two devices per round; the first done, the second active with Rabbit Bedroom picked.
    yield return ("trial-entry-truth-2p", s =>
    {
        ShowTrial(s, PreviewData.Trial("FPI_MT02", "Easy", "811811", Clock.Started) with { Players = 2 });
        var input = TruthEntry(s, "trial-entry-truth-2p");
        if (input.Devices != 2) throw new InvalidOperationException("trial-entry-truth-2p: the entry has " + input.Devices + " devices, not 2.");
        input.PickRoom("IllusionCube");
        input.PickSign("sharing");
        TypeKey(s, Key.D4, "trial-entry-truth-2p");
        input.PickRoom("RabbitBedroom");
    });
    // Round 1 with two entries, round 2 with one; Temizle on round 2 empties round 2 only (round 1 still 2/4).
    yield return ("trial-entry-truth-clear", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[9]);
        var input = TruthEntry(s, "trial-entry-truth-clear");
        input.Load("4|IllusionCube.sharing.4 Library.water.7|Showroom.brushteeth.3|");
        input.SelectRound(1);
        s.Live.Code.Parts.ClearButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (input.Code != "4|IllusionCube.sharing.4 Library.water.7||" || input.Round != 1)
            throw new InvalidOperationException("trial-entry-truth-clear: Temizle left " + input.Code + " on round " + (input.Round + 1) + ".");
    });
    // Designs 6 and 7: the saved code (three columns under the plate; ink rows with the small stamp) and the entry half
    // done (restacked down the page side; across the paper under the compact header).
    yield return ("trial-known-truth-d6", s => { s.Live.SetDesign(DesignId.Design6); ShowTrial(s, PreviewData.Cycle(Clock.Started)[8]); });
    yield return ("trial-known-truth-d7", s => { s.Live.SetDesign(DesignId.Design7); ShowTrial(s, PreviewData.Cycle(Clock.Started)[8]); });
    yield return ("trial-known-truth-2p-d6", s =>
    {
        s.Live.SetDesign(DesignId.Design6);
        ShowTrial(s, PreviewData.Trial("FPI_MT02", "Easy", "809809", Clock.Started) with { Players = 2 });
    });
    yield return ("trial-known-truth-2p-d7", s =>
    {
        s.Live.SetDesign(DesignId.Design7);
        ShowTrial(s, PreviewData.Trial("FPI_MT02", "Easy", "809809", Clock.Started) with { Players = 2 });
    });
    yield return ("trial-partial-truth-d7", s =>
    {
        s.Live.SetDesign(DesignId.Design7);
        ShowTrial(s, PreviewData.Trial("FPI_MT02", "Easy", "808808", Clock.Started) with { Players = 4 });
    });
    yield return ("trial-entry-truth-d6", s => { s.Live.SetDesign(DesignId.Design6); TruthMidEntry(s); });
    yield return ("trial-entry-truth-d7", s =>
    {
        s.Live.SetDesign(DesignId.Design7);
        TruthMidEntry(s);
        CompactHeader(s, true, "trial-entry-truth-d7");
    });
    // The entry half done in design 5, then 7, 5 and 7 again: the entries, the round and the active device stay, and
    // the header is compact exactly while design 7 shows the entry. Must match trial-entry-truth-d7.
    yield return ("switch-mid-truth-entry-d7", s =>
    {
        TruthMidEntry(s);
        var code = TruthEntry(s, "switch-mid-truth-entry-d7").Code;
        foreach (var design in new[] { DesignId.Design7, DesignId.Design5, DesignId.Design7 })
        {
            s.Live.SetDesign(design);
            var input = TruthEntry(s, "switch-mid-truth-entry-d7");
            if (input.Code != code || input.Round != 0 || input.Slot != 2)
                throw new InvalidOperationException("switch-mid-truth-entry-d7: after " + design + " the entry is " + input.Code
                    + ", round " + (input.Round + 1) + ", device " + (input.Slot + 1) + ".");
            CompactHeader(s, design == DesignId.Design7, "switch-mid-truth-entry-d7");
        }
    });
}

// Design 7's header is compact exactly when expected (no design 7 on screen: nothing to check unless expected).
static void CompactHeader(ShellView shell, bool expected, string scene)
{
    var area = FindLogical<CodeLayout7>(shell);
    if (area is null)
    {
        if (expected) throw new InvalidOperationException(scene + ": no design 7 code area on screen.");
        return;
    }
    var top = Canvas.GetTop(area);
    if (area.WantsCompactHeader != expected || top != (expected ? 210 : 310))
        throw new InvalidOperationException(scene + ": the header is " + (area.WantsCompactHeader ? "compact" : "full")
            + " (code area at " + top + "), expected " + (expected ? "compact" : "full") + ".");
}

static T? FindLogical<T>(DependencyObject node) where T : DependencyObject
{
    if (node is T found) return found;
    foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
        if (FindLogical<T>(child) is { } inner) return inner;
    return null;
}

// Win the Truth state checks with no picture: each throws on a wrong state and prints one TRUTH-CHECK line.
static void TruthChecks(string localesFolder)
{
    var checks = new (string Name, Action<ShellView> Check)[]
    {
        // Düzelt of the saved four-device code in a two-player run: the entry keeps the code's four devices, unchanged.
        ("edit-keeps-devices", s =>
        {
            var store = PreviewData.CreateStore();
            var saved = store.Table.Find("FPI_MT02", "807807")?.Code ?? throw new InvalidOperationException("edit-keeps-devices: no 807807 in the preview store.");
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[8] with { Players = 2 }, store);
            s.Live.Code.SetRun(false, 2);
            s.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var input = TruthEntry(s, "edit-keeps-devices");
            if (input.Devices != 4 || input.Code != saved)
                throw new InvalidOperationException("edit-keeps-devices: Düzelt gave " + input.Devices + " devices and " + input.Code + ", not 4 and " + saved + ".");
        }),
        // The player count arrives under an open two-device entry: every typed part stays, and so does the device
        // the player selected (here a complete one).
        ("grow-keeps-entries", s =>
        {
            ShowTrial(s, PreviewData.Trial("FPI_MT02", "Easy", "811811", Clock.Started) with { Players = 2 });
            var input = TruthEntry(s, "grow-keeps-entries");
            if (input.Devices != 2) throw new InvalidOperationException("grow-keeps-entries: the entry starts with " + input.Devices + " devices, not 2.");
            input.PickRoom("IllusionCube");
            input.PickSign("sharing");
            input.PickDigit(4);
            input.PickRoom("Library");
            input.SelectRound(2);
            input.PickRoom("Storm");
            input.PickSign("cleaning");
            input.PickDigit(4);
            input.SelectSlot(0);
            s.Live.Code.SetRun(false, 4);
            if (input.Devices != 4 || input.Round != 2 || input.Slot != 0)
                throw new InvalidOperationException("grow-keeps-entries: after the player count the entry has " + input.Devices
                    + " devices, round " + (input.Round + 1) + ", device " + (input.Slot + 1) + " (expected 4, 3, 1).");
            input.SelectRound(0);
            if (input.Slot != 1) throw new InvalidOperationException("grow-keeps-entries: round 1 opens at device " + (input.Slot + 1) + ", not 2.");
            input.PickSign("water");
            input.PickDigit(7);
            const string expected = "4|IllusionCube.sharing.4 Library.water.7||Storm.cleaning.4";
            if (input.Code != expected) throw new InvalidOperationException("grow-keeps-entries: the code is " + input.Code + ", not " + expected + ".");
        }),
        // Design 7: the compact header goes on the saved code, comes back with Düzelt and goes on another trial.
        ("compact-header-returns", s =>
        {
            s.Live.SetDesign(DesignId.Design7);
            TruthMidEntry(s);
            CompactHeader(s, true, "compact-header-returns (entry)");
            s.Live.Code.TrySave();
            if (s.Live.Code.Input is not null) throw new InvalidOperationException("compact-header-returns: Kaydet did not show the saved code.");
            CompactHeader(s, false, "compact-header-returns (saved)");
            s.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CompactHeader(s, true, "compact-header-returns (Düzelt)");
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[3]);
            CompactHeader(s, false, "compact-header-returns (another trial)");
        }),
    };
    foreach (var (name, check) in checks)
    {
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use(Locales.Turkish);
        var shell = new ShellView();
        Art.Apply(shell.Resources);
        check(shell);
        Console.WriteLine("TRUTH-CHECK ok " + name);
    }
}

// The seedless RES_MT01 run (no seed in the log): its notepad. A complete code and Enter save nothing and keep the
// entry, Esc clears it; then 1 and 6 typed. Throws on a wrong state.
static void SeedlessMurder(ShellView shell)
{
    const string scene = "trial-seedless-murder";
    var store = PreviewData.CreateStore();
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[10], store);
    var code = shell.Live.Code;
    if (code.Parts.SaveButton.Visibility == Visibility.Visible || code.Parts.Subtitle.Text != WindowText.PosterNotes)
        throw new InvalidOperationException(scene + ": the section is not the notepad (Kaydet shown or another subtitle).");
    var table = store.Table;
    foreach (var key in new[] { Key.D2, Key.D6, Key.D6, Key.Enter }) TypeKey(shell, key, scene);
    if (!ReferenceEquals(table, store.Table) || code.Input?.Code != "266")
        throw new InvalidOperationException(scene + ": Enter in the notepad saved or left the entry.");
    TypeKey(shell, Key.Escape, scene);
    if (code.Input?.Code is not null) throw new InvalidOperationException(scene + ": Esc did not clear the notepad.");
    TypeKey(shell, Key.D1, scene);
    TypeKey(shell, Key.D6, scene);
}

// Seedless checks with no picture: each throws on a wrong state and prints one SEEDLESS-CHECK line.
static void SeedlessChecks(string localesFolder)
{
    var checks = new (string Name, Action<ShellView> Check)[]
    {
        // The seedless last trial's strip button opens its run's notepad.
        ("last-trial-opens-notepad", s =>
        {
            var last = PreviewData.Last(null);
            Lobby(s, last);
            Click(s, WindowText.ShowLastTrial);
            var code = s.Live.Code;
            if (code.Input is null || code.RunKey != last.State.RunKey || code.RunKey is null
                || code.Parts.SaveButton.Visibility == Visibility.Visible || code.Parts.Subtitle.Text != WindowText.PosterNotes)
                throw new InvalidOperationException("last-trial-opens-notepad: the last trial view is not its run's notepad.");
        }),
        // The notepad, then a seeded entry in the same view: Kaydet is back, with the entry's subtitle.
        ("notepad-then-seeded-kaydet", s =>
        {
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[10]);
            if (s.Live.Code.Parts.SaveButton.Visibility == Visibility.Visible)
                throw new InvalidOperationException("notepad-then-seeded-kaydet: the notepad shows Kaydet.");
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[3]);
            var code = s.Live.Code;
            if (code.Input is null || code.Parts.SaveButton.Visibility != Visibility.Visible || code.Parts.Subtitle.Text == WindowText.PosterNotes)
                throw new InvalidOperationException("notepad-then-seeded-kaydet: the seeded entry after the notepad has no Kaydet.");
        }),
        // The Decoder notepad: a DecoderInput, no Kaydet, the notes subtitle; a digit is kept as a draft, Enter keeps the entry.
        ("notepad-decoder", s =>
        {
            var state = PreviewData.Cycle(Clock.Started)[13] with { Seed = null, RunStart = Clock.Started };
            ShowTrial(s, state);
            var code = s.Live.Code;
            if (code.Input is not DecoderInput input || code.Parts.SaveButton.Visibility == Visibility.Visible || code.Parts.Subtitle.Text != WindowText.PosterNotes)
                throw new InvalidOperationException("notepad-decoder: the seedless Decoder is not a notepad over a DecoderInput.");
            TypeKey(s, Key.D1, "notepad-decoder");
            if (input.Draft != "Triangle 1__ · Skull ___ · _ ___")
                throw new InvalidOperationException("notepad-decoder: the draft is " + input.Draft + ".");
            TypeKey(s, Key.Enter, "notepad-decoder");
            if (s.Live.Code.Input is null || code.Parts.SaveButton.Visibility == Visibility.Visible)
                throw new InvalidOperationException("notepad-decoder: Enter did not keep the notepad entry.");
        }),
    };
    RunChecks("SEEDLESS-CHECK", checks, localesFolder);
}

// Each check on a fresh Turkish shell; prints "<label> ok <name>".
static void RunChecks(string label, IEnumerable<(string Name, Action<ShellView> Check)> checks, string localesFolder)
{
    foreach (var (name, check) in checks)
    {
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use(Locales.Turkish);
        var shell = new ShellView();
        Art.Apply(shell.Resources);
        check(shell);
        Console.WriteLine(label + " ok " + name);
    }
}

// The live run of <last> with killer 1 and weapon 6 typed (the room left open), then the trial ends and the strip's
// Son imtihanı gör opens its last trial view: the entry (or, seedless, the notepad) comes back from the run's draft.
static void LastDraft(ShellView shell, LastTrial last, string scene)
{
    var store = PreviewData.CreateStore();
    ShowTrial(shell, last.State with { EndedAt = null }, store);
    TypeKey(shell, Key.D1, scene);
    TypeKey(shell, Key.D6, scene);
    Lobby(shell, last, store);
    Click(shell, WindowText.ShowLastTrial);
    var code = shell.Live.Code;
    var input = code.Input as MurderInput ?? throw new InvalidOperationException(scene + ": the last trial view shows no murder entry.");
    if (code.RunKey != last.State.RunKey || input.Draft != "16_" || input.Code is not null || input.Active != 2 || code.Drafts.Find(code.RunKey) != "16_")
        throw new InvalidOperationException(scene + ": the entry is " + input.Draft + " at machine " + (input.Active + 1) + ", not 16_ at the room.");
    var save = code.Parts.SaveButton;
    var notepad = last.State.Seed is null;
    if (notepad ? save.Visibility == Visibility.Visible || code.Parts.Subtitle.Text != WindowText.PosterNotes
        : save.Visibility != Visibility.Visible || save.IsEnabled)
        throw new InvalidOperationException(scene + (notepad ? ": the restored notepad is not a notepad." : ": Kaydet is not shown disabled."));
}

// Draft checks with no picture (spec "Drafts"): each throws on a wrong state and prints one DRAFT-CHECK line. The drafts
// live in an in-memory store; nothing is written.
static void DraftChecks(string localesFolder)
{
    var at = new DateTimeOffset(2026, 12, 7, 9, 39, 11, 347, TimeSpan.Zero);
    var checks = new (string Name, Action<ShellView> Check)[]
    {
        // After a restart: drafts.json's table restores the entry; the digit typed goes in at the open machine; a save
        // removes the draft.
        ("restart-restores-save-removes", s =>
        {
            var drafts = PreviewData.CreateDrafts(DraftFile.Parse(DraftFile.Serialize(DraftTable.Empty.Put("RES_MT01|412412", "4_7", at))));
            var store = PreviewData.CreateStore();
            s.Live.Bind(store, drafts);
            s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, PreviewData.Cycle(Clock.Started)[3]), PreviewData.Cycle(Clock.Started)[3], PreviewData.Network, Clock.Now);
            var input = s.Live.Code.Input as MurderInput ?? throw new InvalidOperationException("restart-restores-save-removes: no murder entry.");
            if (input.Draft != "4_7" || input.Active != 1 || s.Live.Code.Parts.SaveButton.IsEnabled)
                throw new InvalidOperationException("restart-restores-save-removes: the entry is " + input.Draft + " at machine " + (input.Active + 1) + ".");
            TypeKey(s, Key.D1, "restart-restores-save-removes");
            if (drafts.Find("RES_MT01|412412") != "417" || !s.Live.Code.Parts.SaveButton.IsEnabled)
                throw new InvalidOperationException("restart-restores-save-removes: the draft did not follow the typed digit.");
            TypeKey(s, Key.Enter, "restart-restores-save-removes");
            if (s.Live.Code.Input is not null || store.Table.Find("RES_MT01", "412412")?.Code != "417" || drafts.Table.Entries.Count != 0)
                throw new InvalidOperationException("restart-restores-save-removes: the save did not remove the draft.");
        }),
        // A saved code found when the section opens removes the key's draft; a Düzelt edit never reads or writes one.
        ("known-removes-edit-ignores", s =>
        {
            var drafts = PreviewData.CreateDrafts(DraftTable.Empty.Put("RES_MT01|978978", "1__", at).Put("TSR_MT01|123123", "_14", at));
            ShowTrialWith(s, PreviewData.Cycle(Clock.Started)[2], drafts);
            if (drafts.Find("RES_MT01|978978") is not null || drafts.Find("TSR_MT01|123123") != "_14")
                throw new InvalidOperationException("known-removes-edit-ignores: Known left the key's draft, or removed another.");
            var table = drafts.Table;
            s.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var input = s.Live.Code.Input as MurderInput ?? throw new InvalidOperationException("known-removes-edit-ignores: Düzelt opened no murder entry.");
            if (input.Draft != "266") throw new InvalidOperationException("known-removes-edit-ignores: Düzelt shows " + input.Draft + ", not the saved 266.");
            foreach (var key in new[] { Key.Back, Key.D5, Key.Escape, Key.D1 }) TypeKey(s, key, "known-removes-edit-ignores");
            if (!ReferenceEquals(table, drafts.Table)) throw new InvalidOperationException("known-removes-edit-ignores: the Düzelt edit wrote a draft.");
        }),
        // Without a seed each run has its own notepad: two runs of the same trial, each typed, each comes back.
        ("notepad-per-run", s =>
        {
            var drafts = PreviewData.CreateDrafts();
            var first = PreviewData.Cycle(Clock.Started)[10];
            var second = first with { RunStart = Clock.Started.AddMinutes(20) };
            ShowTrialWith(s, first, drafts);
            TypeKey(s, Key.D1, "notepad-per-run");
            ShowTrialWith(s, second, drafts);
            if (s.Live.Code.Input?.Draft is not null) throw new InvalidOperationException("notepad-per-run: the second run opened with the first run's notes.");
            TypeKey(s, Key.D2, "notepad-per-run");
            TypeKey(s, Key.D2, "notepad-per-run");
            ShowTrialWith(s, first, drafts);
            if (s.Live.Code.Input?.Draft != "1__" || drafts.Find(second.RunKey) != "22_")
                throw new InvalidOperationException("notepad-per-run: the first run's notepad came back as " + s.Live.Code.Input?.Draft + ".");
        }),
        // Every format: what is typed comes back as it was when the run is shown again (a new key in between).
        ("formats-come-back", s =>
        {
            var drafts = PreviewData.CreateDrafts();
            var cycle = PreviewData.Cycle(Clock.Started);
            void Again(TrialState state, string expected, string format)
            {
                ShowTrialWith(s, cycle[2], drafts);
                ShowTrialWith(s, state, drafts);
                var draft = s.Live.Code.Input?.Draft;
                if (draft != expected || drafts.Find(state.RunKey) != expected)
                    throw new InvalidOperationException("formats-come-back: the " + format + " entry came back as " + draft + ", not " + expected + ".");
            }

            ShowTrialWith(s, cycle[7], drafts);
            var beguile = (BeguileInput)s.Live.Code.Input!;
            beguile.PickSymbol("moon");
            beguile.SelectMonitor(2);
            beguile.PickSymbol("star");
            Again(cycle[7], "moon _ star _", "Beguile");

            ShowTrialWith(s, cycle[5], drafts);
            var broadcast = (BroadcastInput)s.Live.Code.Input!;
            ClickKey(broadcast, "14");
            ClickKey(broadcast, "22");
            TypeKey(s, Key.K, "formats-come-back");
            Again(cycle[5], "_14 K22", "Broadcast");

            TruthMidEntry(s);
            Again(cycle[9], "4|IllusionCube.sharing.4 Library.water.7 RabbitBedroom._._||", "Win the Truth");
            var truth = TruthEntry(s, "formats-come-back");
            if (truth.Round != 0 || truth.Slot != 2) throw new InvalidOperationException("formats-come-back: Win the Truth came back at round " + (truth.Round + 1) + ", device " + (truth.Slot + 1) + ".");

            ShowTrialWith(s, cycle[1], drafts);
            s.Live.Code.Input!.Load("Taç 2, Ku");
            Again(cycle[1], "Taç 2, Ku", "free-text");

            DecoderMidEntry(s, 13, drafts);
            Again(cycle[13], "Triangle 123 · Skull 34_ · Sun ___", "Decoder (MHS)");
            DecoderMidEntry(s, 15, drafts);
            Again(cycle[15], "Skull 736 · Spiral 48_ · Triangle 139 · Star ___ · Sun ___", "Decoder (CHJ)");
            DecoderMidEntry(s, 17, drafts);
            Again(cycle[17], "Eye 615 · Skull 482 · Spiral 20_ · _ ___", "Decoder (MH)");
        }),
        // A Decoder entry restored from its draft draws the same picture as the entry as it was typed.
        ("decoder-draft-draws-same", s =>
        {
            foreach (var index in new[] { 13, 17 })
            {
                var state = PreviewData.Cycle(Clock.Started)[index];
                var drafts = PreviewData.CreateDrafts();
                var typedShell = new ShellView();
                Art.Apply(typedShell.Resources);
                DecoderMidEntry(typedShell, index, drafts);
                var draft = drafts.Find(state.RunKey) ?? throw new InvalidOperationException("decoder-draft-draws-same: no draft for state " + index + ".");
                var typed = LiveBytes(typedShell);
                var restored = new ShellView();
                Art.Apply(restored.Resources);
                ShowTrialWith(restored, state, PreviewData.CreateDrafts(DraftTable.Empty.Put(state.RunKey, draft, at)));
                if (!typed.AsSpan().SequenceEqual(LiveBytes(restored)))
                    throw new InvalidOperationException("decoder-draft-draws-same: the restored entry " + index + " is drawn differently from the typed one.");
            }
        }),
        // A Decoder entry opened with 3 boxes (players known) restored from a 4-box draft or code draws 4 stations.
        ("decoder-draft-grows-stations", s =>
        {
            var trial = DecoderCode.For("MH_Trial") ?? throw new InvalidOperationException("decoder-draft-grows-stations: no MH_Trial.");
            var fromDraft = new DecoderInput(trial, 3);
            fromDraft.LoadDraft("Eye 615 · Skull 482 · Spiral 20_ · _ ___");
            var fromCode = new DecoderInput(trial, 3);
            fromCode.Load("Eye 615 · Skull 482 · Spiral 207 · Sun 931");
            foreach (var (name, input) in new[] { ("draft", fromDraft), ("code", fromCode) })
            {
                var drawn = DecoderStations(input).Count();
                if (input.Boxes != 4 || drawn != input.Boxes)
                    throw new InvalidOperationException("decoder-draft-grows-stations: " + name + " restored " + input.Boxes + " boxes but draws " + drawn + " stations.");
            }
        }),
        // Win the Truth Düzelt: a round changed, Temizle on another round, Esc: the change stays (Temizle emptied one
        // round only); the murder Düzelt with Temizle then Esc goes back to the saved code.
        ("clear-keeps-other-edits", s =>
        {
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[8]);
            s.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var truth = TruthEntry(s, "clear-keeps-other-edits");
            truth.SelectRound(1);
            truth.PickDigit(9);
            truth.SelectRound(0);
            s.Live.Code.Parts.ClearButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            TypeKey(s, Key.Escape, "clear-keeps-other-edits");
            if (s.Live.Code.Input is not TruthInput after || after.Code?.Contains("Showroom.brushteeth.9", StringComparison.Ordinal) != true)
                throw new InvalidOperationException("clear-keeps-other-edits: Esc after a one-round Temizle dropped the edit.");

            ShowTrial(s, PreviewData.Cycle(Clock.Started)[2]);
            s.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            s.Live.Code.Parts.ClearButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            TypeKey(s, Key.Escape, "clear-keeps-other-edits");
            if (s.Live.Code.Input is not null) throw new InvalidOperationException("clear-keeps-other-edits: Temizle then Esc did not cancel the murder Düzelt.");
        }),
    };
    RunChecks("DRAFT-CHECK", checks, localesFolder);
}

// The saved broadcast code's panel (spec A) is on screen: read-only (the mouse passes through, nothing focusable, no
// hand cursor on a key), the side column filled by the layout. Returns the display.
static BroadcastDisplay BroadcastPanelShown(ShellView shell, string scene)
{
    var display = shell.Live.Code.Parts.Display as BroadcastDisplay ?? throw new InvalidOperationException(scene + ": the saved code is not the broadcast panel.");
    var panel = FindLogical<BroadcastPanel>(display) ?? throw new InvalidOperationException(scene + ": the broadcast display holds no panel.");
    if (panel.IsHitTestVisible || panel.Focusable || panel.Visibility != Visibility.Visible)
        throw new InvalidOperationException(scene + ": the saved broadcast panel is not read-only (hit testing or focus on) or is hidden.");
    if (Descendants(panel).OfType<FrameworkElement>().Any(e => e.ReadLocalValue(FrameworkElement.CursorProperty) != DependencyProperty.UnsetValue || e.Focusable))
        throw new InvalidOperationException(scene + ": a key of the saved broadcast panel has a cursor or takes focus.");
    if (display.Side is null || !IsInside(shell.Live.Code.Parts.Stamp, display))
        throw new InvalidOperationException(scene + ": the stamp is not in the panel's side column.");
    return display;
}

static IEnumerable<DependencyObject> Descendants(DependencyObject node)
{
    foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
    {
        yield return child;
        foreach (var inner in Descendants(child)) yield return inner;
    }
}

static bool IsInside(DependencyObject element, DependencyObject ancestor)
{
    for (var node = element; node is not null; node = LogicalTreeHelper.GetParent(node))
        if (ReferenceEquals(node, ancestor)) return true;
    return false;
}

// The saved broadcast panel's state checks (spec A) with no picture: each throws on a wrong state and prints one
// BROADCAST-CHECK line.
static void BroadcastChecks(string localesFolder)
{
    var known = PreviewData.Cycle(Clock.Started)[4]; // TSR_MT01, seed 215215: C01 I14 L25 saved
    var checks = new (string Name, Action<ShellView> Check)[]
    {
        // Every design switch moves the parts along: design 5 has the stamp, the own-entry line and Düzelt in the side
        // column, designs 6 and 7 the stamp only (their line and Düzelt are where Kaydet and Temizle are).
        ("switch-moves-side-column", s =>
        {
            ShowTrial(s, known);
            foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7, DesignId.Design5, DesignId.Design7, DesignId.Design6, DesignId.Design5 })
            {
                s.Live.SetDesign(design);
                var display = BroadcastPanelShown(s, "switch-moves-side-column (" + design + ")");
                var parts = s.Live.Code.Parts;
                var inColumn = IsInside(parts.OwnLine, display) && IsInside(parts.EditButton, display);
                if (inColumn != (design == DesignId.Design5) || parts.OwnLine.Parent is null || parts.EditButton.Parent is null)
                    throw new InvalidOperationException("switch-moves-side-column: in " + design + " the own-entry line and Düzelt are "
                        + (inColumn ? "" : "not ") + "in the side column.");
            }
        }),
        // Düzelt (in the side column) opens the entry with the saved code; Esc goes back to the panel, which takes the
        // parts again.
        ("edit-and-back", s =>
        {
            foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
            {
                s.Live.SetDesign(design);
                ShowTrial(s, known);
                BroadcastPanelShown(s, "edit-and-back (" + design + ")");
                s.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                var input = s.Live.Code.Input as BroadcastInput ?? throw new InvalidOperationException("edit-and-back: Düzelt opened no broadcast entry.");
                if (input.Code != "C01 I14 L25") throw new InvalidOperationException("edit-and-back: Düzelt shows " + input.Code + ", not C01 I14 L25.");
                TypeKey(s, Key.Escape, "edit-and-back");
                BroadcastPanelShown(s, "edit-and-back (" + design + ", after Esc)");
            }
        }),
        // A code that does not parse as a broadcast code shows nothing on the panel (the section shows it as text); a
        // good one shows, and a screen reader reads it as the code.
        ("bad-code-shows-nothing", s =>
        {
            var display = new BroadcastDisplay();
            display.Show("C11 I14 L25");
            var panel = FindLogical<BroadcastPanel>(display) ?? throw new InvalidOperationException("bad-code-shows-nothing: no panel.");
            if (panel.Visibility == Visibility.Visible || AutomationProperties.GetName(panel) != "")
                throw new InvalidOperationException("bad-code-shows-nothing: the panel shows a code that does not parse.");
            display.Show("c01  i14 l25");
            if (panel.Visibility != Visibility.Visible || AutomationProperties.GetName(panel) != "C01 I14 L25")
                throw new InvalidOperationException("bad-code-shows-nothing: the panel stays hidden for a good code or reads it as " + AutomationProperties.GetName(panel) + ".");
        }),
    };
    RunChecks("BROADCAST-CHECK", checks, localesFolder);
}

// Release 1.3.0 (spec B, D): the source line and the vote row. Murder, broadcast and free text in each source state;
// Beguile and Win the Truth with an adder's badge; the gate closed; the cross pressed; and the last trial view.
static IEnumerable<(string Name, Action<ShellView> Build)> SourceScenes()
{
    foreach (var (format, index) in new[] { ("murder", 2), ("broadcast", 4), ("freetext", 0) })
        foreach (var (state, meta) in Sources.States)
            yield return ("source-" + format + "-" + state, s => ShowSource(s, PreviewData.Cycle(Clock.Started)[index], meta));
    yield return ("source-beguile-by-up", s => ShowSource(s, PreviewData.Cycle(Clock.Started)[6], Sources.ByUp));
    yield return ("source-truth-by-up", s => ShowSource(s, PreviewData.Cycle(Clock.Started)[8], Sources.ByUp));
    // The gate closed: the badge and the name stay, the vote row goes.
    yield return ("source-murder-gate-closed", s => ShowSource(s, PreviewData.Cycle(Clock.Started)[2], Sources.ByUp, gateOpen: false));
    // The cross pressed (through the button) on a code the caller voted up: 3 up, 0 down becomes 2 up, 1 down.
    yield return ("source-murder-pressed-down", s =>
    {
        ShowSource(s, PreviewData.Cycle(Clock.Started)[2], Sources.ByUp);
        Click(s, WindowText.VoteDown);
        ExpectVotes(s, new CodeMeta(Sources.Kadrxy, 2, 1, CodeVote.Down), "source-murder-pressed-down");
    });
    // A vote button with its hover look (Motion.Show, no animation).
    yield return ("source-murder-vote-hover", s =>
    {
        ShowSource(s, PreviewData.Cycle(Clock.Started)[2], Sources.ByNone);
        Motion.Show(s.Live.Code.Parts.Votes.UpButton, MotionState.Hover);
    });
    // The caller's own contribution (final review M1): the adder line and badge, no vote row.
    yield return ("source-murder-own-contribution", s => ShowSource(s, PreviewData.Cycle(Clock.Started)[2], Sources.OwnContribution));
    // A 64-character adder's name (the longest the server's card holds), the widest letters: the line ends in an
    // ellipsis within the design (review R4).
    yield return ("source-murder-long-name", s => ShowSource(s, PreviewData.Cycle(Clock.Started)[2], Sources.LongName));
    yield return ("source-broadcast-long-name", s => ShowSource(s, PreviewData.Cycle(Clock.Started)[4], Sources.LongName));
    // The last trial view under a community code: the same line and row as the live view.
    yield return ("last-source-broadcast-by-up", s => LastSource(s, "TSR_MT01", "215215", Sources.ByUp));
    yield return ("last-source-murder-archive-down", s => LastSource(s, "RES_MT01", "978978", Sources.ArchiveDown));
}

// <state>'s saved code shown from the community with <meta> (null: the player's own record) over the preview store, the
// vote row connected (the gate open unless told otherwise; a press changes the store only, as in --preview).
static AnswerStore ShowSource(ShellView shell, TrialState state, CodeMeta? meta, bool gateOpen = true)
{
    var store = SourceStore(PreviewData.CreateStore(), state.TrialId!, state.Seed!, meta);
    shell.Live.UseVotes(() => gateOpen, (trial, seed, _, pressed) => store.ApplyVote(trial, seed, pressed));
    ShowTrial(shell, state, store);
    return store;
}

// The store's own code for (trial, seed) becomes the community code with <meta>, next to the preview contributors and
// owner (null meta: the store as it is, the code stays the player's own).
static AnswerStore SourceStore(AnswerStore store, string trial, string seed, CodeMeta? meta)
{
    if (meta is not null && store.Table.Find(trial, seed) is { } shown)
        store.SetCommunity(CommunityCodes.Create("render", new (AnswerEntry, CodeMeta?)[] { (shown, meta) }, PreviewData.Contributors(), PreviewData.Owner));
    return store;
}

// The lobby with the last trial (trial, seed) whose code comes from the community with <meta>, its view opened.
static void LastSource(ShellView shell, string trial, string seed, CodeMeta meta)
{
    var store = SourceStore(CodeFormats.Store(), trial, seed, meta);
    shell.Live.UseVotes(() => true, (t, sd, _, pressed) => store.ApplyVote(t, sd, pressed));
    Lobby(shell, CodeFormats.Last(trial, seed, "Normal"), store);
    Click(shell, WindowText.ShowLastTrial);
}

static void ExpectVotes(ShellView shell, CodeMeta expected, string scene)
{
    var votes = shell.Live.Code.Parts.Votes;
    if (votes.Visibility != Visibility.Visible || votes.Shown != expected)
        throw new InvalidOperationException(scene + ": the vote row shows " + votes.Shown + " (" + votes.Visibility + "), expected " + expected + ".");
}

// The İstatistik page over five trials' codes, then a codes sync brings <count> contributors (0: none, no owner); scrolled
// to the end, where the card is.
static AnswerStore StatsContributors(ShellView shell, int count)
{
    var store = new AnswerStore(StatsTable(("RES_MT01", 914), ("TSR_MT01", 916), ("CHJ_MT02", 882), ("FPI_MT01", 793), ("MHS_MT01", 11)), _ => null);
    shell.Stats.Bind(store);
    shell.ShowTab(ShellTab.Stats);
    store.SetCommunity(CommunityCodes.Create("render", Array.Empty<(AnswerEntry, CodeMeta?)>(), PreviewData.Contributors(count),
        count > 0 ? PreviewData.Owner : null));
    shell.Stats.ScrollToEnd();
    return store;
}

// Emeği geçenler bound to a store that a codes sync then fills with the preview's 30 contributors and owner (and, with
// <signOut>, empties again).
static void CreditsStore(ShellView shell, bool signOut)
{
    var store = PreviewData.CreateStore();
    shell.Credits.Bind(store);
    store.SetCommunity(PreviewData.Community(30));
    if (signOut) store.SetCommunity(CommunityCodes.Empty);
    shell.ShowTab(ShellTab.Credits);
    LayOut(shell);
}

// The source line and the vote row's state checks with no picture: each throws on a wrong state and prints one
// SOURCE-CHECK line.
static void SourceChecks(string localesFolder)
{
    var murder = PreviewData.Cycle(Clock.Started)[2]; // RES_MT01, seed 978978: 266
    static void Expect(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    var checks = new (string Name, Action<ShellView> Check)[]
    {
        // A press changes the vote at once; pressing the selected one clears it.
        ("press-applies-and-clears", s =>
        {
            ShowSource(s, murder, Sources.ByUp);
            ExpectVotes(s, Sources.ByUp, "press-applies-and-clears (shown)");
            Click(s, WindowText.VoteUp);
            ExpectVotes(s, new CodeMeta(Sources.Kadrxy, 2, 0, CodeVote.None), "press-applies-and-clears (up cleared)");
            Click(s, WindowText.VoteDown);
            ExpectVotes(s, new CodeMeta(Sources.Kadrxy, 2, 1, CodeVote.Down), "press-applies-and-clears (down)");
            Click(s, WindowText.VoteDown);
            ExpectVotes(s, new CodeMeta(Sources.Kadrxy, 2, 0, CodeVote.None), "press-applies-and-clears (down cleared)");
        }),
        // The gate closed hides the row (the badge and the name stay); the tick after it opens shows the row.
        ("gate-follows-the-tick", s =>
        {
            var open = false;
            var store = SourceStore(PreviewData.CreateStore(), "RES_MT01", "978978", Sources.ByUp);
            s.Live.UseVotes(() => open, (trial, seed, _, pressed) => store.ApplyVote(trial, seed, pressed));
            ShowTrial(s, murder, store);
            var parts = s.Live.Code.Parts;
            Expect(parts.Votes.Visibility == Visibility.Collapsed && parts.Badge.Visibility == Visibility.Visible
                && parts.OwnLine.Text == "Ekleyen: Kadrxy 620km/h", "gate-follows-the-tick: with the gate closed the row shows or the line is " + parts.OwnLine.Text);
            open = true;
            s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, murder), murder, PreviewData.Network, Clock.Now);
            ExpectVotes(s, Sources.ByUp, "gate-follows-the-tick (opened)");
        }),
        // Not a real seed (not n x 1001): the line stays, the row never shows.
        ("fake-seed-hides", s =>
        {
            var state = PreviewData.Trial("RES_MT01", "Easy", "12345", Clock.Started);
            var store = new AnswerStore(AnswerTable.Empty, _ => null);
            store.SetCommunity(CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[]
            {
                (new AnswerEntry("RES_MT01", "12345", "266", null, DateTimeOffset.UnixEpoch), Sources.ByUp),
            }));
            s.Live.UseVotes(() => true, (trial, seed, _, pressed) => store.ApplyVote(trial, seed, pressed));
            ShowTrial(s, state, store);
            var parts = s.Live.Code.Parts;
            Expect(parts.Votes.Visibility == Visibility.Collapsed && parts.OwnLine.Text == "Ekleyen: Kadrxy 620km/h",
                "fake-seed-hides: the row shows for seed 12345 or the line is " + parts.OwnLine.Text);
        }),
        // An own code that differs from the community one is the player's record: no badge, no row.
        ("own-differs", s =>
        {
            var store = PreviewData.CreateStore();
            store.SetCommunity(CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[]
            {
                (new AnswerEntry("RES_MT01", "978978", "123", null, DateTimeOffset.UnixEpoch), Sources.ByUp),
            }));
            s.Live.UseVotes(() => true, (trial, seed, _, pressed) => store.ApplyVote(trial, seed, pressed));
            ShowTrial(s, murder, store);
            var parts = s.Live.Code.Parts;
            Expect(parts.Votes.Visibility == Visibility.Collapsed && parts.Badge.Visibility == Visibility.Collapsed
                && parts.OwnLine.Text.StartsWith("Senin kaydın", StringComparison.Ordinal), "own-differs: the line is " + parts.OwnLine.Text);
        }),
        // Community codes arriving under an open own view change the line and show the row at once (no tick).
        ("community-arrives", s =>
        {
            var store = PreviewData.CreateStore();
            s.Live.UseVotes(() => true, (trial, seed, _, pressed) => store.ApplyVote(trial, seed, pressed));
            ShowTrial(s, murder, store);
            var parts = s.Live.Code.Parts;
            Expect(parts.OwnLine.Text.StartsWith("Senin kaydın", StringComparison.Ordinal) && parts.Votes.Visibility == Visibility.Collapsed,
                "community-arrives: before the sync the line is " + parts.OwnLine.Text);
            SourceStore(store, "RES_MT01", "978978", Sources.ByUp);
            Expect(parts.OwnLine.Text == "Ekleyen: Kadrxy 620km/h" && parts.Badge.Visibility == Visibility.Visible,
                "community-arrives: after the sync the line is " + parts.OwnLine.Text);
            ExpectVotes(s, Sources.ByUp, "community-arrives");
        }),
        // Review M5: an own code saved for the key elsewhere (Veriler, an import) makes the code the player's own at once,
        // with no tick: no badge, no row, the own line; deleting it brings the community code, its line and row back.
        ("own-save-follows-without-a-tick", s =>
        {
            var store = ShowSource(s, murder, Sources.ByUp);
            var parts = s.Live.Code.Parts;
            Expect(store.Put(new AnswerEntry("RES_MT01", "978978", "123", "Easy", DateTimeOffset.UnixEpoch)) is null, "own-save-follows-without-a-tick: the save failed.");
            Expect(parts.Votes.Visibility == Visibility.Collapsed && parts.Badge.Visibility == Visibility.Collapsed
                && parts.OwnLine.Text.StartsWith("Senin kaydın", StringComparison.Ordinal),
                "own-save-follows-without-a-tick: after the own save the line is " + parts.OwnLine.Text);
            Expect(store.Remove("RES_MT01", "978978") is null, "own-save-follows-without-a-tick: the delete failed.");
            Expect(parts.OwnLine.Text == "Ekleyen: Kadrxy 620km/h" && parts.Badge.Visibility == Visibility.Visible,
                "own-save-follows-without-a-tick: after the delete the line is " + parts.OwnLine.Text);
            ExpectVotes(s, Sources.ByUp, "own-save-follows-without-a-tick");
        }),
        // Düzelt hides the line and the row (an entry has neither); Esc brings both back, in every design.
        ("edit-hides-the-row", s =>
        {
            foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
            {
                s.Live.SetDesign(design);
                ShowSource(s, murder, Sources.ByUp);
                var parts = s.Live.Code.Parts;
                parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Expect(parts.Votes.Visibility == Visibility.Collapsed && parts.Source.Visibility == Visibility.Collapsed,
                    "edit-hides-the-row: the entry in " + design + " still shows the line or the row.");
                TypeKey(s, Key.Escape, "edit-hides-the-row");
                ExpectVotes(s, Sources.ByUp, "edit-hides-the-row (" + design + ", after Esc)");
            }
        }),
        // Every design places the line and the row inside the live view for every format, design switches included.
        ("every-design-places-them", s =>
        {
            foreach (var index in new[] { 0, 2, 4, 6, 8 })
            {
                ShowSource(s, PreviewData.Cycle(Clock.Started)[index], Sources.ByUp);
                foreach (var design in new[] { DesignId.Design6, DesignId.Design7, DesignId.Design5, DesignId.Design7, DesignId.Design6, DesignId.Design5 })
                {
                    s.Live.SetDesign(design);
                    var parts = s.Live.Code.Parts;
                    Expect(IsInside(parts.Source, s.Live) && IsInside(parts.Votes, s.Live) && IsInside(parts.OwnLine, parts.Source)
                        && IsInside(parts.Badge, parts.Source), "every-design-places-them: cycle " + index + " in " + design + " leaves the line or the row out.");
                    Expect(parts.Votes.Look == (design == DesignId.Design7 ? CodeLook.Paper : CodeLook.Dark),
                        "every-design-places-them: the row has the " + parts.Votes.Look + " look in " + design + ".");
                    ExpectVotes(s, Sources.ByUp, "every-design-places-them (cycle " + index + ", " + design + ")");
                }
            }
        }),
        // The İstatistik card and the credits page follow the store: a vote keeps the list (no rebuild), a sign-out hides
        // the card.
        ("stats-and-credits-follow", s =>
        {
            var store = ShowSource(s, murder, Sources.ByUp);
            s.Stats.Bind(store);
            s.Credits.Bind(store);
            var card = FindNamed(s.Stats, "ContributorsBlock");
            var before = FindLogical<PlayerBadge>(FindNamed(s.Stats, "LeftContributors"));
            Expect(card.Visibility == Visibility.Visible && before is not null, "stats-and-credits-follow: the card does not show the contributors.");
            Click(s, WindowText.VoteDown);
            Expect(ReferenceEquals(before, FindLogical<PlayerBadge>(FindNamed(s.Stats, "LeftContributors"))),
                "stats-and-credits-follow: a vote rebuilt the card.");
            store.SetCommunity(CommunityCodes.Empty);
            Expect(card.Visibility == Visibility.Collapsed, "stats-and-credits-follow: the card stays after a sign-out.");
        }),
    };
    RunChecks("SOURCE-CHECK", checks, localesFolder);
    RunChecks("SOURCE-CHECK", SourceRoomChecks(), localesFolder);
}

// Review R1, R4: in every language and design, a 64-character adder's name keeps the source line and Düzelt inside the
// design (every fixed-size box around them, and design 7's paper margins), the whole line in the tooltip; and in Arabic
// the line's text box is as wide as its text, so right-to-left text stays next to the badge.
static IEnumerable<(string Name, Action<ShellView> Check)> SourceRoomChecks()
{
    var formats = new[] { ("murder", PreviewData.Cycle(Clock.Started)[2]), ("broadcast", PreviewData.Cycle(Clock.Started)[4]), ("decoder", PreviewData.Cycle(Clock.Started)[14]) };
    foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
    {
        foreach (var (format, state) in formats)
            yield return ("long-name-in-room-" + format + "-" + design, s =>
            {
                foreach (var language in Locales.All)
                {
                    Switch(s, language);
                    s.Live.SetDesign(design);
                    ShowSource(s, state, Sources.LongName);
                    LayOut(s);
                    var parts = s.Live.Code.Parts;
                    var scene = "long-name-in-room " + format + " " + design + " " + language;
                    ExpectInRoom(parts.Source, scene);
                    ExpectInRoom(parts.EditButton, scene);
                    if (parts.OwnLine.ToolTip as string != parts.OwnLine.Text || !parts.OwnLine.Text.Contains(Sources.LongName.By!.Name))
                        throw new InvalidOperationException(scene + ": the tooltip is not the whole line (" + parts.OwnLine.ToolTip + ").");
                }
            });
        yield return ("rtl-text-next-to-badge-" + design, s =>
        {
            Switch(s, "ar-SA");
            s.Live.SetDesign(design);
            ShowSource(s, formats[0].Item2, Sources.ByUp);
            LayOut(s);
            var own = s.Live.Code.Parts.OwnLine;
            own.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (own.ActualWidth > own.DesiredSize.Width + 1)
                throw new InvalidOperationException("rtl-text-next-to-badge " + design + ": the text box is " + own.ActualWidth
                    + " px wide for a " + own.DesiredSize.Width + " px text, so the text sits away from the badge.");
        });
        yield return ("rtl-text-next-to-badge-decoder-" + design, s =>
        {
            Switch(s, "ar-SA");
            s.Live.SetDesign(design);
            ShowSource(s, formats[2].Item2, Sources.ByUp);
            LayOut(s);
            var own = s.Live.Code.Parts.OwnLine;
            own.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (own.ActualWidth > own.DesiredSize.Width + 1)
                throw new InvalidOperationException("rtl-text-next-to-badge-decoder " + design + ": the text box is " + own.ActualWidth
                    + " px wide for a " + own.DesiredSize.Width + " px text, so the text sits away from the badge.");
        });
    }
}

// <part> lies inside every ancestor up to its code layout that has a set width or height, and inside design 7's paper
// margins (the dashed line's 50 px).
static void ExpectInRoom(FrameworkElement part, string scene)
{
    var box = new Rect(0, 0, part.ActualWidth, part.ActualHeight);
    // A Viewbox holds its child in a plain visual: the walk goes on through such visuals.
    for (var at = VisualTreeHelper.GetParent(part); at is not null; at = VisualTreeHelper.GetParent(at))
    {
        if (at is not FrameworkElement room) continue;
        var inRoom = part.TransformToAncestor(room).TransformBounds(box);
        var margin = room is CodeLayout7 ? 50 : 0;
        var wide = !double.IsNaN(room.Width) && (inRoom.Left < margin - 0.5 || inRoom.Right > room.Width - margin + 0.5);
        var tall = !double.IsNaN(room.Height) && (inRoom.Top < -0.5 || inRoom.Bottom > room.Height + 0.5);
        if (wide || tall)
            throw new InvalidOperationException(scene + ": " + part.GetType().Name + " at " + inRoom + " leaves its " + room.GetType().Name
                + " (" + room.Width + " x " + room.Height + ").");
        if (room is ICodeLayout) return;
    }
    throw new InvalidOperationException(scene + ": " + part.GetType().Name + " is not inside a code layout.");
}

static FrameworkElement FindNamed(FrameworkElement root, string name) =>
    root.FindName(name) as FrameworkElement ?? throw new InvalidOperationException("No element named " + name + ".");

static void ShowTrialWith(ShellView shell, TrialState state, DraftStore drafts)
{
    shell.Live.Bind(PreviewData.CreateStore(), drafts);
    shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, Clock.Now);
}

// The Win the Truth entry (four players): round 1 with Illusion Cube / sharing / 4 and Library / water / 7, the third
// device active with Rabbit Bedroom picked. The digits go through the code section's key path.
static void TruthMidEntry(ShellView shell)
{
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[9]);
    var input = TruthEntry(shell, "TruthMidEntry");
    input.PickRoom("IllusionCube");
    input.PickSign("sharing");
    TypeKey(shell, Key.D4, "TruthMidEntry");
    input.PickRoom("Library");
    input.PickSign("water");
    TypeKey(shell, Key.D7, "TruthMidEntry");
    input.PickRoom("RabbitBedroom");
    if (input.Slot != 2) throw new InvalidOperationException("TruthMidEntry: device " + (input.Slot + 1) + " is active, not 3.");
}

static TruthInput TruthEntry(ShellView shell, string scene) =>
    shell.Live.Code.Input as TruthInput ?? throw new InvalidOperationException(scene + ": the entry is not the Win the Truth input.");

static IEnumerable<(string Name, Action<ShellView> Build)> LastTrialScenes()
{
    yield return ("lobby-last-known", s => Lobby(s, PreviewData.Last("978978")));
    yield return ("last-trial-view", s =>
    {
        Lobby(s, PreviewData.Last("296296"));
        Click(s, WindowText.ShowLastTrial);
    });
    // The strip's code line for the per-trial formats: Beguile icons, Win the Truth digits (partial), no code at all.
    yield return ("lobby-last-beguile", s => Lobby(s, CodeFormats.Last("FPI_MT01", "77077", "Normal"), CodeFormats.Store()));
    yield return ("lobby-last-truth", s => Lobby(s, CodeFormats.Last("FPI_MT02", "808808", "Normal"), CodeFormats.Store()));
    yield return ("lobby-last-nocode", s => Lobby(s, CodeFormats.Last("ORS_MT01", "512512", "Hard"), CodeFormats.Store()));
    // The saved broadcast code in the last trial view: the read-only panel, as in the live view (spec A).
    yield return ("last-trial-broadcast", s =>
    {
        Lobby(s, CodeFormats.Last("TSR_MT01", "215215", "Normal"), CodeFormats.Store());
        Click(s, WindowText.ShowLastTrial);
        BroadcastPanelShown(s, "last-trial-broadcast");
    });
}

// The lobby scene with a last trial under it (the preview store: 978978 has the code 266, 296296 none).
static void Lobby(ShellView shell, LastTrial last, AnswerStore? store = null)
{
    shell.Live.Bind(store ?? PreviewData.CreateStore());
    shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive), null, null, Clock.Now, last);
}

// Clicks the button the layout placed (found by its accessible name), so the wiring is checked too.
static void Click(ShellView shell, string name)
{
    var button = FindButton(shell, name) ?? throw new InvalidOperationException("No placed button named " + name + ".");
    button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
}

static Button? FindButton(DependencyObject node, string name)
{
    if (node is Button button && AutomationProperties.GetName(button) == name) return button;
    foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
        if (FindButton(child, name) is { } found) return found;
    return null;
}

// A key through the code section's own key path (as from the window). That path ignores Ctrl/Alt combinations and
// reads the real keyboard: wait for a held modifier to be released, and fail rather than draw a wrong scene.
static void TypeKey(ShellView shell, Key key, string scene)
{
    var deadline = DateTime.Now.AddSeconds(10);
    while (Keyboard.Modifiers != ModifierKeys.None && DateTime.Now < deadline) Thread.Sleep(50);
    if (!shell.Live.Code.HandleKey(key))
        throw new InvalidOperationException(scene + ": the code section did not take " + key + " (a modifier key is held?).");
}

// A complete murder code, so Kaydet is enabled, then the button in the given state.
static void MurderButton(ShellView shell, string scene, MotionState state)
{
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[3]);
    foreach (var key in new[] { Key.D4, Key.D7, Key.D1, Key.D9 }) TypeKey(shell, key, scene);
    var save = shell.Live.Code.Parts.SaveButton;
    if (!save.IsEnabled) throw new InvalidOperationException(scene + ": Kaydet is disabled, the code is not complete.");
    Motion.Show(save, state);
}

// The Beguile entry with the moon picked, then the star key (found by its accessible name) in the given state.
static void BeguileKey(ShellView shell, string scene, MotionState state)
{
    BeguileMidEntry(shell);
    var name = WindowText.BeguileSymbol("star");
    var key = FindButton(shell, name) ?? throw new InvalidOperationException(scene + ": no symbol key named " + name + ".");
    Motion.Show(key, state);
}

// Rows Primary, Secondary, Danger; columns Idle, Hover, Pressed, Focused, Disabled: every one drawn by Motion.Show on
// a dark panel laid over the whole view.
static void ButtonsSheet(ShellView shell)
{
    string[] titles = { "Normal", "Üzerinde", "Basılı", "Klavye odağı", "Devre dışı" };
    var states = new[] { MotionState.Idle, MotionState.Hover, MotionState.Pressed, MotionState.Focused, MotionState.Disabled };
    var rows = new (string Label, string Style, string Text)[]
    {
        ("Birincil", "PrimaryButton", WindowText.Save), ("İkincil", "SecondaryButton", WindowText.ContactOwner), ("Tehlike", "DangerButton", WindowText.DeleteAll),
    };
    var grid = new Grid { Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x0E, 0x12)) };
    Grid.SetRowSpan(grid, 2);
    grid.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/TrialsOverlay;component/Theme.xaml", UriKind.Relative) });
    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
    foreach (var _ in titles) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
    for (var r = 0; r <= rows.Length; r++) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(r == 0 ? 90 : 110) });
    TextBlock Label(string text, int row, int column)
    {
        var block = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = column == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Center };
        block.SetResourceReference(FrameworkElement.StyleProperty, "BodyText");
        Grid.SetRow(block, row);
        Grid.SetColumn(block, column);
        grid.Children.Add(block);
        return block;
    }
    for (var c = 0; c < titles.Length; c++) Label(titles[c], 0, c + 1);
    for (var r = 0; r < rows.Length; r++)
    {
        Label(rows[r].Label, r + 1, 0).Margin = new Thickness(40, 0, 0, 0);
        for (var c = 0; c < states.Length; c++)
        {
            var button = new Button { Content = rows[r].Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsEnabled = states[c] != MotionState.Disabled };
            button.SetResourceReference(FrameworkElement.StyleProperty, rows[r].Style);
            Grid.SetRow(button, r + 1);
            Grid.SetColumn(button, c + 1);
            grid.Children.Add(button);
            // Ready before Show: the style and template must be applied for the part to be found.
            button.ApplyTemplate();
            Motion.Show(button, states[c]);
        }
    }
    ((Panel)shell.Content).Children.Add(grid);
}

// The Decoder's shared parts on one sheet: the vault keypad with 3 and 4 dimmed, the row keypad, and five stations (a named
// one with a code, the active one with the caret, Train Depot split with Sun picked, an idle unnamed one, an unknown one).
// Each part is checked for its accessible name and size; a wrong one throws.
static void DecoderParts(ShellView shell, CodeLook look)
{
    var paper = look == CodeLook.Paper;
    var scene = paper ? "decoder-parts-paper" : "decoder-parts";
    var sheet = new Canvas { Background = PageBrush(paper ? ArtNames.NewspaperPaper : ArtNames.PageBackground) };
    Grid.SetRowSpan(sheet, 2);
    var vault = new PuzzleKeypad(KeypadFace.AmberTag, KeypadLayout.Vault);
    vault.Dim(new HashSet<int> { 3, 4 });
    var row = new PuzzleKeypad(KeypadFace.AmberTag, KeypadLayout.Row);
    var shipping = new DecoderStation("Shipping Yard", true);
    shipping.Show("Triangle", new int?[] { 1, 2, 3 }, false, null, false);
    var chem = new DecoderStation("Chem Co", true);
    chem.Show("Skull", new int?[] { 3, 4, null }, true, 2, false);
    var depot = new DecoderStation("Train Depot", true);
    depot.Show("Sun", new int?[] { null, null, null }, false, null, false, new[] { "Eye", "Sun", "Spiral" });
    var star = new DecoderStation(null, true);
    star.Show("Star", new int?[] { null, null, null }, false, null, true);
    var unknown = new DecoderStation(null, true);
    unknown.Show(null, new int?[] { null, null, null }, false, null, false);
    var parts = new (FrameworkElement Part, double X, double Y)[]
    {
        (vault, 40, 30), (row, 250, 30), (shipping, 40, 250), (chem, 250, 250), (depot, 460, 250), (star, 670, 250), (unknown, 880, 250),
    };
    foreach (var (part, x, y) in parts)
    {
        ((ILookable)part).SetLook(look);
        Canvas.SetLeft(part, x);
        Canvas.SetTop(part, y);
        sheet.Children.Add(part);
    }
    ((Panel)shell.Content).Children.Add(sheet);
    LayOut(shell);

    string[] expected = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", WindowText.KeypadErase };
    var names = Descendants(vault).OfType<Button>().Where(b => CodeRole.Of(b) == CodeRole.Key).Select(AutomationProperties.GetName).ToArray();
    if (!names.OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(expected.OrderBy(n => n, StringComparer.Ordinal)))
        throw new InvalidOperationException(scene + ": the vault pad's keys are named " + string.Join("|", names));
    foreach (var pad in new[] { vault, row })
        foreach (var key in Descendants(pad).OfType<Button>().Where(b => CodeRole.Of(b) == CodeRole.Key))
        {
            // The vault's 0 spans two columns (86 px); every other key is 40 x 32.
            var wide = pad == vault && AutomationProperties.GetName(key) == "0";
            if (key.ActualWidth != (wide ? 86 : 40) || key.ActualHeight != 32)
                throw new InvalidOperationException(scene + ": key " + AutomationProperties.GetName(key) + " is " + key.ActualWidth + " x " + key.ActualHeight);
        }
    if (AutomationProperties.GetName(shipping) != "Shipping Yard: 123")
        throw new InvalidOperationException(scene + ": the first station is named " + AutomationProperties.GetName(shipping));
    if (AutomationProperties.GetName(star) != "Yıldız: ???")
        throw new InvalidOperationException(scene + ": the idle station is named " + AutomationProperties.GetName(star));
    Console.WriteLine("DECODER-PARTS ok " + scene);
}

static Brush PageBrush(string name) =>
    Art.Image(name) is { } image ? new ImageBrush(image) { Stretch = Stretch.UniformToFill } : Brushes.DimGray;

static void ShowTrial(ShellView shell, TrialState state, AnswerStore? store = null)
{
    shell.Live.Bind(store ?? PreviewData.CreateStore());
    shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, Clock.Now);
}

static void EntryWithError(ShellView shell)
{
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[1], PreviewData.CreateStore(_ => "disk dolu"));
    shell.Live.Code.Input!.Load("Taç 2, Kupa 3");
    shell.Live.Code.TrySave();
}

// The key goes through the code section's own key path (as from the window), not straight into the input. That
// path ignores Ctrl/Alt combinations and reads the real keyboard, so a modifier held by whoever uses the PC would
// drop the key: wait for it to be released, and fail rather than draw a scene without the digit.
static void SwitchMidEntry(ShellView shell, DesignId design)
{
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[3]);
    var deadline = DateTime.Now.AddSeconds(10);
    while (Keyboard.Modifiers != ModifierKeys.None && DateTime.Now < deadline) Thread.Sleep(50);
    if (!shell.Live.Code.HandleKey(Key.D4))
        throw new InvalidOperationException("switch-mid-entry: the code section did not take the key (a modifier key is held).");
    shell.Live.SetDesign(design);
}

// In-memory store only: the save delegate returns null, nothing touches disk, no dialog is ever opened.
static void SettingsScene(ShellView shell, AnswerTable table, string? brokenName, bool locked, DesignId design = DesignId.Design5,
    SettingsPage page = SettingsPage.Design, Func<string, string?>? pickLanguage = null, AnswerTable? community = null)
{
    shell.Settings.BindDesign(design, _ => null);
    shell.Settings.BindGeneral(Strings.Current.Language, CursorChoice.Game, pickLanguage ?? (_ => null), _ => null);
    var store = new AnswerStore(table, _ => null);
    shell.Settings.Bind(store, brokenName, locked, new Window());
    // After the bind, as a sync does: the page follows the store's Changed event.
    if (community != null) store.SetCommunity(community);
    shell.Settings.ShowPage(page);
    shell.ShowTab(ShellTab.Settings);
}

// About as many community codes as the server starts with, on trials the own samples (Sample, Many) never use, so
// none of the own rows is dropped as equal to a community code.
static AnswerTable CommunitySample() =>
    StatsTable(("RES_MT01", 999), ("TSR_MT01", 999), ("FPI_MT02", 999), ("TSR_MT02", 457));

// The Stats tab over an in-memory store.
static void StatsScene(ShellView shell, AnswerTable table)
{
    shell.Stats.Bind(new AnswerStore(table, _ => null));
    shell.ShowTab(ShellTab.Stats);
}

// count distinct synthetic seeds (n x 1001, n = 1..count) for each trial.
static AnswerTable StatsTable(params (string Trial, int Count)[] trials)
{
    var t = AnswerTable.Empty;
    var now = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
    foreach (var (trial, count) in trials)
        for (var n = 1; n <= count; n++)
            t = t.Put(new AnswerEntry(trial, (n * 1001).ToString(System.Globalization.CultureInfo.InvariantCulture), "4 7 1 9", null, now));
    return t;
}

// n distinct saved codes, newest first by their save time.
static AnswerTable Many(int n)
{
    var t = AnswerTable.Empty;
    var now = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
    string[] trials = { "DTS_MT01", "AET_MT02", "DTS_MT02", "SMC_MT01" };
    for (var i = 0; i < n; i++)
    {
        var seed = ((i + 1) * 1001).ToString(System.Globalization.CultureInfo.InvariantCulture);
        t = t.Put(new AnswerEntry(trials[i % trials.Length], seed, "4 7 1 9", null, now.AddHours(-i)));
    }
    return t;
}

static AnswerTable Sample()
{
    var t = AnswerTable.Empty;
    var now = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
    t = t.Put(new AnswerEntry("DTS_MT01", "978978", "4 7 1 9", "Hard", now));
    t = t.Put(new AnswerEntry("AET_MT02", "123123", "8 2 6 0", null, now.AddHours(-5)));
    t = t.Put(new AnswerEntry("DTS_MT02", "5005", "3 3 9 1", "Normal", now.AddDays(-2)));
    return t;
}

// Emeği geçenler with <count> fake contributors and the owner's card (0: none and no owner, the offline page), on a
// shell <width> wide (wider than 1120: maximized), scrolled to the top, the Katkı verenler block ("list") or the end.
static void CreditsScene(ShellView shell, int count, string scroll = "top", double width = ShellFrame.DesignWidth)
{
    if (width > ShellFrame.DesignWidth) shell.ShowMaximized(true);
    shell.Width = width;
    shell.Credits.SetContributors(PreviewData.Contributors(count), count > 0 ? PreviewData.Owner : null);
    shell.ShowTab(ShellTab.Credits);
    LayOut(shell);
    if (scroll == "list") shell.Credits.ScrollToContributors();
    else if (scroll == "end") shell.Credits.ScrollToEnd();
}

// The shell as a maximized window draws it: the restore glyph and the wide design width, then the scene.
static void Maximized(ShellView shell, Action build, double width = WideWidth)
{
    shell.ShowMaximized(true);
    shell.Width = ShellFrame.WideWidth(width, ShellFrame.DesignHeight);
    build();
}

// The shell's own width (1120, or wider when a scene makes it maximized) by the 720 design height.
static Size ShellSize(ShellView shell) => new(double.IsNaN(shell.Width) ? ShellFrame.DesignWidth : shell.Width, ShellFrame.DesignHeight);

static void LayOut(ShellView shell)
{
    var size = ShellSize(shell);
    shell.Measure(size);
    shell.Arrange(new Rect(size));
    shell.UpdateLayout();
}

static void Save(ShellView shell, string path) => File.WriteAllBytes(path, PngBytes(shell));

// The live page alone as PNG bytes (the title bar's tab underline animates, so a whole-shell compare is not stable).
static byte[] LiveBytes(ShellView shell)
{
    LayOut(shell);
    shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    var live = shell.Live;
    var bmp = new RenderTargetBitmap((int)Math.Ceiling(live.ActualWidth * 2), (int)Math.Ceiling(live.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
    bmp.Render(live);
    var encoder = new PngBitmapEncoder();
    encoder.Frames.Add(BitmapFrame.Create(bmp));
    using var stream = new MemoryStream();
    encoder.Save(stream);
    return stream.ToArray();
}

// The PNG bytes Save writes.
static byte[] PngBytes(ShellView shell)
{
    var size = ShellSize(shell);
    shell.Measure(size);
    shell.Arrange(new Rect(size));
    shell.UpdateLayout();
    // Let pending dynamic-resource and layout work finish before drawing.
    shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    var bmp = new RenderTargetBitmap((int)Math.Round(size.Width * 2), 1440, 192, 192, PixelFormats.Pbgra32);
    bmp.Render(shell);
    var encoder = new PngBitmapEncoder();
    encoder.Frames.Add(BitmapFrame.Create(bmp));
    using var stream = new MemoryStream();
    encoder.Save(stream);
    return stream.ToArray();
}

// The game cursor at 100/125/150/200 %: whether CursorFactory.Create builds it (in memory on this route, it writes
// nothing), whether its canvas has clean alpha, and cursor-check-<pct>.png with the normal and pressed canvas side by
// side on a checkerboard, enlarged 4x nearest-neighbour, with a 1 px red cross on the hotspot (the canvas centre).
static void CursorChecks(string outDir)
{
    const int zoom = 4, margin = 8, arm = 12;
    bool alphaOk = true;
    foreach (var pct in new[] { 100, 125, 150, 200 })
    {
        double scale = pct / 100.0;
        Console.WriteLine($"cursor-create {pct} " + (CursorFactory.Create(scale) is null ? "none" : "ok"));
        var canvases = new[] { CursorFactory.Compose(scale, pressed: false), CursorFactory.Compose(scale, pressed: true) };
        if (canvases.Any(png => png is null))
        {
            alphaOk = false;
            continue;
        }
        var images = canvases.Select(png => PngPixels(png!)).ToArray();
        int size = images[0].Width, tile = size * zoom;
        int width = 2 * tile + 3 * margin, height = tile + 2 * margin;
        var output = new byte[width * height * 4];
        for (var i = 0; i < output.Length; i++) output[i] = i % 4 == 3 ? (byte)255 : (byte)32;
        for (var n = 0; n < 2; n++)
        {
            var (w, h, px) = images[n];
            alphaOk &= CleanAlpha(w, h, px);
            int left = margin + n * (tile + margin), top = margin;
            for (var y = 0; y < tile; y++)
                for (var x = 0; x < tile; x++)
                {
                    int s = ((y / zoom) * w + x / zoom) * 4, o = ((top + y) * width + left + x) * 4;
                    byte back = ((x / 16 + y / 16) % 2 == 0) ? (byte)255 : (byte)200;
                    int a = px[s + 3];
                    for (var c = 0; c < 3; c++) output[o + c] = (byte)((px[s + c] * a + back * (255 - a) + 127) / 255);
                    output[o + 3] = 255;
                }
            int cx = left + size / 2 * zoom, cy = top + size / 2 * zoom;
            for (var d = -arm; d <= arm; d++)
            {
                Red(output, width, cx + d, cy);
                Red(output, width, cx, cy + d);
            }
        }
        SavePixels(Path.Combine(outDir, $"cursor-check-{pct}.png"), width, height, output);
        Console.WriteLine($"cursor-check-{pct}.png");
    }
    Console.WriteLine("cursor-alpha " + (alphaOk ? "ok" : "BAD"));
}

// Clean alpha: the four corners are fully transparent, and at least one pixel is partly transparent (soft edges).
static bool CleanAlpha(int width, int height, byte[] bgra)
{
    int Alpha(int x, int y) => bgra[(y * width + x) * 4 + 3];
    bool cornersClear = Alpha(0, 0) == 0 && Alpha(width - 1, 0) == 0 && Alpha(0, height - 1) == 0 && Alpha(width - 1, height - 1) == 0;
    bool soft = false;
    for (var i = 3; i < bgra.Length && !soft; i += 4) soft = bgra[i] is > 0 and < 255;
    return cornersClear && soft;
}

static void Red(byte[] bgra, int width, int x, int y)
{
    int o = (y * width + x) * 4;
    bgra[o] = 0;
    bgra[o + 1] = 0;
    bgra[o + 2] = 255;
}

// The twelve stage 3b art files at 128 px with their names, for the reviewer's check that none is a Murkoff logo.
static void NewArtSheet(string outDir)
{
    string[] names =
    {
        ArtNames.Cursor, ArtNames.CursorPressed, ArtNames.ObjectiveTv, ArtNames.CustoCellPoster,
        ArtNames.CluesmallHeart, ArtNames.CustoPlayerIcon, ArtNames.ObjectifInteract, ArtNames.TagInProgress,
        ArtNames.ObjectiveCheckmark, ArtNames.TagSave, ArtNames.Group, ArtNames.PlayerIcon(38),
        ArtNames.CluesmallCrown, ArtNames.CluesmallClub, ArtNames.CluesmallSpades, ArtNames.CluesmallDiamond,
        ArtNames.CluesmallStar, ArtNames.CluesmallEye, ArtNames.CluesmallMoon, ArtNames.CluesmallFire,
        ArtNames.CluesmallBunny, ArtNames.VariatorMirrorWorld, ArtNames.WttSymbolSleep, ArtNames.WttSymbolApple,
        ArtNames.WttSymbolBook, ArtNames.WttSymbolCleaning, ArtNames.WttSymbolDumbbells, ArtNames.WttSymbolWater,
        ArtNames.WttSymbolSharing, ArtNames.WttSymbolWashhands, ArtNames.WttSymbolBrushteeth,
        ArtNames.DecoderTriangle, ArtNames.DecoderSkull, ArtNames.DecoderSpiral, ArtNames.DecoderSun, ArtNames.DecoderStar,
    };
    const int cell = 176, art = 128, columns = 4;
    int rows = (names.Length + columns - 1) / columns;
    var visual = new DrawingVisual();
    using (var dc = visual.RenderOpen())
    {
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(42, 42, 42)), null, new Rect(0, 0, columns * cell, rows * cell));
        for (var i = 0; i < names.Length; i++)
        {
            double left = i % columns * cell + (cell - art) / 2.0, top = i / columns * cell + 12;
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(70, 70, 70)), null, new Rect(left, top, art, art));
            var image = Art.Image(names[i]);
            if (image != null)
            {
                double fit = art / Math.Max(image.Width, image.Height), w = image.Width * fit, h = image.Height * fit;
                dc.DrawImage(image, new Rect(left + (art - w) / 2, top + (art - h) / 2, w, h));
            }
            var label = new FormattedText(image != null ? names[i] : names[i] + " (missing)", System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, image != null ? Brushes.White : Brushes.OrangeRed, 1.0);
            dc.DrawText(label, new Point(i % columns * cell + (cell - label.Width) / 2, top + art + 8));
        }
    }
    var bmp = new RenderTargetBitmap(columns * cell, rows * cell, 96, 96, PixelFormats.Pbgra32);
    bmp.Render(visual);
    var encoder = new PngBitmapEncoder();
    encoder.Frames.Add(BitmapFrame.Create(bmp));
    using var stream = File.Create(Path.Combine(outDir, "art-new.png"));
    encoder.Save(stream);
    Console.WriteLine("art-new.png");
}

static (int Width, int Height, byte[] Bgra) PngPixels(byte[] png)
{
    using var stream = new MemoryStream(png);
    return Pixels(stream);
}

static (int Width, int Height, byte[] Bgra) Pixels(Stream stream)
{
    var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
    var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
    var pixels = new byte[bgra.PixelWidth * bgra.PixelHeight * 4];
    bgra.CopyPixels(pixels, bgra.PixelWidth * 4, 0);
    return (bgra.PixelWidth, bgra.PixelHeight, pixels);
}

static void SavePixels(string path, int width, int height, byte[] bgra)
{
    var encoder = new PngBitmapEncoder();
    encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, bgra, width * 4)));
    using var stream = File.Create(path);
    encoder.Save(stream);
}

// --compare: one line per PNG (same, DIFF, missing = in A only, new = in B only), BGRA rows from fromRow down.
// Exit 0 when nothing is DIFF or missing, else 1. Reads only; writes nothing.
static int Compare(string dirA, string dirB, int fromRow)
{
    foreach (var dir in new[] { dirA, dirB })
        if (!Directory.Exists(dir))
        {
            Console.Error.WriteLine("No such folder: " + dir);
            return 2;
        }
    HashSet<string> Names(string dir) => Directory.EnumerateFiles(dir, "*.png").Select(f => Path.GetFileName(f)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var a = Names(dirA);
    var b = Names(dirB);
    int same = 0, diff = 0, missing = 0, added = 0;
    foreach (var name in a.Union(b, StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.Ordinal))
    {
        string status;
        if (!b.Contains(name)) { status = "missing"; missing++; }
        else if (!a.Contains(name)) { status = "new"; added++; }
        else if (SamePixels(Path.Combine(dirA, name), Path.Combine(dirB, name), fromRow)) { status = "same"; same++; }
        else { status = "DIFF"; diff++; }
        Console.WriteLine(status + " " + name);
    }
    Console.WriteLine($"compare: {same} same, {diff} DIFF, {missing} missing, {added} new");
    return diff == 0 && missing == 0 ? 0 : 1;
}

static bool SamePixels(string pathA, string pathB, int fromRow)
{
    (int Width, int Height, byte[] Bgra) Read(string path)
    {
        using var stream = File.OpenRead(path);
        return Pixels(stream);
    }
    var (wa, ha, pa) = Read(pathA);
    var (wb, hb, pb) = Read(pathB);
    if (wa != wb || ha != hb) return false;
    int start = Math.Min(fromRow, ha) * wa * 4;
    return pa.AsSpan(start).SequenceEqual(pb.AsSpan(start));
}

// Release 1.3.0: what the server says about a community code in the source scenes.
static class Sources
{
    public static readonly PlayerCard Kadrxy = new("Kadrxy 620km/h", 38, 12, 45);

    // Added by a player with a full card, voted up by the caller.
    public static readonly CodeMeta ByUp = new(Kadrxy, 3, 0, CodeVote.Up);

    // From the base archive, voted down by the caller.
    public static readonly CodeMeta ArchiveDown = new(null, 1, 2, CodeVote.Down);

    // Added by a player with the longest name a card holds (64 characters, OnlineJson.MaxCardName), the widest letters.
    public static readonly CodeMeta LongName = new(new PlayerCard(string.Concat(Enumerable.Repeat("WM", 32)), 38, 12, 45), 3, 0, CodeVote.Up);

    // Added by the caller (own: the server takes no vote on it): the badge and the line, no vote row.
    public static readonly CodeMeta OwnContribution = new(Kadrxy, 3, 0, CodeVote.None, Own: true);

    // Added by a player at prestige 0 (the level alone on the chip), no vote from the caller.
    public static readonly CodeMeta ByNone = new(new PlayerCard("Rook", 5, 0, 23), 2, 1, CodeVote.None);

    // The scene suffixes: the own record (no community code), then the three community states.
    public static readonly (string Name, CodeMeta? Meta)[] States =
    {
        ("own", null), ("by-up", ByUp), ("archive-down", ArchiveDown), ("by-none", ByNone),
    };
}

static class Clock
{
    public static readonly DateTime Started = new(2026, 12, 6, 14, 0, 0);
    public static readonly DateTime Now = Started + TimeSpan.FromSeconds(192);
}

// Task 11 data: one saved code per format, built here so PreviewData stays untouched.
static class CodeFormats
{
    const string TruthPartial = "4|IllusionCube.sharing.4 Library.water.7 RabbitBedroom.book.2 QueenThrone.apple.9|Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1|";
    const string TruthFull = TruthPartial + "WallOfEyes.dumbbells.8 CarrotStorage.sleep.2 SpaceStation.washhands.7 Storm.cleaning.4";

    public static LastTrial Last(string id, string seed, string difficulty)
    {
        var started = new DateTime(2026, 12, 6, 13, 50, 0);
        var state = new TrialState(true, id, difficulty, seed, started, started + TimeSpan.FromSeconds(245), System.Collections.Immutable.ImmutableList<string>.Empty);
        return new LastTrial(state, PreviewData.Network);
    }

    // Newest first: Beguile, Win the Truth, murder, broadcast.
    public static AnswerTable Table()
    {
        var local = TimeSpan.Zero;
        var t = AnswerTable.Empty;
        t = t.Put(new AnswerEntry("FPI_MT01", "77077", "moon spades heart moon", "Normal", new DateTimeOffset(2026, 12, 7, 21, 14, 0, local)));
        t = t.Put(new AnswerEntry("FPI_MT02", "807807", TruthFull, "Normal", new DateTimeOffset(2026, 12, 7, 20, 2, 0, local)));
        t = t.Put(new AnswerEntry("RES_MT01", "978978", "266", "Easy", new DateTimeOffset(2026, 12, 6, 14, 32, 0, local)));
        t = t.Put(new AnswerEntry("TSR_MT01", "215215", "C01 I14 L25", "Normal", new DateTimeOffset(2026, 12, 5, 18, 47, 0, local)));
        return t;
    }

    // The lobby's store: the four rows plus the partial Win the Truth code of the strip.
    public static AnswerStore Store() =>
        new(Table().Put(new AnswerEntry("FPI_MT02", "808808", TruthPartial, "Normal", new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero))), _ => null);
}
