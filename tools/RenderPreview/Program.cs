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
// checks draw the maximized window on 16:9, 1440p (at 100 % and at 150 %), ultrawide, 5:4 and portrait work areas and
// print FRAME-GATE ok|BAD <name>; the restore gates maximize a scene, change it, restore it and print RESTORE-GATE
// same|DIFF <name> against the scene never maximized.
// RenderPreview --compare <dirA> <dirB> [fromRow] compares two such folders pixel by pixel and writes nothing.
// RenderPreview --candidates <outDir> [assetsDir] draws only the piece candidate scenes and their gate, and runs
// CANDIDATE-CHECK (a quick loop while working on the card). RenderPreview --frames <outDir> [assetsDir] runs only the
// frame checks and the restore gates (FRAME-GATE, RESTORE-GATE and their PNGs; no key is typed).
// RenderPreview --seedless <outDir> [assetsDir] draws the seedless-run scenes (saved and complete codes, the seedless candidates,
// Veriler with seedless rows), runs SEEDLESS-CHECK, SEEDLESS-LAYOUT and CANDIDATE-CHECK.
// RenderPreview --island <outDir> [assetsDir] draws the floating island's states (IslandPill) in all ten languages on three screens
// and runs ISLAND-CHECK, ISLAND-SETTING (the Yüzen ada card in Ayarlar > Genel) and the island SWITCH-GATEs; any BAD is a non-zero exit.
// The work areas of the maximized (wide) scenes: 1920 x 1032 (a 1080p monitor; design 1318.6 x 708.7, page scale 1.456)
// and 3440 x 1392 (ultrawide; design 1735.2 x 702.2, page scale 1.982). Laid out as MainWindow does it (UseFrame).
const double WideAreaWidth = 1920, WideAreaHeight = 1032;
const double UltraAreaWidth = 3440, UltraAreaHeight = 1392;
const string Usage = "Usage: RenderPreview <outDir> [assetsDir] | RenderPreview --candidates <outDir> [assetsDir] | RenderPreview --frames <outDir> [assetsDir] | RenderPreview --seedless <outDir> [assetsDir] | RenderPreview --island <outDir> [assetsDir] | RenderPreview --compare <dirA> <dirB> [fromRow] | RenderPreview --icon <path>";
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

var candidatesOnly = args[0] == "--candidates";
var framesOnly = args[0] == "--frames";
var seedlessOnly = args[0] == "--seedless";
var islandOnly = args[0] == "--island";
if (candidatesOnly || framesOnly || seedlessOnly || islandOnly)
{
    if (args.Length is < 2 or > 3)
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }
    args = args[1..];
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
        var locales = Path.Combine(RepoRoot(), "locales");
        if (framesOnly)
        {
            FrameChecks(outDir, locales);
            RestoreGates(outDir, locales);
            return;
        }
        if (islandOnly)
        {
            var islandProblems = IslandAll(outDir, locales);
            if (islandProblems > 0) throw new InvalidOperationException("ISLAND-CHECK: " + islandProblems + " BAD line(s) above.");
            return;
        }
        if (seedlessOnly)
        {
            foreach (var (name, language, build) in SeedlessRenders()) Render(outDir, name, build, locales, language);
            SeedlessChecks(locales);
            RefChecks(locales);
            SwitchGates(outDir, locales, RefGates());
            var layoutBad = SeedlessLayoutChecks(locales);
            var candidateProblems = CandidateChecks(locales);
            if (layoutBad > 0) throw new InvalidOperationException("SEEDLESS-LAYOUT: " + layoutBad + " BAD line(s) above.");
            if (candidateProblems > 0) throw new InvalidOperationException("CANDIDATE-CHECK: " + candidateProblems + " BAD line(s) above.");
            return;
        }
        if (candidatesOnly)
        {
            foreach (var (name, language, build) in CandidateRenders()) Render(outDir, name, build, locales, language);
            SwitchGates(outDir, locales, CandidateGates());
            var bad = CandidateChecks(locales);
            if (bad > 0) throw new InvalidOperationException("CANDIDATE-CHECK: " + bad + " BAD line(s) above.");
            return;
        }
        foreach (var logoSize in AppLogo.IconSizes) File.WriteAllBytes(Path.Combine(outDir, $"logo-{logoSize}.png"), AppLogo.Png(logoSize));
        foreach (var (name, build) in Scenes()) Render(outDir, name, build, locales);
        foreach (var (name, language, build) in LanguageScenes()) Render(outDir, name, build, locales, language);
        SwitchGates(outDir, locales, Gates());
        FrameChecks(outDir, locales);
        RestoreGates(outDir, locales);
        TruthChecks(locales);
        SeedlessChecks(locales);
        RefChecks(locales);
        DraftChecks(locales);
        BroadcastChecks(locales);
        DecoderChecks(locales);
        SourceChecks(locales);
        BarChecks(locales);
        DataKeysChecks(locales);
        EdgeChecks(locales);
        var codeBad = CodeChecks(locales);
        var seedlessBad = SeedlessLayoutChecks(locales);
        var candidateBad = CandidateChecks(locales);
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
        // The piece candidates, grouped at the end of the run: the scenes above keep their order.
        foreach (var (name, language, build) in CandidateRenders()) Render(outDir, name, build, locales, language);
        SwitchGates(outDir, locales, CandidateGates());
        // The floating island: its states in ten languages on three screens, the settings card and the language switch gates.
        var islandBad = IslandAll(outDir, locales);
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        if (codeBad > 0) throw new InvalidOperationException("CODE-CHECK: " + codeBad + " BAD line(s) above.");
        if (seedlessBad > 0) throw new InvalidOperationException("SEEDLESS-LAYOUT: " + seedlessBad + " BAD line(s) above.");
        if (candidateBad > 0) throw new InvalidOperationException("CANDIDATE-CHECK: " + candidateBad + " BAD line(s) above.");
        if (islandBad > 0) throw new InvalidOperationException("ISLAND-CHECK: " + islandBad + " BAD line(s) above.");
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
    // No seed in the log: the run's notepad with 1 and 6 typed (the seed row ??? / the candidates, the notes subtitle, no Kaydet) in every
    // design, and the lobby strip of a seedless last trial (the title alone, no code line).
    yield return ("trial-seedless-murder", SeedlessMurder);
    yield return ("trial-seedless-murder-d6", s => { s.Live.SetDesign(DesignId.Design6); SeedlessMurder(s); });
    yield return ("trial-seedless-murder-d7", s => { s.Live.SetDesign(DesignId.Design7); SeedlessMurder(s); });
    yield return ("scene-lobby-seedless-last", s => Lobby(s, PreviewData.Last(null)));
    // A complete code in a seedless run (Kaydet shown) and the same saved (stamp, Düzelt, no source line, no vote row), over a
    // store with no RES_MT01 code; the vault Decoder saved the same way.
    foreach (var (name, build) in new (string, Action<ShellView>)[]
    {
        ("trial-seedless-saved-murder", s => SeedlessCode(s, "2", "6", "6", "Enter")),
        ("trial-seedless-complete-murder", s => SeedlessCode(s, "2", "6", "6")),
        ("trial-seedless-saved-decoder-mhs", SeedlessSavedDecoder),
    })
    {
        yield return (name, build);
        yield return (name + "-d6", s => { s.Live.SetDesign(DesignId.Design6); build(s); });
        yield return (name + "-d7", s => { s.Live.SetDesign(DesignId.Design7); build(s); });
    }
    // Drafts: killer 1 and weapon 6 typed in the live run, the trial ends, and its last trial view opens from the strip
    // with the entry as it was left (the cursor on ROOM, Kaydet disabled); then the same for a seedless run's notepad.
    yield return ("last-entry-draft", s => LastDraft(s, PreviewData.Last("296296"), "last-entry-draft"));
    yield return ("last-entry-draft-d6", s => { s.Live.SetDesign(DesignId.Design6); LastDraft(s, PreviewData.Last("296296"), "last-entry-draft-d6"); });
    yield return ("last-entry-draft-d7", s => { s.Live.SetDesign(DesignId.Design7); LastDraft(s, PreviewData.Last("296296"), "last-entry-draft-d7"); });
    yield return ("last-notes-seedless", s => LastDraft(s, PreviewData.Last(null), "last-notes-seedless"));
    yield return ("last-notes-seedless-d6", s => { s.Live.SetDesign(DesignId.Design6); LastDraft(s, PreviewData.Last(null), "last-notes-seedless-d6"); });
    yield return ("last-notes-seedless-d7", s => { s.Live.SetDesign(DesignId.Design7); LastDraft(s, PreviewData.Last(null), "last-notes-seedless-d7"); });
    // The optional REF number (spec 2026-12-18-seedless-codes): the field open with 1 and 2, the red line after 0 and Enter, the
    // accepted 12 (the seed row then reads 12012 / #12), and the seedless last trial view with the field open, in every design.
    foreach (var scene in RefScenes()) yield return scene;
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
    // block (-list) and at the end, at 1120 and on a maximized 1920 x 1032 work area (-wide: 1318.6 design width; -ultra:
    // 3440 x 1392, 1735.2). "credits" above is the offline page (no contributors, no owner). With 1 or 2 people the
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
    yield return ("credits-0-wide", s => CreditsScene(s, 0, wide: true));
    yield return ("credits-3-wide-list", s => CreditsScene(s, 3, "list", true));
    yield return ("credits-30-wide", s => CreditsScene(s, 30, wide: true));
    yield return ("credits-30-wide-list", s => CreditsScene(s, 30, "list", true));
    yield return ("credits-100-wide-end", s => CreditsScene(s, 100, "end", true));
    yield return ("credits-100-ultra-list", s => Maximized(s, () => CreditsScene(s, 100, "list"), UltraAreaWidth, UltraAreaHeight));
    // The title bar normal (the middle caption button a square) and maximized (two squares) with the pages on the wide
    // shell: each keeps its content centred at 1120, the page art keeps its 1120 size (its edges fade); maximized the
    // title bar is drawn smaller in the shell (its design size on screen) and the page row keeps its 684 height.
    yield return ("shell-normal", s => s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive)));
    yield return ("shell-maximized", s => Maximized(s, () => s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive))));
    yield return ("shell-maximized-ultra", s => Maximized(s, () => s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive)), UltraAreaWidth, UltraAreaHeight));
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
    // The REF field's red line in the long German and in right-to-left Arabic (language text flips, the digits do not).
    yield return ("trial-ref-invalid-de", "de-DE", scenes["trial-ref-invalid"]);
    yield return ("trial-ref-invalid-ar", "ar-SA", scenes["trial-ref-invalid"]);
    yield return ("trial-ref-invalid-d7-ar", "ar-SA", scenes["trial-ref-invalid-d7"]);
    // Final review M5: the strip of a seedless last trial with its saved code, every design, in English, German and Arabic.
    foreach (var (suffix, language) in new[] { ("en", Locales.English), ("de", "de-DE"), ("ar", "ar-SA") })
        foreach (var name in new[] { "last-seedless-code", "last-seedless-code-d6", "last-seedless-code-d7" })
            yield return (name + "-" + suffix, language, scenes[name]);
    // Veriler with seedless rows: the seed column says "seed yok" (language text; Arabic flips it, not the codes).
    foreach (var (name, language) in new[] { ("data-seedless", Locales.Turkish), ("data-seedless-de", "de-DE"), ("data-seedless-ar", "ar-SA") })
        yield return (name, language, s => SettingsScene(s, SeedlessDataTable(), null, false, page: SettingsPage.Data));
}

// Veriler's own codes with seedless ones: RES_MT01 714 at 296296 and the seedless 266 and 625, all saved at the same time.
static AnswerTable SeedlessDataTable()
{
    var at = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
    return AnswerTable.Empty
        .Put(new AnswerEntry("RES_MT01", "296296", "714", "Normal", at))
        .Put(new AnswerEntry("RES_MT01", "", "266", null, at))
        .Put(new AnswerEntry("RES_MT01", "", "625", null, at));
}

// The maximized window on work areas of six shapes, laid out as MainWindow does it (UseFrame: ShellFrame.Maximized's
// design size and chrome factor), the shell in a Viewbox top-aligned in the area, with the caption area tinted red over
// it. Each area three times: the lobby (design 5), the lobby under the update bar (-bar) and design 7's live trial (-d7).
// The areas and checks are in DIP; each PNG is drawn at its area's DPI (1440p at 150 %, the owner's screen: 2560 x 1368
// device px at 144 DPI, where WPF's layout rounding lands on device pixels; the others at 96).
// FRAME-GATE ok: the shell starts at the top and is as wide as the area; the title bar's bottom edge is the caption
// area's bottom edge (40 c, c = min(1, page scale): 40 DIP once the page scales up; I1: a 5:4 or portrait area must not
// push the title bar below it); a tab is 40 c tall and the close button 46 c x 40 c at the area's right edge; the page row
// starts at 36 c and ends at the frame's page bottom; the side the table expects decides the page scale (the height: the
// page ends at the area's bottom; the width: 1120 design wide with spare height below the page); the page art starts
// 36 design px above the page row, as at 1120. The lobby: design 5's own copy of the page art (StagePage) lines up with
// the shell's art at the 1120 edges (the bands inside them drawn with that copy hidden must match, seam = the mean
// channel difference). The bar: the update bar 38 c tall, 4 c under the title row, full width. Design 7: the layout (its
// desk) covers exactly the centred 1120 x 684 page rect. Above 96 DPI the chrome's 1 DIP lines are rounded to whole
// device pixels as in the normal window: the title bar's bottom line spans whole pixels, and the update bar's bottom
// border fills both of its rows (blur = its upper row against its lower one, relative to the bar above: 0 sharp, about
// 0.5 for a line 1.5 px tall at a half pixel).
static void FrameChecks(string outDir, string localesFolder)
{
    Art.LocalesFolder = localesFolder;
    UiLanguage.Use(Locales.Turkish);
    var areas = new (string Name, double Width, double Height, double Dpi, bool HeightDecides)[]
    {
        ("frame-maximized-16x9", 1920, 1032, 96, true),
        ("frame-maximized-1440p100", 2560, 1368, 96, true),
        ("frame-maximized-1440p150", 2560 / 1.5, 1368 / 1.5, 144, true),
        ("frame-maximized-ultra", 3440, 1392, 96, true),
        ("frame-maximized-5x4", 1280, 984, 96, false),
        ("frame-maximized-portrait", 1080, 1872, 96, false),
    };
    foreach (var (area, width, height, dpi, heightDecides) in areas)
        foreach (var variant in new[] { "", "-bar", "-d7" })
        {
            var name = area + variant;
            var shell = new ShellView();
            Art.Apply(shell.Resources);
            var frame = UseFrame(shell, width, height);
            if (variant == "-d7")
            {
                shell.Live.SetDesign(DesignId.Design7);
                ShowTrial(shell, PreviewData.Cycle(Clock.Started)[2]);
            }
            else shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
            if (variant == "-bar") shell.Update.Show("1.4.0");
            var root = new Grid { Width = width, Height = height, Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x0E, 0x12)) };
            root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Child = shell });
            var tint = new System.Windows.Shapes.Rectangle
            {
                Height = frame.CaptionHeight, VerticalAlignment = VerticalAlignment.Top,
                Fill = new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0x30, 0x30)),
            };
            root.Children.Add(tint);
            FrameLayOut(root, width, height);

            var c = frame.ChromeScale;
            var shellBox = BoxIn(shell, root);
            var title = BoxIn((FrameworkElement)shell.FindName("TitleBar"), root);
            var tab = BoxIn((FrameworkElement)shell.FindName("TabLive"), root);
            var close = BoxIn((FrameworkElement)shell.FindName("CloseButton"), root);
            var pageRow = (FrameworkElement)shell.Update.Parent;
            var page = BoxIn(pageRow, root);
            var artOffset = pageRow.TransformToAncestor(shell).Transform(new Point(0, 0)).Y
                - ((FrameworkElement)shell.FindName("Backdrop")).TransformToAncestor(shell).Transform(new Point(0, 0)).Y;
            var bad = new List<string>();
            void Expect(bool ok, string what) { if (!ok) bad.Add(what); }
            static bool Near(double a, double b, double tolerance = 0.5) => Math.Abs(a - b) < tolerance;
            Expect(Near(shellBox.Top, 0) && Near(shellBox.Left, 0) && Near(shellBox.Width, width), "shell");
            Expect(shellBox.Height <= height + 0.5, "taller than the area");
            Expect(Near(frame.CaptionHeight, ShellFrame.CaptionHeight * c, 1e-6) && c <= 1 + 1e-9, "caption");
            Expect(Near(title.Top, 0) && Near(title.Bottom, frame.CaptionHeight) && Near(title.Width, width), "title bar");
            Expect(Near(tab.Height, ShellFrame.CaptionHeight * c), "tab height");
            Expect(Near(close.Width, 46 * c) && Near(close.Height, ShellFrame.CaptionHeight * c) && Near(close.Right, width), "close button");
            Expect(Near(page.Top, frame.PageTop) && Near(page.Top, ShellFrame.TitleHeight * c) && Near(page.Bottom, frame.PageBottom), "page row");
            Expect(Near(frame.ShellHeight, height, 1e-6) == heightDecides, "limiting side");
            if (heightDecides) Expect(Near(page.Bottom, height), "page bottom");
            else Expect(Near(frame.DesignWidth, ShellFrame.DesignWidth, 1e-6) && page.Bottom < height - 0.5, "spare height below the page");
            Expect(Near(artOffset, ShellFrame.TitleHeight, 0.01), "art offset");
            var px = dpi / 96;
            var bmp = new RenderTargetBitmap((int)Math.Round(width * px), (int)Math.Round(height * px), dpi, dpi, PixelFormats.Pbgra32);
            bmp.Render(root);
            static bool Whole(double devicePx) => Math.Abs(devicePx - Math.Round(devicePx)) < 0.01;
            var detail = "";
            if (dpi != 96)
            {
                var titleBar = (Grid)shell.FindName("TitleBar");
                var line = BoxIn(titleBar.Children.OfType<System.Windows.Shapes.Rectangle>().First(r => r.Height == 1), root);
                Expect(Whole(line.Top * px) && Whole(line.Bottom * px) && Near(line.Bottom, frame.CaptionHeight), "title bar line");
                detail += $", title bar line {line.Top * px:0.##}..{line.Bottom * px:0.##} px";
            }
            if (variant == "-bar")
            {
                var bar = BoxIn(shell.Update, root);
                Expect(Near(bar.Height, 38 * c) && Near(bar.Top, page.Top + 4 * c) && Near(bar.Width, width), "update bar");
                detail += $", update bar {bar.Height:0.##} at {bar.Top - page.Top:0.##}";
                if (dpi != 96)
                {
                    var bottom = bar.Bottom * px;
                    var blur = LineBlur(bmp, (int)Math.Round(bottom), (int)(bar.Left * px) + 30, (int)(bar.Right * px) - 30);
                    Expect(Whole(bar.Top * px) && Whole(bottom) && blur < 0.2, "update bar line");
                    detail += $", update bar {bar.Top * px:0.##}..{bottom:0.##} px, line blur {blur:0.###}";
                }
            }
            else
            {
                var layout = VisualDescendants(shell.Live).OfType<FrameworkElement>().First(e => e is Design5Layout or Design7Layout);
                var box = BoxIn(layout, root);
                var expectedLeft = (width - ShellFrame.DesignWidth * frame.Scale) / 2;
                Expect(Near(box.Left, expectedLeft) && Near(box.Top, page.Top) && Near(box.Width, ShellFrame.DesignWidth * frame.Scale)
                    && Near(box.Height, ShellFrame.PageHeight * frame.Scale), "layout rect");
                detail += $", layout {box.Left:0.#}..{box.Right:0.#}";
                if (layout is Design5Layout design5)
                {
                    var seam = Seam(root, design5, box);
                    Expect(seam <= 0.1, "seam");
                    detail += $", seam {seam:0.###}";
                }
            }
            var ok = bad.Count == 0;
            Console.WriteLine($"FRAME-GATE {(ok ? "ok" : "BAD")} {name} (c {c:0.###}, k {frame.ChromeFactor:0.###}, design {frame.DesignWidth:0.#} x {frame.DesignHeight:0.#}, " +
                $"title bar bottom {title.Bottom:0.##}, caption {frame.CaptionHeight:0.##}, tab {tab.Height:0.##}, close {close.Width:0.##} x {close.Height:0.##}, " +
                $"page {page.Top:0.##}..{page.Bottom:0.##} of {height:0.##}, {(heightDecides ? "height" : "width")} decides, art offset {artOffset:0.##}{detail}){(ok ? "" : " " + string.Join(", ", bad))}");
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var stream = File.Create(Path.Combine(outDir, name + ".png"));
            encoder.Save(stream);
            Console.WriteLine(name + ".png");
        }
}

static void FrameLayOut(FrameworkElement root, double width, double height)
{
    var size = new Size(width, height);
    root.Measure(size);
    root.Arrange(new Rect(size));
    root.UpdateLayout();
    root.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
}

// <part>'s bounds in <root>'s pixels.
static Rect BoxIn(FrameworkElement part, Visual root) =>
    part.TransformToAncestor(root).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));

// How soft a 1 DIP horizontal line is that ends at device row <bottom> of <bmp>, over the columns <left>..<right>: the
// mean channel difference between its two rows (bottom - 2 against bottom - 1) over that between the row above them and
// its last row. Rounded to 2 device px (1.333 DIP, as layout rounding draws it at 150 %) both rows are the line: about
// 0. Drawn 1.5 px tall from a half pixel, its upper row is a half blend: about 0.5.
static double LineBlur(BitmapSource bmp, int bottom, int left, int right)
{
    var stride = (right - left) * 4;
    var rows = new byte[stride * 3];
    bmp.CopyPixels(new Int32Rect(left, bottom - 3, right - left, 3), rows, stride, 0);
    long inner = 0, edge = 0;
    for (var i = 0; i < stride; i++)
    {
        inner += Math.Abs(rows[stride + i] - rows[2 * stride + i]);
        edge += Math.Abs(rows[i] - rows[2 * stride + i]);
    }
    return edge == 0 ? double.NaN : (double)inner / edge;
}

// Design 5's page copy against the shell's art: the two bands 120 design px wide just inside the layout's 1120 edges,
// from 8 to 88 design px under the page row's top (where the art shows most; lower down the right band meets a small
// difference that is there at 1120 too), drawn with the copy shown and again with it hidden (the shell's art shows
// through). The mean channel difference over both bands: about 0.03 when the copy lines up with the art, 0.19 to 0.48
// with the art drawn at the page row's top instead (4.5 to 17.5 design px off; the art is dark there).
static double Seam(Grid root, Design5Layout layout, Rect box)
{
    var scale = box.Width / ShellFrame.DesignWidth;
    var band = (int)Math.Floor(120 * scale);
    var top = (int)Math.Ceiling(box.Top + 8 * scale);
    var rows = (int)Math.Floor(box.Top + 88 * scale) - top;
    var lefts = new[] { (int)Math.Ceiling(box.Left) + 1, (int)Math.Floor(box.Right) - 1 - band };
    byte[] Bands()
    {
        var bmp = new RenderTargetBitmap((int)root.Width, (int)root.Height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(root);
        var all = new List<byte>();
        foreach (var left in lefts)
        {
            var pixels = new byte[band * 4 * rows];
            bmp.CopyPixels(new Int32Rect(left, top, band, rows), pixels, band * 4, 0);
            all.AddRange(pixels);
        }
        return all.ToArray();
    }
    var shown = Bands();
    layout.ShowPage(false);
    FrameLayOut(root, root.Width, root.Height);
    var hidden = Bands();
    layout.ShowPage(true);
    FrameLayOut(root, root.Width, root.Height);
    long sum = 0;
    for (var i = 0; i < shown.Length; i++) sum += Math.Abs(shown[i] - hidden[i]);
    return shown.Length == 0 ? double.NaN : (double)sum / shown.Length;
}

// Each restore gate draws <name>-ref.png (the scene at 1120, never maximized) and <name>.png (the same scene built at
// 1120, maximized on the 1440p work area (UseFrame), changed while maximized and changed back, then restored as
// MainWindow does it). The two must be the same PNG bytes: a restore leaves no chrome size, transform or unrounded layout
// behind (layout rounding is off while the page scales up, and a page that keeps its size is not laid out again by the
// restore alone). The changes: a language switch and back (lobby, update bar), another live state and back (design 7's
// known trial), a scroll and back (Emeği geçenler).
static void RestoreGates(string outDir, string localesFolder)
{
    static void Lobby5(ShellView s) => s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
    static void KnownD7(ShellView s)
    {
        s.Live.SetDesign(DesignId.Design7);
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[2]);
    }
    static void UpdateBarShown(ShellView s)
    {
        Lobby5(s);
        s.Update.Show("1.1.0");
    }
    static void LanguageAndBack(ShellView s)
    {
        Switch(s, Locales.English);
        LayOut(s);
        Switch(s, Locales.Turkish);
    }
    var gates = new (string Name, Action<ShellView> Build, Action<ShellView> Change)[]
    {
        ("restore-lobby", Lobby5, LanguageAndBack),
        ("restore-trial-known-murder-d7", KnownD7, s =>
        {
            Lobby5(s);
            LayOut(s);
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[2]);
        }),
        ("restore-update-bar", UpdateBarShown, LanguageAndBack),
        ("restore-credits-30", s => CreditsScene(s, 30), s =>
        {
            s.Credits.ScrollToContributors();
            LayOut(s);
            s.Credits.ScrollToTop();
        }),
    };
    foreach (var (name, build, change) in gates)
    {
        Render(outDir, name + "-ref", build, localesFolder);
        Render(outDir, name, s =>
        {
            build(s);
            LayOut(s);
            UseFrame(s, 2560, 1368);
            LayOut(s);
            change(s);
            LayOut(s);
            Restore(s);
        }, localesFolder);
        var same = File.ReadAllBytes(Path.Combine(outDir, name + ".png")).AsSpan()
            .SequenceEqual(File.ReadAllBytes(Path.Combine(outDir, name + "-ref.png")));
        Console.WriteLine("RESTORE-GATE " + (same ? "same" : "DIFF") + " " + name);
    }
}

// Each gate draws <name>.png (built in Turkish, then switched like a pick in Genel does) and <name>-ref.png (the same
// steps, in the target language from the start). The two must be the same PNG bytes: a switch leaves nothing stale.
static void SwitchGates(string outDir, string localesFolder, IEnumerable<(string Name, Action<ShellView> Switched, string Language, Action<ShellView> Direct)> gates)
{
    foreach (var (name, switched, language, direct) in gates)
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
    foreach (var gate in RefGates()) yield return gate;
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
    // The maximized shell (1920 x 1032, laid out as MainWindow does) under the two-line German consent bar, the bar-wide-* scenes'
    // states: the bar is full width, at the top of the page row (4 c under it) and taller than the one-line update bar; the live
    // page starts under it, reaches the area's bottom and spans its width; every shown part of the code section lies inside the
    // live page.
    var wideScenes = Scenes().ToDictionary(scene => scene.Name, scene => scene.Build, StringComparer.Ordinal);
    foreach (var state in new[] { "lobby-last-known", "trial-known-murder", "trial-known-broadcast", "trial-entry-freetext", "trial-nocode" })
        foreach (var suffix in new[] { "", "-d6", "-d7" })
            checks.Add(("wide-consent-" + state + suffix, s =>
            {
                var scene = "wide-consent " + state + suffix;
                Switch(s, "de-DE");
                var frame = UseFrame(s, WideAreaWidth, WideAreaHeight);
                wideScenes[state + suffix](s);
                s.Consent.ShowBar();
                var root = new Grid { Width = WideAreaWidth, Height = WideAreaHeight };
                root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Child = s });
                FrameLayOut(root, WideAreaWidth, WideAreaHeight);
                var c = frame.ChromeScale;
                Expect(s.Consent.Visibility == Visibility.Visible && s.Consent.ActualHeight > 0, scene + ": the consent bar is not shown.");
                var bar = BoxIn(s.Consent, root);
                var page = BoxIn((FrameworkElement)s.Update.Parent, root);
                var live = BoxIn(s.Live, root);
                Expect(Math.Abs(bar.Left) < 0.5 && Math.Abs(bar.Width - WideAreaWidth) < 0.5, scene + ": the consent bar at " + bar + " is not the area's full width.");
                Expect(Math.Abs(bar.Top - (page.Top + 4 * c)) < 0.5, scene + ": the consent bar at " + bar + " is not 4 c under the page row " + page + ".");
                Expect(bar.Height > 38 * c + 0.5, scene + ": the consent bar is " + bar.Height.ToString("0.#") + " tall, not two lines (the update bar is " + (38 * c) + ").");
                Expect(live.Top >= bar.Bottom - 0.5, scene + ": the live page at " + live + " starts above the consent bar's bottom " + bar.Bottom.ToString("0.#") + ".");
                Expect(Math.Abs(live.Bottom - frame.PageBottom) < 0.5 && live.Bottom <= WideAreaHeight + 0.5, scene + ": the live page at " + live + " does not end at the page bottom " + frame.PageBottom.ToString("0.#") + ".");
                Expect(Math.Abs(live.Left) < 0.5 && Math.Abs(live.Width - WideAreaWidth) < 0.5, scene + ": the live page at " + live + " is not the area's full width.");
                Expect(s.Live.LayoutScale > 0 && s.Live.LayoutScale <= 1, scene + ": the layout scale is " + s.Live.LayoutScale + ".");
                var code = s.Live.Code.Parts;
                foreach (var (name, part) in new (string, FrameworkElement)[] { ("source", code.Source), ("votes", code.Votes), ("Düzelt", code.EditButton), ("Kaydet", code.SaveButton), ("Temizle", code.ClearButton) })
                {
                    if (!Shown(part, s.Live) || part.ActualWidth <= 0 || part.ActualHeight <= 0) continue;
                    var box = BoxIn(part, root);
                    Expect(box.Left >= live.Left - 0.5 && box.Top >= live.Top - 0.5 && box.Right <= live.Right + 0.5 && box.Bottom <= live.Bottom + 0.5,
                        scene + ": " + name + " at " + box + " leaves the live page " + live + ".");
                }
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

// CODE-CHECK: the 18 Decoder scenes (and the 3 seedless saved vault Decoder ones) in every language, each on a fresh shell. Prints one line per scene and language and
// returns the number of BAD lines (the caller throws after the whole run). Writes no PNG.
static int CodeChecks(string localesFolder)
{
    var scenes = Scenes().ToDictionary(scene => scene.Name, scene => scene.Build, StringComparer.Ordinal);
    var bad = 0;
    foreach (var name in DecoderSceneNames().Concat(new[] { "trial-seedless-saved-decoder-mhs", "trial-seedless-saved-decoder-mhs-d6", "trial-seedless-saved-decoder-mhs-d7" }))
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
                if (s.Live.Code.HandleKey(key, Keyboard.Modifiers)) throw new InvalidOperationException("keys-not-captured: " + key + " was taken.");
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

// The seedless RES_MT01 run (no seed in the log): its notepad. An incomplete code (2, 6) and Enter save nothing and keep the
// entry with no Kaydet, Esc clears it; then 1 and 6 typed. Throws on a wrong state.
static void SeedlessMurder(ShellView shell) => SeedlessMurderOver(shell, PreviewData.CreateStore());

static void SeedlessMurderOver(ShellView shell, AnswerStore store)
{
    const string scene = "trial-seedless-murder";
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[10], store);
    var code = shell.Live.Code;
    if (code.Parts.SaveButton.Visibility == Visibility.Visible || code.Parts.Subtitle.Text != WindowText.PosterNotes)
        throw new InvalidOperationException(scene + ": the section is not the notepad (Kaydet shown or another subtitle).");
    var table = store.Table;
    foreach (var key in new[] { Key.D2, Key.D6, Key.Enter }) TypeKey(shell, key, scene);
    if (!ReferenceEquals(table, store.Table) || code.Input?.Draft != "26_" || code.Parts.SaveButton.Visibility == Visibility.Visible)
        throw new InvalidOperationException(scene + ": Enter on an incomplete code saved, dropped the entry or showed Kaydet.");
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
        // Kaydet appears with the last digit of a complete code and goes with Esc (collapsed, not disabled).
        ("complete-code-shows-kaydet", s =>
        {
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[10]);
            var save = s.Live.Code.Parts.SaveButton;
            foreach (var key in new[] { Key.D2, Key.D6 }) TypeKey(s, key, "complete-code-shows-kaydet");
            SeedlessExpect(save.Visibility == Visibility.Collapsed, "complete-code-shows-kaydet: Kaydet shows for 26_.");
            TypeKey(s, Key.D6, "complete-code-shows-kaydet");
            SeedlessExpect(save.Visibility == Visibility.Visible && save.IsEnabled, "complete-code-shows-kaydet: Kaydet is not shown and enabled for 266.");
            TypeKey(s, Key.Escape, "complete-code-shows-kaydet");
            SeedlessExpect(save.Visibility == Visibility.Collapsed, "complete-code-shows-kaydet: Kaydet stays after Esc.");
        }),
        // Enter saves the complete code with no seed: one Saved, the draft gone, Known (stamp, Düzelt) with no source line or
        // vote row, the notes subtitle and the seed row ??? / seed yok.
        ("enter-saves-seedless", s =>
        {
            var store = SeedlessStore();
            var saved = new List<AnswerEntry>();
            store.Saved += saved.Add;
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[10], store);
            foreach (var key in new[] { Key.D2, Key.D6, Key.D6, Key.Enter }) TypeKey(s, key, "enter-saves-seedless");
            var code = s.Live.Code;
            SeedlessExpect(store.Own.Find(new AnswerEntry("RES_MT01", "", "266", null, Clock.Now)) is not null, "enter-saves-seedless: the own table has no seedless 266.");
            SeedlessExpect(saved.Count == 1 && saved[0].Seed == "", "enter-saves-seedless: Saved raised " + saved.Count + " time(s).");
            SeedlessExpect(code.Drafts.Find(code.RunKey) is null, "enter-saves-seedless: the run's draft stays.");
            SeedlessKnown(s, "enter-saves-seedless");
            var (text, label) = SeedRow(s);
            SeedlessExpect(text == "???" && label == WindowText.NoSeed, "enter-saves-seedless: the seed row reads '" + text + "' / '" + label + "'.");
        }),
        // The last trial view and the live run of one seedless run find the saved code again (same store).
        ("seedless-reopen-shows-known", s =>
        {
            var store = SeedlessStore();
            var last = PreviewData.Last(null);
            var live = last.State with { EndedAt = null };
            ShowTrial(s, live, store);
            foreach (var key in new[] { Key.D2, Key.D6, Key.D6, Key.Enter }) TypeKey(s, key, "seedless-reopen-shows-known");
            var entry = s.Live.Code.Runs.SavedFor(s.Live.Code.RunKey);
            SeedlessExpect(entry is not null, "seedless-reopen-shows-known: the run remembers no saved entry.");
            Lobby(s, last, store);
            Click(s, WindowText.ShowLastTrial);
            SeedlessKnown(s, "seedless-reopen-shows-known (last trial view)");
            SeedlessExpect(s.Live.Code.Runs.SavedFor(s.Live.Code.RunKey) == entry && store.Own.Find(entry!) == entry, "seedless-reopen-shows-known: the last trial view shows another entry.");
            ShowTrial(s, live, store);
            SeedlessKnown(s, "seedless-reopen-shows-known (live run again)");
        }),
        // Düzelt: Esc on the unchanged entry goes back to Known; a new code replaces the old one (Removed 266, Saved 277).
        ("duzelt-replaces-seedless", s =>
        {
            var store = SeedlessStore();
            var (saved, removed) = (new List<AnswerEntry>(), new List<AnswerEntry>());
            store.Saved += saved.Add;
            store.Removed += removed.Add;
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[10], store);
            foreach (var key in new[] { Key.D2, Key.D6, Key.D6, Key.Enter }) TypeKey(s, key, "duzelt-replaces-seedless");
            var code = s.Live.Code;
            Click(s, WindowText.Edit);
            SeedlessExpect(code.Input is not null && code.Input.Code == "266", "duzelt-replaces-seedless: Düzelt did not open the entry with 266.");
            TypeKey(s, Key.Escape, "duzelt-replaces-seedless");
            SeedlessKnown(s, "duzelt-replaces-seedless (Esc)");
            Click(s, WindowText.Edit);
            Click(s, WindowText.Clear);
            foreach (var key in new[] { Key.D2, Key.D7, Key.D7, Key.Enter }) TypeKey(s, key, "duzelt-replaces-seedless");
            SeedlessExpect(store.Own.Find(new AnswerEntry("RES_MT01", "", "277", null, Clock.Now)) is not null
                && store.Own.Find(new AnswerEntry("RES_MT01", "", "266", null, Clock.Now)) is null, "duzelt-replaces-seedless: Own does not hold 277 alone.");
            SeedlessExpect(removed.Count == 1 && removed[0].Code == "266" && saved.Count == 2 && saved[1].Code == "277",
                "duzelt-replaces-seedless: Removed " + removed.Count + ", Saved " + saved.Count + ".");
            SeedlessKnown(s, "duzelt-replaces-seedless (after the edit)");
        }),
        // A Düzelt that spells the stored code differently keeps the stored spelling and the run still replaces it later:
        // abc, then ABC (same key, kept as abc), then xyz: Own holds xyz alone and Removed got abc.
        ("duzelt-respelled-then-replaced", s =>
        {
            var store = SeedlessStore();
            var removed = new List<AnswerEntry>();
            store.Removed += removed.Add;
            ShowTrial(s, Seedless(1), store);
            var code = s.Live.Code;
            void Enter(string text, string step)
            {
                Descendants((DependencyObject)code.Input!).OfType<TextBox>().First().Text = text;
                TypeKey(s, Key.Enter, "duzelt-respelled-then-replaced " + step);
                SeedlessExpect(code.Input is null, "duzelt-respelled-then-replaced: " + step + " did not save.");
            }
            Enter("abc", "abc");
            Click(s, WindowText.Edit);
            Enter("ABC", "ABC");
            SeedlessExpect(store.Own.Entries.Count(e => e.Trial == "NEW_MT01" && e.IsSeedless) == 1 && code.Runs.SavedFor(code.RunKey)?.Code == "abc",
                "duzelt-respelled-then-replaced: the run holds " + code.Runs.SavedFor(code.RunKey)?.Code + " of " + string.Join(", ", store.Own.Entries.Select(e => e.Trial + "/" + e.Seed + "/" + e.Code)) + ".");
            Click(s, WindowText.Edit);
            Enter("xyz", "xyz");
            var own = store.Own.Entries.Where(e => e.Trial == "NEW_MT01" && e.IsSeedless).ToList();
            SeedlessExpect(own.Count == 1 && own[0].Code == "xyz" && own[0].IsSeedless, "duzelt-respelled-then-replaced: Own holds " + string.Join(", ", own.Select(e => e.Code)) + ".");
            SeedlessExpect(removed.Count == 1 && removed[0].Code == "abc", "duzelt-respelled-then-replaced: Removed got " + string.Join(", ", removed.Select(e => e.Code)) + ".");
        }),
        // Review Focus 5: the run's code deleted in Veriler under an open Known view: the notepad is back, saving works again.
        ("veriler-delete-returns-notepad", s =>
        {
            var store = SeedlessStore();
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[10], store);
            foreach (var key in new[] { Key.D2, Key.D6, Key.D6, Key.Enter }) TypeKey(s, key, "veriler-delete-returns-notepad");
            var code = s.Live.Code;
            var saved = store.Own.Find(new AnswerEntry("RES_MT01", "", "266", null, Clock.Now))!;
            SeedlessExpect(store.Remove(saved) is null, "veriler-delete-returns-notepad: the delete failed.");
            SeedlessExpect(code.Input is not null && code.Parts.SaveButton.Visibility == Visibility.Collapsed && code.Parts.Stamp.Visibility == Visibility.Collapsed
                && code.Parts.EditButton.Visibility == Visibility.Collapsed, "veriler-delete-returns-notepad: the section is not the notepad after the delete.");
            foreach (var key in new[] { Key.D2, Key.D6, Key.D6, Key.Enter }) TypeKey(s, key, "veriler-delete-returns-notepad");
            SeedlessKnown(s, "veriler-delete-returns-notepad (saved again)");
        }),
        // Review Focus 1: a seedless free-text run: the first character completes the code; the box keeps its text and instance.
        ("freetext-kaydet-keeps-input", s =>
        {
            var store = SeedlessStore();
            ShowTrial(s, Seedless(1), store);
            var code = s.Live.Code;
            var input = code.Input as FreeTextInput ?? throw new InvalidOperationException("freetext-kaydet-keeps-input: no free-text notepad.");
            SeedlessExpect(code.Parts.SaveButton.Visibility == Visibility.Collapsed, "freetext-kaydet-keeps-input: Kaydet shows for an empty box.");
            Descendants(input).OfType<TextBox>().First().Text = "A";
            SeedlessExpect(ReferenceEquals(code.Input, input) && input.Code == "A", "freetext-kaydet-keeps-input: the input or its text changed.");
            SeedlessExpect(code.Parts.SaveButton.Visibility == Visibility.Visible, "freetext-kaydet-keeps-input: Kaydet is not shown for 'A'.");
            TypeKey(s, Key.Enter, "freetext-kaydet-keeps-input");
            SeedlessExpect(store.Own.Find(new AnswerEntry("NEW_MT01", "", "A", null, Clock.Now)) is not null, "freetext-kaydet-keeps-input: Enter saved no seedless 'A'.");
        }),
        // Veriler: the seedless 266 row deleted by the Delete key: the others stay, the withdrawal names the seedless code.
        ("veriler-deletes-seedless-row", s =>
        {
            var store = new AnswerStore(SeedlessDataTable(), _ => null);
            var removed = new List<AnswerEntry>();
            store.Removed += removed.Add;
            SettingsScene(s, AnswerTable.Empty, null, false, page: SettingsPage.Data, use: store);
            LayOut(s);
            var page = FindLogical<DataPage>(s) ?? throw new InvalidOperationException("no Veriler page");
            var rows = FindLogical<RowList>(page) ?? throw new InvalidOperationException("no list on the Veriler page");
            page.Confirmer = _ => true;
            SeedlessExpect(rows.HandleKey(Key.Home) && rows.HandleKey(Key.Down) && rows.CurrentIndex == 1, "veriler-deletes-seedless-row: the second row is not current.");
            var name = AutomationProperties.GetName(rows.ContainerAt(1) ?? throw new InvalidOperationException("row 1 is not built."));
            SeedlessExpect(name == TrialCatalog.TrialName("RES_MT01") + " " + WindowText.NoSeed, "veriler-deletes-seedless-row: the row is named '" + name + "'.");
            SeedlessExpect(rows.HandleKey(Key.Delete), "veriler-deletes-seedless-row: Delete was not taken.");
            SeedlessExpect(store.Own.Count == 2 && store.Own.Find("RES_MT01", "296296")?.Code == "714"
                && store.Own.Find(new AnswerEntry("RES_MT01", "", "625", null, Clock.Now)) is not null
                && store.Own.Find(new AnswerEntry("RES_MT01", "", "266", null, Clock.Now)) is null, "veriler-deletes-seedless-row: Own is not 714 and 625.");
            SeedlessExpect(removed.Count == 1 && (removed[0].Trial, removed[0].Seed, removed[0].Code) == ("RES_MT01", "", "266"), "veriler-deletes-seedless-row: Removed is wrong.");
            var body = System.Text.Encoding.UTF8.GetString(OnlineJson.WithdrawBody(removed[0]));
            SeedlessExpect(body == "{\"trial\":\"RES_MT01\",\"seed\":\"\",\"code\":\"266\"}", "veriler-deletes-seedless-row: the withdraw body is " + body + ".");
        }),
        // Final review M6: the delete question of a seedless row names its code, so two seedless codes of one trial differ.
        ("veriler-delete-question-names-seedless-code", s =>
        {
            var store = new AnswerStore(SeedlessDataTable(), _ => null);
            SettingsScene(s, AnswerTable.Empty, null, false, page: SettingsPage.Data, use: store);
            LayOut(s);
            var page = FindLogical<DataPage>(s) ?? throw new InvalidOperationException("no Veriler page");
            var rows = FindLogical<RowList>(page) ?? throw new InvalidOperationException("no list on the Veriler page");
            var asked = new List<string>();
            page.Confirmer = question => { asked.Add(question); return false; };
            SeedlessExpect(rows.HandleKey(Key.Home) && rows.HandleKey(Key.Down) && rows.HandleKey(Key.Delete), "veriler-delete-question-names-seedless-code: Delete was not taken on the second row.");
            SeedlessExpect(rows.HandleKey(Key.Down) && rows.HandleKey(Key.Delete), "veriler-delete-question-names-seedless-code: Delete was not taken on the third row.");
            var name = TrialCatalog.TrialName("RES_MT01");
            SeedlessExpect(asked.Count == 2 && asked[0] == WindowText.ConfirmDelete(name, WindowText.NoSeed + " · 266") && asked[1] == WindowText.ConfirmDelete(name, WindowText.NoSeed + " · 625"),
                "veriler-delete-question-names-seedless-code: the questions are '" + string.Join("' / '", asked) + "'.");
        }),
    };
    RunChecks("SEEDLESS-CHECK", checks, localesFolder);
}

static void SeedlessExpect(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}


// A seedless run's Known view: no input, the stamp and Düzelt shown, no source line, no vote row, the notes subtitle.
static void SeedlessKnown(ShellView shell, string step)
{
    var code = shell.Live.Code;
    var parts = code.Parts;
    SeedlessExpect(code.Input is null && parts.Stamp.Visibility == Visibility.Visible && parts.EditButton.Visibility == Visibility.Visible,
        step + ": the section is not Known (input, stamp or Düzelt).");
    SeedlessExpect(parts.Source.Visibility == Visibility.Collapsed && parts.Votes.Visibility == Visibility.Collapsed,
        step + ": a source line or vote row shows over a seedless code.");
    SeedlessExpect(parts.Subtitle.Text == WindowText.PosterNotes, step + ": the subtitle is '" + parts.Subtitle.Text + "'.");
}

// SEEDLESS-LAYOUT: the saved and the complete seedless Murder scenes in every design and language, each on a fresh shell. One
// line per scene and language; returns the number of BAD lines (the caller throws after the whole run). Writes no PNG.
static int SeedlessLayoutChecks(string localesFolder)
{
    var scenes = Scenes().Where(scene => scene.Name.StartsWith("trial-seedless-saved-murder", StringComparison.Ordinal)
        || scene.Name.StartsWith("trial-seedless-complete-murder", StringComparison.Ordinal)
        || scene.Name.StartsWith("trial-ref-", StringComparison.Ordinal) || scene.Name.StartsWith("last-ref-open", StringComparison.Ordinal)).ToList();
    var bad = 0;
    foreach (var (name, build) in scenes)
        foreach (var language in Locales.All)
        {
            Art.LocalesFolder = localesFolder;
            UiLanguage.Use(language);
            var shell = new ShellView();
            Art.Apply(shell.Resources);
            string? reason;
            try
            {
                build(shell);
                LayOut(shell);
                shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
                reason = SeedlessProblem(shell);
            }
            catch (Exception e)
            {
                reason = "threw " + e.GetType().Name + ": " + e.Message;
            }
            if (reason is null) Console.WriteLine("SEEDLESS-LAYOUT ok " + name + " " + language);
            else
            {
                bad++;
                Console.WriteLine("SEEDLESS-LAYOUT BAD " + name + " " + language + " " + reason);
            }
        }
    return bad;
}

// The first problem of a laid-out seedless run, or null. Known: the stamp and Düzelt drawn, no source line and no vote row.
// Entry: the input and Temizle drawn, Kaydet drawn exactly when the code is complete. Every drawn part lies inside the live page,
// the interactive ones do not overlap; then the seed row (SeedRowProblem).
static string? SeedlessProblem(ShellView shell)
{
    var live = shell.Live;
    var parts = live.Code.Parts;
    Rect Box(FrameworkElement element) => element.TransformToAncestor(live).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    bool Drawn(FrameworkElement element) => Shown(element, live) && element.ActualWidth > 0 && element.ActualHeight > 0;
    var placed = new List<(string Role, FrameworkElement Part, bool Interactive)>();
    if (live.Code.Input is { } entry)
    {
        if (entry is not FrameworkElement input || !Drawn(input)) return "the input is not shown";
        placed.Add(("input", input, true));
        if (!Drawn(parts.ClearButton)) return "Temizle is not shown";
        placed.Add(("clear", parts.ClearButton, true));
        // A REF number gave the run a seed: its entry is a seeded one, which always shows Kaydet (disabled until complete).
        var complete = entry.Code is not null || parts.Subtitle.Text != WindowText.PosterNotes;
        if (complete != Drawn(parts.SaveButton)) return complete ? "Kaydet is not drawn for a complete code" : "Kaydet is drawn for an incomplete code";
        if (complete) placed.Add(("save", parts.SaveButton, true));
        if (Shown(parts.Stamp, live) || Shown(parts.EditButton, live)) return "the stamp or Düzelt shows in an entry";
    }
    else
    {
        if (!Drawn(parts.Stamp)) return "the stamp is not shown";
        if (!Drawn(parts.EditButton)) return "Düzelt is not shown";
        placed.Add(("stamp", parts.Stamp, false));
        placed.Add(("edit", parts.EditButton, true));
        if (Shown(parts.Source, live) || Shown(parts.Votes, live)) return "a source line or vote row shows over a seedless code";
        if (parts.Display is FrameworkElement display && Drawn(display)) placed.Add(("code", display, false));
        else return "the saved code is not shown";
    }
    var whole = new Rect(0, 0, live.ActualWidth, live.ActualHeight);
    foreach (var (role, part, _) in placed)
    {
        var box = Box(part);
        // The stamp is tilted 14 degrees: its bounding box may overhang a little, its ink circle (CodeProblem's 0.46 side) must not.
        if (role == "stamp")
        {
            var radius = 0.46 * box.Width / (Math.Cos(14 * Math.PI / 180) + Math.Sin(14 * Math.PI / 180));
            box = new Rect(box.Left + box.Width / 2 - radius, box.Top + box.Height / 2 - radius, 2 * radius, 2 * radius);
        }
        if (box.Left < -0.5 || box.Top < -0.5 || box.Right > whole.Right + 0.5 || box.Bottom > whole.Bottom + 0.5)
            return role + " at " + box + " lies outside the live page " + whole;
    }
    if (ClipProblem(live, placed.Select(p => (p.Role, p.Part))) is { } clippedPart) return clippedPart;
    var hit = placed.Where(p => p.Interactive).ToList();
    for (var i = 0; i < hit.Count; i++)
        for (var j = i + 1; j < hit.Count; j++)
        {
            var (a, b) = (hit[i], hit[j]);
            if (IsAncestor(a.Part, b.Part) || IsAncestor(b.Part, a.Part)) continue;
            var cut = Rect.Intersect(Box(a.Part), Box(b.Part));
            if (!cut.IsEmpty && cut.Width * cut.Height > 0.5) return a.Role + " " + Box(a.Part) + " overlaps " + b.Role + " " + Box(b.Part);
        }
    return SeedRowProblem(shell);
}

// What --seedless draws: the seedless run scenes (saved, complete; Murder and the vault Decoder; three designs), Veriler with
// seedless rows, the seedless candidates and the notepad over a store with no archive code, each language as its scene names it.
static IEnumerable<(string Name, string Language, Action<ShellView> Build)> SeedlessRenders()
{
    foreach (var (name, build) in Scenes())
        if (name.StartsWith("trial-seedless-", StringComparison.Ordinal) || name.StartsWith("trial-ref-", StringComparison.Ordinal)
            || name.StartsWith("last-ref-open", StringComparison.Ordinal) || name.StartsWith("last-seedless-code", StringComparison.Ordinal)) yield return (name, Locales.Turkish, build);
    foreach (var (name, language, build) in LanguageScenes())
        if (name.StartsWith("data-seedless", StringComparison.Ordinal) || name.StartsWith("trial-ref-", StringComparison.Ordinal)
            || name.StartsWith("last-seedless-code", StringComparison.Ordinal)) yield return (name, language, build);
    foreach (var (name, language, build) in CandidateRenders())
        if (name.Contains("candidates-seedless-", StringComparison.Ordinal) || name.StartsWith("trial-noarchive-murder", StringComparison.Ordinal))
            yield return (name, language, build);
}

// Piece candidates (spec 2026-12-18-piece-candidates): seedless notepads over the preview store's invented codes. Broadcast
// with many (7), two, one, none and three left; Murder with three and two; Beguile with one, two and three; Decoder (Chimera
// Juvenile) with two, one and three; the four-box Decoder (four players) and the vault Decoder with a digit typed in a box
// without its symbol, one each, and three each over harness-only codes (a pick station's symbol beside its digits); a
// three-digit count over a harness-only store, Murder and Chimera Juvenile. Each throws when the section does not hold the
// expected number of candidates.
static IEnumerable<(string Name, Action<ShellView> Build)> CandidateScenes()
{
    yield return ("trial-candidates-broadcast-many", s => BroadcastCandidates(s, 7, "02", "M"));
    yield return ("trial-candidates-broadcast-two", s => BroadcastCandidates(s, 2, "02", "M", "23"));
    yield return ("trial-candidates-broadcast-one", s => BroadcastCandidates(s, 1, "02", "M", "23", "G"));
    yield return ("trial-candidates-broadcast-none", s => BroadcastCandidates(s, 0, "05", "K"));
    yield return ("trial-candidates-murder", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[10]);
        TypeKey(s, Key.D4, "trial-candidates-murder");
        ExpectCandidates(s, 3, "trial-candidates-murder");
    });
    yield return ("trial-candidates-beguile", s =>
    {
        ShowTrial(s, Seedless(7));
        var input = s.Live.Code.Input as BeguileInput ?? throw new InvalidOperationException("trial-candidates-beguile: no Beguile notepad.");
        input.PickSymbol("moon");
        input.PickSymbol("star");
        ExpectCandidates(s, 1, "trial-candidates-beguile");
    });
    yield return ("trial-candidates-decoder", s =>
    {
        ShowTrial(s, Seedless(15));
        var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("trial-candidates-decoder: no Decoder notepad.");
        input.SelectBox(0);
        DecoderDigits(s, "73648");
        ExpectCandidates(s, 2, "trial-candidates-decoder");
    });
    yield return ("trial-candidates-murder-two", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[10]);
        TypeKey(s, Key.D1, "trial-candidates-murder-two");
        ExpectCandidates(s, 2, "trial-candidates-murder-two");
    });
    yield return ("trial-candidates-beguile-two", s =>
    {
        ShowTrial(s, Seedless(7));
        var input = s.Live.Code.Input as BeguileInput ?? throw new InvalidOperationException("trial-candidates-beguile-two: no Beguile notepad.");
        input.PickSymbol("moon");
        input.SelectMonitor(2);
        input.PickSymbol("fire");
        ExpectCandidates(s, 2, "trial-candidates-beguile-two");
    });
    yield return ("trial-candidates-beguile-three", s =>
    {
        ShowTrial(s, Seedless(7));
        var input = s.Live.Code.Input as BeguileInput ?? throw new InvalidOperationException("trial-candidates-beguile-three: no Beguile notepad.");
        input.PickSymbol("moon");
        ExpectCandidates(s, 3, "trial-candidates-beguile-three");
    });
    yield return ("trial-candidates-decoder-one", s => ChimeraCandidates(s, "736486", 1, "trial-candidates-decoder-one"));
    yield return ("trial-candidates-decoder-three", s => ChimeraCandidates(s, "7", 3, "trial-candidates-decoder-three"));
    yield return ("trial-candidates-decoder-mh", s =>
    {
        // Four players: the Eye box and three boxes to pick; 48 typed in the second before its symbol.
        ShowTrial(s, Seedless(17) with { Players = 4 });
        var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("trial-candidates-decoder-mh: no Decoder notepad.");
        if (input.Boxes != 4) throw new InvalidOperationException("trial-candidates-decoder-mh: " + input.Boxes + " boxes, not 4.");
        input.SelectBox(0);
        DecoderDigits(s, "615");
        input.SelectBox(1);
        DecoderDigits(s, "48");
        ExpectCandidates(s, 1, "trial-candidates-decoder-mh");
    });
    yield return ("trial-candidates-decoder-mhs", s =>
    {
        // The vault Decoder: 57 typed in the train depot box before its symbol.
        ShowTrial(s, Seedless(13));
        var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("trial-candidates-decoder-mhs: no Decoder notepad.");
        input.SelectBox(2);
        DecoderDigits(s, "57");
        ExpectCandidates(s, 1, "trial-candidates-decoder-mhs");
    });
    yield return ("trial-candidates-murder-shared", s => SharedMurder(s, "trial-candidates-murder-shared", 371, 746));
    yield return ("trial-candidates-murder-shared-many", s => SharedMurder(s, "trial-candidates-murder-shared-many", 12, 371, 402, 590, 746, 811));
    yield return ("trial-candidates-shared-murder-two", s => SharedList(s, "trial-candidates-shared-murder-two", 2, PreviewData.Cycle(Clock.Started)[10],
        "RES_MT01", new[] { ("625", 5), ("629", 1) }, sh => TypeKey(sh, Key.D6, "trial-candidates-shared-murder-two")));
    yield return ("trial-candidates-shared-murder-three", s => SharedList(s, "trial-candidates-shared-murder-three", 3, PreviewData.Cycle(Clock.Started)[10],
        "RES_MT01", new[] { ("625", 9), ("629", 1), ("684", 2) }, sh => TypeKey(sh, Key.D6, "trial-candidates-shared-murder-three")));
    yield return ("trial-candidates-shared-broadcast-two", s => SharedList(s, "trial-candidates-shared-broadcast-two", 2, PreviewData.Cycle(Clock.Started)[19],
        "TSR_MT01", new[] { ("A01 F11 K21", 6), ("A01 G12 L22", 1) }, sh => ClickKey((BroadcastInput)sh.Live.Code.Input!, "A")));
    yield return ("trial-candidates-shared-broadcast-three", s => SharedList(s, "trial-candidates-shared-broadcast-three", 3, PreviewData.Cycle(Clock.Started)[19],
        "TSR_MT01", new[] { ("A01 F11 K21", 4), ("A01 G12 L22", 3), ("A01 H13 M23", 1) }, sh => ClickKey((BroadcastInput)sh.Live.Code.Input!, "A")));
    yield return ("trial-candidates-shared-decoder-three", s =>
    {
        // The vault Decoder's three codes (57 in the train depot box), the first stored under five seeds.
        var table = DecoderCodesStore().Table;
        for (var n = 500; n < 504; n++)
            table = table.Put(new AnswerEntry("MHS_MT01", (n * 1001).ToString(System.Globalization.CultureInfo.InvariantCulture), "Triangle 451 · Skull 302 · Spiral 577", "Normal", new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero)));
        ShowTrial(s, Seedless(13), new AnswerStore(table, _ => null));
        var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("trial-candidates-shared-decoder-three: no Decoder notepad.");
        input.SelectBox(2);
        DecoderDigits(s, "57");
        ExpectCandidates(s, 3, "trial-candidates-shared-decoder-three");
        ExpectLongLabel(s, "trial-candidates-shared-decoder-three");
    });
    // Seedless codes among the candidates: a row says "seed yok", and a seedless-only single says it in place of its REF.
    yield return ("trial-candidates-seedless-murder-two", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[10], SeedlessMixedStore());
        TypeKey(s, Key.D6, "trial-candidates-seedless-murder-two");
        TypeKey(s, Key.D2, "trial-candidates-seedless-murder-two");
        ExpectCandidates(s, 2, "trial-candidates-seedless-murder-two");
        var named = Descendants(s.Live.Code.Parts.Candidates).OfType<FrameworkElement>()
            .Count(e => AutomationProperties.GetName(e).EndsWith(WindowText.NoSeed, StringComparison.Ordinal));
        if (named != 1) throw new InvalidOperationException("trial-candidates-seedless-murder-two: " + named + " row(s) named '... " + WindowText.NoSeed + "', not 1.");
    });
    yield return ("trial-candidates-seedless-murder-single", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[10], SeedlessStore(("625", "")));
        TypeKey(s, Key.D6, "trial-candidates-seedless-murder-single");
        ExpectCandidates(s, 1, "trial-candidates-seedless-murder-single");
        if (s.Live.Code.Candidates!.Single!.HasSeed) throw new InvalidOperationException("trial-candidates-seedless-murder-single: the candidate has a seed.");
    });
    // A complete code beside its candidates card (Kaydet, Temizle and the card together), one per candidate format.
    yield return ("trial-candidates-complete-broadcast", s => CompleteWithCard(s, "trial-candidates-complete-broadcast", PreviewData.Cycle(Clock.Started)[19], null, "A02 G13 M23"));
    yield return ("trial-candidates-complete-beguile", s => CompleteWithCard(s, "trial-candidates-complete-beguile", Seedless(7), null, "moon spades heart moon"));
    yield return ("trial-candidates-complete-decoder", s => CompleteWithCard(s, "trial-candidates-complete-decoder", Seedless(13), DecoderCodesStore(), "Triangle 451 · Skull 302 · Spiral 577"));
    yield return ("trial-candidates-many", s =>
    {
        ShowTrial(s, PreviewData.Cycle(Clock.Started)[10], ManyCodesStore("RES_MT01", n => (n * 7 % 1000).ToString("000", System.Globalization.CultureInfo.InvariantCulture)));
        ExpectCandidates(s, 900, "trial-candidates-many");
    });
    yield return ("trial-candidates-broadcast-three", s => BroadcastCandidates(s, 3, "A"));
    yield return ("trial-candidates-decoder-mhs-three", s =>
    {
        // The vault Decoder: 57 typed in the train depot box fits a Sun, a Spiral and a Star code.
        ShowTrial(s, Seedless(13), DecoderCodesStore());
        var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("trial-candidates-decoder-mhs-three: no Decoder notepad.");
        input.SelectBox(2);
        DecoderDigits(s, "57");
        ExpectCandidates(s, 3, "trial-candidates-decoder-mhs-three");
    });
    yield return ("trial-candidates-decoder-mh-three", s =>
    {
        // Four players: three four-part codes with the Eye's 615, each with three picked symbols.
        ShowTrial(s, Seedless(17) with { Players = 4 }, DecoderCodesStore());
        var input = s.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException("trial-candidates-decoder-mh-three: no Decoder notepad.");
        input.SelectBox(0);
        DecoderDigits(s, "615");
        ExpectCandidates(s, 3, "trial-candidates-decoder-mh-three");
    });
    yield return ("trial-candidates-decoder-many", s =>
    {
        // Design 7's compact header with a three-digit count: the wide Decoder puts the card under the code.
        ShowTrial(s, Seedless(15), ManyCodesStore("CHJ_MT02", n => string.Join(" · ", new[] { "Skull", "Spiral", "Triangle", "Star", "Sun" }
            .Select((symbol, i) => symbol + " " + (n * (2 * i + 1) % 1000).ToString("000", System.Globalization.CultureInfo.InvariantCulture)))));
        ExpectCandidates(s, 900, "trial-candidates-decoder-many");
    });
}

// The preview store without its RES_MT01 codes, plus RES_MT01 entries saved at a fixed time: (code, seed) with seed "" for a seedless one.
static AnswerStore SeedlessStore(params (string Code, string Seed)[] entries)
{
    var at = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
    var table = PreviewData.CreateStore().Table.Entries.Where(e => e.Trial != "RES_MT01").Aggregate(AnswerTable.Empty, (t, e) => t.Put(e));
    foreach (var (code, seed) in entries) table = table.Put(new AnswerEntry("RES_MT01", seed, code, "Normal", at));
    return new AnswerStore(table, _ => null);
}

// 625 under the seed 371371 and the seedless 629.
static AnswerStore SeedlessMixedStore() => SeedlessStore(("625", "371371"), ("629", ""));

// The text and the count line of the live page's seed row (the card's SeedText and SeedShort; design 7 writes the count line
// in brackets, taken off here).
static (string? Text, string? Short) SeedRow(ShellView shell)
{
    var page = Descendants(shell.Live).OfType<FrameworkElement>().FirstOrDefault(e => e is Design5Layout or Design6Layout or Design7Layout)
        ?? throw new InvalidOperationException("SeedRow: no live layout.");
    static string? TextOf(object? part) => part switch { TextBlock block => block.Text, System.Windows.Documents.Run run => run.Text, _ => null };
    var count = TextOf(page.FindName("SeedShort"))?.Trim();
    if (page is Design7Layout && count is ['(', .., ')']) count = count[1..^1];
    // A run that takes a REF number shows the seed as the REF button's text (design 7 leaves its seed run empty then).
    var text = FindButton(page, WindowText.RefPrompt) is { Content: TextBlock seed } ? seed.Text : TextOf(page.FindName("SeedText"));
    return (text, count);
}

// The seedless Murder run over a store with no RES_MT01 code, <keys> typed ("2" a digit, "Enter").
static void SeedlessCode(ShellView shell, params string[] keys)
{
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[10], SeedlessStore());
    foreach (var key in keys) TypeKey(shell, key == "Enter" ? Key.Enter : Enum.Parse<Key>("D" + key), "SeedlessCode");
}

// The seedless vault Decoder run (Cycle 12) with its stored code loaded and saved through Kaydet.
static void SeedlessSavedDecoder(ShellView shell)
{
    ShowTrial(shell, Seedless(12), SeedlessStore());
    var code = shell.Live.Code;
    code.Input!.Load("Triangle 438 · Skull 345 · Sun 574");
    code.TrySave();
    if (code.Input is not null || code.Parts.Stamp.Visibility != Visibility.Visible)
        throw new InvalidOperationException("trial-seedless-saved-decoder-mhs: the seedless Decoder code was not saved.");
}

// A seedless notepad with the whole code <code> loaded: its candidates card shows with Kaydet and Temizle beside it.
static void CompleteWithCard(ShellView shell, string scene, TrialState state, AnswerStore? store, string code)
{
    ShowTrial(shell, state, store);
    var section = shell.Live.Code;
    section.Input!.Load(code);
    if (section.Input.Code is null) throw new InvalidOperationException(scene + ": " + code + " is not a complete code.");
    if (section.Candidates is not { Count: >= 1 } || section.Parts.Candidates.Visibility != Visibility.Visible)
        throw new InvalidOperationException(scene + ": no candidates card for " + code + ".");
}

// The seedless RES_MT01 notepad (trial-seedless-murder) over a store without any RES_MT01 code: no card and no seed row
// count, the notepad exactly as before the piece candidates (compare with trial-seedless-murder of a base render).
static IEnumerable<(string Name, Action<ShellView> Build)> NoArchiveScenes()
{
    static void Build(ShellView shell)
    {
        var all = PreviewData.CreateStore().Table;
        var table = all.Entries.Where(e => e.Trial != "RES_MT01").Aggregate(AnswerTable.Empty, (t, e) => t.Put(e));
        SeedlessMurderOver(shell, new AnswerStore(table, _ => null));
        var code = shell.Live.Code;
        if (code.Candidates is not null || code.Parts.Candidates.Visibility == Visibility.Visible)
            throw new InvalidOperationException("trial-noarchive-murder: a trial the archive holds no code for shows the candidates card.");
        // The seed row stays (R1): ??? and "seed yok", never a missing row.
        var (text, label) = SeedRow(shell);
        if (text != "???" || label != WindowText.NoSeed)
            throw new InvalidOperationException("trial-noarchive-murder: the seed row reads '" + text + "' / '" + label + "', not ??? / " + WindowText.NoSeed + ".");
    }
    yield return ("trial-noarchive-murder", Build);
    yield return ("trial-noarchive-murder-d6", s => { s.Live.SetDesign(DesignId.Design6); Build(s); });
    yield return ("trial-noarchive-murder-d7", s => { s.Live.SetDesign(DesignId.Design7); Build(s); });
}

// The preview store plus invented Decoder codes for three candidates with picked symbols: the vault Decoder (MHS_MT01)
// and the four-box one (MH_Trial). Harness-only, so the other scenes' data stays as it is.
static AnswerStore DecoderCodesStore()
{
    var at = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
    var table = PreviewData.CreateStore().Table;
    foreach (var (trial, seed, code) in new[]
    {
        ("MHS_MT01", "135135", "Triangle 451 · Skull 302 · Spiral 577"),
        ("MHS_MT01", "246246", "Triangle 429 · Skull 318 · Star 571"),
        ("MHS_MT01", "357357", "Triangle 467 · Skull 390 · Sun 815"),
        ("MH_Trial", "152152", "Eye 615 · Triangle 734 · Spiral 482 · Star 109"),
        ("MH_Trial", "263263", "Eye 615 · Skull 905 · Sun 248 · Star 316"),
    })
        table = table.Put(new AnswerEntry(trial, seed, code, "Normal", at));
    return new AnswerStore(table, _ => null);
}

// The seedless RES_MT01 notepad over a harness-only store whose one invented code 625 sits under the short seeds <seeds>
// (the archive stores a code under several seeds): the whole code typed, one candidate holding every seed.
static void SharedMurder(ShellView shell, string scene, params int[] seeds)
{
    var at = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
    var table = PreviewData.CreateStore().Table.Entries.Where(e => e.Trial != "RES_MT01").Aggregate(AnswerTable.Empty, (t, e) => t.Put(e));
    foreach (var n in seeds)
        table = table.Put(new AnswerEntry("RES_MT01", (n * 1001).ToString(System.Globalization.CultureInfo.InvariantCulture), "625", "Normal", at));
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[10], new AnswerStore(table, _ => null));
    TypeKey(shell, Key.D6, scene);
    TypeKey(shell, Key.D2, scene);
    TypeKey(shell, Key.D5, scene);
    ExpectCandidates(shell, 1, scene);
    if (shell.Live.Code.Candidates!.Single!.Seeds.Count != seeds.Length)
        throw new InvalidOperationException(scene + ": the candidate holds " + shell.Live.Code.Candidates.Single.Seeds.Count + " seeds, not " + seeds.Length + ".");
}

// A notepad whose archive holds, for <trial>, each (code, seed count) of <codes> (invented; the seed counts make "+N" labels): <type>
// enters the piece the candidates share, <expected> distinct codes are left and one of them carries a "+N" label.
static void SharedList(ShellView shell, string scene, int expected, TrialState state, string trial, (string Code, int Seeds)[] codes, Action<ShellView> type)
{
    var at = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
    var table = PreviewData.CreateStore().Table.Entries.Where(e => e.Trial != trial).Aggregate(AnswerTable.Empty, (t, e) => t.Put(e));
    var n = 100;
    foreach (var (code, count) in codes)
        for (var i = 0; i < count; i++)
            table = table.Put(new AnswerEntry(trial, (n++ * 1001).ToString(System.Globalization.CultureInfo.InvariantCulture), code, "Normal", at));
    ShowTrial(shell, state, new AnswerStore(table, _ => null));
    type(shell);
    ExpectCandidates(shell, expected, scene);
    ExpectLongLabel(shell, scene);
}

static void ExpectLongLabel(ShellView shell, string scene)
{
    if (!shell.Live.Code.Candidates!.Candidates.Any(c => c.SeedLabel.Contains('+')))
        throw new InvalidOperationException(scene + ": no candidate carries a +N seed label.");
}

// The seedless Chimera Juvenile run (Decoder) with <digits> typed from the Skull box.
static void ChimeraCandidates(ShellView shell, string digits, int expected, string scene)
{
    ShowTrial(shell, Seedless(15));
    var input = shell.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException(scene + ": no Decoder notepad.");
    input.SelectBox(0);
    DecoderDigits(shell, digits);
    ExpectCandidates(shell, expected, scene);
}

// A harness-only store for a three-digit count: 900 invented codes of <trial> (seeds n x 1001 for n = 100..999, the code
// <code>(n)), so a seedless notepad opens on 900 candidates. Not in PreviewData, so the other scenes' data stays as it is.
static AnswerStore ManyCodesStore(string trial, Func<int, string> code)
{
    var at = new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero);
    var table = AnswerTable.Empty;
    for (var n = 100; n <= 999; n++)
        table = table.Put(new AnswerEntry(trial, (n * 1001).ToString(System.Globalization.CultureInfo.InvariantCulture), code(n), "Normal", at));
    return new AnswerStore(table, _ => null);
}

// The candidate scenes in every design (-d6, -d7).
static IEnumerable<(string Name, Action<ShellView> Build)> CandidateDesignScenes()
{
    foreach (var (name, build) in CandidateScenes())
    {
        yield return (name, build);
        yield return (name + "-d6", s => { s.Live.SetDesign(DesignId.Design6); build(s); });
        yield return (name + "-d7", s => { s.Live.SetDesign(DesignId.Design7); build(s); });
    }
}

// What is drawn: every design in Turkish, then English, German (long words) and Arabic (right to left; codes and
// seeds stay left to right).
static IEnumerable<(string Name, string Language, Action<ShellView> Build)> CandidateRenders()
{
    foreach (var (name, build) in CandidateDesignScenes()) yield return (name, Locales.Turkish, build);
    foreach (var (name, build) in NoArchiveScenes()) yield return (name, Locales.Turkish, build);
    foreach (var (suffix, language) in new[] { ("en", Locales.English), ("de", "de-DE"), ("ar", "ar-SA") })
        foreach (var (name, build) in CandidateDesignScenes()) yield return (name + "-" + suffix, language, build);
}

static IEnumerable<(string Name, Action<ShellView> Switched, string Language, Action<ShellView> Direct)> CandidateGates()
{
    // Two piece candidates of a Broadcast notepad: the card, its hint line and the seed row's count re-text in place.
    yield return ("switch-candidates-ar", s =>
    {
        BroadcastCandidates(s, 2, "02", "M", "23");
        Switch(s, "ar-SA");
    }, "ar-SA", s => BroadcastCandidates(s, 2, "02", "M", "23"));
    // Design 7's wide card under a Decoder code (the compact header): the card and the seed row re-text in place.
    yield return ("switch-candidates-decoder-d7-ar", s =>
    {
        s.Live.SetDesign(DesignId.Design7);
        ChimeraCandidates(s, "73648", 2, "switch-candidates-decoder-d7-ar");
        Switch(s, "ar-SA");
    }, "ar-SA", s =>
    {
        s.Live.SetDesign(DesignId.Design7);
        ChimeraCandidates(s, "73648", 2, "switch-candidates-decoder-d7-ar");
    });
}

// The Cycle state <index> with no seed in the log: its run's notepad.
static TrialState Seedless(int index) => PreviewData.Cycle(Clock.Started)[index] with { Seed = null, RunStart = Clock.Started };

// The seedless Broadcast run (the Cycle's last state) with the panel keys named <keys> clicked in order.
static void BroadcastCandidates(ShellView shell, int expected, params string[] keys)
{
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[19]);
    var input = shell.Live.Code.Input as BroadcastInput ?? throw new InvalidOperationException("BroadcastCandidates: no Broadcast notepad.");
    foreach (var key in keys) ClickKey(input, key);
    ExpectCandidates(shell, expected, "BroadcastCandidates " + string.Join(" ", keys));
}

static void ExpectCandidates(ShellView shell, int expected, string scene)
{
    var set = shell.Live.Code.Candidates;
    if (set?.Count != expected)
        throw new InvalidOperationException(scene + ": " + (set is null ? "no candidates" : set.Count + " candidate(s)") + ", not " + expected
            + " (draft " + shell.Live.Code.Input?.Draft + ").");
}

// CANDIDATE-CHECK: the piece candidate scenes (CandidateDesignScenes) in every language, each on a fresh shell. Prints one line per scene and
// language and returns the number of BAD lines (the caller throws after the whole run). Writes no PNG.
static int CandidateChecks(string localesFolder)
{
    var bad = 0;
    foreach (var (name, build) in CandidateDesignScenes())
        foreach (var language in Locales.All)
        {
            Art.LocalesFolder = localesFolder;
            UiLanguage.Use(language);
            var shell = new ShellView();
            Art.Apply(shell.Resources);
            string? reason;
            try
            {
                build(shell);
                LayOut(shell);
                shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
                reason = CandidateProblem(shell);
            }
            catch (Exception e)
            {
                reason = "threw " + e.GetType().Name + ": " + e.Message;
            }
            if (reason is null) Console.WriteLine("CANDIDATE-CHECK ok " + name + " " + language);
            else
            {
                bad++;
                Console.WriteLine("CANDIDATE-CHECK BAD " + name + " " + language + " " + reason);
            }
        }
    return bad;
}

// The first problem of a laid-out candidates notepad, or null: the card, Temizle and the input (its key panel when the card
// sits inside the input) shown, inside the live page and apart, and design 6's bottom panel clear of the code above it;
// Kaydet hidden; a fixed-height card (design 5) holding its codes, so Temizle never moves; the input's keys and slots at
// least 24 x 24 (CODE-CHECK's rule); everything drawn in the card inside the card, no card text shrunk under 0.65 by its
// fit nor drawn under 11 px, and the card as tall as its content needs (a MaxHeight under it would cut it); no Broadcast
// slot shown beside the card; the seed row's count on the trial card (design 7: inside its row and clear of its label) and
// the seed row's texts inside their row from top to bottom (design 5: the info grid's row).
static string? CandidateProblem(ShellView shell)
{
    var live = shell.Live;
    var parts = live.Code.Parts;
    var card = parts.Candidates;
    Rect Box(FrameworkElement element) => element.TransformToAncestor(live).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    bool Drawn(FrameworkElement element) => Shown(element, live) && element.ActualWidth > 0 && element.ActualHeight > 0;
    if (!Drawn(card)) return "the candidates card is not shown";
    if (!Drawn(parts.ClearButton)) return "Temizle is not shown";
    if (live.Code.Input is not FrameworkElement input || !Drawn(input)) return "the input is not shown";
    var complete = live.Code.Input!.Code is not null;
    if (complete && parts.SaveButton.Visibility != Visibility.Visible) return "Kaydet is hidden for a complete code";
    if (!complete && parts.SaveButton.Visibility == Visibility.Visible) return "Kaydet is shown for an incomplete code";
    var keys = IsAncestor(input, card) ? VisualDescendants(input).OfType<BroadcastPanel>().FirstOrDefault() ?? input : input;
    var whole = new Rect(0, 0, live.ActualWidth, live.ActualHeight);
    var placed = new List<(string Role, FrameworkElement Part)> { ("card", card), ("clear", parts.ClearButton), ("input", keys) };
    if (complete) placed.Add(("save", parts.SaveButton));
    if (VisualDescendants(live).OfType<CodeLayout6>().FirstOrDefault()?.FindName("BottomCard") is FrameworkElement bottom && Drawn(bottom))
    {
        placed.Add(("bottom panel", bottom));
        var (inner, panel) = (Box(card), Box(bottom));
        if (inner.Top < panel.Top - 0.5 || inner.Bottom > panel.Bottom + 0.5) return "the card at " + inner + " leaves the bottom panel " + panel;
    }
    foreach (var (role, part) in placed)
    {
        var box = Box(part);
        if (box.Left < -0.5 || box.Top < -0.5 || box.Right > whole.Right + 0.5 || box.Bottom > whole.Bottom + 0.5)
            return role + " at " + box + " lies outside the live page " + whole;
    }
    for (var i = 0; i < placed.Count; i++)
        for (var j = i + 1; j < placed.Count; j++)
        {
            var (a, b) = (placed[i], placed[j]);
            if (IsAncestor(a.Part, b.Part) || IsAncestor(b.Part, a.Part)) continue;
            var cut = Rect.Intersect(Box(a.Part), Box(b.Part));
            if (!cut.IsEmpty && cut.Width * cut.Height > 0.5) return a.Role + " " + Box(a.Part) + " overlaps " + b.Role + " " + Box(b.Part);
        }
    if (ClipProblem(live, placed) is { } clipped) return clipped;
    if (card.MinHeight > 0 && card.ActualHeight > card.MinHeight + 0.5)
        return "the card is " + card.ActualHeight.ToString("0.#") + " tall, over its fixed " + card.MinHeight.ToString("0.#") + " (Temizle would move)";
    foreach (var element in VisualDescendants(live).OfType<FrameworkElement>())
    {
        if (CodeRole.Of(element) is not { } role || (role != CodeRole.Key && role != CodeRole.Slot) || !Drawn(element)) continue;
        var box = Box(element);
        if (box.Width < 24 - 0.01 || box.Height < 24 - 0.01)
            return role + " " + AutomationProperties.GetName(element) + " is drawn " + box.Width.ToString("0.#") + " x " + box.Height.ToString("0.#") + ", under 24 x 24";
    }
    var cardBox = Box(card);
    foreach (var element in VisualDescendants(card).OfType<FrameworkElement>())
    {
        if (!Drawn(element)) continue;
        var box = Box(element);
        if (box.Left < cardBox.Left - 0.5 || box.Top < cardBox.Top - 0.5 || box.Right > cardBox.Right + 0.5 || box.Bottom > cardBox.Bottom + 0.5)
            return element.GetType().Name + " " + (element is TextBlock leaving ? "'" + leaving.Text + "' " : "") + "at " + box + " leaves the card " + cardBox;
        if (element is TextBlock text)
        {
            var map = text.TransformToAncestor(card);
            var scale = (map.Transform(new Point(1, 0)) - map.Transform(new Point(0, 0))).Length;
            if (scale < 0.65) return "the card's text '" + text.Text + "' is shrunk to " + scale.ToString("0.00");
            var onPage = text.TransformToAncestor(live);
            var drawn = text.FontSize * (onPage.Transform(new Point(1, 0)) - onPage.Transform(new Point(0, 0))).Length;
            if (drawn < 11 - 0.01) return "the card's text '" + text.Text + "' is drawn at " + drawn.ToString("0.#") + " px, under 11";
        }
    }
    // The card's body (the one StackPanel in its root) at the card's width with no height limit: what it needs.
    if (card.Content is Panel cardRoot && cardRoot.Children.OfType<StackPanel>().SingleOrDefault() is { } cardBody)
    {
        cardBody.Measure(new Size(card.ActualWidth, double.PositiveInfinity));
        if (cardBody.DesiredSize.Height > card.ActualHeight + 0.5)
            return "the card's content needs " + cardBody.DesiredSize.Height.ToString("0.#") + " px, the card is " + card.ActualHeight.ToString("0.#")
                + " (MaxHeight " + card.MaxHeight.ToString("0.#") + ")";
    }
    if (input is BroadcastInput broadcast && broadcast.FindName("SlotsPanel") is Panel slots
        && slots.Children.OfType<Border>().Any(slot => Shown(slot, live)))
        return "a Broadcast slot is shown beside the card";
    return SeedRowProblem(shell);
}

// The first placed part whose box is cut by the layout clip of itself or of an ancestor up to <live> (an element larger than
// the room its parent gave it is clipped to that room: LayoutInformation.GetLayoutClip), or null. A box inside the page is not
// enough: a centred row wider than its column keeps its box and loses its ends.
static string? ClipProblem(FrameworkElement live, IEnumerable<(string Role, FrameworkElement Part)> placed)
{
    foreach (var (role, part) in placed)
    {
        var box = part.TransformToAncestor(live).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));
        for (DependencyObject? at = part; at is not null && !ReferenceEquals(at, live); at = VisualTreeHelper.GetParent(at))
        {
            if (at is not FrameworkElement node) continue;
            var clips = new List<Rect>();
            if (LayoutInformation.GetLayoutClip(node) is { } layoutClip) clips.Add(layoutClip.Bounds);
            if (node.ClipToBounds) clips.Add(new Rect(0, 0, node.ActualWidth, node.ActualHeight));
            foreach (var clip in clips)
            {
                var room = node.TransformToAncestor(live).TransformBounds(clip);
                if (box.Left < room.Left - 0.5 || box.Top < room.Top - 0.5 || box.Right > room.Right + 0.5 || box.Bottom > room.Bottom + 0.5)
                    return role + " at " + box + " is cut by the clip " + room + " of " + node.GetType().Name + (node.Name.Length > 0 ? " " + node.Name : "");
            }
        }
        // A button's label (its text) must fit the button's box: a label wider than its button keeps the button's box inside the
        // page and every clip above, and loses its ends (design 6's 108 px Kaydet / Temizle).
        foreach (var button in new[] { part }.Concat(VisualDescendants(part).OfType<FrameworkElement>()).OfType<Button>())
            if (LabelProblem(live, button) is { } wide) return role + " " + wide;
    }
    return null;
}

// The text of a button whose content is a TextBlock needs more room than the button's box gives it (padding included), or null.
// The label is measured as a detached copy with no width limit, so what it needs is known whatever the real label was given.
static string? LabelProblem(FrameworkElement live, Button button)
{
    if (button.Content is not TextBlock label || label.Text.Length == 0 || button.ActualWidth <= 0 || !Shown(label, live)) return null;
    var copy = new TextBlock
    {
        Text = label.Text, FontFamily = label.FontFamily, FontSize = label.FontSize, FontWeight = label.FontWeight,
        FontStyle = label.FontStyle, FontStretch = label.FontStretch, FlowDirection = label.FlowDirection,
    };
    // The text options are inherited from the window in the real tree: the copy takes the label's own, so both measure alike.
    TextOptions.SetTextFormattingMode(copy, TextOptions.GetTextFormattingMode(label));
    TextOptions.SetTextRenderingMode(copy, TextOptions.GetTextRenderingMode(label));
    TextOptions.SetTextHintingMode(copy, TextOptions.GetTextHintingMode(label));
    copy.UseLayoutRounding = label.UseLayoutRounding;
    copy.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    // The room is what the template's root leaves inside its own padding and border (a template may ignore Button.Padding).
    var room = button.ActualWidth;
    if (VisualTreeHelper.GetChildrenCount(button) > 0 && VisualTreeHelper.GetChild(button, 0) is FrameworkElement root)
    {
        room = root.ActualWidth;
        if (root is Border frame) room -= frame.Padding.Left + frame.Padding.Right + frame.BorderThickness.Left + frame.BorderThickness.Right;
    }
    if (copy.DesiredSize.Width > room + 0.5)
        return "label '" + label.Text + "' needs " + copy.DesiredSize.Width.ToString("0.#") + " px, its " + AutomationProperties.GetName(button) + " button gives " + room.ToString("0.#");
    return null;
}

// The seed row of a laid-out live page (design 7's header and seed row, design 5's info row), or null: the header never shows
// seed labels while candidates are shown (???), the row's value inside its row and clear of its label, the count or "seed yok"
// inside the trial card, and every text of the row inside it from top to bottom.
static string? SeedRowProblem(ShellView shell)
{
    var live = shell.Live;
    Rect Box(FrameworkElement element) => element.TransformToAncestor(live).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    bool Drawn(FrameworkElement element) => Shown(element, live) && element.ActualWidth > 0 && element.ActualHeight > 0;
    var page = VisualDescendants(live).OfType<UserControl>().FirstOrDefault(c => c is Design5Layout or Design6Layout or Design7Layout);
    if (page is Design7Layout && page.FindName("SeedNo") is TextBlock header && live.Code.Candidates?.Candidates.Count > 0
        && header.Text.Contains('/') | header.Text.Contains('#') | header.Text.Contains('+'))
        return "the file header '" + header.Text + "' shows seed labels instead of ???";
    if (page is Design7Layout && page.FindName("SeedValue") is TextBlock value && Drawn(value)
        && page.FindName("SeedRow") is FrameworkElement seedRow && page.FindName("SeedLabel") is FrameworkElement seedLabel)
    {
        var (valueBox, seedRowBox, labelBox) = (Box(value), Box(seedRow), Box(seedLabel));
        if (valueBox.Left < seedRowBox.Left - 0.5 || valueBox.Right > seedRowBox.Right + 0.5)
            return "the seed row's '" + value.Text + "' at " + valueBox + " leaves its row " + seedRowBox;
        var cut = Rect.Intersect(valueBox, labelBox);
        if (!cut.IsEmpty && cut.Width * cut.Height > 0.5) return "the seed row's '" + value.Text + "' at " + valueBox + " overlaps its label " + labelBox;
    }
    if (page?.FindName("SeedShort") is TextBlock count && Drawn(count)
        && page.FindName(page is Design5Layout ? "InfoPanel" : "SeedRow") is FrameworkElement row)
    {
        var (countBox, rowBox) = (Box(count), Box(row));
        if (countBox.Left < rowBox.Left - 0.5 || countBox.Right > rowBox.Right + 0.5)
            return "the seed row's '" + count.Text + "' at " + countBox + " leaves the trial card " + rowBox;
    }
    if (page?.FindName("SeedRow") is FrameworkElement seedLine && Drawn(seedLine))
    {
        // The row's own box; in design 5 its cell is the info grid's row (the stack in it is centred and may outgrow it).
        var span = Box(seedLine);
        if (page is Design5Layout && VisualTreeHelper.GetParent(seedLine) is Grid info)
        {
            var cell = info.RowDefinitions[Grid.GetRow(seedLine)];
            span = info.TransformToAncestor(live).TransformBounds(new Rect(0, cell.Offset, info.ActualWidth, cell.ActualHeight));
        }
        foreach (var name in new[] { "SeedLabel", "SeedText", "SeedShort", "SeedValue" })
            if (page.FindName(name) is FrameworkElement seedPart && Drawn(seedPart))
            {
                var partBox = Box(seedPart);
                if (partBox.Top < span.Top - 0.5 || partBox.Bottom > span.Bottom + 0.5)
                    return "the seed row's " + name + (seedPart is TextBlock seedText ? " '" + seedText.Text + "'" : "") + " at " + partBox + " leaves its row " + span;
            }
        // The REF entry's button, field and red line: each drawn one inside the row's span and the live page, not cut by a clip,
        // clear of the seed label.
        if (live.Ref.View is Panel refView && Shown(refView, live) && page.FindName("SeedLabel") is FrameworkElement refLabel)
            foreach (var part in refView.Children.OfType<FrameworkElement>().Where(Drawn))
            {
                var role = part is Button ? "REF button" : part is TextBlock ? "REF red line" : "REF field";
                var partBox = Box(part);
                if (partBox.Top < span.Top - 0.5 || partBox.Bottom > span.Bottom + 0.5)
                    return "the " + role + " at " + partBox + " leaves the seed row " + span;
                if (partBox.Left < -0.5 || partBox.Right > live.ActualWidth + 0.5)
                    return "the " + role + " at " + partBox + " leaves the live page";
                var onLabel = Rect.Intersect(partBox, Box(refLabel));
                if (!onLabel.IsEmpty && onLabel.Width * onLabel.Height > 0.5) return "the " + role + " at " + partBox + " is over the seed label " + Box(refLabel);
                if (ClipProblem(live, new[] { (role, part) }) is { } cut) return cut;
            }
    }
    return null;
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
            Expect(store.Remove(new AnswerEntry("RES_MT01", "978978", "123", "Easy", DateTimeOffset.UnixEpoch)) is null, "own-save-follows-without-a-tick: the delete failed.");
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
    // A person typing in another window can press a modifier between the wait and the key: a refused key is tried again.
    var deadline = DateTime.Now.AddSeconds(60);
    var taken = false;
    while (!taken && DateTime.Now < deadline)
    {
        // The thread's key state only moves when it takes messages, so every wait turn lets the dispatcher run.
        while (Keyboard.Modifiers != ModifierKeys.None && DateTime.Now < deadline)
        {
            Thread.Sleep(50);
            shell.Dispatcher.Invoke(DispatcherPriority.Background, () => { });
        }
        taken = shell.Live.HandleKey(key);
        if (!taken)
        {
            Thread.Sleep(50);
            shell.Dispatcher.Invoke(DispatcherPriority.Background, () => { });
        }
    }
    if (!taken)
        throw new InvalidOperationException(scene + ": the code section did not take " + key + " (a modifier key is held?).");
}

// The seedless Murder run (Cycle 10): the REF field opened from the seed row's button, then <keys> typed through the window's key path.
static void RefOpen(ShellView shell, string scene, params Key[] keys) => RefOpenRun(shell, scene, Seedless(10), null, keys);

static void RefOpenRun(ShellView shell, string scene, TrialState run, AnswerStore? store, params Key[] keys)
{
    ShowTrial(shell, run, store);
    Click(shell, WindowText.RefPrompt);
    foreach (var key in keys) TypeKey(shell, key, scene);
}

// The REF scenes of the three designs: <name>, <name>-d6, <name>-d7.
static IEnumerable<(string Name, Action<ShellView> Build)> RefScenes()
{
    foreach (var (name, keys) in new (string, Key[])[]
    {
        ("trial-ref-open", new[] { Key.D1, Key.D2 }),
        ("trial-ref-invalid", new[] { Key.D0, Key.Enter }),
        ("trial-ref-accepted", new[] { Key.D1, Key.D2, Key.Enter }),
    })
    {
        yield return (name, s => RefOpen(s, name, keys));
        yield return (name + "-d6", s => { s.Live.SetDesign(DesignId.Design6); RefOpen(s, name + "-d6", keys); });
        yield return (name + "-d7", s => { s.Live.SetDesign(DesignId.Design7); RefOpen(s, name + "-d7", keys); });
    }
    foreach (var (suffix, design) in new[] { ("", DesignId.Design5), ("-d6", DesignId.Design6), ("-d7", DesignId.Design7) })
        yield return ("last-seedless-code" + suffix, s =>
        {
            s.Live.SetDesign(design);
            LastSeedlessCode(s, Seedless(10));
        });
    foreach (var (suffix, design) in new[] { ("", DesignId.Design5), ("-d6", DesignId.Design6), ("-d7", DesignId.Design7) })
        yield return ("last-ref-open" + suffix, s =>
        {
            s.Live.SetDesign(design);
            Lobby(s, PreviewData.Last(null));
            Click(s, WindowText.ShowLastTrial);
            Click(s, WindowText.RefPrompt);
        });
}

// Final review M5: the seedless Murder <run> played with the code 266 saved, then ended: the lobby with its strip. Returns the
// store and the last trial.
static (AnswerStore Store, LastTrial Last) LastSeedlessCode(ShellView shell, TrialState run)
{
    var store = SeedlessStore();
    ShowTrial(shell, run, store);
    foreach (var key in new[] { Key.D2, Key.D6, Key.D6, Key.Enter }) TypeKey(shell, key, "last-seedless-code");
    SeedlessExpect(shell.Live.Code.Runs.SavedFor(shell.Live.Code.RunKey) is { IsSeedless: true }, "last-seedless-code: the seedless 266 was not saved.");
    var last = new LastTrial(run with { EndedAt = run.StartedAt + TimeSpan.FromSeconds(245) }, PreviewData.Network);
    Lobby(shell, last, store);
    return (store, last);
}

// The REF gates: a live language switch with the red line showing gives the pixels of the same steps started in that language,
// in design 5 (Arabic) and design 7 (German).
static IEnumerable<(string Name, Action<ShellView> Switched, string Language, Action<ShellView> Direct)> RefGates()
{
    yield return ("switch-ref-open-ar", s =>
    {
        RefOpen(s, "switch-ref-open-ar", Key.D0, Key.Enter);
        Switch(s, "ar-SA");
    }, "ar-SA", s => RefOpen(s, "switch-ref-open-ar", Key.D0, Key.Enter));
    yield return ("switch-ref-open-d7-de", s =>
    {
        s.Live.SetDesign(DesignId.Design7);
        RefOpen(s, "switch-ref-open-d7-de", Key.D0, Key.Enter);
        Switch(s, "de-DE");
    }, "de-DE", s =>
    {
        s.Live.SetDesign(DesignId.Design7);
        RefOpen(s, "switch-ref-open-d7-de", Key.D0, Key.Enter);
    });
}

// The seedless Murder run number <index> of a shell: its own run key, so a new store and a new section start.
static TrialState RefRun(int index) => Seedless(10) with { RunStart = Clock.Started.AddMinutes(index) };

// The REF-CHECK lines: the optional REF number, each check on a fresh Turkish shell (the designs inside a check are walked on
// that shell, one run each).
static void RefChecks(string localesFolder)
{
    static void Expect(bool ok, string message) => SeedlessExpect(ok, message);
    static IEnumerable<DesignId> Designs3() => new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 };
    static string Own(AnswerStore store) => string.Join(", ", store.Own.Entries.Where(e => e.Trial == "RES_MT01").OrderBy(e => e.Seed, StringComparer.Ordinal).Select(e => (e.Seed.Length == 0 ? "seedless" : e.Seed) + "=" + e.Code));
    // The run saved seedless as 266, wired to a store whose events the caller reads.
    static (AnswerStore Store, List<AnswerEntry> Removed, List<AnswerEntry> Saved) SavedRun(ShellView s, TrialState run, AnswerTable? community = null, AnswerStore? own = null, CommunityCodes? codes = null)
    {
        var store = own ?? SeedlessStore();
        if (community is not null) store.SetCommunity(community);
        if (codes is not null) store.SetCommunity(codes);
        ShowTrial(s, run, store);
        foreach (var key in new[] { Key.D2, Key.D6, Key.D6, Key.Enter }) TypeKey(s, key, "REF-CHECK");
        Expect(s.Live.Code.Runs.SavedFor(s.Live.Code.RunKey) is { IsSeedless: true }, "the seedless 266 was not saved.");
        var removed = new List<AnswerEntry>();
        var saved = new List<AnswerEntry>();
        store.Removed += removed.Add;
        store.Saved += saved.Add;
        return (store, removed, saved);
    }
    static void TypeRef(ShellView s, string digits)
    {
        Click(s, WindowText.RefPrompt);
        foreach (var digit in digits) TypeKey(s, Enum.Parse<Key>("D" + digit), "REF-CHECK");
        TypeKey(s, Key.Enter, "REF-CHECK");
    }
    var checks = new (string Name, Action<ShellView> Check)[]
    {
        // The button shows in a seedless run of a code trial in every design, and in no seeded run or no-code trial.
        ("ref-button-in-seedless-run", s =>
        {
            foreach (var design in Designs3())
            {
                s.Live.SetDesign(design);
                ShowTrial(s, RefRun(0));
                Expect(FindButton(s, WindowText.RefPrompt) is not null, "ref-button-in-seedless-run: no REF button in the seedless run (" + design + ").");
                ShowTrial(s, PreviewData.Cycle(Clock.Started)[3]);
                Expect(FindButton(s, WindowText.RefPrompt) is null, "ref-button-in-seedless-run: a REF button in the seeded run (" + design + ").");
                ShowTrial(s, RefRun(1) with { TrialId = "RES_MT02" });
                Expect(FindButton(s, WindowText.RefPrompt) is null, "ref-button-in-seedless-run: a REF button in a no-code trial (" + design + ").");
                // Final review M3: the game never shows an escalation run a REF.
                ShowTrial(s, RefRun(2) with { Modifiers = RefRun(2).Modifiers.Add("Escalation") });
                Expect(FindButton(s, WindowText.RefPrompt) is null, "ref-button-in-seedless-run: a REF button in an escalation run (" + design + ").");
            }
        }),
        // 0 and Enter: the field stays open with the red line, nothing was saved.
        ("ref-invalid-shows-line", s =>
        {
            foreach (var design in Designs3())
            {
                s.Live.SetDesign(design);
                var store = SeedlessStore();
                ShowTrial(s, RefRun(0), store);
                var table = store.Table; // the bound store: RefOpen shows the same run over it again
                RefOpenRun(s, "ref-invalid-shows-line", RefRun(0), store, Key.D0, Key.Enter);
                Expect(s.Live.Ref.IsOpen && s.Live.Ref.ShowsInvalid && ReferenceEquals(table, store.Table),
                    "ref-invalid-shows-line: open " + s.Live.Ref.IsOpen + ", red line " + s.Live.Ref.ShowsInvalid + ", the store changed (" + design + ").");
                TypeKey(s, Key.Back, "ref-invalid-shows-line");
                Expect(!s.Live.Ref.ShowsInvalid, "ref-invalid-shows-line: the red line stays after Backspace.");
                s.Live.Ref.Close();
                ShowTrial(s, PreviewData.Cycle(Clock.Started)[3]);
            }
        }),
        // 1, 2, Enter: the field is closed and the run is a seeded entry of the seed 12012 (Kaydet shown, disabled).
        ("ref-accept-switches-to-seeded", s =>
        {
            var index = 0;
            foreach (var design in Designs3())
            {
                s.Live.SetDesign(design);
                RefOpenRun(s, "ref-accept-switches-to-seeded", RefRun(++index), null, Key.D1, Key.D2, Key.Enter);
                var code = s.Live.Code;
                var step = "ref-accept-switches-to-seeded (" + design + "): ";
                Expect(!s.Live.Ref.IsOpen, step + "the field is still open.");
                Expect(code.Input is not null && code.Parts.SaveButton.Visibility == Visibility.Visible && !code.Parts.SaveButton.IsEnabled,
                    step + "the section is not a seeded entry with Kaydet disabled.");
                Expect(code.Parts.Subtitle.Text == WindowText.PosterEntry("#12"), step + "the subtitle is '" + code.Parts.Subtitle.Text + "'.");
                var (text, label) = SeedRow(s);
                Expect(text == "12012" && label == "#12", step + "the seed row reads '" + text + "' / '" + label + "'.");
                if (design == DesignId.Design7 && Descendants(s.Live).OfType<FrameworkElement>().First(e => e is Design7Layout).FindName("SeedNo") is TextBlock no)
                    Expect(no.Text == WindowText.FileSeedNo("12"), step + "SEED No. reads '" + no.Text + "'.");
            }
        }),
        // A seedless 266 saved, then REF 12: the entry moves under 12012 (the seedless one is withdrawn, the new one contributed).
        ("ref-moves-saved-seedless", s =>
        {
            var (store, removed, saved) = SavedRun(s, RefRun(0));
            TypeRef(s, "12");
            Expect(Own(store) == "12012=266", "ref-moves-saved-seedless: Own holds '" + Own(store) + "'.");
            Expect(removed.Count == 1 && removed[0].IsSeedless && removed[0].Code == "266" && saved.Count == 1 && saved[0].Seed == "12012",
                "ref-moves-saved-seedless: Removed " + removed.Count + ", Saved " + saved.Count + ".");
            Expect(s.Live.Code.Input is null && store.Table.Find("RES_MT01", "12012")?.Code == "266" && s.Live.Code.Parts.Stamp.Visibility == Visibility.Visible,
                "ref-moves-saved-seedless: Known does not show 266 under 12012.");
        }),
        // The community already shows 266 under 12012: the run's seedless entry is dropped, not kept as an own copy.
        ("ref-same-community-code-drops", s =>
        {
            var community = AnswerTable.Empty.Put(new AnswerEntry("RES_MT01", "12012", "266", "Normal", Clock.Now));
            var (store, removed, saved) = SavedRun(s, RefRun(0), community);
            TypeRef(s, "12");
            Expect(!store.Own.Entries.Any(e => e.Trial == "RES_MT01"), "ref-same-community-code-drops: Own holds '" + Own(store) + "'.");
            Expect(removed.Count == 1 && saved.Count == 0, "ref-same-community-code-drops: Removed " + removed.Count + ", Saved " + saved.Count + ".");
            Expect(s.Live.Code.Input is null && store.Table.Find("RES_MT01", "12012")?.Code == "266" && !store.Own.Entries.Any(e => e.Trial == "RES_MT01"),
                "ref-same-community-code-drops: Known does not show the community 266.");
        }),
        // Review Focus 4: a typo (12) corrected (21): nothing stays under the typo's seed, locally or in the withdrawals.
        ("ref-change-moves-entry", s =>
        {
            var (store, removed, saved) = SavedRun(s, RefRun(0));
            TypeRef(s, "12");
            TypeRef(s, "21");
            Expect(Own(store) == "21021=266", "ref-change-moves-entry: Own holds '" + Own(store) + "'.");
            Expect(removed.Select(e => e.Seed).SequenceEqual(new[] { "", "12012" }) && saved.Select(e => e.Seed).SequenceEqual(new[] { "12012", "21021" }),
                "ref-change-moves-entry: Removed " + string.Join("/", removed.Select(e => e.Seed.Length == 0 ? "seedless" : e.Seed)) + ", Saved " + string.Join("/", saved.Select(e => e.Seed)) + ".");
            Expect(s.Live.Code.Parts.Subtitle.Text.Length > 0 && s.Live.Code.Runs.SeedFor(s.Live.Code.RunKey) == "21021", "ref-change-moves-entry: the run's seed is not 21021.");
        }),
        // Final review I1: a REF typo onto a seed that holds the player's own different code must not move the run's code over
        // it, and correcting the REF must not withdraw that own code.
        ("ref-typo-onto-own-code-keeps-it", s =>
        {
            var (store, removed, saved) = SavedRun(s, RefRun(0), own: SeedlessStore(("714", "12012")));
            TypeRef(s, "12");
            Expect(removed.Count == 0 && saved.Count == 0, "ref-typo-onto-own-code-keeps-it: the 12012 step raised Removed " + removed.Count + ", Saved " + saved.Count + ".");
            Expect(Own(store) == "seedless=266, 12012=714", "ref-typo-onto-own-code-keeps-it: after REF 12 Own holds '" + Own(store) + "'.");
            Expect(s.Live.Code.Input is null && store.Table.Find("RES_MT01", "12012")?.Code == "714" && s.Live.Code.Parts.Stamp.Visibility == Visibility.Visible, "ref-typo-onto-own-code-keeps-it: the section does not show the own 714 as Known.");
            TypeRef(s, "21");
            Expect(Own(store) == "12012=714, 21021=266", "ref-typo-onto-own-code-keeps-it: Own holds '" + Own(store) + "'.");
            Expect(!removed.Any(e => e.Seed == "12012") && !saved.Any(e => e.Seed == "12012"), "ref-typo-onto-own-code-keeps-it: a 12012 entry was removed or contributed.");
        }),
        ("ref-typo-onto-own-community-code-keeps-it", s =>
        {
            var codes = CommunityCodes.Create("v", new[] { (new AnswerEntry("RES_MT01", "12012", "714", "Normal", Clock.Now), (CodeMeta?)new CodeMeta(null, 0, 0, CodeVote.None, true)) });
            var (store, removed, saved) = SavedRun(s, RefRun(0), codes: codes);
            TypeRef(s, "12");
            Expect(removed.Count == 0 && saved.Count == 0, "ref-typo-onto-own-community-code-keeps-it: the 12012 step raised Removed " + removed.Count + ", Saved " + saved.Count + ".");
            Expect(Own(store) == "seedless=266", "ref-typo-onto-own-community-code-keeps-it: after REF 12 Own holds '" + Own(store) + "'.");
            TypeRef(s, "21");
            Expect(Own(store) == "21021=266" && !removed.Any(e => e.Seed == "12012") && !saved.Any(e => e.Seed == "12012"),
                "ref-typo-onto-own-community-code-keeps-it: Own holds '" + Own(store) + "', a 12012 entry was removed or contributed.");
        }),
        // Wave minor 6: a REF only picks the run's seed; it never deletes the run's typed draft. A typo REF onto a seed that has a
        // code shows that code (Known); the right REF, onto a seed with none, shows the entry with the same draft again.
        ("ref-typo-keeps-draft", s =>
        {
            ShowTrial(s, RefRun(0), SeedlessStore(("714", "219219")));
            var code = s.Live.Code;
            foreach (var key in new[] { Key.D6, Key.D2 }) TypeKey(s, key, "REF-CHECK");
            Expect(code.Input?.Draft == "62_" && code.Drafts.Find(code.RunKey) == "62_", "ref-typo-keeps-draft: the typed draft is '" + code.Input?.Draft + "'.");
            TypeRef(s, "219");
            Expect(code.Input is null && code.Parts.Stamp.Visibility == Visibility.Visible, "ref-typo-keeps-draft: REF 219 does not show 219219's 714 as Known.");
            Expect(code.Drafts.Find(code.RunKey) == "62_", "ref-typo-keeps-draft: after REF 219 the run's draft is '" + code.Drafts.Find(code.RunKey) + "'.");
            TypeRef(s, "291");
            Expect(code.Input?.Draft == "62_", "ref-typo-keeps-draft: after REF 291 the entry shows '" + code.Input?.Draft + "', not the typed 62_.");
            Expect(code.Drafts.Find(code.RunKey) == "62_", "ref-typo-keeps-draft: after REF 291 the run's draft is '" + code.Drafts.Find(code.RunKey) + "'.");
        }),
        // REF 21, then 12 (own 714 there: no move), then 21 again: the run's code is still under 21021, never removed.
        ("ref-back-to-its-own-seed-keeps-it", s =>
        {
            var (store, removed, saved) = SavedRun(s, RefRun(0), own: SeedlessStore(("714", "12012")));
            TypeRef(s, "21");
            TypeRef(s, "12");
            TypeRef(s, "21");
            Expect(Own(store) == "12012=714, 21021=266", "ref-back-to-its-own-seed-keeps-it: Own holds '" + Own(store) + "'.");
            Expect(!removed.Any(e => e.Seed == "21021"), "ref-back-to-its-own-seed-keeps-it: the 21021 entry was removed.");
        }),
        // Final review M1: the card of a running seedless trial is drawn again every second; the REF button must stay the same
        // instance in the same parent, never detached and re-attached, its look never rebuilt.
        ("ref-entry-kept-across-ticks", s =>
        {
            foreach (var design in Designs3())
            {
                s.Live.SetDesign(design);
                var run = RefRun(0);
                ShowTrial(s, run);
                var button = FindButton(s, WindowText.RefPrompt) ?? throw new InvalidOperationException("ref-entry-kept-across-ticks: no REF button (" + design + ").");
                var parent = button.Parent;
                var (lends, builds) = (s.Live.Ref.Lends, s.Live.Ref.LookBuilds);
                for (var second = 1; second <= 3; second++)
                    s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now.AddSeconds(second));
                Expect(ReferenceEquals(FindButton(s, WindowText.RefPrompt), button) && ReferenceEquals(button.Parent, parent),
                    "ref-entry-kept-across-ticks: the REF button is another instance or sits in another parent (" + design + ").");
                Expect(s.Live.Ref.Lends == lends && s.Live.Ref.LookBuilds == builds,
                    "ref-entry-kept-across-ticks: the entry was lent " + (s.Live.Ref.Lends - lends) + " and rebuilt " + (s.Live.Ref.LookBuilds - builds) + " times by three ticks (" + design + ").");
            }
        }),
        // Final review M5: the strip of a seedless last trial that saved a code names that code.
        ("ref-last-seedless-strip-names-code", s =>
        {
            foreach (var design in Designs3())
            {
                s.Live.SetDesign(design);
                var (_, last) = LastSeedlessCode(s, RefRun(0));
                var expected = WindowText.LastTrialCode("266");
                Expect(Descendants(s.Live).OfType<TextBlock>().Any(t => t.Text == expected),
                    "ref-last-seedless-strip-names-code: the strip does not read '" + expected + "' (" + design + ").");
                Expect(last.State.Seed is null, "ref-last-seedless-strip-names-code: the last trial has a seed.");
            }
        }),
        // Re-review N1: the lobby strip of a seedless Beguile run with a saved code (symbols parsed anew every tick) is not rebuilt.
        ("ref-last-seedless-beguile-strip-kept-across-ticks", s =>
        {
            foreach (var design in Designs3())
            {
                s.Live.SetDesign(design);
                var run = Seedless(7);
                var store = SeedlessStore();
                ShowTrial(s, run, store);
                var saved = new AnswerEntry(run.TrialId!, "", "moon spades heart moon", "Normal", Clock.Now);
                Expect(store.Put(saved) is null, "ref-last-seedless-beguile-strip-kept-across-ticks: the Beguile code was not saved.");
                s.Live.Code.Runs.SetSaved(s.Live.Code.RunKey, store.Own.Find(saved));
                var last = new LastTrial(run with { EndedAt = run.StartedAt + TimeSpan.FromSeconds(245) }, PreviewData.Network);
                Lobby(s, last, store);
                var button = FindButton(s, WindowText.ShowLastTrial) ?? throw new InvalidOperationException("ref-last-seedless-beguile-strip-kept-across-ticks: no strip button (" + design + ").");
                var parent = button.Parent;
                var icons = Descendants(s.Live).OfType<Image>().ToList();
                Expect(icons.Count >= 4, "ref-last-seedless-beguile-strip-kept-across-ticks: the strip shows " + icons.Count + " images, not the code's symbols (" + design + ").");
                for (var second = 1; second <= 3; second++)
                    s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive), null, null, Clock.Now.AddSeconds(second), last);
                var after = Descendants(s.Live).OfType<Image>().ToList();
                Expect(ReferenceEquals(FindButton(s, WindowText.ShowLastTrial), button) && ReferenceEquals(button.Parent, parent) && after.SequenceEqual(icons),
                    "ref-last-seedless-beguile-strip-kept-across-ticks: the strip was rebuilt by a tick (" + design + ").");
            }
        }),
        // Re-review N3: the run turns escalation (the variator line follows the stage info) while the REF field is open: the field
        // closes with the card's button, and the next digit reaches the code section.
        ("ref-closes-when-run-turns-escalation", s =>
        {
            var store = SeedlessStore();
            var run = RefRun(0);
            ShowTrial(s, run, store);
            Click(s, WindowText.RefPrompt);
            Expect(s.Live.Ref.IsOpen, "ref-closes-when-run-turns-escalation: the field did not open.");
            var escalation = run with { Modifiers = run.Modifiers.Add("Escalation") };
            s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, escalation), escalation, PreviewData.Network, Clock.Now.AddSeconds(1));
            Expect(!s.Live.Ref.IsOpen, "ref-closes-when-run-turns-escalation: the field stays open with no button.");
            TypeKey(s, Key.D2, "ref-closes-when-run-turns-escalation");
            Expect(s.Live.Ref.Text == "" && s.Live.Code.Input?.Draft?.StartsWith("2") == true,
                "ref-closes-when-run-turns-escalation: the digit did not reach the code section (field '" + s.Live.Ref.Text + "', draft '" + s.Live.Code.Input?.Draft + "').");
        }),
        // Review Focus 2: with the field open no key reaches the code section (a digit into the notepad, Enter saving, Esc clearing).
        ("ref-keys-stay-in-box", s =>
        {
            var store = SeedlessStore();
            ShowTrial(s, RefRun(0), store);
            var code = s.Live.Code;
            TypeKey(s, Key.D1, "ref-keys-stay-in-box");
            Click(s, WindowText.RefPrompt);
            TypeKey(s, Key.D2, "ref-keys-stay-in-box");
            TypeKey(s, Key.D5, "ref-keys-stay-in-box");
            Expect(s.Live.Ref.Text == "25" && code.Input?.Draft == "1__", "ref-keys-stay-in-box: field '" + s.Live.Ref.Text + "', draft '" + code.Input?.Draft + "'.");
            TypeKey(s, Key.Escape, "ref-keys-stay-in-box");
            Expect(!s.Live.Ref.IsOpen && code.Input?.Draft == "1__", "ref-keys-stay-in-box: Esc left the field open or cleared the notepad.");
            var table = store.Table;
            Click(s, WindowText.RefPrompt);
            TypeKey(s, Key.D0, "ref-keys-stay-in-box");
            TypeKey(s, Key.Enter, "ref-keys-stay-in-box");
            Expect(s.Live.Ref.IsOpen && s.Live.Ref.ShowsInvalid && ReferenceEquals(table, store.Table) && code.Input?.Draft == "1__",
                "ref-keys-stay-in-box: Enter with 0 did not keep the field open with the red line, or saved.");
        }),
        // The seedless last trial view: REF 7 binds it to 7007, and the strip after Geri names that seed.
        ("ref-last-trial-view", s =>
        {
            var last = PreviewData.Last(null);
            Lobby(s, last);
            Click(s, WindowText.ShowLastTrial);
            TypeRef(s, "7");
            var code = s.Live.Code;
            Expect(code.Runs.SeedFor(code.RunKey) == "7007" && code.Parts.Subtitle.Text == WindowText.PosterEntry("#7") && code.Input is not null,
                "ref-last-trial-view: the section is not the seeded entry of 7007 ('" + code.Parts.Subtitle.Text + "').");
            Click(s, WindowText.Back);
            var expected = LastTrialLine.For(last with { State = last.State with { Seed = "7007" } }, PreviewData.CreateStore().Table, Clock.Now).Summary;
            Expect(Descendants(s.Live).OfType<TextBlock>().Any(t => t.Text == expected), "ref-last-trial-view: the strip does not read '" + expected + "'.");
        }),
        // A design switch keeps the open field and its digits; a new run closes it.
        // The owner's live test (2026-12-19): Open used to clear the keyboard focus, so the window got no key event at all. It
        // moves the focus to the window now. The offscreen harness holds no keyboard focus (an unshown window reports none, even
        // logically), so this reads where Open sends it through the FocusTo seam; only the owner's smoke test proves the real keys.
        ("ref-open-keeps-a-key-target", s =>
        {
            var window = new Window { Content = s };
            ShowTrial(s, RefRun(0));
            LayOut(s);
            var sent = new List<IInputElement>();
            s.Live.Ref.FocusTo = sent.Add;
            Click(s, WindowText.RefPrompt);
            Expect(s.Live.Ref.IsOpen && sent.Count == 1 && ReferenceEquals(sent[0], window),
                "ref-open-keeps-a-key-target: Open sent the focus to " + (sent.Count == 0 ? "nothing (it cleared it)" : sent[0].GetType().Name) + ", not the window.");
            // Alt combinations (Alt+F4) are not taken and leave the field open; the code section sees no key either way.
            Expect(!s.Live.Ref.HandleKey(Key.System, Keyboard.Modifiers) && s.Live.Ref.IsOpen, "ref-open-keeps-a-key-target: Key.System was taken or closed the field.");
            Expect(s.Live.HandleKey(Key.System) == false && s.Live.Ref.IsOpen, "ref-open-keeps-a-key-target: the live view took Key.System.");
        }),
        ("ref-field-survives-design-switch", s =>
        {
            ShowTrial(s, RefRun(0));
            RefOpen(s, "ref-field-survives-design-switch", Key.D4);
            s.Live.SetDesign(DesignId.Design7);
            LayOut(s);
            Expect(s.Live.Ref.IsOpen && s.Live.Ref.Text == "4" && Shown(s.Live.Ref.View, s.Live), "ref-field-survives-design-switch: the field did not survive in design 7.");
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[3]);
            Expect(!s.Live.Ref.IsOpen && s.Live.Ref.Text == "", "ref-field-survives-design-switch: a new run left the field open.");
        }),
    };
    RunChecks("REF-CHECK", checks, localesFolder);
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
    if (!shell.Live.Code.HandleKey(Key.D4, Keyboard.Modifiers))
        throw new InvalidOperationException("switch-mid-entry: the code section did not take the key (a modifier key is held).");
    shell.Live.SetDesign(design);
}

// In-memory store only: the save delegate returns null, nothing touches disk, no dialog is ever opened.
static void SettingsScene(ShellView shell, AnswerTable table, string? brokenName, bool locked, DesignId design = DesignId.Design5,
    SettingsPage page = SettingsPage.Design, Func<string, string?>? pickLanguage = null, AnswerTable? community = null, AnswerStore? use = null,
    bool island = false, Func<bool, string?>? pickIsland = null)
{
    shell.Settings.BindDesign(design, _ => null);
    shell.Settings.BindGeneral(Strings.Current.Language, CursorChoice.Game, island, pickLanguage ?? (_ => null), _ => null, pickIsland ?? (_ => null));
    var store = use ?? new AnswerStore(table, _ => null);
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

// Emeği geçenler with <count> fake contributors and the owner's card (0: none and no owner, the offline page), at 1120
// or <wide>: maximized on the 1920 x 1032 work area, scrolled to the top, the Katkı verenler block ("list") or the end.
static void CreditsScene(ShellView shell, int count, string scroll = "top", bool wide = false)
{
    if (wide) UseFrame(shell, WideAreaWidth, WideAreaHeight);
    shell.Credits.SetContributors(PreviewData.Contributors(count), count > 0 ? PreviewData.Owner : null);
    shell.ShowTab(ShellTab.Credits);
    LayOut(shell);
    if (scroll == "list") shell.Credits.ScrollToContributors();
    else if (scroll == "end") shell.Credits.ScrollToEnd();
}

// The shell as a maximized window on a work area of <areaWidth> x <areaHeight> draws it (UseFrame), then the scene.
static void Maximized(ShellView shell, Action build, double areaWidth = WideAreaWidth, double areaHeight = WideAreaHeight)
{
    UseFrame(shell, areaWidth, areaHeight);
    build();
}

// What MainWindow.ApplyFrame does for a maximized window on that work area (no inset): the restore glyph, the shell's
// design size from ShellFrame.Maximized and the chrome drawn at its factor.
static MaximizedFrame UseFrame(ShellView shell, double areaWidth, double areaHeight)
{
    var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), areaWidth, areaHeight);
    shell.ShowMaximized(true);
    shell.Width = frame.DesignWidth;
    shell.Height = frame.DesignHeight;
    shell.UseChrome(frame.ChromeFactor);
    return frame;
}

// What MainWindow.ApplyFrame does when the window is restored: the maximize glyph, the 1120 x 720 design size and the
// chrome at its design size.
static void Restore(ShellView shell)
{
    shell.ShowMaximized(false);
    shell.Width = ShellFrame.DesignWidth;
    shell.Height = ShellFrame.DesignHeight;
    shell.UseChrome(1);
}

// The shell's own design size: 1120 x 720, or the maximized frame's (UseFrame).
static Size ShellSize(ShellView shell) => new(
    double.IsNaN(shell.Width) ? ShellFrame.DesignWidth : shell.Width,
    double.IsNaN(shell.Height) ? ShellFrame.DesignHeight : shell.Height);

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
    var bmp = new RenderTargetBitmap((int)Math.Round(size.Width * 2), (int)Math.Round(size.Height * 2), 192, 192, PixelFormats.Pbgra32);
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

// ---- The floating island (dynamic island plan, task 2) ----
// RenderPreview --island <outDir> [assetsDir] draws the island's states in all ten languages on three screens and runs
// ISLAND-CHECK, ISLAND-SETTING and the island SWITCH-GATEs; any BAD is a non-zero exit. The full run does the same.

static (string Name, int Width, int Height, double Scale)[] IslandScreens() => new[]
{
    ("1440p150", 2560, 1440, 1.5), ("720p100", 1280, 720, 1.0), ("4k150", 3840, 2160, 1.5),
};

static DateTime IslandNow() => new(2026, 12, 19, 20, 0, 0);

static TrialState IslandRun(string trial, string? seed, string difficulty = "Hard") =>
    new(true, trial, difficulty, seed, IslandNow().AddMinutes(-2), null, System.Collections.Immutable.ImmutableList<string>.Empty,
        RunStart: IslandNow().AddMinutes(-3));

static AnswerEntry IslandEntry(string trial, string seed, string code) =>
    new(trial, seed, code, null, new DateTimeOffset(2026, 12, 19, 19, 0, 0, TimeSpan.Zero));

// Five distinct Murder codes (625 under two seeds): the compact island's five candidates, 6_5 -> 625, 62_ -> 629 and 625.
static AnswerTable IslandMurder() => AnswerTable.Empty
    .Put(IslandEntry("RES_MT01", "371371", "625")).Put(IslandEntry("RES_MT01", "746746", "625")).Put(IslandEntry("RES_MT01", "104104", "629"))
    .Put(IslandEntry("RES_MT01", "296296", "714")).Put(IslandEntry("RES_MT01", "812812", "266")).Put(IslandEntry("RES_MT01", "450450", "183"));

// Five distinct Decoder codes of CHJ_MT02 (five fixed boxes, the entry starts in Triangle): Triangle 812 fits only the first, the
// code of the owner's live test (2026-12-19, REF 291); nothing typed fits all five.
static AnswerTable IslandDecoder() => AnswerTable.Empty
    .Put(IslandEntry("CHJ_MT02", "291291", "Skull 058 · Spiral 946 · Triangle 812 · Star 295 · Sun 294"))
    .Put(IslandEntry("CHJ_MT02", "104104", "Skull 781 · Spiral 870 · Triangle 826 · Star 249 · Sun 623"))
    .Put(IslandEntry("CHJ_MT02", "202202", "Skull 111 · Spiral 222 · Triangle 333 · Star 444 · Sun 555"))
    .Put(IslandEntry("CHJ_MT02", "303303", "Skull 123 · Spiral 456 · Triangle 789 · Star 012 · Sun 345"))
    .Put(IslandEntry("CHJ_MT02", "404404", "Skull 900 · Spiral 801 · Triangle 702 · Star 603 · Sun 504"));

static AnswerTable IslandBroadcast() => AnswerTable.Empty
    .Put(IslandEntry("TSR_MT01", "101101", "A01 F11 K21")).Put(IslandEntry("TSR_MT01", "202202", "A01 G12 L22"))
    .Put(IslandEntry("TSR_MT01", "303303", "A01 H13 M23"));

static CodeSnapshot IslandSnap(TrialState s, string? draft, AnswerTable table, string? known = null) =>
    new(s.RunKey, s.TrialId!, s.Seed, known is null, draft, known, known is null ? CodeCandidates.ForNotepad(s.TrialId!, draft, table) : null);

static IslandInput IslandInputOf(TrialState s, CodeSnapshot? snap, AnswerTable table, LastTrial? last = null) =>
    new(s, PreviewData.Network, last, IslandNow(), snap, table);

// One known code of a seeded trial of the preview store: the Found state in each format.
static IslandInput IslandKnown(string trial, string seed, string code)
{
    var s = PreviewData.Trial(trial, "Normal", seed, IslandNow().AddMinutes(-2));
    var table = PreviewData.CreateStore().Table;
    return IslandInputOf(s, IslandSnap(s, null, table, code), table);
}

static IEnumerable<(string Name, Func<IslandInput> Input)> IslandScenes()
{
    yield return ("compact", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, IslandSnap(s, null, IslandMurder()), IslandMurder());
    });
    // The start card shows only before the clock starts (IslandTimers.ShowsStart): no time. `start` has a seed, `start-prestart`
    // is seedless (`???`).
    yield return ("start", () =>
    {
        var s = PreviewData.Trial("SMC_MT01", "Easy", "396396", IslandNow().AddSeconds(-1)) with { StartedAt = null };
        return IslandInputOf(s, null, PreviewData.CreateStore().Table) with { ShowsStart = true };
    });
    yield return ("start-prestart", () =>
    {
        var s = PreviewData.Trial("SMC_MT01", "Easy", null, IslandNow().AddSeconds(-1)) with { StartedAt = null };
        return IslandInputOf(s, null, PreviewData.CreateStore().Table) with { ShowsStart = true };
    });
    yield return ("found", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, IslandSnap(s, "6_5", IslandMurder()), IslandMurder());
    });
    yield return ("candidates", () =>
    {
        var s = IslandRun("TSR_MT01", null);
        return IslandInputOf(s, IslandSnap(s, "A01", IslandBroadcast()), IslandBroadcast());
    });
    yield return ("saved", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, null, IslandMurder()) with { Saved = IslandEntry("RES_MT01", "", "266") };
    });
    // Wave minor 4: a saved own free-text code of the longest length; past the cap its line ends in an ellipsis.
    yield return ("saved-freetext-long", () =>
    {
        var s = IslandRun("NEW_MT01", null);
        return IslandInputOf(s, null, AnswerTable.Empty) with { Saved = IslandEntry("NEW_MT01", "", IslandLongFreeText()) };
    });
    yield return ("lobby", () => IslandInputOf(TrialState.Inactive, null, PreviewData.CreateStore().Table, PreviewData.Last("978978")));
    yield return ("found-decoder", () => IslandKnown("MHS_MT01", "282282", "Triangle 438 · Skull 345 · Sun 574"));
    yield return ("found-beguile", () => IslandKnown("FPI_MT01", "77077", "moon spades heart moon"));
    yield return ("found-freetext", () => IslandKnown("NEW_MT01", "396396", "Taç 1, Kupa 5"));
    yield return ("found-truth", () => IslandKnown("FPI_MT02", "807807",
        "4|IllusionCube.sharing.4 Library.water.7 RabbitBedroom.book.2 QueenThrone.apple.9|Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1|WallOfEyes.dumbbells.8 CarrotStorage.sleep.2 SpaceStation.washhands.7 Storm.cleaning.4"));
    yield return ("candidates-murder", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, IslandSnap(s, "62_", IslandMurder()), IslandMurder());
    });
    // Live fix 2: the folded Found and Candidates cards (the Compact pill with the code on one line / the count chip).
    yield return ("folded-found-decoder", () => IslandKnown("CHJ_MT02", "713713", "Skull 781 \u00B7 Spiral 870 \u00B7 Triangle 826 \u00B7 Star 249 \u00B7 Sun 623") with { Folded = true });
    yield return ("folded-found-murder", () => IslandKnown("RES_MT01", "978978", "266") with { Folded = true });
    yield return ("folded-found-broadcast", () => IslandKnown("TSR_MT01", "215215", "C01 I14 L25") with { Folded = true });
    yield return ("folded-found-freetext", () => IslandKnown("NEW_MT01", "396396", "Ta\u00E7 1, Kupa 5") with { Folded = true });
    yield return ("folded-found-long-title", () =>
    {
        var s = IslandRun(IslandLongest(), "512512");
        var snap = new CodeSnapshot(s.RunKey, s.TrialId!, s.Seed, false, null, "Taç 1, Kupa 5", null);
        return IslandInputOf(s, snap, AnswerTable.Empty) with { Folded = true };
    });
    // Wave minor 4: the one fold that draws symbol icons, and the longest own free-text code (its line ends in an ellipsis past the cap).
    yield return ("folded-found-beguile", () => IslandKnown("FPI_MT01", "77077", "moon spades heart moon") with { Folded = true });
    yield return ("folded-found-freetext-long", () => IslandKnown("NEW_MT01", "396396", IslandLongFreeText()) with { Folded = true });
    yield return ("folded-candidates", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, IslandSnap(s, "62_", IslandMurder()), IslandMurder()) with { Folded = true };
    });
    // Quick entry (task 4): the open mode's states and the F1 keycap.
    yield return ("entry-murder", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, IslandSnap(s, "62_", IslandMurder()), IslandMurder()) with { Quick = new QuickView(QuickKind.Code, false, "", false) };
    });
    yield return ("entry-broadcast", () =>
    {
        var s = IslandRun("TSR_MT01", null);
        return IslandInputOf(s, IslandSnap(s, "A01 _14", IslandBroadcast()), IslandBroadcast()) with { Quick = new QuickView(QuickKind.Code, false, "", false) };
    });
    yield return ("entry-decoder", () =>
    {
        // CHJ_MT02 (every symbol fixed) is the one Decoder that still has quick entry; its five boxes are the widest Entry.
        var s = IslandRun("CHJ_MT02", null);
        return IslandInputOf(s, IslandSnap(s, "Skull 4__ · Spiral 38_ · Triangle ___ · Star ___ · Sun ___", AnswerTable.Empty), AnswerTable.Empty)
            with { Quick = new QuickView(QuickKind.Code, false, "", false) };
    });
    yield return ("entry-freetext", () =>
    {
        var s = IslandRun("NEW_MT01", null);
        return IslandInputOf(s, IslandSnap(s, "AB", AnswerTable.Empty), AnswerTable.Empty) with { Quick = new QuickView(QuickKind.Code, false, "", false) };
    });
    yield return ("entry-freetext-long", () =>
    {
        var s = IslandRun("NEW_MT01", null);
        return IslandInputOf(s, IslandSnap(s, string.Concat(Enumerable.Repeat("WM7 ", 15)), AnswerTable.Empty), AnswerTable.Empty)
            with { Quick = new QuickView(QuickKind.Code, false, "", false) };
    });
    // Width, not characters: 22 full-width characters, and full-width characters with emoji (surrogate pairs) all through the draft.
    yield return ("entry-freetext-cjk", () =>
    {
        var s = IslandRun("NEW_MT01", null);
        return IslandInputOf(s, IslandSnap(s, "你好世界你好世界你好世界你好世界你好世界你好", AnswerTable.Empty), AnswerTable.Empty)
            with { Quick = new QuickView(QuickKind.Code, false, "", false) };
    });
    yield return ("entry-freetext-emoji", () =>
    {
        var s = IslandRun("NEW_MT01", null);
        return IslandInputOf(s, IslandSnap(s, string.Concat(Enumerable.Repeat("字😀", 14)), AnswerTable.Empty), AnswerTable.Empty)
            with { Quick = new QuickView(QuickKind.Code, false, "", false) };
    });
    yield return ("entry-taken", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, IslandSnap(s, "62_", IslandMurder()), IslandMurder()) with { Quick = new QuickView(QuickKind.Code, true, "", false) };
    });
    yield return ("ref-entry", () =>
        IslandInputOf(TrialState.Inactive, null, PreviewData.CreateStore().Table, PreviewData.Last(null)) with { Quick = new QuickView(QuickKind.Ref, false, "12", false) });
    yield return ("ref-invalid", () =>
        IslandInputOf(TrialState.Inactive, null, PreviewData.CreateStore().Table, PreviewData.Last(null)) with { Quick = new QuickView(QuickKind.Ref, false, "0", true) });
    // The end screen of the owner's seedless Decoder run (2026-12-19): the run itself takes the REF; its typed draft does not show.
    yield return ("ref-entry-end", () =>
    {
        var s = IslandRun("CHJ_MT02", null) with { EndedAt = IslandNow().AddSeconds(-20) };
        return IslandInputOf(s, IslandSnap(s, "Skull ___ · Spiral ___ · Triangle 812 · Star ___ · Sun ___", IslandDecoder()), IslandDecoder())
            with { Quick = new QuickView(QuickKind.Ref, false, "29", false) };
    });
    yield return ("compact-f1", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, IslandSnap(s, null, IslandMurder()), IslandMurder()) with { OpenKey = IslandKeys.OpenKeyName };
    });
    // The longest trial name of the scene's language with the count chip of five candidates (the chip is set on the model:
    // the longest name is not always the name of a trial that has candidates), and the same name on the start card, where
    // the 28 px title is the one that reaches the cap on a small screen.
    yield return ("long-title", () => IslandInputOf(IslandRun(IslandLongest(), "512512"), null, AnswerTable.Empty));
    yield return ("long-title-start", () => IslandInputOf(IslandRun(IslandLongest(), "512512") with { StartedAt = null }, null, AnswerTable.Empty) with { ShowsStart = true });
}

// An own free-text code of FreeTextCode.MaxLength characters.
static string IslandLongFreeText()
{
    const string code = "Ta\u00E7 1, Kupa 5, K\u0131l\u0131\u00E7 7, De\u011Fnek 3, Y\u0131ld\u0131z 9, Ay 2, G\u00FCne\u015F 4 ve";
    return code.Length == FreeTextCode.MaxLength ? code : throw new InvalidOperationException("the long free-text code has " + code.Length + " characters.");
}

static string IslandLongest() =>
    TrialCatalog.Ids.OrderByDescending(i => TrialCatalog.TrialName(i).Length).ThenBy(i => i, StringComparer.Ordinal).First();

static IslandModel IslandModelOf(string scene, IslandInput input)
{
    var model = IslandView.For(input) ?? throw new InvalidOperationException("island " + scene + ": no model.");
    return scene == "long-title" ? model with { Chip = WindowText.Candidates(5) } : model;
}

static string IslandPng(string scene, string screen, string language) => scene switch
{
    "long-title" or "long-title-start" when screen == "720p100" => "island-" + scene + "-" + language[..2] + ".png",
    "long-title" or "long-title-start" => "island-" + scene + "-" + screen + "-" + language[..2] + ".png",
    _ => "island-" + scene + "-" + language[..2] + ".png",
};

// The host the island is drawn on: the screen's DIP width, the pill's room under it, a flat backdrop. The pill follows its
// own extent as the overlay window will (IslandFit.Place on the screen's area).
static (Grid Host, IslandPill Pill, double WidthDip, double Cap) BuildIsland(IslandModel model, (string Name, int Width, int Height, double Scale) screen)
{
    var widthDip = screen.Width / screen.Scale;
    var cap = IslandFit.MaxWidth(widthDip);
    var host = new Grid { Width = widthDip, Height = IslandFit.Top + 300, Background = SpacedTextHex("#1C1F24") };
    Art.Apply(host.Resources);
    var pill = new IslandPill { Cap = cap, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    var area = new ScreenRect(0, 0, screen.Width, screen.Height);
    pill.ExtentChanged += extent =>
    {
        var (left, top) = IslandFit.Place(area, screen.Scale, extent.Width);
        pill.Margin = new Thickness(left, top, 0, 0);
    };
    host.Children.Add(pill);
    pill.ApplyLanguage();
    pill.Show(model, animate: false);
    IslandLayOut(host);
    return (host, pill, widthDip, cap);
}

static Brush SpacedTextHex(string color) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

static void IslandLayOut(Grid host)
{
    host.Measure(new Size(host.Width, host.Height));
    host.Arrange(new Rect(0, 0, host.Width, host.Height));
    host.UpdateLayout();
    host.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
}

static byte[] IslandBytes(Grid host, double scale)
{
    IslandLayOut(host);
    var bmp = new RenderTargetBitmap((int)Math.Round(host.Width * scale), (int)Math.Round(host.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
    bmp.Render(host);
    var encoder = new PngBitmapEncoder();
    encoder.Frames.Add(BitmapFrame.Create(bmp));
    using var stream = new MemoryStream();
    encoder.Save(stream);
    return stream.ToArray();
}

static IEnumerable<DependencyObject> IslandVisuals(DependencyObject node)
{
    for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
    {
        var child = VisualTreeHelper.GetChild(node, i);
        yield return child;
        foreach (var inner in IslandVisuals(child)) yield return inner;
    }
}

// The width a text needs on one line, in the font the block uses (digits as the block aligns them); a part that holds
// another element (the right to left REF line) adds that element's width.
static double IslandNeeds(TextBlock block)
{
    var clone = new TextBlock
    {
        FontFamily = block.FontFamily, FontSize = block.FontSize, FontWeight = block.FontWeight, FontStyle = block.FontStyle,
        FontStretch = block.FontStretch, FlowDirection = block.FlowDirection, TextWrapping = TextWrapping.NoWrap,
    };
    System.Windows.Documents.Typography.SetNumeralAlignment(clone, System.Windows.Documents.Typography.GetNumeralAlignment(block));
    var extra = 0.0;
    foreach (var inline in block.Inlines)
    {
        if (inline is System.Windows.Documents.Run run) clone.Inlines.Add(new System.Windows.Documents.Run(run.Text));
        else if (inline is System.Windows.Documents.InlineUIContainer { Child: FrameworkElement child })
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            extra += child.DesiredSize.Width;
        }
    }
    clone.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    return clone.DesiredSize.Width + extra;
}

// The first thing wrong with one drawn island, or null; trimmed says whether the title ends in an ellipsis.
static string? IslandProblem(IslandModel model, Grid host, IslandPill pill, double widthDip, double cap, out bool trimmed)
{
    trimmed = false;
    var body = pill.Body;
    var box = body.TransformToAncestor(host).TransformBounds(new Rect(0, 0, body.ActualWidth, body.ActualHeight));
    if (box.Width <= 0 || box.Height <= 0) return "the body has no size " + box;
    if (box.Left < -0.01 || box.Right > widthDip + 0.01) return "the body " + box + " leaves the screen (" + widthDip + " DIP wide)";
    if (Math.Abs(box.Top - IslandFit.Top) > 0.5) return "the body's top is " + box.Top + ", not " + IslandFit.Top;
    if (Math.Abs((box.Left + box.Right) / 2 - widthDip / 2) > 0.5) return "the body " + box + " is not centred on " + widthDip / 2;
    if (box.Width > cap + 0.5) return "the body is " + box.Width + " wide, over the cap " + cap;
    if (box.Height > 300) return "the body is " + box.Height + " high, over 300";

    foreach (var block in IslandVisuals(body).OfType<TextBlock>())
    {
        var at = block.TransformToAncestor(host).TransformBounds(new Rect(0, 0, block.ActualWidth, block.ActualHeight));
        if (at.Left < box.Left - 0.5 || at.Right > box.Right + 0.5 || at.Top < box.Top - 0.5 || at.Bottom > box.Bottom + 0.5)
            return "the text '" + block.Text + "' at " + at + " leaves the body " + box;
        if (ReferenceEquals(block, pill.TitleBlock) || ReferenceEquals(block, pill.CodeLineBlock) || block.TextWrapping != TextWrapping.NoWrap) continue;
        var needs = IslandNeeds(block);
        if (needs > block.ActualWidth + 0.5) return "the text '" + block.Text + "' needs " + needs + " but has " + block.ActualWidth;
    }

    // Before the clock starts the start card shows no time (a "0:00" reads as a broken clock).
    if (model.Time is null && IslandVisuals(body).OfType<TextBlock>().Any(b => System.Text.RegularExpressions.Regex.IsMatch(b.Text, @"^\d+:\d\d(:\d\d)?$")))
        return "the island draws a time that the model does not have";

    // The island shows no ping in any state (the game logs its pings once, at launch).
    if (IslandVisuals(body).OfType<TextBlock>().Any(b => b.Text.EndsWith(" ms", StringComparison.Ordinal)))
        return "the island draws a ping";

    // Data reads left to right in every language and is its own text (a time, the seed label).
    var data = model.Kind switch
    {
        IslandKind.Compact => new[] { model.Time, model.CodeText },
        IslandKind.Start => new[] { model.Time, model.SeedLabel },
        IslandKind.Lobby or IslandKind.RefEntry => new[] { model.Time },
        _ => Array.Empty<string?>(),
    };
    foreach (var value in data.OfType<string>())
    {
        var own = IslandVisuals(body).OfType<TextBlock>().FirstOrDefault(b => b.Text == value);
        if (own is null) return "'" + value + "' is not drawn as a text of its own (it shares a run with language text)";
        if (own.FlowDirection != FlowDirection.LeftToRight) return "'" + value + "' is not left to right";
    }

    if (pill.TitleBlock is { } title)
    {
        trimmed = IslandNeeds(title) > title.ActualWidth + 0.5;
        // An ellipsis cuts at a character, so the body may end up to one glyph (the title's font size) short of the cap.
        if (trimmed && box.Width < cap - title.FontSize) return "the title '" + title.Text + "' is trimmed while the body (" + box.Width + ") is under the cap " + cap;
        if (trimmed && title.TextTrimming != TextTrimming.CharacterEllipsis) return "the title '" + title.Text + "' is cut without an ellipsis";
        if (title.ActualWidth < 30) return "the title '" + title.Text + "' has only " + title.ActualWidth + " DIP";
    }

    // The one-line code of the folded Compact and the Saved card may end in an ellipsis once the title is down to its least, the
    // body then at the cap; a code is cut nowhere else (any other code text falls under "needs ... but has" above).
    if (pill.CodeLineBlock is { } line)
    {
        var cut = IslandNeeds(line) > line.ActualWidth + 0.5;
        if (cut && model.Kind is not (IslandKind.Compact or IslandKind.Saved)) return "the code '" + line.Text + "' is trimmed in a " + model.Kind + " card";
        if (cut && line.TextTrimming != TextTrimming.CharacterEllipsis) return "the code '" + line.Text + "' is cut without an ellipsis";
        if (cut && box.Width < cap - line.FontSize) return "the code '" + line.Text + "' is trimmed while the body (" + box.Width + ") is under the cap " + cap;
        if (cut && pill.TitleBlock is { } first && IslandNeeds(first) <= first.ActualWidth + 0.5 && first.ActualWidth > 60)
            return "the code '" + line.Text + "' is trimmed while the title '" + first.Text + "' keeps " + first.ActualWidth + " DIP";
        trimmed |= cut;
    }

    // A field cut from the start (a long typed draft) is at the cap's room, not at its content's width, like a trimmed title.
    trimmed |= pill.FieldTrimmed;
    // Sized to content: the same island with no cap is the width it needs; under the cap the body is exactly that.
    var wide = new IslandPill { Cap = double.PositiveInfinity };
    wide.ApplyLanguage();
    wide.Show(model, animate: false);
    wide.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    var expected = Math.Min(wide.DesiredSize.Width, cap);
    if (trimmed ? box.Width > cap + 0.5 : Math.Abs(box.Width - expected) > 0.5) return "the body is " + box.Width + " wide, its content needs " + wide.DesiredSize.Width + " (cap " + cap + ")";
    return null;
}

// Every scene in all ten languages on the three screens: the PNGs (1440p150, long-title also at 720p100), ISLAND-CHECK, the
// settings card and the switch gates. Returns the number of BAD lines.
static int IslandAll(string outDir, string localesFolder)
{
    var bad = 0;
    var longTrimmed = 0;
    var compactHeights = new Dictionary<string, double>();
    Art.LocalesFolder = localesFolder;
    foreach (var language in Locales.All)
    {
        UiLanguage.Use(language);
        foreach (var (name, build) in IslandScenes())
        {
            var model = IslandModelOf(name, build());
            foreach (var screen in IslandScreens())
            {
                var (host, pill, widthDip, cap) = BuildIsland(model, screen);
                // A folded card is the Compact pill: the same height, in every language on every screen.
                var heightKey = language + screen.Name;
                if (name == "compact") compactHeights[heightKey] = pill.Body.ActualHeight;
                else if (name.StartsWith("folded-", StringComparison.Ordinal) && compactHeights.TryGetValue(heightKey, out var compactHeight) && Math.Abs(pill.Body.ActualHeight - compactHeight) > 0.5)
                {
                    bad++;
                    Console.WriteLine("ISLAND-CHECK BAD " + name + " " + language[..2] + " " + screen.Name + " the folded pill is " + pill.Body.ActualHeight + " high, the Compact " + compactHeight);
                }
                var picture = screen.Name == "1440p150" || (name.StartsWith("long-title", StringComparison.Ordinal) && screen.Name == "720p100");
                if (picture)
                {
                    var file = IslandPng(name, screen.Name, language);
                    File.WriteAllBytes(Path.Combine(outDir, file), IslandBytes(host, screen.Scale));
                    Console.WriteLine(file);
                }
                var problem = IslandProblem(model, host, pill, widthDip, cap, out var trimmed);
                if (name == "long-title-start" && screen.Name == "720p100" && trimmed) longTrimmed++;
                if (problem is not null) bad++;
                Console.WriteLine("ISLAND-CHECK " + (problem is null ? "ok" : "BAD") + " " + name + " " + language[..2] + " " + screen.Name + (problem is null ? "" : " " + problem));
            }
        }
    }
    // The trim path is the one Review Focus 3 is about: at least one language must really reach it at 720p100.
    if (longTrimmed == 0)
    {
        bad++;
        Console.WriteLine("ISLAND-CHECK BAD long-title-start all 720p100 no language trims the title, so the trim is never drawn");
    }
    else Console.WriteLine("ISLAND-CHECK ok long-title-start-trims " + longTrimmed + "-of-10 720p100");

    var morph = IslandMorphProblems();
    foreach (var (name, problem, skipped) in morph)
    {
        if (skipped)
        {
            Console.WriteLine("ISLAND-MORPH skip " + name + " (animations off)");
            continue;
        }
        if (problem is not null) bad++;
        Console.WriteLine("ISLAND-CHECK " + (problem is null ? "ok" : "BAD") + " " + name + (problem is null ? "" : " " + problem));
    }
    IslandSettingChecks(outDir, localesFolder);
    bad += IslandFeedChecks(localesFolder);
    bad += QuickChecks(localesFolder);
    bad += CaretChecks(localesFolder);
    SwitchGatesIsland(outDir, localesFolder);
    return bad;
}

// Lets the dispatcher run (the animation clock ticks on it) for about <ms> milliseconds.
static void IslandPump(Grid host, int ms)
{
    var clock = System.Diagnostics.Stopwatch.StartNew();
    while (clock.ElapsedMilliseconds < ms)
    {
        host.Dispatcher.Invoke(DispatcherPriority.Render, () => { });
        Thread.Sleep(8);
    }
}

// The morph, driven for real on the WPF clock but never by wall time: every state is read right after the call that makes it
// (a running morph is body.Width set, an ended one NaN), and the only wait is for the morph to end, with a long limit. With the
// system's animations off there is no morph to drive: the checks are skipped, not failed.
static (string Name, string? Problem, bool Skipped)[] IslandMorphProblems()
{
    const string same = "morph-same-kind-update-keeps-running", cap = "cap-change-after-morph-follows", cover = "retarget-extent-covers-body";
    if (!Motion.Animates) return new[] { (same, (string?)null, true), (cap, null, true), (cover, null, true) };
    UiLanguage.Use(Locales.Turkish);
    var screen = IslandScreens()[0];
    var scenes = IslandScenes().ToDictionary(s => s.Name, s => s.Input);
    var found = IslandModelOf("found", scenes["found"]());
    var compact = IslandModelOf("compact", scenes["compact"]());

    string? Same(out (Grid Host, IslandPill Pill, List<Size> Extents) shown)
    {
        var (host, pill, _, _) = BuildIsland(compact, screen);
        var extents = new List<Size>();
        pill.ExtentChanged += extents.Add;
        shown = (host, pill, extents);
        pill.Show(found, animate: true);
        if (double.IsNaN(pill.Body.Width)) return "no morph started on a kind change";
        // Right away, before the clock has moved: the update must not end the morph.
        var updated = found with { Chip = WindowText.Candidates(2) };
        pill.Show(updated, animate: true);
        if (double.IsNaN(pill.Body.Width)) return "a same-kind update ended the running morph";
        if (!Equals(pill.Model, updated) || pill.TitleBlock is null) return "the update was not drawn";
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!double.IsNaN(pill.Body.Width) && clock.ElapsedMilliseconds < 10000) IslandPump(host, 30);
        IslandLayOut(host);
        if (!double.IsNaN(pill.Body.Width)) return "the morph never ended";
        var (_, reference, _, _) = BuildIsland(updated, screen);
        var want = reference.Body;
        if (Math.Abs(pill.Body.ActualWidth - want.ActualWidth) > 0.5 || Math.Abs(pill.Body.ActualHeight - want.ActualHeight) > 0.5)
            return "the morph ended at " + pill.Body.ActualWidth + " x " + pill.Body.ActualHeight + ", not the updated content's " + want.ActualWidth + " x " + want.ActualHeight;
        if (extents.Count == 0 || Math.Abs(extents[^1].Width - want.ActualWidth) > 0.5 || Math.Abs(extents[^1].Height - want.ActualHeight) > 0.5)
            return "the last extent " + (extents.Count == 0 ? "(none)" : extents[^1].ToString()) + " is not the end size";
        return null;
    }
    var sameProblem = Same(out var after);
    string? capProblem = null;
    if (sameProblem is null)
    {
        after.Extents.Clear();
        after.Pill.Cap = 300;
        IslandLayOut(after.Host);
        if (after.Extents.Count == 0) capProblem = "a Cap change after a morph raised no ExtentChanged";
        else if (after.Extents[^1].Width > 300.5 || Math.Abs(after.Extents[^1].Width - after.Pill.Body.ActualWidth) > 0.5)
            capProblem = "after the Cap change the extent is " + after.Extents[^1] + " but the body is " + after.Pill.Body.ActualWidth + " wide (cap 300)";
    }
    else capProblem = "not run: " + sameProblem;

    // The body is larger than both the morph's start and the new target (put there by hand, the clock is not needed): a smaller
    // same-kind update must not take the host window below the body that is still drawn.
    string? coverProblem;
    {
        var (_, pill, _, _) = BuildIsland(compact, screen);
        var extents = new List<Size>();
        pill.ExtentChanged += extents.Add;
        pill.Show(found, animate: true);
        pill.Body.BeginAnimation(FrameworkElement.WidthProperty, null);
        pill.Body.BeginAnimation(FrameworkElement.HeightProperty, null);
        pill.Body.Width = 900;
        pill.Body.Height = 400;
        pill.Show(found with { Chip = null, RefLine = null }, animate: true);
        coverProblem = extents.Count == 0 ? "a same-kind update during a morph raised no ExtentChanged"
            : extents[^1].Width < 899.5 || extents[^1].Height < 399.5 ? "the extent " + extents[^1] + " is smaller than the body (900 x 400) still drawn"
            : null;
    }
    return new[] { (same, sameProblem, false), (cap, capProblem, false), (cover, coverProblem, false) };
}
// The Genel page's Yüzen ada card (spec "Setting"): both texts whole in all ten languages, the switch's wiring and its error line.
static void IslandSettingChecks(string outDir, string localesFolder)
{
    static ToggleSwitch Island(ShellView s) => s.Settings.General.IslandSwitch;
    static TextBlock Part(ShellView s, string name) =>
        s.Settings.General.FindName(name) as TextBlock ?? throw new InvalidOperationException("the Genel page has no " + name + ".");
    // What a mouse click does: the button's own click handling toggles it and raises Click.
    static void ClickSwitch(ToggleSwitch toggle) =>
        typeof(System.Windows.Controls.Primitives.ButtonBase).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(toggle, null);
    var checks = new (string Name, Action<ShellView> Check)[]
    {
        ("card-in-ten-languages", s =>
        {
            foreach (var language in Locales.All)
                foreach (var account in new[] { false, true })
                {
                    UiLanguage.Use(language);
                    s.ApplyLanguage();
                    SettingsScene(s, Sample(), null, false, page: SettingsPage.General, island: true);
                    if (account) s.Settings.SetAccount("Kadrxy");
                    LayOut(s);
                    var card = s.Settings.General.IslandCard;
                    var where = language + (account ? " with the account row" : "");
                    if (card.Visibility != Visibility.Visible || s.Settings.General.Visibility != Visibility.Visible || card.ActualWidth <= 0) throw new InvalidOperationException("the island card is not shown in " + where);
                    var label = Part(s, "IslandLabel");
                    var hint = Part(s, "IslandHint");
                    if (label.Text != WindowText.IslandSetting || hint.Text != WindowText.IslandHint)
                        throw new InvalidOperationException("the island card's texts are not IslandSetting and IslandHint in " + where);
                    var inside = card.TransformToAncestor(s).TransformBounds(new Rect(0, 0, card.ActualWidth, card.ActualHeight));
                    // The page ends 20 DIP above the window's bottom (the settings view's margin): the card and the account row are drawn whole.
                    var size = ShellSize(s);
                    var visible = size.Height - 20;
                    if (inside.Bottom > visible + 0.5 || inside.Right > size.Width) throw new InvalidOperationException("the island card " + inside + " leaves the window " + size + " in " + where);
                    if (account && s.Settings.General.FindName("AccountRow") is FrameworkElement row
                        && row.TransformToAncestor(s).TransformBounds(new Rect(0, 0, row.ActualWidth, row.ActualHeight)) is var rowBox && rowBox.Bottom > visible + 0.5)
                        throw new InvalidOperationException("the account row " + rowBox + " leaves the page (ends at " + visible + ") in " + where);
                    foreach (var part in new FrameworkElement[] { label, hint, Island(s) })
                    {
                        var box = part.TransformToAncestor(card).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));
                        if (box.Left < -0.5 || box.Top < -0.5 || box.Right > card.ActualWidth + 0.5 || box.Bottom > card.ActualHeight + 0.5)
                            throw new InvalidOperationException("a part of the island card " + box + " leaves the card in " + where);
                    }
                    // Wrapped text is whole when it needs no more lines than it shows: it needs no more width than the column gives it.
                    foreach (var text in new[] { label, hint })
                        if (IslandNeeds(text) > 0 && text.ActualHeight < text.FontSize)
                            throw new InvalidOperationException("the island card's text '" + text.Text + "' is cut in " + where);
                    var switchBox = Island(s).TransformToAncestor(card).TransformBounds(new Rect(0, 0, Island(s).ActualWidth, Island(s).ActualHeight));
                    var column = label.TransformToAncestor(card).TransformBounds(new Rect(0, 0, label.ActualWidth, label.ActualHeight));
                    if (column.Right > switchBox.Left + 0.5) throw new InvalidOperationException("the island card's text runs under the switch in " + where);
                }
        }),
        ("switch-calls-pick", s =>
        {
            var calls = new List<bool>();
            SettingsScene(s, Sample(), null, false, page: SettingsPage.General, pickIsland: on =>
            {
                calls.Add(on);
                return null;
            });
            LayOut(s);
            if (Island(s).IsChecked == true) throw new InvalidOperationException("the switch starts on.");
            ClickSwitch(Island(s));
            if (!calls.SequenceEqual(new[] { true }) || Island(s).IsChecked != true) throw new InvalidOperationException("a click did not call pickIsland(true) once: " + string.Join(",", calls));
            ClickSwitch(Island(s));
            if (!calls.SequenceEqual(new[] { true, false }) || Island(s).IsChecked != false) throw new InvalidOperationException("a second click did not call pickIsland(false): " + string.Join(",", calls));
        }),
        ("switch-save-error", s =>
        {
            SettingsScene(s, Sample(), null, false, page: SettingsPage.General, pickIsland: _ => "disk dolu");
            LayOut(s);
            ClickSwitch(Island(s));
            var line = Part(s, "IslandError");
            if (line.Visibility != Visibility.Visible || !line.Text.Contains("disk dolu", StringComparison.Ordinal) || Island(s).IsChecked != true)
                throw new InvalidOperationException("the failed save is not shown under the island card (" + line.Visibility + ", '" + line.Text + "').");
            // The app's wiring: a save that works (another field's) calls ClearSaveErrors.
            s.Settings.ClearSaveErrors();
            if (Part(s, "IslandError").Visibility == Visibility.Visible) throw new InvalidOperationException("a later successful save left the island error up.");
        }),
        ("switch-bound-on", s =>
        {
            SettingsScene(s, Sample(), null, false, page: SettingsPage.General, island: true);
            if (Island(s).IsChecked != true) throw new InvalidOperationException("Bind(island: true) left the switch off.");
        }),
    };
    RunChecks("ISLAND-SETTING", checks, localesFolder);
    foreach (var language in new[] { Locales.Turkish, "de-DE", "ar-SA" })
        Render(outDir, "settings-general-island-" + language[..2], s => SettingsScene(s, Sample(), null, false, page: SettingsPage.General, island: true), localesFolder, language);
}

// What the code section hands the island (dynamic island plan, task 3): the read-only snapshot, its change event, the save event and the
// last trial's REF facts. Each check runs on a fresh Turkish shell and prints "ISLAND-FEED ok|BAD <name>"; returns the number of BAD lines.
static int IslandFeedChecks(string localesFolder)
{
    static void Need(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    static IslandModel Model(TrialState state, CodeSnapshot? snap, AnswerTable table, LastTrial? last = null, AnswerEntry? saved = null,
        string? refSeed = null, AnswerEntry? runEntry = null) =>
        IslandView.For(new IslandInput(state, PreviewData.Network, last, Clock.Now, snap, table) { Saved = saved, LastRefSeed = refSeed, LastRunEntry = runEntry })
            ?? throw new InvalidOperationException("the island has no model.");
    var checks = new (string Name, Action<ShellView> Check)[]
    {
        ("feed-snapshot-matches-section", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run);
            Need(s.Live.Snapshot is { Entry: true, Draft: null }, "a fresh notepad has no snapshot of an empty entry: " + s.Live.Snapshot);
            TypeKey(s, Key.D6, "feed-snapshot-matches-section");
            TypeKey(s, Key.D2, "feed-snapshot-matches-section");
            var snap = s.Live.Snapshot ?? throw new InvalidOperationException("no snapshot while a live trial is shown.");
            var want = new CodeSnapshot(run.RunKey, "RES_MT01", null, true, "62_", null, s.Live.Code.Candidates);
            Need(snap == want && ReferenceEquals(snap.Candidates, s.Live.Code.Candidates) && snap.Candidates is not null,
                "the snapshot " + snap + " is not " + want + " with the section's own candidate set.");
        }),
        ("feed-raised-on-change", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run);
            var raised = 0;
            s.Live.SnapshotChanged += () => raised++;
            TypeKey(s, Key.D6, "feed-raised-on-change");
            Need(raised == 1, "the first key raised " + raised + " times.");
            TypeKey(s, Key.D2, "feed-raised-on-change");
            Need(raised == 2, "the second key raised " + (raised - 1) + " times.");
            s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
            s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now.AddSeconds(1));
            Need(raised == 2, "a Render that changes nothing raised " + (raised - 2) + " more times.");
        }),
        ("feed-saved-once", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run);
            var saved = new List<AnswerEntry>();
            s.Live.CodeSaved += saved.Add;
            foreach (var key in new[] { Key.D6, Key.D2, Key.D5, Key.Enter }) TypeKey(s, key, "feed-saved-once");
            Need(saved.Count == 1 && saved[0].IsSeedless && saved[0].Code == "625" && saved[0].Trial == "RES_MT01",
                "CodeSaved raised " + saved.Count + " times (" + string.Join(", ", saved.Select(e => e.Trial + " " + e.Code)) + ").");
            var timers = new IslandTimers();
            timers.NoteSaved(saved[0], Clock.Now);
            var model = Model(run, s.Live.Snapshot, PreviewData.CreateStore().Table, saved: timers.SavedShown(Clock.Now));
            Need(model.Kind == IslandKind.Saved && model.NoSeedChip == WindowText.NoSeed && model.CodeText is not null,
                "the saved card is " + model.Kind + " with chip '" + model.NoSeedChip + "'.");
        }),
        // Review Focus 4: the last trial view's section is not the live run's.
        ("feed-last-view-ignored", s =>
        {
            Lobby(s, PreviewData.Last(null));
            Need(s.Live.Snapshot is null, "the lobby scene has a snapshot.");
            Click(s, WindowText.ShowLastTrial);
            Need(s.Live.Code.Input is not null && s.Live.Snapshot is null, "the last trial view has a snapshot " + s.Live.Snapshot + ".");
        }),
        // Review Focus 4: a new run before the section re-shows must not draw the old run's candidates.
        ("feed-new-run-drops-old", s =>
        {
            var a = Seedless(10);
            var b = a with { RunStart = Clock.Started.AddMinutes(5), StartedAt = Clock.Started.AddMinutes(5) };
            Need(a.RunKey != b.RunKey, "the two runs share a key.");
            ShowTrial(s, a);
            TypeKey(s, Key.D6, "feed-new-run-drops-old");
            var old = s.Live.Snapshot ?? throw new InvalidOperationException("run A has no snapshot.");
            Need(old.RunKey == a.RunKey, "run A's snapshot names " + old.RunKey + ".");
            ShowTrial(s, b);
            Need(s.Live.Snapshot is { } fresh && fresh.RunKey == b.RunKey, "after run B the snapshot names " + s.Live.Snapshot?.RunKey + ".");
            var model = Model(b, old, PreviewData.CreateStore().Table);
            Need(model.Kind == IslandKind.Compact && model.Chip is null && model.Rows is null, "run B with A's snapshot is " + model.Kind + " with chip '" + model.Chip + "'.");
        }),
        ("feed-lobby-chip-follows-ref", s =>
        {
            var last = PreviewData.Last(null);
            var store = PreviewData.CreateStore();
            Lobby(s, last, store);
            Click(s, WindowText.ShowLastTrial);
            Click(s, WindowText.RefPrompt);
            TypeKey(s, Key.D7, "feed-lobby-chip-follows-ref");
            TypeKey(s, Key.Enter, "feed-lobby-chip-follows-ref");
            var facts = s.Live.RunFacts(last.State.RunKey);
            Need(facts.RefSeed == "7007" && facts.Saved is null, "the run's facts are REF '" + facts.RefSeed + "'.");
            var before = Model(TrialState.Inactive, null, store.Table, last, refSeed: facts.RefSeed, runEntry: facts.Saved);
            var held = store.Table.Find("RES_MT01", "7007") is not null;
            Need(before.SavedChip == (held ? WindowText.IslandSavedChip : null), "the chip is '" + before.SavedChip + "' while the table " + (held ? "holds" : "has no") + " a code under 7007.");
            Need(store.Put(IslandEntry("RES_MT01", "7007", "625")) is null, "the preview store refused a code.");
            var after = Model(TrialState.Inactive, null, store.Table, last, refSeed: facts.RefSeed, runEntry: facts.Saved);
            Need(after.SavedChip == WindowText.IslandSavedChip, "the chip is '" + after.SavedChip + "' with a code under 7007.");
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
            Console.WriteLine("ISLAND-FEED ok " + name);
        }
        catch (Exception e)
        {
            bad++;
            Console.WriteLine("ISLAND-FEED BAD " + name + " " + e.Message);
        }
    }
    return bad;
}

// Quick entry (dynamic island plan, task 4), proven only through the fake hotkey seam: the app never registers a real key here.
// Each check runs on a fresh Turkish shell and prints "QUICK-CHECK ok|BAD <name>"; returns the number of BAD lines.
static int QuickChecks(string localesFolder)
{
    static void Need(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    var t0 = Clock.Now;
    uint F(Key key) => (uint)KeyInterop.VirtualKeyFromKey(key);
    static int Id(uint vk) => IslandKeys.IdOf(vk);
    static string Held(FakeHotkeys fake) => string.Join(",", fake.Held.Keys.OrderBy(k => k).Select(k => k.ToString("X")));
    static bool NoModeKeys(FakeHotkeys fake) => fake.Held.Keys.All(k => k < 0x100);
    static void WantHeld(FakeHotkeys fake, IEnumerable<int> ids, string where)
    {
        var want = string.Join(",", ids.OrderBy(k => k).Select(k => k.ToString("X")));
        Need(Held(fake) == want, where + ": held [" + Held(fake) + "], expected [" + want + "].");
    }
    static IEnumerable<int> ModeIds(QuickKind kind, string trial) =>
        new[] { IslandKeys.OpenId }.Concat(IslandKeys.ModeKeys(kind, trial).Select(Id));
    AnswerStore Murder() => new(IslandMurder(), _ => null);
    TrialState Free() => Seedless(10) with { TrialId = "NEW_MT01" };
    // A model of the island for the shell's facts and the quick mode (what the host draws).
    IslandModel ModelOf(ShellView s, AnswerStore store, QuickEntry q, TrialState state, LastTrial? last = null) =>
        IslandModels.Build(s.Live, store, new IslandTimers(), q, state, PreviewData.Network, last, t0, false)
            ?? throw new InvalidOperationException("the island has no model.");
    (QuickEntry Quick, FakeHotkeys Fake) Start(ShellView s, TrialState run, AnswerStore? store = null, params uint[] taken)
    {
        ShowTrial(s, run, store ?? Murder());
        var fake = new FakeHotkeys();
        foreach (var key in taken) fake.Taken.Add(key);
        var q = new QuickEntry(fake, s.Live);
        q.Update(true, run, null, t0);
        return (q, fake);
    }
    (IslandPresence Presence, FakeHotkeys Fake) PresenceOf(ShellView s)
    {
        var fake = new FakeHotkeys();
        return (new IslandPresence(fake, new QuickEntry(fake, s.Live), false), fake);
    }
    (QuickEntry Quick, FakeHotkeys Fake, LastTrial Last) StartRef(ShellView s)
    {
        var last = PreviewData.Last(null);
        Lobby(s, last);
        var fake = new FakeHotkeys();
        var q = new QuickEntry(fake, s.Live);
        q.Update(true, TrialState.Inactive, last, t0);
        return (q, fake, last);
    }

    // The island redraws of one trial end, wired as the host wires them (gated) or straight to the draw (the old wiring).
    List<IslandModel?> TrialEndDraws(ShellView s, bool gated)
    {
        var store = Murder();
        var run = Seedless(10);
        ShowTrial(s, run, store);
        var last = new LastTrial(run with { EndedAt = Clock.Now }, PreviewData.Network);
        (TrialState State, LastTrial? Last) facts = (run, null);
        var models = new List<IslandModel?>();
        var posted = new List<Action>();
        var timers = new IslandTimers();
        void Draw() => models.Add(IslandModels.Build(s.Live, store, timers, null, facts.State, PreviewData.Network, facts.Last, t0, false));
        var gate = new RedrawGate(posted.Add, Draw);
        if (gated) s.Live.SnapshotChanged += gate.Request;
        else s.Live.SnapshotChanged += Draw;
        void Flush()
        {
            while (posted.Count > 0)
            {
                var next = posted[0];
                posted.RemoveAt(0);
                next();
            }
        }
        // Two keys narrow the notepad to two candidates; the island shows them.
        s.Live.HandleQuickKey(Key.D6);
        s.Live.HandleQuickKey(Key.D2);
        gate.Draw();
        Flush();
        Need(models[^1] is { Kind: IslandKind.Candidates }, "before the end the island is " + models[^1]?.Kind + ", not Candidates.");
        models.Clear();
        // The trial ends: the window renders the lobby (raising the snapshot change), then the tick brings the new state.
        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive), null, null, Clock.Now, last);
        facts = (TrialState.Inactive, last);
        gate.Draw();
        Flush();
        return models;
    }

    // The owner's live run (2026-12-19, OPP.log): CHJ_MT02 with no seed, from the trial map to the end screen, fed as the app's tick
    // feeds it: each line through the parser into the last trial, the trial state, the network and the scene (TrialMonitor's order),
    // then the window's Render, quick entry's Update and the island's model. <type> runs once right after StageStarted; what the
    // island and the snapshot show after each phase line is returned by phase. <after> (if any) runs after each phase is recorded,
    // and after the closing lobby LoadMap as "Lobby", with quick entry, the time and the island's model of that moment.
    Dictionary<string, (IslandModel? Model, CodeSnapshot? Snap)> OwnerRun(ShellView s, AnswerStore store, Action<QuickEntry, DateTime> type,
        Action<string, QuickEntry, DateTime, Func<IslandModel?>>? after = null)
    {
        string[] lines =
        {
            "[2026.12.19-15.36.46:038][927]LogLoad: LoadMap: 10.0.0.1:7779/Game/Maps/Global/OPP_Persistent?Source=Lobby",
            "[2026.12.19-15.36.47:331][963]RB:  Variator Active: EasyMode",
            "[2026.12.19-15.36.47:331][963]RB:  GamePhase changed to WaitingForPlayers from None.",
            "[2026.12.19-15.36.47:334][963]RB:  GameStageInfo changed. Program ID: programCoreCH, Trial ID: CHJ_MT02, Program difficulty: Easy, Stage: CourthouseJudicial, Mission: CHJ_MT02, Seed: 0, EffectiveNumberOfPlayers: 1",
            "[2026.12.19-15.36.47:741][976]RB:  Variator Active: LargeGiftsSecondaryObj",
            "[2026.12.19-15.36.58:577][558]RB:  GamePhase changed to WaitingForPlayersSitting from WaitingForPlayers.",
            "[2026.12.19-15.37.08:725][771]RB:  GamePhase changed to LoadingStage from WaitingForPlayersSitting.",
            "[2026.12.19-15.37.19:809][ 63]RB:  GamePhase changed to Populating from LoadingStage.",
            "[2026.12.19-15.38.00:665][873]RB:  GamePhase changed to WaitingForClientsPopulate from Populating.",
            "[2026.12.19-15.38.12:748][316]RB:  GamePhase changed to StageReady from WaitingForClientsPopulate.",
            "[2026.12.19-15.38.12:748][316]RB:  StageReady. Trial ID: CHJ_MT02, Stage: CourthouseJudicial, Mission: CHJ_MT02, Seed: 0, ENbPlayer: 1",
            "[2026.12.19-15.38.20:083][187]RB:  GamePhase changed to StageStarted from StageReady.",
            "[2026.12.19-15.40.03:709][ 73]RB:  GamePhase changed to StageEnding from StageStarted.",
            "[2026.12.19-15.40.12:518][119]RB:  GamePhase changed to StageSuccess from StageEnding.",
            // The owner's lobby line, its session and token parameters left out.
            "[2026.12.19-15.41.01:152][207]LogLoad: LoadMap: 10.0.0.1:7781/Game/Maps/Lobby/Lobby_Persistent?Source=Experiment?ProgramId=programCoreCH?Stage=CourthouseJudicial?Trial=CHJ_MT02",
        };
        var state = TrialState.Inactive;
        var network = NetworkInfo.Unknown;
        var scene = GameScene.Starting;
        LastTrial? last = null;
        var now = DateTime.MinValue;
        var q = new QuickEntry(new FakeHotkeys(), s.Live);
        var timers = new IslandTimers();
        var seen = new Dictionary<string, (IslandModel?, CodeSnapshot?)>();
        foreach (var line in lines)
        {
            var e = LogParser.Parse(line) ?? throw new InvalidOperationException("the parser took nothing from: " + line);
            last = LastTrialRules.Capture(last, state, e, network);
            state = state.Apply(e);
            network = network.Apply(e);
            scene = scene.Apply(e);
            now = e.Time ?? now;
            s.Live.Render(LiveScreen.For(true, true, scene, state), state, network, now, last);
            q.Update(true, state, last, now);
            if (e is MapLoadEvent { Kind: MapKind.Lobby }) after?.Invoke("Lobby", q, now, () => IslandModels.Build(s.Live, store, timers, q, state, network, last, now, false));
            if (e is not PhaseChangedEvent { Phase: var phase }) continue;
            if (phase == "StageStarted") type(q, now);
            seen[phase] = (IslandModels.Build(s.Live, store, timers, q, state, network, last, now, false), s.Live.Snapshot);
            after?.Invoke(phase, q, now, () => IslandModels.Build(s.Live, store, timers, q, state, network, last, now, false));
        }
        return seen;
    }

    // The owner's found code: the folded pill (IslandTimers.ExpandFor after it first showed) is the Compact with its line and <chip>.
    const string OwnerCode = "Skull 058 · Spiral 946 · Triangle 812 · Star 295 · Sun 294";
    bool FoldedFound(IslandModel? m, string? chip)
    {
        var line = IslandTiles.Line("CHJ_MT02", OwnerCode);
        return m is { Kind: IslandKind.Compact } && m.Tiles is null && m.CodeText == line.Text
            && (m.Symbols is null ? line.Symbols is null : line.Symbols is not null && m.Symbols.SequenceEqual(line.Symbols)) && m.Chip == chip;
    }
    string Shown(IslandModel? m) => m?.Kind + " '" + m?.CodeText + "' chip '" + m?.Chip + "'";

    // What the owner's run shows from StageStarted (after the typing) to the end screen: the island's found card with `1 aday` right
    // after the typing, folded (with the code's line and the chip) at the end phases; the snapshot's draft and its one candidate,
    // at every phase; and the draft kept for the run.
    void KeptToTheEnd(Dictionary<string, (IslandModel? Model, CodeSnapshot? Snap)> seen, DraftStore drafts)
    {
        const string Typed = "Skull ___ · Spiral ___ · Triangle 812 · Star ___ · Sun ___";
        foreach (var phase in new[] { "StageStarted", "StageEnding", "StageSuccess" })
        {
            var (model, snap) = seen[phase];
            Need(snap is { Entry: true, Draft: Typed, Candidates.Count: 1 },
                phase + ": the snapshot holds draft '" + snap?.Draft + "' with " + snap?.Candidates?.Count + " candidates, not 812's one.");
            if (phase == "StageStarted")
                Need(model is { Kind: IslandKind.Found } && model.Chip == WindowText.Candidates(1) && model.Tiles?.Count == 5,
                    phase + ": the island is " + Shown(model) + ", not the found card with " + WindowText.Candidates(1) + ".");
            else
                Need(FoldedFound(model, WindowText.Candidates(1)), phase + ": the island is " + Shown(model) + ", not the folded found code with " + WindowText.Candidates(1) + ".");
            Need(snap!.RunKey is { } key && drafts.Find(key) == Typed, phase + ": the run's stored draft is '" + drafts.Find(snap.RunKey) + "'.");
        }
    }

    var checks = new (string Name, Action<ShellView> Check)[]
    {
        // Live fix round, item 4: the owner typed the found code's piece and the end screen showed every candidate again.
        ("decoder-draft-kept-to-stage-success-quick", s =>
        {
            var store = new AnswerStore(IslandDecoder(), _ => null);
            var drafts = new DraftStore(DraftTable.Empty, _ => null);
            s.Live.Bind(store, drafts);
            var seen = OwnerRun(s, store, (q, now) =>
            {
                Need(q.Press(IslandKeys.OpenId, now, true), "F1 was not taken in the run.");
                foreach (var key in new[] { Key.D8, Key.D1, Key.D2 }) Need(q.Press(Id(F(key)), now, true), key + " was not taken.");
                Need(q.Press(IslandKeys.OpenId, now, true) && q.View is null, "F1 did not close the mode.");
            });
            KeptToTheEnd(seen, drafts);
        }),
        ("decoder-draft-kept-to-stage-success-window", s =>
        {
            var store = new AnswerStore(IslandDecoder(), _ => null);
            var drafts = new DraftStore(DraftTable.Empty, _ => null);
            s.Live.Bind(store, drafts);
            var seen = OwnerRun(s, store, (_, _) =>
            {
                foreach (var key in new[] { Key.D8, Key.D1, Key.D2 }) TypeKey(s, key, "decoder-draft-kept-to-stage-success-window");
            });
            KeptToTheEnd(seen, drafts);
        }),
        // Fix round, item 4: on the end screen of a seedless run F1 gives the REF (the game shows it there), as the lobby does. The
        // REF digits go to the REF field, never to the typed draft; an accepted REF finds the run's code.
        ("ref-at-end-screen", s =>
        {
            const string Typed = "Skull ___ · Spiral ___ · Triangle 812 · Star ___ · Sun ___";
            var store = new AnswerStore(IslandDecoder(), _ => null);
            var drafts = new DraftStore(DraftTable.Empty, _ => null);
            s.Live.Bind(store, drafts);
            string? runKey = null;
            var lobby = false;
            void DraftStays(string at)
            {
                Need(s.Live.Snapshot is { Entry: true, Draft: Typed, Candidates.Count: 1 } snap && drafts.Find(snap.RunKey) == Typed,
                    at + ": the draft is '" + s.Live.Snapshot?.Draft + "' with " + s.Live.Snapshot?.Candidates?.Count + " candidates, not 812's one.");
            }
            var seen = OwnerRun(s, store, (q, now) =>
            {
                Need(q.Press(IslandKeys.OpenId, now, true) && q.View is { Kind: QuickKind.Code }, "StageStarted: F1 opened " + q.View?.Kind + ", not the code.");
                foreach (var key in new[] { Key.D8, Key.D1, Key.D2 }) Need(q.Press(Id(F(key)), now, true), key + " was not taken.");
                Need(q.Press(IslandKeys.OpenId, now, true) && q.View is null, "F1 did not close the mode.");
            }, (phase, q, now, model) =>
            {
                if (phase == "StageEnding")
                {
                    Need(q.OpenKeyHeld, "StageEnding: F1 is not held.");
                    Need(q.Press(IslandKeys.OpenId, now, true) && q.View is { Kind: QuickKind.Ref } && s.Live.Ref.IsOpen,
                        "StageEnding: F1 opened " + (q.View?.Kind.ToString() ?? "nothing") + " (REF field open: " + s.Live.Ref.IsOpen + "), not the REF.");
                    foreach (var key in new[] { Key.D2, Key.D9, Key.D1 }) Need(q.Press(Id(F(key)), now, true), "StageEnding: REF " + key + " was not taken.");
                    Need(s.Live.Ref.Text == "291" && q.View is { RefText: "291" }, "StageEnding: the REF field holds '" + s.Live.Ref.Text + "'.");
                    DraftStays("StageEnding, REF typed");
                    Need(model() is { Kind: IslandKind.RefEntry, RefText: "291" } m && m.Title == TrialCatalog.TrialName("CHJ_MT02"),
                        "StageEnding: the island is " + model()?.Kind + " with '" + model()?.RefText + "', not the REF entry of CHJ_MT02.");
                    Need(q.Press(Id(IslandKeys.Escape), now, true) && q.View is null && !s.Live.Ref.IsOpen, "StageEnding: Esc did not close the REF.");
                    DraftStays("StageEnding, after Esc");
                    // The REF entry in between neither re-arms nor resets the fold: Esc gives the folded pill back.
                    Need(FoldedFound(model(), WindowText.Candidates(1)), "StageEnding: after Esc the island is " + Shown(model()) + ", not the folded found code.");
                }
                else if (phase == "StageSuccess")
                {
                    runKey = s.Live.Snapshot?.RunKey;
                    Need(q.Press(IslandKeys.OpenId, now, true) && q.View is { Kind: QuickKind.Ref }, "StageSuccess: F1 opened " + q.View?.Kind + ", not the REF.");
                    foreach (var key in new[] { Key.D2, Key.D9, Key.D1 }) q.Press(Id(F(key)), now, true);
                    DraftStays("StageSuccess, REF typed");
                    Need(q.Press(Id(IslandKeys.Enter), now, true) && q.View is null && !s.Live.Ref.IsOpen, "StageSuccess: Enter did not accept the REF and close.");
                    Need(s.Live.RunFacts(runKey).RefSeed == "291291", "StageSuccess: the run's REF seed is " + s.Live.RunFacts(runKey).RefSeed + ".");
                    Need(s.Live.Snapshot is { Entry: false, KnownCode: OwnerCode }, "StageSuccess: the REF did not find 291291's code: " + s.Live.Snapshot?.KnownCode + ".");
                    Need(drafts.Find(runKey) == Typed, "StageSuccess: the accepted REF deleted the run's draft ('" + drafts.Find(runKey) + "').");
                    // The REF's code is the folded one: it stays folded (no chip for a known code).
                    Need(FoldedFound(model(), null), "StageSuccess: after the REF the island is " + Shown(model()) + ", not the folded known code.");
                    // F1 again, 45 s later on the end screen (the lobby loads 3.6 s after it, inside QuickRules.Idle): the REF field
                    // opens once more and is still open when the lobby loads, so only the field's closing can end the mode.
                    Need(q.Press(IslandKeys.OpenId, now.AddSeconds(45), true) && q.View is { Kind: QuickKind.Ref } && s.Live.Ref.IsOpen, "StageSuccess: F1 did not open the REF again.");
                }
                else if (phase == "Lobby")
                {
                    // The window closed the field with the end screen: the mode is over, F1 stays for the last trial's REF.
                    Need(!s.Live.Ref.IsOpen, "Lobby: the window kept the REF field open.");
                    Need(q.View is null, "Lobby: the REF mode is still open (" + q.View?.Kind + ") with its field closed.");
                    Need(q.OpenKeyHeld, "Lobby: F1 is not held for the last trial's REF.");
                    Need(q.Press(IslandKeys.OpenId, now, true) && q.View is { Kind: QuickKind.Ref } && s.Live.Ref.IsOpen && s.Live.Code.RunKey == runKey,
                        "Lobby: F1 again did not open the last trial's REF (mode " + q.View?.Kind + ", field open " + s.Live.Ref.IsOpen + ", run " + s.Live.Code.RunKey + ").");
                    lobby = true;
                }
            });
            Need(lobby, "the lobby line was not fed.");
            // Until F1 each end phase showed the found code, folded, with the draft.
            foreach (var phase in new[] { "StageEnding", "StageSuccess" })
                Need(FoldedFound(seen[phase].Model, WindowText.Candidates(1)) && seen[phase].Snap is { Draft: Typed, Candidates.Count: 1 },
                    phase + ": before F1 the island is " + Shown(seen[phase].Model) + ".");
        }),
        ("open-key-only-when-eligible", s =>
        {
            var cycle = PreviewData.Cycle(Clock.Started);
            bool Holds(TrialState run, bool shown, out FakeHotkeys fake)
            {
                ShowTrial(s, run, PreviewData.CreateStore());
                fake = new FakeHotkeys();
                var q = new QuickEntry(fake, s.Live);
                q.Update(shown, run, null, t0);
                var held = fake.Held.ContainsKey(IslandKeys.OpenId);
                if (held) Need(fake.Calls.Count == 1 && fake.Calls[0] == (IslandKeys.OpenId, 0x4000u, IslandKeys.OpenKey, true), "F1 was registered as " + string.Join(";", fake.Calls) + ".");
                q.ReleaseAll();
                Need(fake.Held.Count == 0, "ReleaseAll left " + Held(fake) + ".");
                return held;
            }
            Need(Holds(Seedless(10), true, out _), "a seedless Murder entry did not hold F1.");
            Need(!Holds(cycle[2], true, out _), "a known Murder code (978978) held F1.");
            Need(!Holds(cycle[6], true, out _), "a Beguile run held F1.");
            Need(!Holds(cycle[8], true, out _), "a Win the Truth run held F1.");
            Need(!Holds(Seedless(10), false, out _), "F1 was held while the island was not shown.");
            Need(!Holds(TrialState.Inactive, true, out _), "F1 was held with no run and no last trial.");
        }),
        ("mode-keys-per-format", s =>
        {
            foreach (var (name, run) in new[] { ("RES_MT01", Seedless(10)), ("CHJ_MT02", Seedless(14)), ("TSR_MT01", Seedless(19)), ("NEW_MT01", Free()) })
            {
                var (q, fake) = Start(s, run);
                Need(q.Press(IslandKeys.OpenId, t0, true), name + ": F1 was not taken.");
                WantHeld(fake, ModeIds(QuickKind.Code, name), name);
                Need(q.Press(IslandKeys.OpenId, t0, true), name + ": the second F1 was not taken.");
                WantHeld(fake, new[] { IslandKeys.OpenId }, name + " closed");
            }
            var (rq, rfake, _) = StartRef(s);
            Need(rq.Press(IslandKeys.OpenId, t0, true), "REF: F1 was not taken.");
            WantHeld(rfake, ModeIds(QuickKind.Ref, "RES_MT01"), "REF");
            rq.Press(IslandKeys.OpenId, t0, true);
            WantHeld(rfake, new[] { IslandKeys.OpenId }, "REF closed");
        }),
        ("keys-reach-section", s =>
        {
            var store = Murder();
            var (q, fake) = Start(s, Seedless(10), store);
            q.Press(IslandKeys.OpenId, t0, true);
            Need(q.Press(Id(F(Key.D6)), t0, true) && q.Press(Id(F(Key.D2)), t0, true), "a mode key was not taken.");
            Need(s.Live.Code.Input?.Draft == "62_", "the section's draft is " + s.Live.Code.Input?.Draft + ".");
            var snap = s.Live.Snapshot ?? throw new InvalidOperationException("no snapshot.");
            Need(snap.Draft == "62_" && ReferenceEquals(snap.Candidates, s.Live.Code.Candidates) && snap.Candidates is { Count: 2 }, "the snapshot " + snap + " is not the section's 62_ with two candidates.");
            var model = ModelOf(s, store, q, Seedless(10));
            Need(model.Kind == IslandKind.Entry && model.Tiles!.Select(x => x.Text).SequenceEqual(new[] { "6", "2", "·" }) && model.Rows!.Count == 2 && model.Chip == WindowText.Candidates(2),
                "the island is " + model.Kind + " with tiles " + string.Join("", model.Tiles?.Select(x => x.Text) ?? Array.Empty<string>()) + " and " + model.Rows?.Count + " rows.");
        }),
        ("enter-saves-and-closes", s =>
        {
            var store = Murder();
            var (q, fake) = Start(s, Seedless(10), store);
            var saved = new List<AnswerEntry>();
            s.Live.CodeSaved += saved.Add;
            q.Press(IslandKeys.OpenId, t0, true);
            foreach (var key in new[] { Key.D6, Key.D2, Key.D5, Key.Enter }) q.Press(Id(F(key)), t0, true);
            Need(saved.Count == 1 && saved[0].IsSeedless && saved[0].Code == "625", "CodeSaved raised " + saved.Count + " times.");
            Need(store.Own.Find(saved[0]) is { Code: "625" }, "the seedless 625 is not in Own.");
            Need(q.View is null && NoModeKeys(fake), "the mode is still open or holds keys: " + Held(fake) + ".");
            q.Update(true, Seedless(10), null, t0);
            Need(fake.Held.Count == 0, "F1 is still held with the code saved: " + Held(fake) + ".");
        }),
        ("enter-incomplete-stays-open", s =>
        {
            var store = Murder();
            var (q, fake) = Start(s, Seedless(10), store);
            var saved = new List<AnswerEntry>();
            var before = store.Own.Count;
            s.Live.CodeSaved += saved.Add;
            q.Press(IslandKeys.OpenId, t0, true);
            q.Press(Id(F(Key.D6)), t0, true);
            q.Press(Id(IslandKeys.Enter), t0, true);
            Need(q.View is not null && saved.Count == 0 && store.Own.Count == before, "the mode closed or something was saved.");
        }),
        ("esc-closes-keeps-draft", s =>
        {
            var (q, fake) = Start(s, Seedless(10));
            q.Press(IslandKeys.OpenId, t0, true);
            q.Press(Id(F(Key.D6)), t0, true);
            q.Press(Id(F(Key.D2)), t0, true);
            q.Press(Id(IslandKeys.Escape), t0, true);
            Need(q.View is null && NoModeKeys(fake) && s.Live.Code.Input?.Draft == "62_", "after Esc the mode is " + (q.View is null ? "closed" : "open") + ", the draft " + s.Live.Code.Input?.Draft + ", held " + Held(fake) + ".");
        }),
        // Review Focus 1.
        ("idle-closes-after-8s", s =>
        {
            var run = Seedless(10);
            var (q, fake) = Start(s, run);
            q.Press(IslandKeys.OpenId, t0, true);
            q.Press(Id(F(Key.D6)), t0.AddSeconds(5), true);
            q.Update(true, run, null, t0.AddSeconds(12.9));
            Need(q.View is not null, "the mode closed 7.9 s after the last key.");
            q.Update(true, run, null, t0.AddSeconds(13));
            Need(q.View is null && NoModeKeys(fake), "the mode is still open 8 s after the last key: held " + Held(fake) + ".");
        }),
        ("leave-game-releases-all", s =>
        {
            var run = Seedless(10);
            var (q, fake) = Start(s, run);
            q.Press(IslandKeys.OpenId, t0, true);
            q.Update(false, run, null, t0);
            Need(fake.Held.Count == 0 && q.View is null && !q.OpenKeyHeld, "keys are still held after the game left the front: " + Held(fake) + ".");
        }),
        ("island-off-releases-all", s =>
        {
            var (q, fake) = Start(s, Seedless(10));
            q.Press(IslandKeys.OpenId, t0, true);
            q.ReleaseAll();
            Need(fake.Held.Count == 0 && q.View is null, "keys are still held after ReleaseAll: " + Held(fake) + ".");
        }),
        ("run-change-closes", s =>
        {
            var a = Seedless(10);
            var b = a with { RunStart = Clock.Started.AddMinutes(5), StartedAt = Clock.Started.AddMinutes(5) };
            var (q, fake) = Start(s, a);
            q.Press(IslandKeys.OpenId, t0, true);
            ShowTrial(s, b, Murder());
            q.Update(true, b, null, t0);
            Need(q.View is null && NoModeKeys(fake), "run B left the mode open: held " + Held(fake) + ".");
            Need(fake.Held.ContainsKey(IslandKeys.OpenId) && fake.Calls.Count(c => c.Id == IslandKeys.OpenId && c.Ok) == 2, "F1 was not held again for run B.");
        }),
        // Review Focus 5.
        ("taken-keys-open-with-rest", s =>
        {
            var store = Murder();
            var (q, fake) = Start(s, Seedless(10), store, 0x36);
            q.Press(IslandKeys.OpenId, t0, true);
            Need(q.View is { KeysTaken: true }, "the view does not say keys are taken.");
            WantHeld(fake, ModeIds(QuickKind.Code, "RES_MT01").Where(i => i != Id(0x36)), "taken 6");
            var model = ModelOf(s, store, q, Seedless(10));
            Need(model.Notice == WindowText.QuickKeysTaken && !model.NoticeIsError, "the notice is '" + model.Notice + "'.");
            Need(q.Press(Id(F(Key.D2)), t0, true) && s.Live.Code.Input?.Draft == "2__", "2 did not reach the section: " + s.Live.Code.Input?.Draft + ".");
        }),
        ("taken-open-key-tried-once", s =>
        {
            var a = Seedless(10);
            var (q, fake) = Start(s, a, null, 0x70);
            q.Update(true, a, null, t0);
            q.Update(true, a, null, t0);
            Need(fake.Calls.Count(c => c.Key == 0x70) == 1 && !q.OpenKeyHeld, "F1 was tried " + fake.Calls.Count(c => c.Key == 0x70) + " times in one context.");
            var b = a with { RunStart = Clock.Started.AddMinutes(5), StartedAt = Clock.Started.AddMinutes(5) };
            ShowTrial(s, b, Murder());
            q.Update(true, b, null, t0);
            q.Update(true, b, null, t0);
            Need(fake.Calls.Count(c => c.Key == 0x70) == 2, "F1 was tried " + fake.Calls.Count(c => c.Key == 0x70) + " times over two contexts, not 2.");
        }),
        // Review Focus 2.
        ("ref-from-lobby", s =>
        {
            var (q, fake, last) = StartRef(s);
            s.Live.Ref.FocusTo = _ => throw new InvalidOperationException("the REF field moved the focus.");
            q.Press(IslandKeys.OpenId, t0, true);
            Need(s.Live.Ref.IsOpen && s.Live.Code.Input is not null, "the last trial view or its field did not open.");
            WantHeld(fake, ModeIds(QuickKind.Ref, "RES_MT01"), "REF keys");
            q.Press(Id(F(Key.D7)), t0, true);
            q.Press(Id(IslandKeys.Enter), t0, true);
            Need(s.Live.RunFacts(last.State.RunKey).RefSeed == "7007" && s.Live.Code.Snapshot?.Seed == "7007", "the seed is '" + s.Live.Code.Snapshot?.Seed + "', not 7007.");
            Need(q.View is null && NoModeKeys(fake), "the mode is still open or holds keys: " + Held(fake) + ".");
        }),
        ("ref-invalid-stays-open", s =>
        {
            var (q, fake, last) = StartRef(s);
            q.Press(IslandKeys.OpenId, t0, true);
            q.Press(Id(F(Key.D0)), t0, true);
            q.Press(Id(IslandKeys.Enter), t0, true);
            Need(s.Live.Ref.IsOpen && s.Live.Ref.ShowsInvalid && q.View is { RefInvalid: true, RefText: "0" }, "the field is not open with the red line.");
            var model = ModelOf(s, Murder(), q, TrialState.Inactive, last);
            Need(model.Kind == IslandKind.RefEntry && model.Notice == WindowText.RefInvalid && model.NoticeIsError, "the island is " + model.Kind + " with notice '" + model.Notice + "'.");
            q.Press(Id(IslandKeys.Escape), t0, true);
            Need(q.View is null && !s.Live.Ref.IsOpen && s.Live.Code.Input is not null && NoModeKeys(fake), "Esc left the mode or the field open, or closed the last trial view.");
        }),
        ("quick-never-focuses", s =>
        {
            var run = Free();
            var (q, fake) = Start(s, run);
            s.Live.Code.FocusTo = _ => throw new InvalidOperationException("the code section moved the focus.");
            s.Live.Ref.FocusTo = _ => throw new InvalidOperationException("the REF field moved the focus.");
            var saved = new List<AnswerEntry>();
            s.Live.CodeSaved += saved.Add;
            q.Press(IslandKeys.OpenId, t0, true);
            foreach (var key in new[] { Key.A, Key.B, Key.Space, Key.D1, Key.Back }) Need(q.Press(Id(F(key)), t0, true), key + " was not taken.");
            Need(s.Live.Code.Input?.Draft == "AB ", "the box holds '" + s.Live.Code.Input?.Draft + "', not 'AB '.");
            q.Press(Id(IslandKeys.Enter), t0, true);
            Need(saved.Count == 1 && saved[0].Code == FreeTextCode.Normalize("AB "), "Enter saved " + string.Join(",", saved.Select(e => e.Code)) + ".");
        }),
        ("quick-takes-no-modifiers", s =>
        {
            var (q, fake) = Start(s, Seedless(10));
            q.Press(IslandKeys.OpenId, t0, true);
            q.Press(IslandKeys.OpenId, t0, true);
            var (rq, rfake, _) = StartRef(s);
            rq.Press(IslandKeys.OpenId, t0, true);
            foreach (var call in fake.Calls.Concat(rfake.Calls))
                Need(call.Modifiers == 0x4000, "key " + call.Key.ToString("X") + " was registered with modifiers " + call.Modifiers.ToString("X") + ".");
            Need(fake.Calls.Count > 3 && rfake.Calls.Count > 3, "no mode keys were registered.");
        }),
        // Final fix wave: a REF field can be opened by F1 again and again, with the last trial view already open (Task 4 review I1).
        ("ref-reopens-after-esc", s =>
        {
            var (q, fake, _) = StartRef(s);
            q.Press(IslandKeys.OpenId, t0, true);
            q.Press(Id(IslandKeys.Escape), t0, true);
            Need(q.View is null && !s.Live.Ref.IsOpen, "Esc left the mode or the field open.");
            Need(q.Press(IslandKeys.OpenId, t0, true) && s.Live.Ref.IsOpen && q.View is not null, "the second F1 did not reopen the REF field.");
            WantHeld(fake, ModeIds(QuickKind.Ref, "RES_MT01"), "second F1");
        }),
        ("ref-reopens-after-accept", s =>
        {
            var (q, fake, last) = StartRef(s);
            q.Press(IslandKeys.OpenId, t0, true);
            q.Press(Id(F(Key.D7)), t0, true);
            q.Press(Id(IslandKeys.Enter), t0, true);
            Need(s.Live.RunFacts(last.State.RunKey).RefSeed == "7007" && q.View is null, "the first REF was not accepted.");
            Need(q.Press(IslandKeys.OpenId, t0, true) && s.Live.Ref.IsOpen, "F1 did not reopen the REF field after an accepted REF.");
            q.Press(Id(F(Key.D8)), t0, true);
            q.Press(Id(IslandKeys.Enter), t0, true);
            Need(s.Live.RunFacts(last.State.RunKey).RefSeed == "8008", "the second REF gave " + s.Live.RunFacts(last.State.RunKey).RefSeed + ".");
        }),
        ("ref-with-view-open", s =>
        {
            var (q, fake, _) = StartRef(s);
            Click(s, WindowText.ShowLastTrial);
            Need(s.Live.Code.Input is not null, "the last trial view did not open.");
            Need(q.Press(IslandKeys.OpenId, t0, true) && s.Live.Ref.IsOpen && q.View is not null, "F1 did nothing with the last trial view open.");
            WantHeld(fake, ModeIds(QuickKind.Ref, "RES_MT01"), "view open");
        }),
        // Final review I1, driven through the host's own rules (IslandPresence, no window): the log says the game is closed and an
        // Unreal window is in front: no key (Ctrl+Shift+H included) is held, nothing is shown.
        ("closed-scene-holds-nothing", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            foreach (var (scene, want) in new[] { (GameScene.Closed, false), (GameScene.Lobby, true) })
            {
                var (presence, fake) = PresenceOf(s);
                var (front, present, shown) = presence.Update(OverlayVisibility.GameWindowClass, scene, run, null, t0);
                Need((front, present, shown) == (want, want, want), scene + ": the presence says " + (front, present, shown) + ".");
                Need(fake.Held.ContainsKey(IslandKeys.HideId) == want && fake.Held.ContainsKey(IslandKeys.OpenId) == want && fake.Held.Count == (want ? 2 : 0), scene + ": held [" + Held(fake) + "].");
                presence.ReleaseAll();
            }
        }),
        // Until the log is found and read to its end the game counts as closed.
        ("log-not-read-is-closed", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            foreach (var (found, caughtUp, want) in new[] { (false, true, false), (true, false, false), (true, true, true) })
            {
                var (presence, fake) = PresenceOf(s);
                presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby.ForIsland(found, caughtUp), run, null, t0);
                Need(fake.Held.ContainsKey(IslandKeys.HideId) == want, "found " + found + ", caught up " + caughtUp + ": held [" + Held(fake) + "].");
                presence.ReleaseAll();
            }
        }),
        // Final re-review m2: every key, the hide key too, is dropped in the gap after the game lost the front.
        ("hotkey-gap-drops-hide-key-too", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            var (presence, fake) = PresenceOf(s);
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            Need(presence.Press(IslandKeys.HideId, t0, "Notepad", GameScene.Lobby) == PressResult.Dropped && !presence.UserHidden && fake.Held.Count == 0,
                "Ctrl+Shift+H in the gap was " + presence.UserHidden + ", held [" + Held(fake) + "].");
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            Need(presence.Press(IslandKeys.HideId, t0, OverlayVisibility.GameWindowClass, GameScene.Lobby) == PressResult.Handled && presence.UserHidden, "Ctrl+Shift+H with the game in front did not hide.");
            Need(presence.Press(IslandKeys.HideId, t0, OverlayVisibility.GameWindowClass, GameScene.Closed) == PressResult.Dropped && presence.UserHidden, "a hide key with the scene closed was taken.");
        }),
        ("decoder-with-pick-has-no-quick-entry", s =>
        {
            foreach (var (run, want) in new[] { (Seedless(14), true), (Seedless(13), false), (Seedless(16), false) })
            {
                ShowTrial(s, run, Murder());
                var fake = new FakeHotkeys();
                var q = new QuickEntry(fake, s.Live);
                q.Update(true, run, null, t0);
                Need(fake.Held.ContainsKey(IslandKeys.OpenId) == want, run.TrialId + ": F1 held " + !want + ", expected " + want + ".");
            }
        }),
        // Task 4 review m1: a press that arrives after the game left the front is dropped, not typed into the draft.
        ("hotkey-after-game-left-is-dropped", s =>
        {
            var (q, fake) = Start(s, Seedless(10));
            q.Press(IslandKeys.OpenId, t0, true);
            q.Press(Id(F(Key.D6)), t0, true);
            Need(!q.Press(Id(F(Key.D2)), t0, gameInFront: false), "a key after the game left the front was taken.");
            Need(s.Live.Code.Input?.Draft == "6__" && fake.Held.Count == 0 && q.View is null, "the draft is " + s.Live.Code.Input?.Draft + ", held [" + Held(fake) + "].");
        }),
        // Task 4 review m2: a Code mode closes an open REF field of the window first, so the keys reach the code.
        ("code-mode-closes-open-ref-field", s =>
        {
            var (q, fake) = Start(s, Seedless(10));
            Click(s, WindowText.RefPrompt);
            Need(s.Live.Ref.IsOpen, "the REF field did not open.");
            q.Press(IslandKeys.OpenId, t0, true);
            Need(!s.Live.Ref.IsOpen, "opening Code mode left the REF field open.");
            q.Press(Id(F(Key.D6)), t0, true);
            Need(s.Live.Code.Input?.Draft == "6__", "the key did not reach the code: " + s.Live.Code.Input?.Draft + ".");
        }),
        // Live fix 4: the found code is lost at the run end. A complete Decoder code typed through quick entry stays in the run's
        // draft and keeps narrowing the candidates through the end phases, until the run is left.
        ("draft-survives-the-run-end", s =>
        {
            // The owner's run of 2026-12-19 (OPP.log, CHJ_MT02, seedless, one player), line by line through the parser and the state.
            string[] lines =
            {
                "[2026.12.19-15.36.47:331][963]RB:  Variator Active: EasyMode",
                "[2026.12.19-15.36.47:334][963]RB:  GameStageInfo changed. Program ID: programCoreCH, Trial ID: CHJ_MT02, Program difficulty: Easy, Stage: CourthouseJudicial, Mission: CHJ_MT02, Seed: 0, EffectiveNumberOfPlayers: 1",
                "[2026.12.19-15.36.47:741][976]RB:  Variator Active: LargeGiftsSecondaryObj",
                "[2026.12.19-15.38.00:665][873]RB:  GamePhase changed to WaitingForClientsPopulate from Populating.",
                "[2026.12.19-15.38.12:748][316]RB:  GamePhase changed to StageReady from WaitingForClientsPopulate.",
                "[2026.12.19-15.38.12:748][316]RB:  StageReady. Trial ID: CHJ_MT02, Stage: CourthouseJudicial, Mission: CHJ_MT02, Seed: 0, ENbPlayer: 1",
                "[2026.12.19-15.38.20:083][187]RB:  GamePhase changed to StageStarted from StageReady.",
            };
            string[] end =
            {
                "[2026.12.19-15.40.03:709][ 73]RB:  GamePhase changed to StageEnding from StageStarted.",
                "[2026.12.19-15.40.12:518][119]RB:  GamePhase changed to StageSuccess from StageEnding.",
                "[2026.12.19-15.40.38:086][696]RB:  GamePhase changed to ReturnToLobby from StageSuccess.",
            };
            var state = TrialState.Inactive.Apply(new MapLoadEvent(null, MapKind.Trial));
            var store = PreviewData.CreateStore();
            DateTime At(string line) => LogParser.Parse(line)!.Time!.Value;
            void Tick(DateTime now)
            {
                s.Live.Render(LiveScreen.For(true, true, GameScene.TrialLoading, state), state, PreviewData.Network, now);
            }
            foreach (var line in lines)
            {
                state = state.Apply(LogParser.Parse(line)!);
                if (state.Active) { s.Live.Bind(store); Tick(At(line)); }
            }
            Need(state.Active && state.RunKey is not null, "the run did not start: " + state);
            var fake = new FakeHotkeys();
            var q = new QuickEntry(fake, s.Live);
            var play = At(lines[^1]).AddSeconds(5);
            Tick(play);
            q.Update(true, state, null, play);
            q.Press(IslandKeys.OpenId, play, true);
            foreach (var digit in "058946812295294") q.Press(Id(F(Key.D0 + (digit - '0'))), play, true);
            var before = s.Live.Snapshot ?? throw new InvalidOperationException("no snapshot while typing.");
            Need(before.Draft is not null && before.Candidates is { Count: < 50 }, "typing narrowed nothing: '" + before.Draft + "', " + before.Candidates?.Count + ".");
            // The window leaves the trial view and comes back (a scene between: the log blinked, a map line), same run.
            s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive), null, null, play.AddSeconds(1));
            Tick(play.AddSeconds(2));
            var back = s.Live.Snapshot;
            Need(back is not null && back.Draft == before.Draft && back.Candidates?.Count == before.Candidates?.Count,
                "after leaving and re-showing the run the draft is '" + back?.Draft + "' with " + back?.Candidates?.Count + " candidates, was '" + before.Draft + "' with " + before.Candidates?.Count + ".");
            foreach (var line in end)
            {
                state = state.Apply(LogParser.Parse(line)!);
                for (var tick = 0; tick < 4; tick++)
                {
                    var now = At(line).AddSeconds(tick * 0.25);
                    Tick(now);
                    q.Update(true, state, null, now);
                }
                var after = s.Live.Snapshot;
                Need(after is not null && after.Draft == before.Draft && after.Candidates?.Count == before.Candidates?.Count,
                    "after '" + line[^40..] + "' the draft is '" + after?.Draft + "' with " + after?.Candidates?.Count + " candidates, was '" + before.Draft + "' with " + before.Candidates?.Count + ".");
            }
        }),
        // Live fix 4, variant: the code was saved from quick entry (Enter), then the table changes under the Known run (a codes sync).
        ("saved-run-survives-a-table-change", s =>
        {
            var run = Seedless(14) with { Players = 1 };
            var store = PreviewData.CreateStore();
            ShowTrial(s, run, store);
            var fake = new FakeHotkeys();
            var q = new QuickEntry(fake, s.Live);
            q.Update(true, run, null, t0);
            q.Press(IslandKeys.OpenId, t0, true);
            foreach (var digit in "058946812295294") q.Press(Id(F(Key.D0 + (digit - '0'))), t0, true);
            q.Press(Id(IslandKeys.Enter), t0, true);
            Need(s.Live.Snapshot is { Entry: false, KnownCode: not null }, "the code was not saved: " + s.Live.Snapshot + ".");
            store.SetCommunity(PreviewData.Community());
            for (var tick = 0; tick < 3; tick++)
            {
                s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, t0.AddSeconds(tick));
                q.Update(true, run, null, t0.AddSeconds(tick));
            }
            Need(s.Live.Snapshot is { Entry: false, KnownCode: not null }, "after a table change the saved run is " + s.Live.Snapshot + ".");
        }),
        // Live fix 2: the Found card folds after ExpandFor, stays folded for the same code (saving it too), and the fold carries the code.
        ("found-card-folds-after-8s", s =>
        {
            var store = Murder();
            var run = Seedless(10);
            ShowTrial(s, run, store);
            var timers = new IslandTimers();
            IslandModel At(double seconds) => IslandModels.Build(s.Live, store, timers, null, run, PreviewData.Network, null, t0.AddSeconds(seconds), false)!;
            foreach (var key in new[] { Key.D6, Key.D2, Key.D5 }) s.Live.HandleQuickKey(key);
            Need(At(0).Kind == IslandKind.Found && At(7.9).Kind == IslandKind.Found, "the found card did not show for 8 s.");
            var folded = At(8);
            Need(folded.Kind == IslandKind.Compact && folded.CodeText == IslandTiles.Line("RES_MT01", "625").Text && folded.Chip == WindowText.Candidates(1), "at 8 s the island is " + folded.Kind + " '" + folded.CodeText + "' chip '" + folded.Chip + "'.");
            s.Live.HandleQuickKey(Key.Enter);
            Need(s.Live.Snapshot is { Entry: false, KnownCode: "625" }, "the code was not saved.");
            var saved = At(9);
            Need(saved.Kind == IslandKind.Compact && saved.CodeText == folded.CodeText && saved.Chip is null, "saving the same code expanded again or lost the line: " + saved.Kind + " chip '" + saved.Chip + "'.");
        }),
        // Wave minor 1: the expand clock of a content starts when the island first draws it. Found while the island is hidden (the
        // game behind the window, Ctrl+Shift+H), the card still shows expanded for the full ExpandFor once the island is back.
        ("fold-clock-waits-while-hidden", s =>
        {
            var store = Murder();
            var run = Seedless(10);
            ShowTrial(s, run, store);
            var timers = new IslandTimers();
            IslandModel? At(bool shown, double seconds) => IslandModels.Drawn(shown, s.Live, store, timers, null, run, PreviewData.Network, null, t0.AddSeconds(seconds), false);
            foreach (var key in new[] { Key.D6, Key.D2, Key.D5 }) s.Live.HandleQuickKey(key);
            Need(At(false, 0) is null && At(false, 5) is null, "the hidden island drew a model.");
            Need(At(true, 10) is { Kind: IslandKind.Found } && At(true, 17.9) is { Kind: IslandKind.Found },
                "shown 10 s after the code was found, the island is " + At(true, 10)?.Kind + ", not the expanded card for 8 s.");
            Need(At(true, 18) is { Kind: IslandKind.Compact }, "8 s after it first showed the card did not fold.");
        }),
        // M3 (Task 3 review): an id maps to one key; another key for a held id is refused, never reported as held.
        ("held-id-other-key-refused", s =>
        {
            var fake = new FakeHotkeys();
            Need(fake.Register(5, 0x4000, 0x36) && fake.Register(5, 0x4000, 0x36), "the same key under a held id was refused.");
            Need(!fake.Register(5, 0x4000, 0x37) && fake.Held[5] == 0x36, "another key under a held id was reported as held.");
            fake.Unregister(5);
            Need(fake.Register(5, 0x4000, 0x37) && fake.Held[5] == 0x37, "a released id could not take another key.");
        }),
        // M1 (Task 3 review): a trial end draws the island once, with the new state; the old wiring drew the stale state first.
        ("redraw-once-on-trial-end", s =>
        {
            var models = TrialEndDraws(s, gated: true);
            Need(models.Count == 1 && models[0] is { Kind: IslandKind.Lobby }, "the trial end drew " + models.Count + " times: " + string.Join(", ", models.Select(m => m?.Kind.ToString() ?? "none")) + ".");
        }),
        ("redraw-direct-wiring-draws-stale", s =>
        {
            var models = TrialEndDraws(s, gated: false);
            Need(models.Count == 2 && models[0] is { Kind: not IslandKind.Lobby }, "the control did not reproduce the stale draw: " + string.Join(", ", models.Select(m => m?.Kind.ToString() ?? "none")) + ".");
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
            Console.WriteLine("QUICK-CHECK ok " + name);
        }
        catch (Exception e)
        {
            bad++;
            Console.WriteLine("QUICK-CHECK BAD " + name + " " + e.Message);
        }
    }
    return bad;
}

// A caret on a filled card must not hide the typed digit (owner, live test 2026-12-19: the Decoder card showed only "|").
// Prints "CARET-CHECK ok|BAD <name>"; returns the number of BAD lines.
static int CaretChecks(string localesFolder)
{
    var bad = 0;
    Art.LocalesFolder = localesFolder;
    UiLanguage.Use(Locales.Turkish);
    foreach (var look in new[] { CodeLook.Dark, CodeLook.Paper })
    {
        var name = "decoder-caret-keeps-the-digit-" + look;
        try
        {
            var station = new DecoderStation("ShippingYard", true);
            station.SetLook(look);
            station.Show("Skull", new int?[] { 8, 2, 6 }, true, 0, false);
            var host = new Grid { Width = 300, Height = 200 };
            Art.Apply(host.Resources);
            host.Children.Add(station);
            IslandLayOut(host);
            var inks = IslandVisuals(station).OfType<TextBlock>().Where(t => CodeRole.Of(t) == CodeRole.Ink && t.Text.Length == 1).Select(t => t.Text).ToList();
            if (!inks.SequenceEqual(new[] { "8", "2", "6" })) throw new InvalidOperationException("the ink digits are [" + string.Join(",", inks) + "], expected 8, 2, 6 with the caret on the first card.");
            Console.WriteLine("CARET-CHECK ok " + name);
        }
        catch (Exception e)
        {
            bad++;
            Console.WriteLine("CARET-CHECK BAD " + name + " " + e.Message);
        }
    }
    return bad;
}

// A language switch with the island showing leaves nothing stale: the pill built in Turkish and switched, and the same
// state built in the target language from the start, must be the same PNG bytes.
static void SwitchGatesIsland(string outDir, string localesFolder)
{
    var screen = IslandScreens()[0];
    var gates = new (string Name, string Scene, string Language)[]
    {
        ("switch-island-candidates-ar", "candidates", "ar-SA"),
        ("switch-island-found-ar", "found", "ar-SA"),
        ("switch-island-lobby-de", "lobby", "de-DE"),
        ("switch-island-entry-ar", "entry-taken", "ar-SA"),
    };
    foreach (var (name, scene, language) in gates)
    {
        var make = IslandScenes().First(x => x.Name == scene).Input;
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use(Locales.Turkish);
        var (host, pill, _, _) = BuildIsland(IslandModelOf(scene, make()), screen);
        UiLanguage.Use(language);
        pill.ApplyLanguage();
        pill.Show(IslandModelOf(scene, make()), animate: false);
        var switched = IslandBytes(host, screen.Scale);
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), switched);

        UiLanguage.Use(language);
        var (direct, _, _, _) = BuildIsland(IslandModelOf(scene, make()), screen);
        var reference = IslandBytes(direct, screen.Scale);
        File.WriteAllBytes(Path.Combine(outDir, name + "-ref.png"), reference);
        Console.WriteLine("SWITCH-GATE " + (switched.AsSpan().SequenceEqual(reference) ? "same" : "DIFF") + " " + name);
    }
    UiLanguage.Use(Locales.Turkish);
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

// The hotkey seam of the quick-entry checks: registers nothing system-wide. An id maps to one key (the production ledger's rule);
// keys in <see cref="Taken"/> are "held by another app" and refuse.
sealed class FakeHotkeys : IHotkeys
{
    public HashSet<uint> Taken { get; } = new();
    public Dictionary<int, uint> Held { get; } = new();
    public List<(int Id, uint Modifiers, uint Key, bool Ok)> Calls { get; } = new();
    readonly HotkeyLedger ledger = new();

    public bool Register(int id, uint modifiers, uint virtualKey)
    {
        var claim = ledger.Check(id, modifiers, virtualKey);
        var ok = claim switch
        {
            HotkeyClaim.Held => true,
            HotkeyClaim.Conflict => false,
            _ => !Taken.Contains(virtualKey),
        };
        if (claim == HotkeyClaim.Free && ok)
        {
            ledger.Add(id, modifiers, virtualKey);
            Held[id] = virtualKey;
        }
        Calls.Add((id, modifiers, virtualKey, ok));
        return ok;
    }

    public void Unregister(int id)
    {
        if (ledger.Remove(id)) Held.Remove(id);
    }
}
