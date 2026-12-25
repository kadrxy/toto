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
using static PageScenes;

// Offscreen render harness: draws the window's views with fake states to PNG files, so views can be checked
// without launching the app. Usage: RenderPreview <outDir> [assetsDir]. It writes only inside <outDir>, never
// creates App, MainWindow or a timer, and never reads a log (a plain Application holds the theme, as the app's does:
// Shells). Every scene is in Turkish from the repo's locales/ folder, except the language scenes (-en, -zh, -ar, -de,
// -es, -ru: that language from the start) and the nolocale-* scenes (an empty locales folder inside <outDir>: the
// compiled English). The switch gates then draw a language switch and the same state drawn in the target language from
// the start, and print SWITCH-GATE same|DIFF <name>. The frame checks draw the maximized window at Otomatik on 16:9, 1440p
// (at 100 % and at 150 %), ultrawide, 5:4 and portrait work areas and print FRAME-GATE ok|BAD <name> (each also as the lobby
// on a Modern shell, -modern); the restore gates maximize a scene, change it, restore it and print RESTORE-GATE same|DIFF <name>
// against the scene never maximized (some on a Modern shell, -modern; some at a fixed percent, -75 and -100). A FRAME-GATE or
// EDGE-CHECK BAD and a RESTORE-GATE DIFF make the exit non-zero (after every line is printed), in the full run and in --frames.
// So does a SCALE-GATE BAD (ScaleChecks: the UI scale on the normal and the maximized window, its shortcut keys and the Genel
// row), a PAGE-GATE BAD (PageChecks: the pages in a maximized page area larger than 1120 x 684, the page art across it
// and, under Outlast, in the normal window with and without a bar), a STATS-FOLLOW BAD (also in the full run), a TRUTH-ENTRY /
// TRUTH-FIT BAD (in the full run and in --seedless) and, in every mode, a SWITCH-GATE DIFF (GateDiffs).
// RenderPreview --compare <dirA> <dirB> [fromRow] compares two such folders pixel by pixel and writes nothing.
// RenderPreview --candidates <outDir> [assetsDir] draws only the piece candidate scenes and their gate, and runs
// CANDIDATE-CHECK (a quick loop while working on the card). RenderPreview --frames <outDir> [assetsDir] runs only the
// frame checks, the restore gates, the edge checks, the Modern theme's switch gates, the shell's rail checks, the one shell build's
// checks, the UI scale's checks, the page area's checks and the theme switch's (FRAME-GATE, RESTORE-GATE and their PNGs, EDGE-CHECK,
// SWITCH-GATE switch-lang-modern-ar, switch-lang-modern-trial-ar and switch-lang-modern-last-de, THEME-KEYS, EXTRA-TAB and RAIL-CHECK with theirs, SHELL-SETUP, SCALE-GATE with scale-16x9-150.png and
// scale-16x9-50.png, PAGE-GATE with its page-*.png and the owner's owner-*.png, SWITCH-GATE switch-theme-modern and switch-theme-outlast with
// theirs, THEME-SWITCH: ThemeChecks, and the Modern shell's ambient light, AMBIENT-CHECK with its ambient-*.png and
// settings-design-ambient-<tr|ar>.png: AmbientChecks; the full run runs it too).
// The live scenes are drawn in design 5 (the stage 1 names), designs 6 and 7 (-d6, -d7) and on a Modern shell (-m: every scene with a
// -d7 twin, by its design 5 build, which under Modern draws ModernLayout; PageScenes.ThemeOf gives a scene's theme by its name, -m- with
// a language after it too; one exception: last-trial-scene-change has a -m twin and no -d7 one).
// RenderPreview --live <outDir> [assetsDir] draws Scenes() (every -m scene with them) and runs the live page's
// gates and checks: SWITCH-GATE (Gates), CODE-CHECK, SEEDLESS-LAYOUT, CANDIDATE-CHECK (their -m lines included), SEEDLESS-CHECK,
// REF-CHECK, DECODER-CHECK, BAR-CHECK, TRUTH-ENTRY / TRUTH-FIT (all with -m lines on a Modern shell), SOON-CHECK (its m lines too)
// LOOK-CHECK (LookChecks: the Glass code look of every -m scene and its code area geometry), EFFECT-BUDGET (EffectChecks: no large
// blur, shadow, opacity mask or faded group in any -m scene)
// and MODERN-CHECK (ModernChecks: the Modern Canlı durum's hero, tiles, code area, scene card, last trial view and seed tile, with modern-tiles-fit-<lang>.png); any BAD or DIFF is a non-zero
// exit after every line. The full run runs MODERN-CHECK, LOOK-CHECK and EFFECT-BUDGET too, after CANDIDATE-CHECK.
// RenderPreview --seedless <outDir> [assetsDir] draws the seedless-run scenes (saved and complete codes, the seedless candidates,
// Veriler with seedless rows), runs SEEDLESS-CHECK, SEEDLESS-LAYOUT and CANDIDATE-CHECK.
// RenderPreview --island <outDir> [assetsDir] draws the floating island's states (IslandPill) in all ten languages on three screens
// and runs ISLAND-CHECK, ISLAND-SETTING (the Yüzen ada card in Ayarlar > Genel) and the island SWITCH-GATEs; any BAD is a non-zero exit.
// RenderPreview --panel <outDir> [assetsDir] draws the modifier panel (PanelChecks: PANEL-CHECK, panel-*.png) and runs ICON-CHECK (every glyph, every game icon decodes).
// RenderPreview --soon <outDir> [assetsDir] draws the read-only Soon code scenes (trial-soon-known-pf*.png) and runs SOON-CHECK (the soon panel
// for every trial without a built code design, a Soon trial's stored code read-only, a stored code that does not parse shown raw, the soon
// texts fitting, the Season 8 trials by name, map and photo).
// RenderPreview --layout <outDir> [assetsDir] draws Ayarlar > Düzen in all ten languages (settings-layout-<lang>.png), runs its language switch gate
// (switch-layout-ar) and LAYOUT-CHECK (LayoutChecks: drags, snapping, keys, reset, the switch, the miniature against HudFit.Place).
// RenderPreview --keys <outDir> [assetsDir] draws Ayarlar > Kısayollar in all ten languages (settings-keys-<lang>.png, settings-keys-capture-tr.png),
// runs KEYS-CHECK (KeysChecks: the capture, the probe, the pauses, the reset, the rows fitting) and its language switch gate (switch-keys-ar),
// then BACKGROUND-CHECK and STARTUP-CHECK (GeneralSwitchChecks: Genel's background card and the startup card under it at the page's end,
// settings-general-end-<lang>.png) and ISLAND-SETTING toggle-clears-stale-errors (the Yüzen ada card's save errors).
// RenderPreview --profile <outDir> [assetsDir] draws Ayarlar > Genel with the profile row in ten languages and four states (settings-profile-<lang>-<state>.png) and runs PROFILE-FIT (ProfileChecks).
// RenderPreview --notes <outDir> [assetsDir] draws Notlar's three pages in all ten languages (notes-<page>-<lang>.png, the repo's
// notes/updates.json and marked samples for the server pages) and runs NOTES-CHECK (NotesChecks).
// RenderPreview --pages <outDir> [assetsDir] draws every page in both themes (ModernPageChecks: <outDir>/outlast and <outDir>/modern)
// and runs PAGES-CHECK, EFFECT-BUDGET and the Modern pages' SWITCH-GATEs (switch-theme-modern-<page>, switch-lang-modern-<page>-ar); any BAD
// or DIFF is a non-zero exit. The full run draws the Modern pages and runs the same checks, before the soon checks.
// RenderPreview --fonts <outDir> [assetsDir] runs the UI font's checks (FontChecks: FONT-WIDTH, FONT-FIT and the font SWITCH-GATEs, with
// their four pictures); any BAD or DIFF is a non-zero exit. The full run runs them too, after the shell's checks.
// RenderPreview --memory <outlast|modern|switch|tray|ambient> [assetsDir] prints MEMORY ok <reading> <MB> <pct>: the private memory one shell
// build costs (the Outlast shell, the Modern shell, a Modern shell switched to Outlast and back, the Modern shell with a tray icon built but not
// shown, the Modern shell with a trial's photo lighting its ambient) against the recorded baseline of today's shell (MemoryChecks); it writes
// nothing.
// RenderPreview --memory window <modern|outlast> [assetsDir] [card] prints WINDOW-MEMORY <theme> <moment> <MB> MB (private <MB>) for the
// app as a cloaked 2560 x 1440 window stands it, then WINDOW-MEMORY ok|BAD <theme> max <MB> usual <MB> (exit 1 on BAD); with card it
// draws on the graphics card, without a gate. RenderPreview --memory smooth <modern|outlast> [assetsDir] prints WINDOW-SMOOTH <theme>
// <what> <mean ms> <longest ms> (WindowMemory). After its gate, window prints WINDOW-COLLECT ok|BAD <theme> <case>: when the app gives its
// garbage back (IdleCollector; exit 1 on BAD).
// RenderPreview --memory art [assetsDir] prints ART-WIDTH ok|BAD <case>: every picture is held once, at the size it is drawn, and Tasarım's
// design miniatures are pictures (ArtChecks; exit 1 on BAD).
// RenderPreview --memory shadows [assetsDir] prints SHADOW ok|BAD <case>: the shadows held as pictures against WPF's live ones, and the pages without a large Effect (ShadowChecks; no window, no file); any BAD is a non-zero exit.
// The work areas of the maximized (wide) scenes, at Otomatik: 1920 x 1032 (a 1080p monitor; step 1, design 1318.6 x 708.7, page scale
// 1.456) and 3440 x 1392 (ultrawide; step 1.25, design 1746.8 x 706.8, page scale 1.969). Laid out as MainWindow does it (UseFrame).
const double WideAreaWidth = 1920, WideAreaHeight = 1032;
const double UltraAreaWidth = 3440, UltraAreaHeight = 1392;
// A stored code that does not parse in its trial's format (shown raw), and the length of the longest such code the island stress scenes use.
const string RawCode = "Ta\u00E7 1, Kupa 5";
const int LongRawCodeLength = 60;
const string Usage = "Usage: RenderPreview <outDir> [assetsDir] | RenderPreview --candidates <outDir> [assetsDir] [--part k/n] | RenderPreview --frames <outDir> [assetsDir] | RenderPreview --live <outDir> [assetsDir] [--part k/n] | RenderPreview --seedless <outDir> [assetsDir] [--part k/n] | RenderPreview --island <outDir> [assetsDir] | RenderPreview --panel <outDir> [assetsDir] | RenderPreview --layout <outDir> [assetsDir] | RenderPreview --keys <outDir> [assetsDir] | RenderPreview --profile <outDir> [assetsDir] | RenderPreview --notes <outDir> [assetsDir] | RenderPreview --soon <outDir> [assetsDir] | RenderPreview --fonts <outDir> [assetsDir] | RenderPreview --pages <outDir> [assetsDir] | RenderPreview --rest <outDir> [assetsDir] | RenderPreview --memory <outlast|modern|switch|tray|ambient> [assetsDir] | RenderPreview --memory window <modern|outlast> [assetsDir] [card] | RenderPreview --memory smooth <modern|outlast> [assetsDir] | RenderPreview --memory art [assetsDir] | RenderPreview --memory shadows [assetsDir] | RenderPreview --compare <dirA> <dirB> [fromRow] | RenderPreview --icon <path>";
if (args.Length < 1)
{
    Console.Error.WriteLine(Usage);
    return 2;
}
if (Part.Take(args) is not { } ownArgs)
{
    Console.Error.WriteLine(Usage);
    return 2;
}
args = ownArgs;
if (ExtraChecks.TryRun(args) is { } extraExit) return extraExit;
if (args[0] == "--memory")
{
    if (args.Length > 1 && args[1] is "window" or "smooth")
    {
        var windowExit = WindowMemory.Run(args[1..]);
        if (windowExit == 2) Console.Error.WriteLine(Usage);
        return windowExit;
    }
    if (args.Length is < 2 or > 3)
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }
    if (args[1] == "art") return ArtChecks.Run(args.Length > 2 ? args[2] : Path.Combine("publish", "assets"));
    if (args[1] == "shadows") return ShadowChecks.Run(args.Length > 2 ? args[2] : Path.Combine("publish", "assets"));
    var memoryExit = MemoryChecks.Run(args[1], args.Length > 2 ? args[2] : Path.Combine("publish", "assets"));
    if (memoryExit == 2) Console.Error.WriteLine(Usage);
    return memoryExit;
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
var liveOnly = args[0] == "--live";
var seedlessOnly = args[0] == "--seedless";
var islandOnly = args[0] == "--island";
var panelOnly = args[0] == "--panel";
var layoutOnly = args[0] == "--layout";
var keysOnly = args[0] == "--keys";
var profileOnly = args[0] == "--profile";
var notesOnly = args[0] == "--notes";
var soonOnly = args[0] == "--soon";
var fontsOnly = args[0] == "--fonts";
var pagesOnly = args[0] == "--pages";
var restOnly = args[0] == "--rest";
if (candidatesOnly || framesOnly || liveOnly || seedlessOnly || islandOnly || panelOnly || layoutOnly || keysOnly || profileOnly || notesOnly || soonOnly || fontsOnly || pagesOnly || restOnly)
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
        // The theme the views read: the application's resources hold Outlast unless a scene builds a shell in another.
        Shells.Start();
        Art.Folder = assets;
        var locales = Path.Combine(RepoRoot(), "locales");
        if (framesOnly)
        {
            var frameBad = FrameChecks(outDir, locales) + RestoreGates(outDir, locales) + EdgeChecks(locales);
            SwitchGates(outDir, locales, ThemeGates(), AppTheme.Modern);
            var frameShellBad = ShellChecks.Run(outDir, locales);
            var frameScaleBad = ScaleChecks.Run(outDir, locales);
            var framePageBad = PageChecks.Run(outDir, locales, Path.Combine(RepoRoot(), "notes"));
            var frameThemeBad = ThemeChecks.Run(outDir, locales);
            var frameAmbientBad = AmbientChecks.Run(outDir, locales);
            if (StatsFollowChecks.Run(outDir, locales) is var statsFollowBad and > 0) throw new InvalidOperationException("STATS-FOLLOW: " + statsFollowBad + " BAD line(s) above.");
            if (frameBad > 0) throw new InvalidOperationException("FRAME-GATE / RESTORE-GATE / EDGE-CHECK: " + frameBad + " BAD or DIFF line(s) above.");
            if (frameShellBad > 0) throw new InvalidOperationException("THEME-KEYS / EXTRA-TAB / RAIL-CHECK / SHELL-SETUP: " + frameShellBad + " BAD line(s) above.");
            if (frameScaleBad > 0) throw new InvalidOperationException("SCALE-GATE: " + frameScaleBad + " BAD line(s) above.");
            if (framePageBad > 0) throw new InvalidOperationException("PAGE-GATE: " + framePageBad + " BAD line(s) above.");
            if (frameThemeBad > 0) throw new InvalidOperationException("THEME-SWITCH: " + frameThemeBad + " BAD line(s) above.");
            if (frameAmbientBad > 0) throw new InvalidOperationException("AMBIENT-CHECK: " + frameAmbientBad + " BAD line(s) above.");
            return;
        }
        if (liveOnly)
        {
            // The live page in every design and on a Modern shell: its scenes, its language gates and its checks, no other page.
            foreach (var (name, build) in Part.Of(Scenes())) Render(outDir, name, build, locales);
            SwitchGates(outDir, locales, Part.Of(Gates()));
            var liveCodeBad = Part.Check(() => CodeChecks(locales));
            var liveSeedlessBad = Part.Check(() => SeedlessLayoutChecks(locales));
            var liveCandidateBad = Part.Check(() => CandidateChecks(locales));
            Part.Check(() => SeedlessChecks(locales));
            Part.Check(() => RefChecks(locales));
            Part.Check(() => DecoderChecks(locales));
            Part.Check(() => BarChecks(locales));
            var liveTruthBad = Part.Check(() => TruthEntryChecks.Run(null, locales));
            var liveSoonBad = Part.Check(() => SoonChecks(locales));
            var liveModernBad = Part.Check(() => ModernChecks(outDir, locales));
            var liveLookBad = Part.Check(() => LookChecks(locales));
            var liveEffectBad = Part.Check(() => EffectChecks(locales));
            if (liveCodeBad > 0) throw new InvalidOperationException("CODE-CHECK: " + liveCodeBad + " BAD line(s) above.");
            if (liveSeedlessBad > 0) throw new InvalidOperationException("SEEDLESS-LAYOUT: " + liveSeedlessBad + " BAD line(s) above.");
            if (liveCandidateBad > 0) throw new InvalidOperationException("CANDIDATE-CHECK: " + liveCandidateBad + " BAD line(s) above.");
            if (liveTruthBad > 0) throw new InvalidOperationException("TRUTH-ENTRY / TRUTH-FIT: " + liveTruthBad + " BAD line(s) above.");
            if (liveSoonBad > 0) throw new InvalidOperationException("SOON-CHECK: " + liveSoonBad + " BAD line(s) above.");
            if (liveModernBad > 0) throw new InvalidOperationException("MODERN-CHECK: " + liveModernBad + " BAD line(s) above.");
            if (liveLookBad > 0) throw new InvalidOperationException("LOOK-CHECK: " + liveLookBad + " BAD line(s) above.");
            if (liveEffectBad > 0) throw new InvalidOperationException("EFFECT-BUDGET: " + liveEffectBad + " BAD line(s) above.");
            return;
        }
        if (panelOnly)
        {
            // The modifier panel's checks and the icon checks (the game art decodes); no island scene.
            var iconProblems = IconChecks(outDir);
            var panelProblems = PanelChecks.Run(outDir, locales);
            if (iconProblems + panelProblems > 0) throw new InvalidOperationException("PANEL-CHECK / ICON-CHECK: " + (iconProblems + panelProblems) + " BAD line(s) above.");
            return;
        }
        if (soonOnly)
        {
            foreach (var (name, build) in SoonKnownScenes()) Render(outDir, name, build, locales);
            var soonProblems = SoonChecks(locales);
            if (soonProblems > 0) throw new InvalidOperationException("SOON-CHECK: " + soonProblems + " BAD line(s) above.");
            foreach (var (name, build) in PrisonScenes())
            {
                Render(outDir, name, build, locales);
                Render(outDir, name + "-d6", s => { s.Live.SetDesign(DesignId.Design6); build(s); }, locales);
                Render(outDir, name + "-d7", s => { s.Live.SetDesign(DesignId.Design7); build(s); }, locales);
            }
            return;
        }
        if (layoutOnly)
        {
            var layoutProblems = LayoutAll(outDir, locales);
            if (layoutProblems > 0) throw new InvalidOperationException("LAYOUT-CHECK: " + layoutProblems + " BAD line(s) above.");
            return;
        }
        if (keysOnly)
        {
            var keysProblems = KeysChecks.Run(outDir, locales);
            if (keysProblems > 0) throw new InvalidOperationException("KEYS-CHECK / BACKGROUND-CHECK / STARTUP-CHECK / ISLAND-SETTING: " + keysProblems + " BAD line(s) above.");
            return;
        }
        if (profileOnly)
        {
            var profileProblems = ProfileChecks.Run(outDir, locales);
            if (profileProblems > 0) throw new InvalidOperationException("PROFILE-FIT: " + profileProblems + " BAD line(s) above.");
            return;
        }
        if (fontsOnly)
        {
            var fontProblems = FontChecks.Run(outDir, locales, Path.Combine(RepoRoot(), "notes"));
            if (fontProblems > 0) throw new InvalidOperationException("FONT-WIDTH / FONT-FIT: " + fontProblems + " BAD line(s) above.");
            return;
        }
        if (pagesOnly)
        {
            var scenes = Scenes().ToDictionary(scene => scene.Name, scene => scene.Build, StringComparer.Ordinal);
            var pagesProblems = ModernPageChecks.Run(outDir, locales, Path.Combine(RepoRoot(), "notes"), scenes, true);
            if (pagesProblems > 0) throw new InvalidOperationException("PAGES-CHECK / EFFECT-BUDGET: " + pagesProblems + " BAD line(s) above.");
            return;
        }
        if (notesOnly)
        {
            var notesProblems = NotesChecks.Run(outDir, locales, Path.Combine(RepoRoot(), "notes"));
            if (notesProblems > 0) throw new InvalidOperationException("NOTES-CHECK: " + notesProblems + " BAD line(s) above.");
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
            foreach (var (name, language, build) in Part.Of(SeedlessRenders())) Render(outDir, name, build, locales, language);
            Part.Check(() => SeedlessChecks(locales));
            Part.Check(() => RefChecks(locales));
            var truthEntryBad = Part.Check(() => TruthEntryChecks.Run(outDir, locales));
            SwitchGates(outDir, locales, Part.Of(RefGates()));
            var layoutBad = Part.Check(() => SeedlessLayoutChecks(locales));
            var candidateProblems = Part.Check(() => CandidateChecks(locales));
            if (truthEntryBad > 0) throw new InvalidOperationException("TRUTH-ENTRY / TRUTH-FIT: " + truthEntryBad + " BAD line(s) above.");
            if (layoutBad > 0) throw new InvalidOperationException("SEEDLESS-LAYOUT: " + layoutBad + " BAD line(s) above.");
            if (candidateProblems > 0) throw new InvalidOperationException("CANDIDATE-CHECK: " + candidateProblems + " BAD line(s) above.");
            return;
        }
        if (candidatesOnly)
        {
            foreach (var (name, language, build) in Part.Of(CandidateRenders())) Render(outDir, name, build, locales, language);
            SwitchGates(outDir, locales, Part.Of(CandidateGates()));
            var bad = Part.Check(() => CandidateChecks(locales));
            if (bad > 0) throw new InvalidOperationException("CANDIDATE-CHECK: " + bad + " BAD line(s) above.");
            return;
        }
        if (restOnly)
        {
            // What only the full run has: with every other mode's run it adds up to the full run.
            foreach (var logoSize in AppLogo.IconSizes) File.WriteAllBytes(Path.Combine(outDir, $"logo-{logoSize}.png"), AppLogo.Png(logoSize));
            foreach (var (name, language, build) in LanguageScenes()) Render(outDir, name, build, locales, language);
            TruthChecks(locales);
            DraftChecks(locales);
            BroadcastChecks(locales);
            SourceChecks(locales);
            DataKeysChecks(locales);
            var restNoLocales = Path.Combine(outDir, "nolocale");
            Directory.CreateDirectory(restNoLocales);
            foreach (var (name, build) in NoLocaleScenes()) Render(outDir, name, build, restNoLocales);
            Art.LocalesFolder = locales;
            UiLanguage.Use(Locales.Turkish);
            CursorChecks(outDir);
            NewArtSheet(outDir);
            return;
        }
        foreach (var logoSize in AppLogo.IconSizes) File.WriteAllBytes(Path.Combine(outDir, $"logo-{logoSize}.png"), AppLogo.Png(logoSize));
        foreach (var (name, build) in Scenes()) Render(outDir, name, build, locales);
        foreach (var (name, language, build) in LanguageScenes()) Render(outDir, name, build, locales, language);
        SwitchGates(outDir, locales, Gates());
        var frameGateBad = FrameChecks(outDir, locales) + RestoreGates(outDir, locales);
        SwitchGates(outDir, locales, ThemeGates(), AppTheme.Modern);
        TruthChecks(locales);
        // Counted like the gates below: a BAD fails the run at its end, after every later line is printed (review Minor 7).
        var fullTruthEntryBad = TruthEntryChecks.Run(outDir, locales);
        var fullStatsFollowBad = StatsFollowChecks.Run(outDir, locales);
        SeedlessChecks(locales);
        RefChecks(locales);
        DraftChecks(locales);
        BroadcastChecks(locales);
        DecoderChecks(locales);
        SourceChecks(locales);
        BarChecks(locales);
        DataKeysChecks(locales);
        var edgeBad = EdgeChecks(locales);
        var codeBad = CodeChecks(locales);
        var seedlessBad = SeedlessLayoutChecks(locales);
        var candidateBad = CandidateChecks(locales);
        var modernBad = ModernChecks(outDir, locales);
        var lookBad = LookChecks(locales);
        var effectBad = EffectChecks(locales);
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
        // The modifier panel: its cells, anchors and fallbacks on three screens.
        var panelBad = PanelChecks.Run(outDir, locales);
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        // Ayarlar > Düzen: the tab in ten languages, its language switch gate and LAYOUT-CHECK.
        var layoutPageBad = LayoutAll(outDir, locales);
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        // Ayarlar > Kısayollar: the tab in ten languages, the capture's checks and its language switch gate.
        var keysPageBad = KeysChecks.Run(outDir, locales);
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        // The two theme dictionaries' keys; the shell's rail in each theme and its extra item: order, names in ten languages, keys, the
        // lock, the symbols; the extra item hidden by default, shown, cleared, locked, in Turkish and Arabic.
        var shellBad = ShellChecks.Run(outDir, locales);
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        // The UI font: each face's width against Inter, the pages in the four other faces in ten languages, the overlays left alone and
        // the font switch gates.
        var fontBad = FontChecks.Run(outDir, locales, Path.Combine(RepoRoot(), "notes"));
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        // The UI scale: the normal window at six scales on six screens, the maximized chrome at 50 and 150 %, the shortcut keys and the
        // Genel row in ten languages.
        var scaleBad = ScaleChecks.Run(outDir, locales);
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        // The pages in a maximized page area larger than 1120 x 684 (their top, the live page's free edges), Outlast's page art in the
        // normal window with and without a bar and the owner's pictures of the maximized window on his screen.
        var pageBad = PageChecks.Run(outDir, locales, Path.Combine(RepoRoot(), "notes"));
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        // The theme switch: the two theme gates (a shell rebuilt in the other theme against one built in it) and THEME-SWITCH (the old
        // shell collected, what moves to the new one, quick entry, the lazy design miniatures, the theme cards in ten languages).
        var themeBad = ThemeChecks.Run(outDir, locales);
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        // The Modern shell's ambient light: the glow, the photo, the shade, the switch on Tasarım, the crossfade, the theme switch's hand-over.
        var ambientBad = AmbientChecks.Run(outDir, locales);
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        // The Modern pages: their pictures (<outDir>/modern), PAGES-CHECK, EFFECT-BUDGET and their switch gates.
        var pageScenes = Scenes().ToDictionary(scene => scene.Name, scene => scene.Build, StringComparer.Ordinal);
        var modernPagesBad = ModernPageChecks.Run(outDir, locales, Path.Combine(RepoRoot(), "notes"), pageScenes, false);
        Art.LocalesFolder = locales;
        UiLanguage.Use(Locales.Turkish);
        // The soon checks run last: run before the island, their many shells (in any of their three families) left every island body a
        // device pixel off centre at 150 % (WPF state the island checks are sensitive to; one shell alone does not), though the island
        // passes on its own and these pass on their own.
        var soonBad = SoonChecks(locales);
        if (fullTruthEntryBad > 0) throw new InvalidOperationException("TRUTH-ENTRY / TRUTH-FIT: " + fullTruthEntryBad + " BAD line(s) above.");
        if (fullStatsFollowBad > 0) throw new InvalidOperationException("STATS-FOLLOW: " + fullStatsFollowBad + " BAD line(s) above.");
        if (frameGateBad + edgeBad > 0) throw new InvalidOperationException("FRAME-GATE / RESTORE-GATE / EDGE-CHECK: " + (frameGateBad + edgeBad) + " BAD or DIFF line(s) above.");
        if (codeBad > 0) throw new InvalidOperationException("CODE-CHECK: " + codeBad + " BAD line(s) above.");
        if (seedlessBad > 0) throw new InvalidOperationException("SEEDLESS-LAYOUT: " + seedlessBad + " BAD line(s) above.");
        if (candidateBad > 0) throw new InvalidOperationException("CANDIDATE-CHECK: " + candidateBad + " BAD line(s) above.");
        if (modernBad > 0) throw new InvalidOperationException("MODERN-CHECK: " + modernBad + " BAD line(s) above.");
        if (lookBad > 0) throw new InvalidOperationException("LOOK-CHECK: " + lookBad + " BAD line(s) above.");
        if (effectBad > 0) throw new InvalidOperationException("EFFECT-BUDGET: " + effectBad + " BAD line(s) above.");
        if (soonBad > 0) throw new InvalidOperationException("SOON-CHECK: " + soonBad + " BAD line(s) above.");
        if (islandBad > 0) throw new InvalidOperationException("ISLAND-CHECK: " + islandBad + " BAD line(s) above.");
        if (panelBad > 0) throw new InvalidOperationException("PANEL-CHECK: " + panelBad + " BAD line(s) above.");
        if (layoutPageBad > 0) throw new InvalidOperationException("LAYOUT-CHECK: " + layoutPageBad + " BAD line(s) above.");
        if (keysPageBad > 0) throw new InvalidOperationException("KEYS-CHECK / BACKGROUND-CHECK / STARTUP-CHECK / ISLAND-SETTING: " + keysPageBad + " BAD line(s) above.");
        if (shellBad > 0) throw new InvalidOperationException("THEME-KEYS / EXTRA-TAB / RAIL-CHECK / SHELL-SETUP: " + shellBad + " BAD line(s) above.");
        if (fontBad > 0) throw new InvalidOperationException("FONT-WIDTH / FONT-FIT: " + fontBad + " BAD line(s) above.");
        if (scaleBad > 0) throw new InvalidOperationException("SCALE-GATE: " + scaleBad + " BAD line(s) above.");
        if (pageBad > 0) throw new InvalidOperationException("PAGE-GATE: " + pageBad + " BAD line(s) above.");
        if (themeBad > 0) throw new InvalidOperationException("THEME-SWITCH: " + themeBad + " BAD line(s) above.");
        if (ambientBad > 0) throw new InvalidOperationException("AMBIENT-CHECK: " + ambientBad + " BAD line(s) above.");
        if (modernPagesBad > 0) throw new InvalidOperationException("PAGES-CHECK / EFFECT-BUDGET: " + modernPagesBad + " BAD line(s) above.");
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
// A SWITCH-GATE DIFF fails the run in every mode that prints one, after all of its lines are out.
if (exit == 0 && GateDiffs.Count > 0)
{
    Console.Error.WriteLine("SWITCH-GATE: " + GateDiffs.Count + " DIFF line(s) above.");
    exit = 1;
}
return exit;

// One scene: the language first (the views read their strings when they are built), then a fresh shell in the theme (by default the
// one the scene's name gives, PageScenes.ThemeOf).
static void Render(string outDir, string name, Action<ShellView> build, string localesFolder, string language = Locales.Turkish,
    AppTheme? theme = null)
{
    Art.LocalesFolder = localesFolder;
    UiLanguage.Use(language);
    var shell = Shells.New(theme ?? ThemeOf(name));
    build(shell);
    Save(shell, Path.Combine(outDir, name + ".png"));
    Console.WriteLine(name + ".png");
    Shells.LetGo();
}

// Ayarlar > Düzen: the tab in all ten languages (settings-layout-<lang>.png: the four tab labels, the screen and the switch card and
// Varsayılana dön on one row), its language switch gate and LAYOUT-CHECK (LayoutChecks). Returns the number of BAD lines.
static int LayoutAll(string outDir, string localesFolder)
{
    foreach (var language in Locales.All)
        Render(outDir, "settings-layout-" + language[..2], s => LayoutChecks.Scene(s), localesFolder, language);
    SwitchGates(outDir, localesFolder, LayoutGates());
    return LayoutChecks.Run(outDir, localesFolder);
}

// The Düzen tab with both blocks moved, the panel off and a save error on the row, switched to Arabic: the miniatures, the row and the
// error re-text in place.
static IEnumerable<(string Name, Action<ShellView> Switched, string Language, Action<ShellView> Direct)> LayoutGates()
{
    yield return ("switch-layout-ar", s =>
    {
        LayoutChecks.GateScene(s);
        Switch(s, "ar-SA");
    }, "ar-SA", LayoutChecks.GateScene);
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

// Every scene of the full run: the live scenes in designs 5, 6 and 7, the other pages, then the live scenes on a Modern shell (-m).
static IEnumerable<(string Name, Action<ShellView> Build)> Scenes() => WithModern(DesignScenes());

// <scenes>, then (name + "-m", the build of name) for every name whose design 7 twin (name + "-d7") is among them, and for
// last-trial-scene-change, which has no -d7 twin (Ruling: generated, so no live scene is missed): on a Modern shell (PageScenes.ThemeOf)
// the design 5 build draws ModernLayout. NoModern leaves out a build that asserts a fact only a design's own layout has.
static IEnumerable<(string Name, Action<ShellView> Build)> WithModern(IEnumerable<(string Name, Action<ShellView> Build)> scenes)
{
    var all = scenes.ToList();
    foreach (var scene in all) yield return scene;
    var names = all.Select(scene => scene.Name).ToHashSet(StringComparer.Ordinal);
    var noModern = NoModern();
    foreach (var (name, build) in all)
        if ((names.Contains(name + "-d7") || name == "last-trial-scene-change") && !noModern.Contains(name)) yield return (name + "-m", build);
}

// The scenes with a design 7 twin whose design 5 build asserts a design-5-only fact (it throws on a Modern shell), so they have no -m scene.
// None today: every such build ran on a Modern shell in the first --live run (2026-12-24); a build that starts to throw there goes here,
// with its reason.
static HashSet<string> NoModern() => new(StringComparer.Ordinal);

static IEnumerable<(string Name, Action<ShellView> Build)> DesignScenes()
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
    yield return ("buttons", s => ButtonsSheet(s, AppTheme.Outlast));
    yield return ("buttons-modern", s => ButtonsSheet(s, AppTheme.Modern));
    // The Decoder's shared parts (task 4): the keypads and the stations on the live page's background, then on paper.
    yield return ("decoder-parts", s => DecoderParts(s, CodeLook.Dark));
    yield return ("decoder-parts-paper", s => DecoderParts(s, CodeLook.Paper));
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
    foreach (var (name, state) in new[] { ("access-login", AccessState.Login), ("access-waiting", AccessState.Waiting),
        ("access-offline", AccessState.Offline), ("access-expired", AccessState.Expired), ("access-noserver", AccessState.NoServer) })
        yield return (name, s => { s.Access.Visibility = Visibility.Visible; s.Access.Show(state); });
    // Release 1.3.0: the longer consent text wraps inside the card (English, the longest languages, Arabic).
    foreach (var (suffix, language) in new[] { ("en", Locales.English), ("de", "de-DE"), ("ru", "ru-RU"), ("ar", "ar-SA") })
        yield return ("access-login-" + suffix, s =>
        {
            UiLanguage.Use(language);
            s.ApplyLanguage();
            s.Access.Visibility = Visibility.Visible;
            s.Access.Show(AccessState.Login);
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
        s.Lock(AccessState.Offline);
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
// three designs, the Genel and Veriler pages in English, Chinese and Arabic; and the trial view and
// the lobby strip in the languages whose labels were shortened to fit (German, Spanish, Russian).
static IEnumerable<(string Name, string Language, Action<ShellView> Build)> LanguageScenes()
{
    var scenes = Scenes().ToDictionary(scene => scene.Name, scene => scene.Build, StringComparer.Ordinal);
    // Release 1.3.0: the maximized shell, in English and Arabic.
    foreach (var (suffix, language) in new[] { ("en", Locales.English), ("ar", "ar-SA") })
        yield return ("shell-maximized-" + suffix, language, scenes["shell-maximized"]);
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
    foreach (var state in new[] { "lobby-last-known", "trial-known-murder", "trial-known-broadcast", "trial-entry-murder", "trial-nocode" })
        foreach (var suffix in new[] { "", "-d6", "-d7", "-m" })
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
        "source-broadcast-archive-down-d6", "source-broadcast-archive-down-d7", "source-raw-by-none", "source-raw-by-none-d7",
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
        "last-trial-broadcast", "settings-general", "settings-list",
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

// The maximized window at Otomatik (the default choice) on work areas of six shapes, laid out as MainWindow does it (UseFrame:
// ShellFrame.Maximized's design size and chrome factor), the shell in a Viewbox top-aligned in the area, with the caption area
// tinted red over it. Each area four times: the lobby (design 5), the lobby under the update bar (-bar), design 7's live trial
// (-d7) and the lobby on a Modern shell (-modern: every geometry check, the shell's page art collapsed, so no art offset or art box).
// The areas and checks are in DIP; each PNG is drawn at its area's DPI (1440p at 150 %, the owner's screen: 2560 x 1368
// device px at 144 DPI, where WPF's layout rounding lands on device pixels; the others at 96). The fixed percents are SCALE-GATE's.
// FRAME-GATE ok: the shell fills the area (the live feedback of 2026-12-24: on every area, also 5:4 and portrait); the rail
// runs down its left side from the top to the area's bottom, 64 c wide (c, the chrome's scale, written out: Otomatik's step
// where the page fitted right of the rail and under the title row reaches it, else the whole shell's fit) and as tall as the
// shell, every shown rail item at least 40 c x 40 c and inside it; the title bar runs from the rail's right edge to the area's
// right edge and its bottom edge is the caption area's bottom edge (40 c); the close button is 46 c x 40 c at the area's right
// edge; the page row runs from the rail's right edge (the frame's PageLeft) to the area's right edge, from 36 c to the area's
// bottom; the side the table expects decides the page scale (the height: the page row 684 design px high; the width: the page
// area 1120 design wide, the design less the rail's, and taller than 684); the page art starts 36 design px above the page
// row, as at 1184 x 720, and its box is the rule's (ruling L21, written out here: up to the width the art has at 720 high that
// box, 720 high, else the page area's width at the art's aspect; centred on the page area; the backdrop, its shade, as tall as
// the box). The lobby and design 7's trial: the page area is larger than the layout, so the layout's own page gives way (hidden)
// and the full page lies behind it over the whole live page (design 7's desk; none for design 5 under Outlast, whose shell's art
// shows). The Modern lobby draws ModernLayout, which has no page of its own (the ambient light is its page): nothing lies behind
// it (re-based from the page art the Modern lobby drew before ModernLayout). The bar: the update bar 38 c tall, 4 c under the
// title row, as wide as the page area. Design 7 and the lobby: the layout covers exactly the 1120 x 684 page rect centred in the
// page area and at its top. Above 96 DPI the chrome's 1 DIP lines are rounded to whole
// device pixels as in the normal window: the title bar's bottom line spans whole pixels, and the update bar's bottom
// border fills both of its rows (blur = its upper row against its lower one, relative to the bar above: 0 sharp, about
// 0.5 for a line 1.5 px tall at a half pixel). Returns the number of BAD lines.
static int FrameChecks(string outDir, string localesFolder)
{
    var badLines = 0;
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
        foreach (var variant in new[] { "", "-bar", "-d7", "-modern" })
        {
            var name = area + variant;
            var modern = variant == "-modern";
            var shell = Shells.New(modern ? AppTheme.Modern : AppTheme.Outlast);
            var frame = UseFrame(shell, width, height);
            if (variant == "-d7")
            {
                shell.Live.SetDesign(DesignId.Design7);
                ShowTrial(shell, PreviewData.Cycle(Clock.Started)[2]);
            }
            else shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
            if (variant == "-bar") shell.Update.Show("1.4.0");
            // The window's background is the theme's (MainWindow: Bg).
            var root = new Grid { Width = width, Height = height, Background = (Brush)shell.FindResource("Bg") };
            root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Child = shell });
            var tint = new System.Windows.Shapes.Rectangle
            {
                Height = frame.CaptionHeight, VerticalAlignment = VerticalAlignment.Top,
                Fill = new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0x30, 0x30)),
            };
            root.Children.Add(tint);
            FrameLayOut(root, width, height);

            var c = frame.ChromeScale;
            var step = UiScales.AutoStep(height);
            var fitted = Math.Min((width - ShellFrame.RailWidth * step) / ShellFrame.PageWidth, (height - ShellFrame.TitleHeight * step) / ShellFrame.PageHeight);
            var expectedC = fitted >= step ? step : Math.Min(width / ShellFrame.DesignWidth, height / ShellFrame.DesignHeight);
            var railWidth = ShellFrame.RailWidth * c;
            var shellBox = BoxIn(shell, root);
            var rail = BoxIn((FrameworkElement)shell.FindName("Rail"), root);
            var title = BoxIn((FrameworkElement)shell.FindName("TitleBar"), root);
            var close = BoxIn((FrameworkElement)shell.FindName("CloseButton"), root);
            var pageRow = (FrameworkElement)shell.Update.Parent;
            var page = BoxIn(pageRow, root);
            var backdrop = (FrameworkElement)shell.FindName("Backdrop");
            var artOffset = pageRow.TransformToAncestor(shell).Transform(new Point(0, 0)).Y - backdrop.TransformToAncestor(shell).Transform(new Point(0, 0)).Y;
            var bad = new List<string>();
            void Expect(bool ok, string what) { if (!ok) bad.Add(what); }
            static bool Near(double a, double b, double tolerance = 0.5) => Math.Abs(a - b) < tolerance;
            Expect(Near(shellBox.Top, 0) && Near(shellBox.Left, 0) && Near(shellBox.Width, width), "shell");
            Expect(Near(shellBox.Height, height), "shell height");
            Expect(Near(frame.CaptionHeight, ShellFrame.CaptionHeight * c, 1e-6) && Near(c, expectedC, 1e-9), "caption");
            Expect(Near(rail.Left, 0) && Near(rail.Top, 0) && Near(rail.Width, railWidth) && Near(rail.Height, shellBox.Height) && Near(rail.Bottom, height), "rail");
            // Every shown item keeps the 40 x 40 hit target at its chrome scale and lies inside the rail.
            foreach (var item in new[] { "TabLive", "TabStats", "TabNotes", "TabExtra", "TabSettings" }.Select(n => (FrameworkElement)shell.FindName(n)))
            {
                if (item.Visibility != Visibility.Visible) continue;
                var box = BoxIn(item, root);
                Expect(box.Width >= 40 * c - 0.5 && box.Height >= 40 * c - 0.5 && box.Left >= rail.Left - 0.5 && box.Right <= rail.Right + 0.5
                    && box.Top >= rail.Top - 0.5 && box.Bottom <= rail.Bottom + 0.5, "rail item " + item.Name);
            }
            Expect(Near(title.Top, 0) && Near(title.Bottom, frame.CaptionHeight) && Near(title.Left, railWidth) && Near(title.Right, width), "title bar");
            Expect(Near(close.Width, 46 * c) && Near(close.Height, ShellFrame.CaptionHeight * c) && Near(close.Right, width), "close button");
            Expect(Near(page.Left, frame.PageLeft) && Near(page.Right, width) && Near(page.Top, frame.PageTop) && Near(page.Top, ShellFrame.TitleHeight * c)
                && Near(page.Bottom, frame.PageBottom), "page row");
            Expect(Near(page.Bottom, height), "page bottom");
            if (heightDecides) Expect(Near(frame.PageAreaHeight, ShellFrame.PageHeight, 1e-6) && frame.PageAreaWidth > ShellFrame.PageWidth + 1, "limiting side");
            else Expect(Near(frame.PageAreaWidth, ShellFrame.PageWidth, 1e-6) && frame.PageAreaHeight > ShellFrame.PageHeight + 1, "limiting side");
            var artText = "";
            if (modern) Expect(backdrop.Visibility == Visibility.Collapsed, "page art shown");
            else
            {
                Expect(Near(artOffset, ShellFrame.TitleHeight, 0.01), "art offset");
                var image = (Image)shell.FindName("PageImage");
                var (artWidth, artHeight) = PageChecks.ArtBoxWrittenOut(frame.PageAreaWidth, (BitmapSource)image.Source);
                var drawnArt = BoxIn(image, root);
                Expect(Near(drawnArt.Width, artWidth * frame.Scale) && Near(drawnArt.Height, artHeight * frame.Scale)
                    && Near((drawnArt.Left + drawnArt.Right) / 2, (page.Left + page.Right) / 2)
                    && Near(drawnArt.Top, page.Top - ShellFrame.TitleHeight * frame.Scale) && Near(backdrop.ActualHeight, artHeight, 0.01), "art box");
                artText = $", art {artWidth:0.#} x {artHeight:0.#} drawn {drawnArt.Width / frame.Scale:0.#} x {drawnArt.Height / frame.Scale:0.#}";
            }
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
                Expect(Near(bar.Height, 38 * c) && Near(bar.Top, page.Top + 4 * c) && Near(bar.Left, railWidth) && Near(bar.Width, width - railWidth), "update bar");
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
                var layout = VisualDescendants(shell.Live).OfType<FrameworkElement>().First(e => e is Design5Layout or Design7Layout or ModernLayout);
                var box = BoxIn(layout, root);
                var expectedLeft = railWidth + (width - railWidth - ShellFrame.PageWidth * frame.Scale) / 2;
                Expect(Near(box.Left, expectedLeft) && Near(box.Top, page.Top) && Near(box.Width, ShellFrame.PageWidth * frame.Scale)
                    && Near(box.Height, ShellFrame.PageHeight * frame.Scale), "layout rect");
                detail += $", layout {box.Left:0.#}..{box.Right:0.#}";
                var fullPage = ((Border)shell.Live.FindName("FullPageHost")).Child as FrameworkElement;
                var live = BoxIn(shell.Live, root);
                if (modern)
                {
                    // ModernLayout has no page of its own: the ambient light (or the plain window background) is its page at every
                    // window size, so nothing stands in for it.
                    Expect(layout is ModernLayout, "the Modern lobby is not ModernLayout");
                    Expect(fullPage is null, "a full page under Modern");
                    detail += fullPage is null ? ", no full page" : ", a full page";
                }
                else
                {
                    // The page area is larger than the layout: its own page gives way and the full page lies over the whole live page
                    // (design 7's desk), or none (design 5 under Outlast: the shell's art shows).
                    var ownPage = (FrameworkElement)layout.FindName("PageHost");
                    Expect(ownPage.Visibility != Visibility.Visible, "own page shown");
                    if (variant == "-d7")
                    {
                        var full = fullPage is null ? Rect.Empty : BoxIn(fullPage, root);
                        Expect(fullPage is not null && Near(full.Left, live.Left) && Near(full.Top, live.Top) && Near(full.Right, live.Right)
                            && Near(full.Bottom, live.Bottom), "full page");
                        detail += fullPage is null ? ", no full page" : $", full page {full.Width:0.#} x {full.Height:0.#}";
                    }
                    else Expect(fullPage is null, "full page over the shell's art");
                }
            }
            var ok = bad.Count == 0;
            if (!ok) badLines++;
            Console.WriteLine($"FRAME-GATE {(ok ? "ok" : "BAD")} {name} (c {c:0.###}, k {frame.ChromeFactor:0.###}, design {frame.DesignWidth:0.#} x {frame.DesignHeight:0.#}, " +
                $"title bar bottom {title.Bottom:0.##}, caption {frame.CaptionHeight:0.##}, rail {rail.Width:0.##}, close {close.Width:0.##} x {close.Height:0.##}, " +
                $"page {page.Top:0.##}..{page.Bottom:0.##} of {height:0.##}, page area {frame.PageAreaWidth:0.#} x {frame.PageAreaHeight:0.#}, {(heightDecides ? "height" : "width")} decides, " +
                $"{(modern ? "no page art" : $"art offset {artOffset:0.##}")}{artText}{detail}){(ok ? "" : " " + string.Join(", ", bad))}");
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var stream = File.Create(Path.Combine(outDir, name + ".png"));
            encoder.Save(stream);
            Console.WriteLine(name + ".png");
        }
    return badLines;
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

// Each restore gate draws <name>-ref.png (the scene at 1184 x 720, never maximized) and <name>.png (the same scene built
// at 1184 x 720, maximized on the 1440p work area (UseFrame) at Otomatik (step 1.25 there: the chrome drawn smaller in the
// shell) or at a fixed percent (-75, -100: the whole shell at the percent, the chrome at its own size in a design size that is
// no whole number), changed while maximized and changed back, then restored as MainWindow does it, through ShellFit). The two
// must be the same PNG bytes: a restore leaves no chrome size, transform or unrounded layout behind (layout rounding is off
// while maximized, and a page that keeps its size is not laid out again by the restore alone). The changes: a language switch
// and back (lobby, update bar), another live state and back (design 7's known trial), another tab and back (Ayarlar). Maximized,
// the page area is larger than the live layout, whose own page gives way to the full page; the restore must show it again (the
// lobbies, -75 in both themes). On a
// Modern shell (-modern): the lobby, design 5's known trial and the update bar, each with a language switch and back (design 5's
// known trial rebuilt while maximized, by another live state and back, leaves its CRT screens' rims up to 4/255 off after the
// restore in either theme; a known gap older than the themes). Returns the number of DIFF lines.
static int RestoreGates(string outDir, string localesFolder)
{
    var diffs = 0;
    static void Lobby5(ShellView s) => s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
    static void Known(ShellView s) => ShowTrial(s, PreviewData.Cycle(Clock.Started)[2]);
    static void KnownD7(ShellView s)
    {
        s.Live.SetDesign(DesignId.Design7);
        Known(s);
    }
    static void LobbyAndBack(ShellView s)
    {
        Lobby5(s);
        LayOut(s);
        Known(s);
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
    var gates = new (string Name, Action<ShellView> Build, Action<ShellView> Change, AppTheme Theme, UiScale Scale)[]
    {
        ("restore-lobby", Lobby5, LanguageAndBack, AppTheme.Outlast, UiScale.Auto),
        ("restore-trial-known-murder-d7", KnownD7, LobbyAndBack, AppTheme.Outlast, UiScale.Auto),
        ("restore-update-bar", UpdateBarShown, LanguageAndBack, AppTheme.Outlast, UiScale.Auto),
        ("restore-lobby-modern", Lobby5, LanguageAndBack, AppTheme.Modern, UiScale.Auto),
        ("restore-trial-known-murder-modern", Known, LanguageAndBack, AppTheme.Modern, UiScale.Auto),
        ("restore-lobby-75", Lobby5, LanguageAndBack, AppTheme.Outlast, UiScale.Percent75),
        ("restore-lobby-modern-75", Lobby5, LanguageAndBack, AppTheme.Modern, UiScale.Percent75),
        ("restore-update-bar-modern-75", UpdateBarShown, LanguageAndBack, AppTheme.Modern, UiScale.Percent75),
        ("restore-trial-known-murder-d7-100", KnownD7, LobbyAndBack, AppTheme.Outlast, UiScale.Percent100),
    };
    foreach (var (name, build, change, theme, scale) in gates)
    {
        Render(outDir, name + "-ref", build, localesFolder, Locales.Turkish, theme);
        Render(outDir, name, s =>
        {
            build(s);
            LayOut(s);
            UseFrame(s, 2560, 1368, scale);
            LayOut(s);
            change(s);
            LayOut(s);
            Restore(s);
        }, localesFolder, Locales.Turkish, theme);
        var same = File.ReadAllBytes(Path.Combine(outDir, name + ".png")).AsSpan()
            .SequenceEqual(File.ReadAllBytes(Path.Combine(outDir, name + "-ref.png")));
        if (!same) diffs++;
        Console.WriteLine("RESTORE-GATE " + (same ? "same" : "DIFF") + " " + name);
    }
    return diffs;
}

// Each gate draws <name>.png (built in Turkish, then switched like a pick in Genel does) and <name>-ref.png (the same
// steps, in the target language from the start), each on a shell in <theme>. The two must be the same PNG bytes: a switch
// leaves nothing stale.
static void SwitchGates(string outDir, string localesFolder, IEnumerable<(string Name, Action<ShellView> Switched, string Language, Action<ShellView> Direct)> gates,
    AppTheme theme = AppTheme.Outlast)
{
    foreach (var (name, switched, language, direct) in gates)
    {
        Render(outDir, name, switched, localesFolder, Locales.Turkish, theme);
        Render(outDir, name + "-ref", direct, localesFolder, language, theme);
        var same = File.ReadAllBytes(Path.Combine(outDir, name + ".png")).AsSpan()
            .SequenceEqual(File.ReadAllBytes(Path.Combine(outDir, name + "-ref.png")));
        GateDiffs.Report(same, name);
    }
}

// The gates SwitchGates draws on a Modern shell (ModernLayout): the lobby with the last trial's strip, built in Turkish and switched
// to Arabic; the known murder in a Düzelt entry with a failed save, switched to Arabic; and the last trial view opened from the strip,
// switched to German; each against the same steps in that language from the start.
static IEnumerable<(string Name, Action<ShellView> Switched, string Language, Action<ShellView> Direct)> ThemeGates()
{
    yield return ("switch-lang-modern-ar", s =>
    {
        Lobby(s, PreviewData.Last("978978"));
        Switch(s, "ar-SA");
    }, "ar-SA", s => Lobby(s, PreviewData.Last("978978")));
    yield return ("switch-lang-modern-trial-ar", s =>
    {
        EditWithError(s);
        Switch(s, "ar-SA");
    }, "ar-SA", EditWithError);
    static void LastView(ShellView s)
    {
        Lobby(s, PreviewData.Last("978978"));
        Click(s, WindowText.ShowLastTrial);
    }
    yield return ("switch-lang-modern-last-de", s =>
    {
        LastView(s);
        Switch(s, "de-DE");
    }, "de-DE", LastView);
    // The lobby with the match summary (two Hunt teams), built in Turkish and switched to Arabic.
    yield return ("switch-summary-modern-ar", s =>
    {
        LobbySummary(s, PreviewData.Summary());
        Switch(s, "ar-SA");
    }, "ar-SA", s => LobbySummary(s, PreviewData.Summary()));
    // switch-bar-gone-d5 on a Modern shell: a bar that goes gives back the page untouched.
    yield return ("switch-bar-gone-m", s =>
    {
        KnownSource(s, DesignId.Design5);
        s.Consent.ShowBar();
        LayOut(s);
        if (s.Live.LayoutScale == 1) throw new InvalidOperationException("switch-bar-gone-m: the layout is not scaled under the bar.");
        s.Consent.HideBar();
    }, Locales.Turkish, s => KnownSource(s, DesignId.Design5));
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
    // German (the consent text on two lines), each design: the bottom row lies inside the page area, the layout scaled down.
    static void RoomKnown(ShellView s, DesignId design, string scene, TrialState? state = null)
    {
        Switch(s, "de-DE");
        ConsentKnown(s, design, state);
        LayOut(s);
        var parts = s.Live.Code.Parts;
        Expect(s.Live.LayoutScale < 1, scene + ": the layout is not scaled under the bar.");
        Expect(parts.Votes.Visibility == Visibility.Visible, scene + ": no vote row.");
        ExpectInPageArea(s, parts.Source, scene);
        ExpectInPageArea(s, parts.Votes, scene);
        ExpectInPageArea(s, parts.EditButton, scene);
    }
    static void RoomEntry(ShellView s, DesignId design, string scene, TrialState? state = null)
    {
        Switch(s, "de-DE");
        ConsentEntry(s, design, state);
        LayOut(s);
        ExpectInPageArea(s, s.Live.Code.Parts.SaveButton, scene);
        ExpectInPageArea(s, s.Live.Code.Parts.ClearButton, scene);
    }
    foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
        checks.Add(("consent-room-known-" + design, s => RoomKnown(s, design, "consent-room-known " + design)));
    foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
        checks.Add(("consent-room-known-decoder-" + design, s => RoomKnown(s, design, "consent-room-known-decoder " + design, PreviewData.Cycle(Clock.Started)[14])));
    checks.Add(("consent-room-entry-decoder-Design7", s => RoomEntry(s, DesignId.Design7, "consent-room-entry-decoder Design7", PreviewData.Cycle(Clock.Started)[17])));
    checks.Add(("consent-room-entry-Design7", s => RoomEntry(s, DesignId.Design7, "consent-room-entry Design7")));
    // The same on a Modern shell (-m), which draws one layout whatever the design.
    var modernChecks = new List<(string Name, Action<ShellView> Check)>
    {
        ("no-bar-no-scale", s =>
        {
            ShowSource(s, PreviewData.Cycle(Clock.Started)[2], Sources.ByUp);
            LayOut(s);
            Expect(s.Live.LayoutScale == 1, "no-bar-no-scale-m: scaled to " + s.Live.LayoutScale + " with no bar.");
        }),
        ("consent-room-known", s => RoomKnown(s, DesignId.Design5, "consent-room-known-m")),
        ("consent-room-known-decoder", s => RoomKnown(s, DesignId.Design5, "consent-room-known-decoder-m", PreviewData.Cycle(Clock.Started)[14])),
        ("consent-room-entry-decoder", s => RoomEntry(s, DesignId.Design5, "consent-room-entry-decoder-m", PreviewData.Cycle(Clock.Started)[17])),
        ("consent-room-entry", s => RoomEntry(s, DesignId.Design5, "consent-room-entry-m")),
    };
    // The maximized shell (1920 x 1032, laid out as MainWindow does) under the two-line German consent bar, the bar-wide-* scenes'
    // states: the bar spans the page area (the rail's right edge, the frame's PageLeft, to the area's right edge), at the top of
    // the page row (4 c under it) and taller than the one-line update bar; the live page starts under it, reaches the area's
    // bottom and spans the page area; every shown part of the code section lies inside the live page.
    var wideScenes = Scenes().ToDictionary(scene => scene.Name, scene => scene.Build, StringComparer.Ordinal);
    foreach (var state in new[] { "lobby-last-known", "trial-known-murder", "trial-known-broadcast", "trial-entry-murder", "trial-nocode" })
        foreach (var suffix in new[] { "", "-d6", "-d7", "-m" })
            (suffix == "-m" ? modernChecks : checks).Add(("wide-consent-" + state + (suffix == "-m" ? "" : suffix), s =>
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
                Expect(Math.Abs(bar.Left - frame.PageLeft) < 0.5 && Math.Abs(bar.Right - WideAreaWidth) < 0.5, scene + ": the consent bar at " + bar + " does not span the page area.");
                Expect(Math.Abs(bar.Top - (page.Top + 4 * c)) < 0.5, scene + ": the consent bar at " + bar + " is not 4 c under the page row " + page + ".");
                Expect(bar.Height > 38 * c + 0.5, scene + ": the consent bar is " + bar.Height.ToString("0.#") + " tall, not two lines (the update bar is " + (38 * c) + ").");
                Expect(live.Top >= bar.Bottom - 0.5, scene + ": the live page at " + live + " starts above the consent bar's bottom " + bar.Bottom.ToString("0.#") + ".");
                Expect(Math.Abs(live.Bottom - frame.PageBottom) < 0.5 && live.Bottom <= WideAreaHeight + 0.5, scene + ": the live page at " + live + " does not end at the page bottom " + frame.PageBottom.ToString("0.#") + ".");
                Expect(Math.Abs(live.Left - frame.PageLeft) < 0.5 && Math.Abs(live.Right - WideAreaWidth) < 0.5, scene + ": the live page at " + live + " does not span the page area.");
                Expect(s.Live.LayoutScale > 0 && s.Live.LayoutScale <= 1, scene + ": the layout scale is " + s.Live.LayoutScale + ".");
                var code = s.Live.Code.Parts;
                // On a Modern shell the parts its state must show are required: one that was never placed is BAD, not skipped.
                if (suffix == "-m")
                    foreach (var (name, part) in StateParts(s, state))
                        Expect(part is not null && Shown(part, s.Live) && part.ActualWidth > 0 && part.ActualHeight > 0, scene + ": " + name + " is not shown.");
                foreach (var (name, part) in new (string, FrameworkElement)[] { ("source", code.Source), ("votes", code.Votes), ("Düzelt", code.EditButton), ("Kaydet", code.SaveButton), ("Temizle", code.ClearButton) })
                {
                    if (!Shown(part, s.Live) || part.ActualWidth <= 0 || part.ActualHeight <= 0) continue;
                    var box = BoxIn(part, root);
                    Expect(box.Left >= live.Left - 0.5 && box.Top >= live.Top - 0.5 && box.Right <= live.Right + 0.5 && box.Bottom <= live.Bottom + 0.5,
                        scene + ": " + name + " at " + box + " leaves the live page " + live + ".");
                }
            }));
    RunChecks("BAR-CHECK", checks, localesFolder);
    RunChecks("BAR-CHECK", modernChecks, localesFolder, AppTheme.Modern, "-m");

    // The parts a wide-consent state's Modern page must show.
    static (string Name, FrameworkElement? Part)[] StateParts(ShellView s, string state)
    {
        var code = s.Live.Code.Parts;
        if (state.StartsWith("trial-known-", StringComparison.Ordinal))
            return new (string, FrameworkElement?)[] { ("the saved code", code.Display as FrameworkElement), ("Düzelt", code.EditButton), ("the source line", code.Source) };
        if (state.StartsWith("trial-entry-", StringComparison.Ordinal))
            return new (string, FrameworkElement?)[] { ("the input", code.Input as FrameworkElement), ("Kaydet", code.SaveButton) };
        if (state == "trial-nocode") return new (string, FrameworkElement?)[] { ("the no-code panel", code.NoCode) };
        var layout = Descendants(s.Live).OfType<ModernLayout>().Single();
        return new (string, FrameworkElement?)[] { ("the last trial's strip", ((Border)layout.FindName("StripHost")).Child as FrameworkElement) };
    }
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
        var shell = Shells.New();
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

// Design 6's info column under the German consent bar (two lines) in the normal window, every trial state: the live page's
// first three columns of pixels (from its left edge, the rail's right edge), from just under the bar to the bottom, are the
// column's dark art (every channel at most 13; the page art there is 18 or lighter) for at least 95 % of them, no strip of
// page art left of it (review KS 1). One EDGE-CHECK ok|BAD line each; returns the number of BAD lines.
static int EdgeChecks(string localesFolder)
{
    var bad = 0;
    foreach (var (name, index) in new[] { ("murder", 2), ("broadcast", 4), ("murder-entry", 3), ("nocode", 11), ("decoder", 14) })
    {
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use("de-DE");
        var shell = Shells.New();
        shell.Live.SetDesign(DesignId.Design6);
        ShowTrial(shell, PreviewData.Cycle(Clock.Started)[index]);
        shell.Consent.ShowBar();
        LayOut(shell);
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
        var size = ShellSize(shell);
        var origin = shell.Live.TransformToAncestor(shell).Transform(new Point(0, 0));
        var left = (int)Math.Ceiling(origin.X);
        var top = (int)Math.Ceiling(origin.Y) + 1;
        var height = (int)size.Height - 1 - top;
        var bmp = new RenderTargetBitmap((int)Math.Round(size.Width), (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(shell);
        var pixels = new byte[3 * 4 * height];
        bmp.CopyPixels(new Int32Rect(left, top, 3, height), pixels, 3 * 4, 0);
        int dark = 0, count = pixels.Length / 4;
        for (var i = 0; i < pixels.Length; i += 4)
            if (pixels[i] <= 13 && pixels[i + 1] <= 13 && pixels[i + 2] <= 13) dark++;
        var ok = shell.Live.LayoutScale < 1 && count > 0 && dark >= count * 0.95;
        if (!ok) bad++;
        Console.WriteLine($"EDGE-CHECK {(ok ? "ok" : "BAD")} d6-{name} (x {left}, dark {dark} of {count}, scale {shell.Live.LayoutScale:0.###})");
    }
    return bad;
}

// <part> is shown and lies fully inside the page area: right of the rail (PageAreaLeft) and inside the window (the shell) on the
// other three sides.
static void ExpectInPageArea(ShellView shell, FrameworkElement part, string scene)
{
    if (part.Visibility != Visibility.Visible || part.ActualWidth <= 0 || part.ActualHeight <= 0)
        throw new InvalidOperationException(scene + ": " + part.GetType().Name + " is not shown.");
    var box = part.TransformToAncestor(shell).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));
    var left = PageAreaLeft(shell);
    if (box.Left < left - 0.5 || box.Top < -0.5 || box.Right > shell.ActualWidth + 0.5 || box.Bottom > shell.ActualHeight + 0.5)
        throw new InvalidOperationException(scene + ": " + part.GetType().Name + " at " + box + " leaves the page area (x " + left
            + " to " + shell.ActualWidth + ", " + shell.ActualHeight + " high).");
}

// The page area's left edge in <shell>'s own units (the rail's right edge): the pages' host (Pages), measured in the laid-out shell as
// EDGE-CHECK measures the live page, so a page part right of x 0 but over the rail is seen leaving it.
static double PageAreaLeft(ShellView shell) => BoxIn((FrameworkElement)shell.FindName("Pages"), shell).Left;

// What a language pick does in the app: the table first, then every view re-texts.
static void Switch(ShellView shell, string language)
{
    UiLanguage.Use(language);
    shell.ApplyLanguage();
}

// The known murder code (266) opened with Düzelt, a different code typed, and a save that failed.
static void EditWithError(ShellView shell)
{
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[2], PreviewData.CreateStore(_ => "disk dolu"));
    shell.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    shell.Live.Code.Input!.Load("267");
    shell.Live.Code.TrySave();
    if (shell.Live.Code.Parts.ErrorLine.Visibility != Visibility.Visible)
        throw new InvalidOperationException("EditWithError: the failed save shows no error line.");
}

static IEnumerable<(string Name, Action<ShellView> Build)> LiveScenes()
{
    yield return ("scene-lobby", s => s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive)));
    yield return ("scene-closed", s => s.Live.Render(LiveScreen.For(false, true, GameScene.Closed, TrialState.Inactive)));
    // A stored code that does not parse in its trial's format (Decoder) shows raw.
    yield return ("trial-known-raw", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[12], RawStore()));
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
    foreach (var scene in PrisonScenes()) yield return scene;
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
            foreach (var suffix in new[] { "", "-d6", "-d7", "-m" })
                yield return "trial-" + kind + "-decoder-" + trial + suffix;
}

// CODE-CHECK: the 24 Decoder scenes (and the 4 seedless saved vault Decoder ones; -m is the Modern shell's) in every language, each
// on a fresh shell in the scene's theme. Prints one line per scene and language and returns the number of BAD lines (the caller
// throws after the whole run). Writes no PNG.
static int CodeChecks(string localesFolder)
{
    var scenes = Scenes().ToDictionary(scene => scene.Name, scene => scene.Build, StringComparer.Ordinal);
    var bad = 0;
    var names = DecoderSceneNames().Concat(new[] { "trial-seedless-saved-decoder-mhs", "trial-seedless-saved-decoder-mhs-d6", "trial-seedless-saved-decoder-mhs-d7", "trial-seedless-saved-decoder-mhs-m" }).ToList();
    foreach (var name in names)
        foreach (var language in Locales.All)
        {
            Art.LocalesFolder = localesFolder;
            UiLanguage.Use(language);
            var shell = Shells.New(ThemeOf(name));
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
            Shells.LetGo();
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
    if (stamp.Part is CodeStamp { Look: CodeLook.Glass } glass)
    {
        // The Glass stamp is a pill, read by its own box: inside the live page and clear of every ink box.
        var pill = glass.Pill.TransformToAncestor(live).TransformBounds(new Rect(0, 0, glass.Pill.ActualWidth, glass.Pill.ActualHeight));
        if (pill.Left < -0.5 || pill.Top < -0.5 || pill.Right > whole.Right + 0.5 || pill.Bottom > whole.Bottom + 0.5)
            return "the stamp's pill " + pill + " lies outside the live page " + whole;
        foreach (var (part, box, role) in all.Where(a => a.Role == CodeRole.Ink))
        {
            var cut = Rect.Intersect(pill, box);
            if (!cut.IsEmpty && cut.Width * cut.Height > 0.5) return "the stamp's pill " + pill + " covers ink " + part.GetType().Name + " at " + box;
        }
    }
    else if (stamp.Part is not null)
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

// EFFECT-BUDGET over the live page's -m scenes and the candidates card's (ModernPageChecks.Effects). Returns the number of BAD lines.
static int EffectChecks(string localesFolder) =>
    ModernPageChecks.Effects(localesFolder, Scenes().Concat(CandidateDesignScenes()).Where(scene => ThemeOf(scene.Name) == AppTheme.Modern));

// LOOK-CHECK: the Glass code look on a Modern shell. One line per -m scene of Scenes(): the shown code parts, strip and back bar hold
// no banned texture and no effect (Motion's hover glow on a button apart), their texts are Glass inks, the stamp is its pill alone and the code section's buttons are the
// Modern ones; then "glass-covers-every-part" (every App part that takes a code look is read by those lines and was drawn in one),
// "control" (a Dark part must be reported), "art" (a Modern live view asks for none of those textures) and the
// geometry lines of the code area (within 0.5 px). Returns the
// number of BAD lines (the caller throws after the whole run). Writes no PNG.
static int LookChecks(string localesFolder)
{
    // The code formats and the candidates card: each is read where it shows, with everything under it.
    var glassFormats = new HashSet<Type>
    {
        typeof(RawCodeDisplay), typeof(MurderInput), typeof(MurderDisplay), typeof(BroadcastInput), typeof(BroadcastDisplay),
        typeof(BeguileInput), typeof(BeguileDisplay), typeof(DecoderInput), typeof(DecoderDisplay), typeof(TruthInput),
        typeof(TruthDisplay), typeof(CandidateCard),
    };
    // The parts every format shares, read by name in SceneProblem.
    var sharedParts = new HashSet<Type> { typeof(CodeHeader), typeof(CodeStamp), typeof(VoteRow), typeof(NoCodePanel) };
    // The looked parts the scene lines met: a format, or a part inside one.
    var drawnParts = new HashSet<Type>();
    // The textures of the Dark and Paper looks: none of them is drawn in the Glass look.
    var textures = new[]
    {
        ArtNames.BlackveilMedium, ArtNames.ListBackgroundDouble, ArtNames.PhotoFrame, ArtNames.Clip, ArtNames.TagBase, ArtNames.StateDigitBase,
        ArtNames.BaseButton, ArtNames.LevekupStamp, ArtNames.BaseMenuSlide, ArtNames.ProgramSticker, ArtNames.NewspaperPaper,
        ArtNames.ScratchesTape, ArtNames.Grain, ArtNames.PageBackground,
    };
    // The textures the app asks for smaller than they are (ArtWidths), at that width: an image of its own beside the native one.
    var smaller = new[] { (ArtNames.ListBackgroundDouble, 990), (ArtNames.LevekupStamp, 174), (ArtNames.Grain, 720) };
    static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    // The Glass text inks, and white on the accent (Ruling).
    var inks = new[] { "#ECECEF", "#B8FFFFFF", "#8CFFFFFF", "#E5484D", "#F5A524", "#5FBF6A", "#FFFFFF" }.Select(Hex).ToHashSet();
    // A Glass part dims by its brush's alpha, which two texts alone may do: the idle "?" of an empty screen (faint at 0.82) and the label
    // of a dimmed broadcast key (ink, white and amber at 0.4).
    // The "?" of a blank Win the Truth screen is fainter (faint at 0.55).
    var idleHints = new[] { "#73FFFFFF", "#4DFFFFFF" }.Select(Hex).ToHashSet();
    var dimmedInks = new[] { "#66ECECEF", "#66FFFFFF", "#66F5A524" }.Select(Hex).ToHashSet();
    // A dimmed broadcast key's face is filled with the key face or the accent at 0.4 of its alpha.
    static bool OnDimmedKey(TextBlock label)
    {
        if (label.Parent is not Border { Background: SolidColorBrush { Color.A: 0x0A or 0x66 } }) return false;
        for (DependencyObject? node = label; node is not null; node = VisualTreeHelper.GetParent(node))
            if (node is BroadcastPanel) return true;
        return false;
    }
    var bad = 0;
    void Line(string name, Func<string?> check)
    {
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use(Locales.Turkish);
        string? reason;
        try
        {
            reason = check();
        }
        catch (Exception e)
        {
            reason = "threw " + e.GetType().Name + ": " + e.Message;
        }
        if (reason is null) Console.WriteLine("LOOK-CHECK ok " + name);
        else
        {
            bad++;
            Console.WriteLine("LOOK-CHECK BAD " + name + " " + reason);
        }
        Shells.LetGo();
    }
    static ShellView Laid(Action<ShellView> build)
    {
        var shell = Shells.New(AppTheme.Modern);
        build(shell);
        LayOut(shell);
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
        LayOut(shell);
        return shell;
    }
    static ModernLayout Layout(ShellView shell) => Descendants(shell.Live).OfType<ModernLayout>().Single();

    // The first thing under <root> that the Glass look does not draw, or null. Hidden subtrees are not read, nor the player's badge
    // (<skip>, drawn by no look).
    string? Problem(FrameworkElement root, UIElement? skip)
    {
        var art = new Dictionary<ImageSource, string>();
        foreach (var name in textures)
            if (Art.Image(name) is { } image) art[image] = name;
        foreach (var (name, width) in smaller)
            if (Art.Image(name, width) is { } image) art[image] = name;
        string? Texture(object? value) =>
            (value is ImageBrush brush ? brush.ImageSource : value as ImageSource) is { } source && art.TryGetValue(source, out var name) ? name : null;
        string? Ink(Brush? brush, TextBlock of) =>
            brush is SolidColorBrush solid && (solid.Color.A == 0 || inks.Contains(solid.Color)
                // The "?" itself, and the same block with nothing in it (the cell under the caret draws no letter).
                || (idleHints.Contains(solid.Color) && (of.Text == WindowText.MurderUnknown || of.Text.Length == 0))
                || (dimmedInks.Contains(solid.Color) && OnDimmedKey(of)))
                ? null : brush is SolidColorBrush other ? other.Color.ToString() : brush?.GetType().Name ?? "none";
        static IEnumerable<System.Windows.Documents.Run> Runs(System.Windows.Documents.InlineCollection inlines)
        {
            foreach (var inline in inlines)
                if (inline is System.Windows.Documents.Run run) yield return run;
                else if (inline is System.Windows.Documents.Span span)
                    foreach (var inner in Runs(span.Inlines)) yield return inner;
        }
        var open = new Stack<DependencyObject>();
        open.Push(root);
        while (open.Count > 0)
        {
            var node = open.Pop();
            if (node is UIElement element)
            {
                if (element.Visibility != Visibility.Visible || ReferenceEquals(element, skip)) continue;
                var at = element.GetType().Name;
                // Motion's hover glow (a shadow with no depth on a button's Feedback part) stays in every look.
                var glow = element is Border { Name: "Feedback", TemplatedParent: Button button } && Motion.GetFeedback(button) != Feedback.None
                    && element.Effect is System.Windows.Media.Effects.DropShadowEffect { ShadowDepth: 0, BlurRadius: 12 };
                if (element.Effect is { } effect && !glow) return at + " has a " + effect.GetType().Name;
                // A code format draws in software: no opacity mask and no element with children at an opacity between 0 and 1.
                if (glassFormats.Contains(root.GetType()) && element.OpacityMask is not null) return at + " has an opacity mask";
                if (glassFormats.Contains(root.GetType()) && element.Opacity is > 0 and < 1 && VisualTreeHelper.GetChildrenCount(element) > 0)
                    return at + " is a group at opacity " + element.Opacity.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var drawn = new[]
                {
                    (element as Image)?.Source,
                    (object?)element.OpacityMask,
                    (element as Panel)?.Background, (element as Border)?.Background, (element as Control)?.Background,
                    (element as TextBlock)?.Background, (element as System.Windows.Shapes.Shape)?.Fill,
                };
                foreach (var value in drawn)
                    if (Texture(value) is { } texture) return at + " draws " + texture;
                if (element is TextBlock text)
                {
                    if (Ink(text.Foreground, text) is { } colour) return "'" + text.Text + "' is inked " + colour;
                    foreach (var run in Runs(text.Inlines))
                        if (Ink(run.Foreground, text) is { } runColour) return "the run '" + run.Text + "' is inked " + runColour;
                }
                if (element is CodeStamp stamp && stamp.Children.Cast<UIElement>().Where(c => c.Visibility == Visibility.Visible).ToList() is var shown
                    && (shown.Count != 1 || !ReferenceEquals(shown[0], stamp.Pill)))
                    return "the stamp shows " + shown.Count + " children, not its pill alone";
            }
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) open.Push(VisualTreeHelper.GetChild(node, i));
        }
        return null;
    }

    string? SceneProblem(ShellView shell)
    {
        var live = shell.Live;
        var parts = live.Code.Parts;
        var layout = Layout(shell);
        var read = new List<(string What, FrameworkElement? Part)>
        {
            ("the header", parts.Header), ("the stamp", parts.Stamp), ("the vote row", parts.Votes), ("the no-code panel", parts.NoCode),
            ("Kaydet", parts.SaveButton), ("Temizle", parts.ClearButton), ("Düzelt", parts.EditButton), ("the source line", parts.OwnLine),
            ("the error line", parts.ErrorLine), ("the REF entry", live.Ref.View),
            ("the strip", ((Border)layout.FindName("StripHost")).Child as FrameworkElement),
            ("the back bar", ((Border)layout.FindName("BackHost")).Child as FrameworkElement),
        };
        foreach (var (what, part) in new (string, UIElement?)[] { ("the saved code", parts.Display), ("the input", parts.Input), ("the candidates card", parts.Candidates) })
            if (part is FrameworkElement format && glassFormats.Contains(format.GetType())) read.Add((what, format));
        foreach (var (what, part) in read)
            if (part is not null && Shown(part, live) && Problem(part, parts.Badge) is { } problem) return what + ": " + problem;
        // Every shown part that takes a code look is one of those read above, or lies inside one.
        foreach (var part in Descendants(live).OfType<FrameworkElement>().Where(e => e is ILookable && Shown(e, live)))
        {
            var held = false;
            for (DependencyObject? node = part; node is not null && !held; node = VisualTreeHelper.GetParent(node))
                held = read.Any(r => ReferenceEquals(r.Part, node));
            if (!held) return part.GetType().Name + " is shown and not read";
            drawnParts.Add(part.GetType());
        }
        var area = (FrameworkElement)layout.Code;
        foreach (var (what, button, key) in new (string, Button, string)[]
            { ("Kaydet", parts.SaveButton, "GlassPrimary"), ("Temizle", parts.ClearButton, "GlassSecondary"), ("Düzelt", parts.EditButton, "GlassSecondary") })
            if (Shown(button, live) && !ReferenceEquals(button.Style, area.Resources[key])) return what + "'s style is not " + key;
        return null;
    }

    var scenes = Scenes().ToDictionary(scene => scene.Name, scene => scene.Build, StringComparer.Ordinal);
    // The candidates card's scenes are not among Scenes().
    foreach (var (name, build) in scenes.Select(scene => (scene.Key, scene.Value)).Concat(CandidateDesignScenes())
        .Where(scene => ThemeOf(scene.Item1) == AppTheme.Modern))
        Line(name, () => SceneProblem(Laid(build)));
    Line("glass-covers-every-part", () =>
    {
        var parts = typeof(ILookable).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ILookable).IsAssignableFrom(t)).ToHashSet();
        if (parts.Count <= glassFormats.Count) return "only " + parts.Count + " parts take a code look";
        var unknown = glassFormats.Concat(sharedParts).Where(t => !parts.Contains(t)).Select(t => t.Name).ToList();
        if (unknown.Count > 0) return "no part that takes a code look: " + string.Join(", ", unknown);
        var unread = parts.Where(t => !drawnParts.Contains(t)).Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
        return unread.Count == 0 ? null : "in no scene: " + string.Join(", ", unread);
    });
    Line("control", () =>
    {
        _ = Shells.New(AppTheme.Modern);
        var dark = new RawCodeDisplay("8008");
        dark.SetLook(CodeLook.Dark);
        if (Problem(dark, null) is null) return "a RawCodeDisplay in the Dark look is not reported";
        // A dim ink on a text that is neither the idle "?" nor a dimmed key's label is reported.
        var glass = new RawCodeDisplay("8008");
        glass.SetLook(CodeLook.Glass);
        if (Problem(glass, null) is { } clean) return "a Glass RawCodeDisplay: " + clean;
        foreach (var dim in dimmedInks.Concat(idleHints))
        {
            var text = Descendants(glass).OfType<TextBlock>().First();
            text.Foreground = new SolidColorBrush(dim);
            foreach (var run in text.Inlines.OfType<System.Windows.Documents.Run>()) run.Foreground = text.Foreground;
            if (Problem(glass, null) is null) return "a code inked " + dim + " is not reported";
        }
        return null;
    });

    // Under Modern the live view asks for none of these (the Outlast looks draw them), so it holds none in memory. Read per state: the
    // constructors of a live view's parts (a second one, built after the shell, whose other pages are not counted), then what the
    // shell's own live view asks for while the state is shown.
    Line("art", () =>
    {
        static void Read(ShellView shell)
        {
            LayOut(shell);
            shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
            LayOut(shell);
        }
        static (ShellView Shell, List<string> Asked) Asked(AppTheme theme, Action<ShellView> build)
        {
            var shell = Shells.New(theme);
            Art.ClearImages();
            _ = new LiveView();
            build(shell);
            Read(shell);
            return (shell, Art.AskedImages.ToList());
        }
        static void LastView(ShellView shell, LastTrial last, AnswerStore? store = null)
        {
            Lobby(shell, last, store);
            Read(shell);
            Click(shell, WindowText.ShowLastTrial);
            Read(shell);
        }
        var raw = scenes["trial-known-raw-m"];
        if (!Asked(AppTheme.Outlast, raw).Asked.Contains(ArtNames.ListBackgroundDouble))
            return "control: an Outlast shell does not ask for " + ArtNames.ListBackgroundDouble;
        Shells.LetGo();
        var states = new List<(string Name, Action<ShellView> Build)>
        {
            ("the lobby", s => Lobby(s, PreviewData.Last("978978"))),
            ("the last trial view, a raw code", s => LastView(s, CodeFormats.Last("MHS_MT01", "282282", "Normal"), RawStore())),
            ("the last trial view, closed", s =>
            {
                LastView(s, CodeFormats.Last("MHS_MT01", "282282", "Normal"), RawStore());
                Click(s, WindowText.Back);
            }),
            ("the last trial view, a murder code", s => LastView(s, PreviewData.Last("978978"))),
        };
        foreach (var name in new[]
        {
            "trial-nocode", "trial-known-raw", "trial-known-murder", "trial-entry-murder", "trial-known-broadcast", "trial-entry-broadcast",
            "trial-known-beguile", "trial-entry-beguile", "trial-known-truth", "trial-entry-truth", "trial-known-decoder-mhs",
            "trial-entry-decoder-mhs",
        })
            states.Add((name + "-m", scenes[name + "-m"]));
        states.AddRange(CandidateScenes().Where(scene => scene.Name is "trial-candidates-murder" or "trial-candidates-broadcast-two"));
        var found = new List<string>();
        foreach (var (name, build) in states)
        {
            var (shell, asked) = Asked(AppTheme.Modern, build);
            var loaded = asked.Intersect(textures).OrderBy(art => art, StringComparer.Ordinal).ToList();
            if (loaded.Count > 0) found.Add(name + " asks for " + string.Join(", ", loaded));
            Shells.LetGo();
        }
        return found.Count == 0 ? null : string.Join("; ", found);
    });

    static Rect Box(FrameworkElement part, Visual root) => part.TransformToAncestor(root).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));
    static bool Near(double a, double b) => Math.Abs(a - b) <= 0.5;
    static string At(Rect box) => FormattableString.Invariant($"({box.Left:0.##}, {box.Top:0.##}, {box.Width:0.##} x {box.Height:0.##})");

    // Kaydet disabled, then enabled by the last digit: its Feedback border's colours, its label's ink and its opacity.
    Line("save-disabled", () =>
    {
        var shell = Laid(s =>
        {
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[3]);
            s.Live.Code.Input!.HandleKey(Key.D4);
            s.Live.Code.Input!.HandleKey(Key.D1);
        });
        var save = shell.Live.Code.Parts.SaveButton;
        string? Drawn(bool enabled, string back, string edge, string ink)
        {
            if (save.IsEnabled != enabled) return "Kaydet is " + (save.IsEnabled ? "enabled" : "disabled");
            if (save.Template.FindName("Feedback", save) is not Border part) return "Kaydet has no Feedback border";
            // The label is the button's Content, so it inherits from the button and not from the border: it is read itself.
            if (save.Content is not TextBlock label) return "Kaydet's content is not a label";
            var (fill, line, text) = ((part.Background as SolidColorBrush)?.Color, (part.BorderBrush as SolidColorBrush)?.Color,
                (label.Foreground as SolidColorBrush)?.Color);
            if (fill != Hex(back) || line != Hex(edge) || text != Hex(ink)) return "Kaydet is drawn " + fill + " / " + line + " / " + text + ", not " + back + " / " + edge + " / " + ink;
            for (DependencyObject? node = part; node is UIElement ui; node = VisualTreeHelper.GetParent(node))
            {
                if (ui.Opacity != 1) return "Kaydet is drawn at opacity " + ui.Opacity + " (" + ui.GetType().Name + ")";
                if (ReferenceEquals(node, save)) break;
            }
            return null;
        }
        if (Drawn(false, "#14FFFFFF", "#31FFFFFF", "#8CFFFFFF") is { } disabled) return "two digits: " + disabled;
        shell.Live.Code.Input!.HandleKey(Key.D2);
        LayOut(shell);
        return Drawn(true, "#E5484D", "#E5484D", "#FFFFFF") is { } full ? "three digits: " + full : null;
    });

    // A Modern murder pad key: the hit area 50 x 42 at a 52 pitch, its face 46 x 42 in the middle; a click in the hit area beside the
    // face still types the digit.
    Line("murder-pad-gap", () =>
    {
        var shell = Laid(scenes["trial-entry-murder-m"]);
        var input = (MurderInput)shell.Live.Code.Input!;
        var keys = ((Panel)input.FindName("PadPanel")).Children.OfType<Border>().ToList();
        if (keys.Count != 10) return keys.Count + " keys";
        for (var i = 0; i < keys.Count; i++)
        {
            var box = Box(keys[i], input);
            if (!Near(box.Width, 50) || !Near(box.Height, 42)) return "key " + i + "'s hit area is " + At(box);
            if (i > 0 && !Near(box.Left - Box(keys[i - 1], input).Left, 52)) return "key " + i + " is not 52 right of the one before it";
            if (keys[i].Child is not Border face) return "key " + i + " has no face of its own";
            var inner = Box(face, input);
            if (!Near(inner.Width, 46) || !Near(inner.Height, 42) || !Near(inner.Left - box.Left, 2) || !Near(inner.Top, box.Top))
                return "key " + i + "'s face " + At(inner) + " is not 46 x 42 in the middle of " + At(box);
            if (face.Background is null || face.BorderThickness.Left != 1) return "key " + i + "'s face draws no fill or edge";
            if (keys[i].BorderThickness.Left != 0 || keys[i].Background is not SolidColorBrush { Color.A: 0 }) return "key " + i + "'s hit area draws something";
        }
        input.Clear();
        var seventh = Box(keys[7], input);
        var hit = VisualTreeHelper.HitTest(input, new Point(seventh.Left + 1, seventh.Top + seventh.Height / 2))?.VisualHit;
        if (!ReferenceEquals(hit, keys[7])) return "1 px inside key 7's hit area lies " + (hit?.GetType().Name ?? "nothing");
        keys[7].RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseDownEvent });
        return input.Draft?.StartsWith('7') == true ? null : "the click typed '" + input.Draft + "', not 7";
    });

    // A Modern decoder entry: each station is 184 (186 without a sign) wide and 196 (156) high, and its TV and its counter strip
    // are one frame each, the only drawn edge around their content (#33FFFFFF over the inset's #40000000, radius 8).
    Line("decoder-one-frame", () =>
    {
        foreach (var name in new[] { "trial-entry-decoder-mhs-m", "trial-entry-decoder-chj2-m", "trial-entry-decoder-mh-m" })
        {
            var shell = Laid(scenes[name]);
            var stations = VisualDescendants(shell.Live.Code.Parts.Input!).OfType<DecoderStation>().ToList();
            if (stations.Count == 0) return name + ": no station";
            foreach (var station in stations)
            {
                var high = station.Width == 184 ? 196 : 156;
                if (!Near(station.ActualHeight, high)) return name + ": a station is " + station.ActualHeight + " high, not " + high;
                foreach (var (what, height) in new[] { ("TV", 68), ("counter", 56) })
                {
                    var frames = VisualDescendants(station).OfType<Border>().Where(b => b.Width == 148 && b.Height == height).ToList();
                    if (frames.Count != 1) return name + ": " + frames.Count + " " + what + " frames in a station";
                    var edged = VisualDescendants(frames[0]).OfType<Border>().Prepend(frames[0])
                        .Where(b => b.ActualWidth >= 100 && b.BorderThickness.Left > 0 && b.BorderBrush is SolidColorBrush { Color.A: > 0 }).ToList();
                    if (edged.Count != 1 || !ReferenceEquals(edged[0], frames[0])) return name + ": the " + what + " draws " + edged.Count + " edges around its content";
                    var colour = ((SolidColorBrush)frames[0].BorderBrush).Color;
                    if (colour != Hex(VisualReading.Over("#40000000", "#33FFFFFF")) || frames[0].CornerRadius.TopLeft != 8)
                        return name + ": the " + what + "'s edge is " + colour + " at radius " + frames[0].CornerRadius.TopLeft;
                }
            }
            Shells.LetGo();
        }
        return null;
    });

    // The Glass parts' sizes (the value sheet) at 100 and 150 %, at most one device pixel off.
    Line("glass-sizes", () =>
    {
        _ = Shells.New(AppTheme.Modern);
        using var perMonitor = DpiScope.PerMonitor();
        var off = new List<string>();
        foreach (var scale in new[] { 1.0, 1.5 })
        {
            var drawn = new List<string>();
            static T Glass<T>(T part, double scale) where T : FrameworkElement, ILookable
            {
                part.SetLook(CodeLook.Glass);
                var host = new Grid { UseLayoutRounding = true };
                VisualTreeHelper.SetRootDpi(host, new DpiScale(scale, scale));
                host.Children.Add(part);
                host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                host.Arrange(new Rect(host.DesiredSize));
                host.UpdateLayout();
                if (DpiScope.Stray(host, scale) is { } stray) throw new InvalidOperationException(stray.GetType().Name + " is not at " + scale);
                return part;
            }
            void Size(string what, FrameworkElement part, double? width, double height)
            {
                drawn.Add(FormattableString.Invariant($"{what} {part.ActualWidth:0.##} x {part.ActualHeight:0.##}"));
                if ((width is { } w && Math.Abs(part.ActualWidth - w) * scale > 1.001) || Math.Abs(part.ActualHeight - height) * scale > 1.001)
                    off.Add(FormattableString.Invariant($"at {scale * 100} % the {what} is {part.ActualWidth:0.##} x {part.ActualHeight:0.##}"));
            }
            static FrameworkElement Named(DependencyObject root, string type) => VisualDescendants(root).OfType<FrameworkElement>().First(e => e.GetType().Name == type);
            Size("machine", Named(Glass(new MurderInput(), scale), "MurderMachine"), 150, 156);
            Size("monitor", Named(Glass(new BeguileInput(), scale), "BeguileMonitor"), 150, 156);
            var broadcast = Glass(new BroadcastInput(), scale);
            var panel = (BroadcastPanel)Named(broadcast, "BroadcastPanel");
            Size("broadcast panel", panel, 660, 230);
            Size("key face", VisualDescendants(panel).OfType<Border>().First(b => b.Child is TextBlock), 40, 58);
            Size("slot", (FrameworkElement)((Panel)broadcast.FindName("SlotsPanel")).Children[0], null, 38);
            Console.WriteLine(FormattableString.Invariant($"LOOK-CHECK sizes at {scale * 100} %: ") + string.Join(", ", drawn));
        }
        return off.Count == 0 ? null : string.Join("; ", off);
    });

    // An edge of a Glass part lies over its own fill, as in the approved pictures (LookTokens). Each part alone on a flat ground, drawn at
    // 200 %: the pixel in the middle of its left edge against the sum of the value sheet's colours, within 2 levels.
    Line("glass-edges", () =>
    {
        _ = Shells.New(AppTheme.Modern);
        var ground = Hex("#7C827C");
        var off = new List<string>();
        static (double R, double G, double B) Over((double R, double G, double B) under, Color top)
        {
            var a = top.A / 255.0;
            return (top.R * a + under.R * (1 - a), top.G * a + under.G * (1 - a), top.B * a + under.B * (1 - a));
        }
        static T Glass<T>(T part) where T : ILookable
        {
            part.SetLook(CodeLook.Glass);
            return part;
        }
        // <part> lies in <whole>; <layers> are the colours under its edge, from the ground up, the edge itself last.
        void Edge(string what, FrameworkElement whole, Func<FrameworkElement> part, params string[] layers)
        {
            var host = new Grid { Background = new SolidColorBrush(ground), UseLayoutRounding = true };
            whole.HorizontalAlignment = HorizontalAlignment.Left;
            whole.VerticalAlignment = VerticalAlignment.Top;
            host.Children.Add(whole);
            host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            host.Arrange(new Rect(host.DesiredSize));
            host.UpdateLayout();
            host.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
            host.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(host.ActualWidth * 2), (int)Math.Ceiling(host.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(host);
            var box = Box(part(), host);
            var pixel = new byte[4];
            bitmap.CopyPixels(new Int32Rect((int)Math.Round(box.Left * 2) + 1, (int)Math.Round((box.Top + box.Height / 2) * 2), 1, 1), pixel, 4, 0);
            var sum = layers.Aggregate(((double)ground.R, (double)ground.G, (double)ground.B), (under, top) => Over(under, Hex(top)));
            if (Math.Abs(pixel[2] - sum.Item1) > 2 || Math.Abs(pixel[1] - sum.Item2) > 2 || Math.Abs(pixel[0] - sum.Item3) > 2)
                off.Add(FormattableString.Invariant($"{what} is ({pixel[2]}, {pixel[1]}, {pixel[0]}), not ({sum.Item1:0}, {sum.Item2:0}, {sum.Item3:0})"));
        }
        static FrameworkElement Machine(DependencyObject root) => VisualDescendants(root).OfType<FrameworkElement>().First(e => e.GetType().Name == "MurderMachine");
        var pad = Glass(new MurderInput());
        Edge("a key", pad, () => (FrameworkElement)((Border)((Panel)pad.FindName("PadPanel")).Children[0]).Child, "#1AFFFFFF", "#24FFFFFF");
        var plate = Glass(new MurderDisplay());
        Edge("a plate", plate, () => Machine(plate), "#610A0A0C", "#17FFFFFF");
        var inset = Glass(new MurderDisplay());
        Edge("an inset", inset, () => VisualDescendants(Machine(inset)).OfType<Border>().First(b => b.Width == 114), "#610A0A0C", "#40000000", "#33FFFFFF");
        var button = new Button { Width = 120, Height = 40 };
        button.SetResourceReference(FrameworkElement.StyleProperty, "SecondaryButton");
        Edge("a secondary button", button, () => button, "#14FFFFFF", "#1FFFFFFF");
        var card = new Border { Width = 120, Height = 60, Style = (Style)new ModernLayout().Resources["GlassCard"] };
        Edge("an info card", card, () => card, "#610A0A0C", "#17FFFFFF");
        // The broadcast panel's edge is laid over a frame that fills under it: the same sum by another road.
        var broadcast = new BroadcastPanel(null);
        broadcast.SetLook(CodeLook.Glass);
        Edge("the broadcast panel", broadcast, () => broadcast, "#610A0A0C", "#17FFFFFF");
        // A decoder station's and its keypad's edge likewise; the station's TV and a truth card's screen are insets in a plate.
        static DecoderStation Station()
        {
            var station = Glass(new DecoderStation(null, false));
            station.Show(null, new int?[] { null, null, null }, false, null, false);
            return station;
        }
        var plain = Station();
        Edge("a decoder station", plain, () => plain, "#610A0A0C", "#17FFFFFF");
        var tv = Station();
        Edge("a decoder's TV", tv, () => VisualDescendants(tv).OfType<Border>().First(b => b.Width == 148 && b.Height == 68),
            "#610A0A0C", "#40000000", "#33FFFFFF");
        var keypad = Glass(new PuzzleKeypad(KeypadFace.AmberTag, KeypadLayout.Vault));
        Edge("the decoder's keypad", keypad, () => keypad, "#610A0A0C", "#17FFFFFF");
        // The entry's first card is the active one, its screen the inset; the second is blank, its screen fainter.
        foreach (var (what, index, fill, line) in new[] { ("a truth screen", 0, "#40000000", "#33FFFFFF"), ("a blank truth screen", 1, "#23000000", "#1CFFFFFF") })
        {
            var truth = Glass(new TruthInput(4));
            Edge(what, truth, () => VisualDescendants(VisualDescendants(truth).Where(e => e.GetType().Name == "TruthCard").ElementAt(index))
                .OfType<Border>().First(b => b.Width == 50 && b.Height == 46), "#610A0A0C", fill, line);
        }
        return off.Count == 0 ? null : string.Join("; ", off);
    });

    Line("stamp-beside-header", () =>
    {
        foreach (var name in new[] { "trial-known-murder-m", "trial-known-decoder-mhs-m", "trial-known-beguile-m", "trial-known-truth-m", "trial-known-raw-m", "trial-entry-murder-m" })
        {
            var shell = Laid(scenes[name]);
            var parts = shell.Live.Code.Parts;
            var area = (FrameworkElement)Layout(shell).Code;
            var letters = VisualDescendants(parts.Header).OfType<TextBlock>().Where(t => Shown(t, shell.Live)).Select(t => Box(t, area))
                .Aggregate(Rect.Empty, (all, box) => Rect.Union(all, box));
            if (letters.IsEmpty) return name + ": the header shows no text";
            var row = Box(parts.Header, area);
            if (!Near(row.Height, 56) || !Near(letters.Top + letters.Height / 2, row.Top + 28)) return name + ": the label " + At(letters) + " is not centred on the 56 row " + At(row);
            if (name.Contains("-entry-", StringComparison.Ordinal))
            {
                if (Shown(parts.Stamp, shell.Live)) return name + ": the stamp shows in an entry";
                if (!Near(letters.Left + letters.Width / 2, 546)) return name + ": the label " + At(letters) + " is not centred on the area";
            }
            else
            {
                var pill = ((CodeStamp)parts.Stamp).Pill;
                if (!Shown(pill, shell.Live)) return name + ": no pill";
                var box = Box(pill, area);
                if (!Near(box.Height, 28) || pill.CornerRadius.TopLeft != 14) return name + ": the pill is " + At(box) + " with radius " + pill.CornerRadius.TopLeft;
                if (!Near(box.Left, letters.Right + 12)) return name + ": the pill " + At(box) + " is not 12 right of the label " + At(letters);
                if (!Near(box.Top + box.Height / 2, row.Top + 28)) return name + ": the pill " + At(box) + " is not centred on the 56 row " + At(row);
                if (!Near((letters.Left + box.Right) / 2, 546)) return name + ": the label and the pill are not centred on the area: " + At(letters) + " " + At(box);
            }
            Shells.LetGo();
        }
        return null;
    });

    Line("broadcast-side-column", () =>
    {
        // The player's own record (two lines in the 212 column) and the archive's (one line, with a vote row).
        foreach (var (meta, wrapped) in new (CodeMeta?, bool)[] { (null, true), (Sources.ArchiveDown, false) })
        {
            var shell = Laid(s => ShowSource(s, PreviewData.Cycle(Clock.Started)[4], meta));
            var what = wrapped ? "two lines: " : "one line: ";
            var parts = shell.Live.Code.Parts;
            var area = (FrameworkElement)Layout(shell).Code;
            var display = BroadcastPanelShown(shell, "broadcast-side-column");
            if (parts.OwnLine.ActualHeight > 24 != wrapped) return what + "the source line is " + parts.OwnLine.ActualHeight + " high";
            var panel = Box(FindLogical<BroadcastPanel>(display)!, area);
            var stamp = (CodeStamp)parts.Stamp;
            if (VisualTreeHelper.GetParent(stamp) is not FrameworkElement slot || !Near(slot.ActualHeight, 114)) return what + "the stamp is not in a 114 high slot";
            var (inSlot, pill) = (Box(slot, area), Box(stamp.Pill, area));
            if (!Near(pill.Left + pill.Width / 2, inSlot.Left + inSlot.Width / 2) || !Near(pill.Top + pill.Height / 2, inSlot.Top + 57))
                return what + "the pill " + At(pill) + " is not centred in its slot " + At(inSlot);
            if (!Near(inSlot.Top, panel.Top - 4)) return what + "the slot " + At(inSlot) + " does not start 4 above the panel " + At(panel);
            var edit = Box(parts.EditButton, area);
            if (!Near(edit.Bottom, panel.Bottom) || !Near(edit.Width, 212) || !Near(edit.Height, 42))
                return what + "Düzelt " + At(edit) + " does not end at the panel's bottom " + At(panel) + " at 212 x 42";
            Shells.LetGo();
        }
        return null;
    });

    Line("no-code-centred", () =>
    {
        var shell = Laid(scenes["trial-nocode-m"]);
        var parts = shell.Live.Code.Parts;
        if (!Shown(parts.NoCode, shell.Live)) return "no panel";
        var box = Box(parts.NoCode, (FrameworkElement)Layout(shell).Code);
        return Near(box.Left, 246) && Near(box.Top, 108) && Near(box.Width, 600) && Near(box.Height, 132) ? null : "the panel is at " + At(box) + ", not (246, 108, 600 x 132)";
    });
    TruthLookChecks(Line, Laid, scenes);
    return bad;
}

// LOOK-CHECK's lines of Win the Truth and the candidates card in the Glass look: the switcher's neutral indicator, every room name
// whole in every language (the chips, the entry's cards, the saved cards), and the card's column with Kaydet inside the code area.
static void TruthLookChecks(Action<string, Func<string?>> line, Func<Action<ShellView>, ShellView> laid, Dictionary<string, Action<ShellView>> scenes)
{
    static string Hex(Brush? brush) => brush is SolidColorBrush solid ? solid.Color.ToString() : brush?.GetType().Name ?? "none";
    static void Again(ShellView shell)
    {
        LayOut(shell);
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
        LayOut(shell);
    }

    line("truth-switcher-neutral", () =>
    {
        var shell = laid(scenes["trial-entry-truth-m"]);
        var input = TruthEntry(shell, "truth-switcher-neutral");
        input.Clear();
        input.SelectSlot(0);
        input.PickSign("water");
        input.SelectSlot(1);
        Again(shell);
        var indicator = (Border)input.FindName("SegIndicator");
        if (Hex(indicator.Background) != "#29FFFFFF" || Hex(indicator.BorderBrush) != VisualReading.Over("#29FFFFFF", "#33FFFFFF") || indicator.BorderThickness.Left != 1
            || indicator.CornerRadius.TopLeft != 6 || indicator.Effect is not null)
            return "the indicator is " + Hex(indicator.Background) + " with a " + indicator.BorderThickness.Left + " px " + Hex(indicator.BorderBrush) + " edge";
        var label = VisualDescendants(input).OfType<TextBlock>().Single(t => t.Text == WindowText.TruthRound(1).ToUpper(Strings.Current.Culture));
        if (Hex(label.Foreground) != "#FFECECEF") return "the shown round's label is " + Hex(label.Foreground);
        return Hex(input.RoundCountInk(0)) == "#FFE5484D" ? null : "the partial round's count is " + Hex(input.RoundCountInk(0));
    });

    foreach (var language in Locales.All)
        line("truth-names-whole-" + language, () =>
        {
            UiLanguage.Use(language);
            var shell = laid(scenes["trial-entry-truth-m"]);
            var input = TruthEntry(shell, "truth-names-whole");
            // A chip's name is measured free and compared with the room inside its 1 px edge.
            var chips = 0;
            foreach (var text in VisualDescendants(input).OfType<TextBlock>().Where(t => TruthCode.Rooms.Any(room => room.Name == t.Text)))
            {
                if (VisualTreeHelper.GetParent(text) is not Border face) continue;
                var copy = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight };
                copy.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (copy.DesiredSize.Width > face.ActualWidth - 2)
                    return "the chip '" + text.Text + "' needs " + copy.DesiredSize.Width.ToString("0.#") + " of " + (face.ActualWidth - 2);
                chips++;
            }
            if (chips != TruthCode.Rooms.Count) return chips + " room chips read, not " + TruthCode.Rooms.Count;
            var rooms = TruthCode.Rooms.Select(room => room.Key).ToList();
            for (var i = 0; i < rooms.Count; i++)
            {
                input.SelectSlot(i % 4);
                input.PickRoom(rooms[i]);
                Again(shell);
                if (input.CutRooms.Count > 0) return "the entry's card cuts " + string.Join(", ", input.CutRooms);
            }
            Shells.LetGo();
            // Two saved codes of twelve entries each hold every room.
            foreach (var first in new[] { 0, rooms.Count - 12 })
            {
                var saved = "4|" + string.Join("|", Enumerable.Range(0, 3).Select(r =>
                    string.Join(" ", Enumerable.Range(0, 4).Select(d => rooms[first + 4 * r + d] + ".sleep." + (d + 1)))));
                var known = laid(s => ShowTrial(s, PreviewData.Trial("FPI_MT02", "Easy", "812812", Clock.Started), new AnswerStore(
                    AnswerTable.Empty.Put(new AnswerEntry("FPI_MT02", "812812", saved, "Easy", new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero))), _ => null)));
                if (known.Live.Code.Parts.Display is not TruthDisplay display) return "the saved code is not drawn as rounds";
                if (display.CutRooms.Count > 0) return "the saved cards cut " + string.Join(", ", display.CutRooms);
                Shells.LetGo();
            }
            return null;
        });

    line("candidates-column", () =>
    {
        // The murder notepad with its three digits typed: the card, Kaydet and Temizle in one column.
        var shell = laid(CandidateScenes().Single(scene => scene.Name == "trial-candidates-murder").Build);
        foreach (var key in new[] { Key.D1, Key.D1 }) shell.Live.Code.Input!.HandleKey(key);
        Again(shell);
        var parts = shell.Live.Code.Parts;
        if (!Shown(parts.Candidates, shell.Live) || !Shown(parts.SaveButton, shell.Live)) return "no card or no Kaydet";
        var area = (FrameworkElement)Descendants(shell.Live).OfType<ModernLayout>().Single().Code;
        Rect Box(FrameworkElement part) => part.TransformToAncestor(area).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));
        if (Math.Abs(parts.SaveButton.ActualHeight - 36) > 0.5 || Math.Abs(parts.ClearButton.ActualHeight - 36) > 0.5)
            return "Kaydet and Temizle are " + parts.SaveButton.ActualHeight + " and " + parts.ClearButton.ActualHeight + " high, not 36";
        return Box(parts.ClearButton).Bottom <= area.ActualHeight + 0.5 ? null
            : "Temizle ends at " + Box(parts.ClearButton).Bottom.ToString("0.#") + ", under the area's " + area.ActualHeight;
    });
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

// The owner, 2026-12-24: Exfiltrate the Prison takes the Beguile code. A saved one and an entry half done, both with a symbol in two
// places. --soon draws these too.
static IEnumerable<(string Name, Action<ShellView> Build)> PrisonScenes()
{
    yield return ("trial-known-prison", PrisonKnown);
    yield return ("trial-entry-prison", PrisonMidEntry);
}

static void PrisonKnown(ShellView shell)
{
    var store = new AnswerStore(PreviewData.CreateStore().Table.Put(
        new AnswerEntry("PFC_MT01", "396396", "crown crown moon club", "Hard", new DateTimeOffset(2026, 12, 24, 21, 0, 0, TimeSpan.Zero))), _ => null);
    ShowTrial(shell, PreviewData.Trial("PFC_MT01", "Hard", "396396", Clock.Started), store);
    if (shell.Live.Code.Parts.Display is not BeguileDisplay) throw new InvalidOperationException("trial-known-prison: the code is not on the Beguile monitors.");
}

// The crown on monitors 1 and 2, monitor 3 active.
static void PrisonMidEntry(ShellView shell)
{
    ShowTrial(shell, PreviewData.Trial("PFC_MT01", "Hard", "396396", Clock.Started));
    var input = shell.Live.Code.Input as BeguileInput ?? throw new InvalidOperationException("trial-entry-prison: the entry is not the Beguile input.");
    input.PickSymbol("crown");
    input.PickSymbol("crown");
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
            expected = "Spiral 736 · Skull 48_ · Triangle 139 · Sun ___ · Star ___";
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
            if (s.Live.Code.Parts.Display is not RawCodeDisplay)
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
    RunChecks("DECODER-CHECK", checks, localesFolder, AppTheme.Modern, "-m");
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
    // Spec 2026-12-22-season8-trials: a former free-text trial and an id the catalog does not know (the preview's NEW_MT01, on the seed
    // without a stored code) show the soon panel; the three Season 8 trials show their name, map and photo (Exfiltrate the Prison over its Beguile entry, the others over the panel).
    yield return ("trial-soon-ch", s => ShowTrial(s, PreviewData.Trial("CH_Trial", "Normal", "396396", Clock.Started)));
    yield return ("trial-soon-unknown", s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[1]));
    foreach (var scene in SoonKnownScenes()) yield return scene;
    yield return ("trial-season8-bl", s => ShowTrial(s, PreviewData.Trial("BL_Trial", "Hard", "396396", Clock.Started)));
    yield return ("trial-season8-pfc", s => ShowTrial(s, PreviewData.Trial("PFC_MT01", "Hard", "396396", Clock.Started)));
    yield return ("trial-season8-res", s => ShowTrial(s, PreviewData.Trial("RES_MT03", "Hard", "396396", Clock.Started)));
}

// Final fix wave, ruling 1(b): PF_Trial on seed 8008 with the community code 4601 added by Rook (no own code), in each design: the code
// shows read-only (the raw text, the stamp, the adder's line and the vote row, no Düzelt). --soon draws these too.
static IEnumerable<(string Name, Action<ShellView> Build)> SoonKnownScenes()
{
    yield return ("trial-soon-known-pf", SoonKnown);
    yield return ("trial-soon-known-pf-d6", s => { s.Live.SetDesign(DesignId.Design6); SoonKnown(s); });
    yield return ("trial-soon-known-pf-d7", s => { s.Live.SetDesign(DesignId.Design7); SoonKnown(s); });
}

static void SoonKnown(ShellView shell)
{
    var store = PreviewData.CreateStore();
    store.SetCommunity(CommunityCodes.Create("render", new (AnswerEntry, CodeMeta?)[]
    {
        (new AnswerEntry("PF_Trial", "8008", "4601", null, new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero)), Sources.ByNone),
    }, PreviewData.Contributors()));
    shell.Live.UseVotes(() => true, (trial, seed, _, pressed) => store.ApplyVote(trial, seed, pressed));
    ShowTrial(shell, PreviewData.Trial("PF_Trial", "Normal", "8008", Clock.Started), store);
}

// The Cycle state for SR_Trial (coming soon), found by id so a later state before it does not move it.
static TrialState SoonState() => PreviewData.Cycle(Clock.Started).Last(t => t.TrialId == "SR_Trial");

static TrialState LongestTitle() => PreviewData.Trial(
    TrialCatalog.Ids.OrderByDescending(id => TrialCatalog.TrialName(id).Length).ThenBy(id => id, StringComparer.Ordinal).First(),
    "Hard", "512512", Clock.Started);

// The preview store with a Vault (MHS_MT01) code that does not parse at 282282, the Cycle's [12]: Known shows it raw (RawCodeDisplay).
static AnswerStore RawStore() => new(PreviewData.CreateStore().Table.Put(
    new AnswerEntry("MHS_MT01", "282282", RawCode, "Normal", new DateTimeOffset(2026, 12, 6, 14, 32, 0, TimeSpan.Zero))), _ => null);

// SOON-CHECK ok|BAD <name> (spec 2026-12-22-season8-trials). A trial without a built code design, the eleven Soon catalog ids and an id the
// catalog does not know (ZZ_MT01), shows the soon panel and nothing to type in every design, seeded and seedless: no input, display or
// button, no ICodeInput in the live view, no snapshot, no quick-entry key, no code on the island (soon-every-pending-trial: seeds with no
// code). A former free-text trial's code stored for the run's real seed (own or community) shows read-only, with no Düzelt, entry, quick
// entry or REF; its seedless code and every draft stay stored and hidden; no key, tick or hidden button changes them (soon-stored-code-read-only).
// A designed trial's stored code that does not parse shows raw (raw-display-unparsable). The soon texts fit the panel in every language
// and design at 100 % and 150 % (soon-texts-fit, with its control). The Season 8 trials show their name, map and photo on the live card and
// the island (season8-named). Exfiltrate the Prison has the Beguile entry in every design, takes a symbol in two places and shows a stored
// code that is not four symbols raw (prison-takes-beguile). Returns the number of BAD lines.
static int SoonChecks(string localesFolder)
{
    var bad = 0;
    void Line(string name, Func<string?> check)
    {
        string? reason;
        try { reason = check(); }
        catch (Exception e) { reason = "threw " + e.GetType().Name + ": " + e.Message; }
        if (reason is null) Console.WriteLine("SOON-CHECK ok " + name);
        else
        {
            bad++;
            Console.WriteLine("SOON-CHECK BAD " + name + " " + reason);
        }
        Shells.LetGo();
    }
    ShellView Shell(string language, DesignId design, AppTheme theme = AppTheme.Outlast)
    {
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use(language);
        var shell = Shells.New(theme);
        shell.Live.SetDesign(design);
        return shell;
    }
    // m is a Modern shell, which draws one layout whatever the design.
    var designs = new[]
    {
        ("d5", DesignId.Design5, AppTheme.Outlast), ("d6", DesignId.Design6, AppTheme.Outlast), ("d7", DesignId.Design7, AppTheme.Outlast),
        ("m", DesignId.Design5, AppTheme.Modern),
    };
    var at = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    static TrialState Seeded(string id, string difficulty = "Normal") => PreviewData.Trial(id, difficulty, "396396", Clock.Started);
    static TrialState NoSeed(string id, string difficulty = "Normal") => PreviewData.Trial(id, difficulty, null, Clock.Started) with { RunStart = Clock.Started };

    // The eleven are the catalog's own Soon ids (the list cannot drift from it); ZZ_MT01 is an id the catalog does not know.
    var soonIds = new[] { "SR_Trial", "SRR_MT01", "SRR_MT03", "CH_Trial", "CHJ_MT01", "PSA_MT01", "SRR_MT02", "DTS_MT01", "PF_Trial", "RES_MT03", "BL_Trial" };
    Line("soon-ids-are-the-catalogs", () =>
    {
        var catalog = TrialCatalog.Ids.Where(id => PuzzleCatalog.For(id) == PuzzleFormat.Soon).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        return catalog.SequenceEqual(soonIds.OrderBy(id => id, StringComparer.Ordinal)) ? null : "the catalog's Soon ids are " + string.Join(",", catalog);
    });
    foreach (var id in soonIds.Append("ZZ_MT01"))
        foreach (var (suffix, design, theme) in designs)
            Line("soon-every-pending-trial " + id + " " + suffix, () =>
            {
                var shell = Shell(Locales.Turkish, design, theme);
                var store = PreviewData.CreateStore();
                if (IslandKeys.ModeKeys(QuickKind.Code, id).Count > 0) return "quick entry has mode keys for it";
                foreach (var run in new[] { Seeded(id), NoSeed(id) })
                {
                    var which = run.Seed is null ? "seedless: " : "seeded: ";
                    ShowTrial(shell, run, store);
                    LayOut(shell);
                    if (SoonPanelProblem(shell) is { } problem) return which + problem;
                    var fake = new FakeHotkeys();
                    var quick = new QuickEntry(fake, shell.Live);
                    quick.Update(true, run, null, Clock.Now);
                    if (quick.OpenKeyHeld || fake.Held.Count > 0) return which + "quick entry holds " + string.Join(",", fake.Held.Keys);
                    if (quick.Press(IslandKeys.OpenId, Clock.Now, true) || quick.View is not null) return which + "F1 opened a mode";
                    foreach (var showsStart in new[] { false, true })
                    {
                        var model = IslandModels.Build(shell.Live, store, new IslandTimers(), quick, run with { StartedAt = showsStart ? null : run.StartedAt },
                            PreviewData.Network, null, Clock.Now, showsStart);
                        if (model is null) return which + "the island has no model";
                        if (model.Kind != (showsStart ? IslandKind.Start : IslandKind.Compact) || model.Tiles is not null || model.CodeText is not null
                            || model.Symbols is not null || model.Chip is not null || model.OpenKey is not null)
                            return which + "the island shows " + model.Kind + " with a code '" + model.CodeText + "', a chip '" + model.Chip + "' or the key '" + model.OpenKey + "'";
                    }
                    quick.ReleaseAll();
                }
                return null;
            });

    // Final fix wave, ruling 1(b): PF_Trial (free text until Season 8) with an own seeded code, a community seeded code (added by Rook), an
    // own seedless code and a draft for each run. Each seeded code shows read-only (its raw text, the stamp, the source line and, for the
    // community code, its vote row; no Düzelt, no entry, a Known snapshot); the seedless run shows the soon panel. No key, Tab, F1, REF or
    // hidden Düzelt/Kaydet/Temizle changes anything; the island draws the code as a known raw code; the store and the drafts are kept, and
    // the Son imtihan strip and the lobby chip show the seeded codes as known.
    Line("soon-stored-code-read-only", () =>
    {
        var ownRun = Seeded("PF_Trial");
        var sharedRun = PreviewData.Trial("PF_Trial", "Normal", "8008", Clock.Started);
        var seedless = NoSeed("PF_Trial");
        var stored = new AnswerEntry("PF_Trial", "396396", "Taç 1, Kupa 5", "Normal", at);
        var own = new AnswerEntry("PF_Trial", "", "Taç 2, Kupa 6", null, at);
        var shared = new AnswerEntry("PF_Trial", "8008", "4601", null, at);
        var store = new AnswerStore(AnswerTable.Empty.Put(stored).Put(own), _ => null);
        store.SetCommunity(CommunityCodes.Create("render", new (AnswerEntry, CodeMeta?)[] { (shared, Sources.ByNone) }, PreviewData.Contributors()));
        var changes = 0;
        store.Saved += _ => changes++;
        store.Removed += _ => changes++;
        store.Cleared += () => changes++;
        var drafts = PreviewData.CreateDrafts(DraftTable.Empty.Put(ownRun.RunKey, "Taç 3", at).Put(sharedRun.RunKey, "46", at).Put(seedless.RunKey, "AB", at));
        foreach (var (suffix, design, theme) in designs)
            foreach (var (run, shown) in new (TrialState Run, AnswerEntry? Shown)[] { (ownRun, stored), (sharedRun, shared), (seedless, null) })
            {
                var where = suffix + " " + (run.Seed ?? "seedless") + ": ";
                var shell = Shell(Locales.Turkish, design, theme);
                shell.Live.UseVotes(() => true, (t, s, _, pressed) => store.ApplyVote(t, s, pressed));
                shell.Live.Bind(store, drafts);
                shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
                LayOut(shell);
                string? Problem() => shown is null ? SoonPanelProblem(shell) : ReadOnlyProblem(shell, shown, ReferenceEquals(shown, shared) ? Sources.ByNone : null);
                if (Problem() is { } problem) return where + problem;
                // Nothing a key, Tab, F1, a tick, a REF or a hidden button could reach does anything.
                var code = shell.Live.Code;
                code.Sync();
                foreach (var key in new[] { Key.D1, Key.D4, Key.A, Key.Back, Key.Delete, Key.Enter, Key.Escape })
                    if (code.HandleKey(key, ModifierKeys.None) || code.HandleQuickKey(key)) return where + key + " was taken";
                if (code.HandleQuickKey(Key.Tab)) return where + "Tab was taken";
                code.TrySave();
                code.UseRef(12);
                foreach (var button in new[] { code.Parts.EditButton, code.Parts.SaveButton, code.Parts.ClearButton })
                    button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                var fake = new FakeHotkeys();
                var quick = new QuickEntry(fake, shell.Live);
                foreach (var state in new[] { run, run with { EndedAt = Clock.Now } })
                {
                    quick.Update(true, state, null, Clock.Now);
                    if (quick.OpenKeyHeld || fake.Held.Count > 0) return where + "quick entry holds " + string.Join(",", fake.Held.Keys);
                    if (quick.Press(IslandKeys.OpenId, Clock.Now, true) || quick.View is not null) return where + "F1 opened a mode";
                }
                if (shell.Live.OpenRef()) return where + "a REF field opened";
                code.Sync();
                LayOut(shell);
                if (Problem() is { } after) return where + "after the keys, Tab, F1, the REF and the hidden buttons: " + after;
                // The island: the panel's run shows no code; a read-only code is a found raw code (folded onto the Compact pill later).
                var model = IslandModels.Build(shell.Live, store, new IslandTimers(), quick, run, PreviewData.Network, null, Clock.Now, false);
                if (shown is null)
                {
                    if (model is null || model.Kind != IslandKind.Compact || model.Tiles is not null || model.CodeText is not null || model.Symbols is not null || model.OpenKey is not null)
                        return where + "the island shows " + model?.Kind + " with '" + model?.CodeText + "'";
                }
                else
                {
                    var folded = IslandView.For(new IslandInput(run, PreviewData.Network, null, Clock.Now, shell.Live.Snapshot, store.Table) { Folded = true });
                    foreach (var (seen, kind) in new[] { (model, IslandKind.Found), (folded, IslandKind.Compact) })
                        if (seen is null || seen.Kind != kind || seen.CodeText != shown.Code || seen.Tiles is not null || seen.OpenKey is not null)
                            return where + "the island shows " + seen?.Kind + " with '" + seen?.CodeText + "', tiles " + (seen?.Tiles is not null) + " or the key '" + seen?.OpenKey + "'";
                }
                quick.ReleaseAll();
            }
        if (!Equals(store.Own.Find(stored), stored) || !Equals(store.Own.Find(own), own) || store.Own.Count != 2 || changes != 0)
            return "the own codes changed: " + string.Join(", ", store.Own.Entries.Select(e => e.Seed + "/" + e.Code)) + " (" + changes + " saves, removals or clears)";
        if (store.Table.Find("PF_Trial", "8008")?.Code != "4601") return "the community code is gone";
        if (drafts.Find(ownRun.RunKey) != "Taç 3" || drafts.Find(sharedRun.RunKey) != "46" || drafts.Find(seedless.RunKey) != "AB")
            return "the drafts are '" + drafts.Find(ownRun.RunKey) + "', '" + drafts.Find(sharedRun.RunKey) + "' and '" + drafts.Find(seedless.RunKey) + "'";
        // The lobby after each run: the strip and the island's chip show the seeded codes as known, the seedless run nothing.
        foreach (var (run, shown) in new (TrialState Run, AnswerEntry? Shown)[] { (ownRun, stored), (sharedRun, shared), (seedless, null) })
        {
            var last = new LastTrial(run with { EndedAt = Clock.Now }, PreviewData.Network);
            var line = LastTrialLine.For(last, store.Table, Clock.Now, run.Seed is null ? own : null);
            var lobby = IslandView.For(new IslandInput(TrialState.Inactive, PreviewData.Network, last, Clock.Now, null, store.Table) { LastRunEntry = run.Seed is null ? own : null });
            var chip = shown is null ? null : WindowText.IslandSavedChip;
            var codeLine = shown is null ? null : "Şifre: " + shown.Code;
            if (line.CodeLine != codeLine || lobby is not { Kind: IslandKind.Lobby } || lobby.SavedChip != chip)
                return (run.Seed ?? "seedless") + " in the lobby: the strip reads '" + line.CodeLine + "', the island is " + lobby?.Kind + " with the chip '" + lobby?.SavedChip + "'";
        }
        return null;
    });

    // The read-only scenes drawn by --soon show what they are meant to.
    foreach (var (name, build) in SoonKnownScenes().Append(("trial-soon-known-pf-m", SoonKnown)))
        Line(name, () =>
        {
            var shell = Shell(Locales.Turkish, DesignId.Design5, ThemeOf(name));
            build(shell);
            LayOut(shell);
            return ReadOnlyProblem(shell, new AnswerEntry("PF_Trial", "8008", "4601", null, at), Sources.ByNone);
        });

    // Review Focus 4: a Vault code that does not parse still shows, as its raw text.
    foreach (var (suffix, design, theme) in designs)
        Line("raw-display-unparsable " + suffix, () =>
        {
            var shell = Shell(Locales.Turkish, design, theme);
            ShowTrial(shell, PreviewData.Cycle(Clock.Started)[12], RawStore());
            LayOut(shell);
            if (shell.Live.Code.Parts.Display is not RawCodeDisplay display) return "Known is " + shell.Live.Code.Parts.Display?.GetType().Name + ", not the raw text";
            var text = Descendants(display).OfType<TextBlock>().SingleOrDefault()?.Text;
            if (text != RawCode) return "the raw display reads '" + text + "'";
            if (!Shown(display, shell) || display.ActualWidth <= 0) return "the raw display is not shown";
            return shell.Live.Code.Input is null ? null : "an input is open over the stored code";
        });

    // Review Focus 5: the soon texts fit the panel (no ellipsis, no glyph outside the plate, the plate inside the live page).
    foreach (var language in Locales.All)
        foreach (var (suffix, design, theme) in designs)
            foreach (var scale in new[] { 1.0, 1.5 })
                Line("soon-texts-fit " + language[..2] + " " + suffix + " " + (scale == 1 ? "100" : "150"), () =>
                {
                    var shell = Shell(language, design, theme);
                    ShowTrial(shell, Seeded("CH_Trial"));
                    LayOutAtDpi(shell, scale);
                    return SoonPanelProblem(shell) ?? SoonTextProblem(shell);
                });
    // The control: the same panel squeezed to 300 x 40 DIP must overflow, so the reading can see an overflow.
    Line("soon-texts-fit-control", () =>
    {
        var shell = Shell(Locales.Turkish, DesignId.Design5);
        ShowTrial(shell, Seeded("CH_Trial"));
        shell.Live.Code.Parts.NoCode.Width = 300;
        shell.Live.Code.Parts.NoCode.Height = 40;
        LayOutAtDpi(shell, 1.0);
        return SoonTextProblem(shell) is null ? "a panel of 300 x 40 DIP reads as fitting" : null;
    });

    // The owner, 2026-12-24: Exfiltrate the Prison takes the Beguile code. A seeded run with no stored code gets the entry FPI_MT01 gets
    // (four monitors, ten symbol keys, no quick-entry key); a symbol put in two places is saved and both show; a stored "4601" (the
    // trial was read-only until then) shows as its raw text with no entry over it.
    foreach (var (suffix, design, theme) in designs)
        Line("prison-takes-beguile " + suffix, () =>
        {
            var beguile = Shell(Locales.Turkish, design, theme);
            ShowTrial(beguile, Seeded("FPI_MT01", "Hard"));
            var theirs = beguile.Live.Code.Input?.GetType();
            if (theirs != typeof(BeguileInput)) return "the control: FPI_MT01's entry is " + theirs?.Name;
            var shell = Shell(Locales.Turkish, design, theme);
            var store = PreviewData.CreateStore();
            if (store.Table.Find("PFC_MT01", "396396") is not null) return "the preview store already holds a code for the run";
            var run = Seeded("PFC_MT01", "Hard");
            ShowTrial(shell, run, store);
            LayOut(shell);
            var code = shell.Live.Code;
            if (code.Input is not BeguileInput entry) return "the entry is " + (code.Input?.GetType().Name ?? "missing");
            if (!Shown(entry, shell) || entry.ActualWidth <= 0) return "the entry is not shown";
            if (Shown(code.Parts.NoCode, shell)) return "the no-code panel is shown";
            FrameworkElement[] Monitors(FrameworkElement root) =>
                VisualDescendants(root).Concat(Descendants(root)).OfType<FrameworkElement>().Where(e => e.GetType().Name == "BeguileMonitor").Distinct().ToArray();
            var monitors = Monitors(entry).Length;
            if (monitors != 4) return monitors + " monitors";
            var keys = VisualDescendants(entry).Concat(Descendants(entry)).OfType<Button>().Distinct().Select(AutomationProperties.GetName).OrderBy(n => n, StringComparer.Ordinal);
            var symbols = BeguileCode.Symbols.Select(WindowText.BeguileSymbol).OrderBy(n => n, StringComparer.Ordinal);
            if (!keys.SequenceEqual(symbols)) return "the keys are " + string.Join(",", keys);
            var fake = new FakeHotkeys();
            var quick = new QuickEntry(fake, shell.Live);
            quick.Update(true, run, null, Clock.Now);
            if (quick.OpenKeyHeld || fake.Held.Count > 0) return "quick entry holds " + string.Join(",", fake.Held.Keys);
            quick.ReleaseAll();
            foreach (var symbol in new[] { "crown", "crown", "moon", "club" }) entry.PickSymbol(symbol);
            code.TrySave();
            LayOut(shell);
            var saved = store.Own.Find("PFC_MT01", "396396")?.Code;
            if (saved != "crown crown moon club") return "the stored code is '" + saved + "'";
            if (code.Input is not null || code.Parts.Display is not BeguileDisplay display)
                return "after Kaydet: the display is " + code.Parts.Display?.GetType().Name + " and the input " + code.Input?.GetType().Name;
            var shown = Monitors(display).Select(AutomationProperties.GetName).ToArray();
            var expected = new[] { "crown", "crown", "moon", "club" }.Select((k, i) => (i + 1) + ": " + WindowText.BeguileSymbol(k)).ToArray();
            if (!shown.SequenceEqual(expected)) return "the saved view shows " + string.Join(", ", shown);

            var old = Shell(Locales.Turkish, design, theme);
            var archive = new AnswerStore(AnswerTable.Empty.Put(new AnswerEntry("PFC_MT01", "8008", "4601", null, at)), _ => null);
            ShowTrial(old, PreviewData.Trial("PFC_MT01", "Hard", "8008", Clock.Started), archive);
            LayOut(old);
            if (old.Live.Code.Parts.Display is not RawCodeDisplay raw) return "4601 shows as " + (old.Live.Code.Parts.Display?.GetType().Name ?? "nothing");
            var text = Descendants(raw).OfType<TextBlock>().SingleOrDefault()?.Text;
            if (text != "4601" || !Shown(raw, old)) return "the raw display reads '" + text + "'";
            return old.Live.Code.Input is null ? null : "an entry is open over the stored 4601";
        });

    // Review Focus 2 and the owner's ask: the Season 8 trials by name, map and photo, in Turkish and English, in every design and on the island.
    foreach (var (id, turkish, english) in new[]
    {
        ("PFC_MT01", "Hapishaneden Kaç", "Exfiltrate the Prison"),
        ("RES_MT03", "Sevilenlerden Kaç", "Escape the Beloved"),
        ("BL_Trial", "Kan Torbasını Kirlet", "Defile the Blood Bag"),
    })
        foreach (var (language, name) in new[] { (Locales.Turkish, turkish), (Locales.English, english) })
            Line("season8-named " + id + " " + language[..2], () =>
            {
                string? map = null;
                foreach (var (suffix, design, theme) in designs)
                {
                    var shell = Shell(language, design, theme);
                    map = MapNames.For(id);
                    if (map is null) return "the catalog gives no map";
                    if (id == "BL_Trial" && map != (language == Locales.Turkish ? "SIĞINAK LABORATUVARI" : "BUNKER LABORATORY")) return "the map is " + map;
                    if (TrialCatalog.TrialName(id) != name) return "the catalog names it '" + TrialCatalog.TrialName(id) + "'";
                    ShowTrial(shell, Seeded(id, "Hard"));
                    LayOut(shell);
                    var title = ShownNamed<TextBlock>(shell.Live, "TrialTitle")?.Text;
                    if (title != name) return suffix + ": the title reads '" + title + "'";
                    var line = ShownNamed<StackPanel>(shell.Live, design == DesignId.Design6 ? "StickerText" : "MapName");
                    var mapText = line is null ? null : string.Concat(line.Children.OfType<TextBlock>().Select(t => t.Text));
                    if (mapText != map.ToUpperInvariant()) return suffix + ": the map line reads '" + mapText + "'";
                    // ModernLayout draws the photo as its hero's brush.
                    var photoSource = theme == AppTheme.Modern
                        ? (ShownNamed<Border>(shell.Live, "Hero")?.Background as ImageBrush)?.ImageSource
                        : ShownNamed<Image>(shell.Live, "PhotoImage")?.Source;
                    if (photoSource is not BitmapSource { PixelWidth: > 0 }) return suffix + ": no photo";
                    // Exfiltrate the Prison has its Beguile entry since 2026-12-24; the other two have no built design.
                    if (id == "PFC_MT01")
                    {
                        if (shell.Live.Code.Input is not BeguileInput entry) return suffix + ": no Beguile entry";
                        if (!Shown(entry, shell) || entry.ActualWidth <= 0) return suffix + ": the Beguile entry is not shown";
                        if (Shown(shell.Live.Code.Parts.NoCode, shell)) return suffix + ": the no-code panel is shown";
                    }
                    else if (SoonPanelProblem(shell) is { } problem) return suffix + ": " + problem;
                }
                var island = Shell(language, DesignId.Design5);
                var run = NoSeed(id, "Hard");
                ShowTrial(island, run);
                var store = PreviewData.CreateStore();
                var start = IslandModels.Build(island.Live, store, new IslandTimers(), null, run with { StartedAt = null }, PreviewData.Network, null, Clock.Now, true);
                if (start is not { Kind: IslandKind.Start } || start.Title != name || start.MapName != map || start.Photo is not { } photo || photo != "photo_" + id || Art.Image(photo) is null)
                    return "the island's start card is " + start?.Kind + " '" + start?.Title + "' on '" + start?.MapName + "' with the photo " + start?.Photo;
                var running = IslandModels.Build(island.Live, store, new IslandTimers(), null, run, PreviewData.Network, null, Clock.Now, false);
                return running?.Title == name ? null : "the running island is titled '" + running?.Title + "'";
            });

    // The owner, 2026-12-24: a run the log names by the level release2_havana_hard is titled Malikane (English Mansion), on the
    // Malikane map, with the soon panel (no code data), in every design and on the island (the name sat on release2_congo by mistake
    // from 2026-12-23).
    foreach (var (language, name, map) in new[] { (Locales.Turkish, "Malikâne", "MALİKÂNE"), (Locales.English, "Mansion", "MANSION") })
        Line("havana-titled " + language[..2], () =>
        {
            const string id = "release2_havana_hard";
            foreach (var (suffix, design, theme) in designs)
            {
                var shell = Shell(language, design, theme);
                if (TrialCatalog.TrialName(id) != name) return "the catalog names it '" + TrialCatalog.TrialName(id) + "'";
                if (MapNames.For(id) != map) return "the map is '" + MapNames.For(id) + "'";
                ShowTrial(shell, Seeded(id, "Hard"));
                LayOut(shell);
                var title = ShownNamed<TextBlock>(shell.Live, "TrialTitle")?.Text;
                if (title != name) return suffix + ": the title reads '" + title + "'";
                var line = ShownNamed<StackPanel>(shell.Live, design == DesignId.Design6 ? "StickerText" : "MapName");
                var mapText = line is null ? null : string.Concat(line.Children.OfType<TextBlock>().Select(t => t.Text));
                if (mapText != map) return suffix + ": the map line reads '" + mapText + "'";
                if (SoonPanelProblem(shell) is { } problem) return suffix + ": " + problem;
            }
            var island = Shell(language, DesignId.Design5);
            var run = NoSeed(id, "Hard");
            ShowTrial(island, run);
            var store = PreviewData.CreateStore();
            var start = IslandModels.Build(island.Live, store, new IslandTimers(), null, run with { StartedAt = null }, PreviewData.Network, null, Clock.Now, true);
            if (start is not { Kind: IslandKind.Start } || start.Title != name || start.MapName != map)
                return "the island's start card is " + start?.Kind + " '" + start?.Title + "' on '" + start?.MapName + "'";
            var running = IslandModels.Build(island.Live, store, new IslandTimers(), null, run, PreviewData.Network, null, Clock.Now, false);
            return running?.Title == name ? null : "the running island is titled '" + running?.Title + "'";
        });
    return bad;
}

// What is wrong with the soon panel the live page shows, or null. It must be the only code part: the two soon texts, no input, display,
// button or stamp, no ICodeInput anywhere in the live view, no snapshot for the island.
static string? SoonPanelProblem(ShellView shell)
{
    var code = shell.Live.Code;
    var parts = code.Parts;
    if (!Shown(parts.NoCode, shell) || parts.NoCode.ActualWidth <= 0) return "the soon panel is not shown";
    var texts = Descendants(parts.NoCode).OfType<TextBlock>().Select(t => t.Text).ToArray();
    if (!texts.SequenceEqual(new[] { WindowText.SoonTitle, WindowText.SoonLine })) return "the panel says '" + string.Join(" | ", texts) + "'";
    if (code.Input is not null || parts.Input is not null) return "an input is open (" + parts.Input?.GetType().Name + ")";
    if (parts.Display is not null) return "a code is shown (" + parts.Display.GetType().Name + ")";
    foreach (var (part, what) in new (FrameworkElement, string)[]
    {
        (parts.SaveButton, "Kaydet"), (parts.ClearButton, "Temizle"), (parts.EditButton, "Düzelt"), (parts.Stamp, "the stamp"),
        (parts.Source, "the source line"), (parts.Votes, "the vote row"), (parts.Candidates, "the candidates card"), (parts.ErrorLine, "the error line"),
    })
        if (Shown(part, shell)) return what + " is shown";
    if (VisualDescendants(shell.Live).Concat(Descendants(shell.Live)).OfType<ICodeInput>().FirstOrDefault() is { } input)
        return input.GetType().Name + " is in the live view";
    return code.Snapshot is null && shell.Live.Snapshot is null ? null : "the section hands the island a snapshot";
}

// What is wrong with a stored code that a trial without an entry shows read-only (final fix wave, ruling 1(b)), or null: its raw text in
// the code font, the stamp and the source line (the own record; or the adder's line, badge and vote row as <community> says), and no
// Düzelt, Kaydet, Temizle, panel, error line or candidates card, no input and no ICodeInput in the live view, a Known snapshot of the code.
static string? ReadOnlyProblem(ShellView shell, AnswerEntry entry, CodeMeta? community)
{
    var code = shell.Live.Code;
    var parts = code.Parts;
    if (parts.Display is not RawCodeDisplay display) return "the code shows as " + (parts.Display?.GetType().Name ?? "nothing") + ", not its raw text";
    var text = Descendants(display).OfType<TextBlock>().SingleOrDefault()?.Text;
    if (text != entry.Code) return "the raw display reads '" + text + "'";
    if (!Shown(display, shell) || display.ActualWidth <= 0) return "the raw display is not shown";
    if (!Shown(parts.Stamp, shell)) return "the stamp is not shown";
    if (!Shown(parts.Source, shell)) return "the source line is not shown";
    var line = parts.OwnLine.Text;
    if (community?.By is not { } by)
    {
        if (!line.StartsWith("Senin kaydın", StringComparison.Ordinal) || parts.Badge.Visibility == Visibility.Visible || Shown(parts.Votes, shell))
            return "the own record reads '" + line + "' with the badge " + parts.Badge.Visibility + " and the vote row " + parts.Votes.Visibility;
    }
    else
    {
        if (line != "Ekleyen: " + by.Name || parts.Badge.Visibility != Visibility.Visible) return "the adder's line reads '" + line + "' with the badge " + parts.Badge.Visibility;
        if (!Shown(parts.Votes, shell) || parts.Votes.Shown != community) return "the vote row shows " + parts.Votes.Shown + " (" + parts.Votes.Visibility + ")";
    }
    foreach (var (part, what) in new (FrameworkElement, string)[]
    {
        (parts.EditButton, "Düzelt"), (parts.SaveButton, "Kaydet"), (parts.ClearButton, "Temizle"), (parts.NoCode, "the soon panel"),
        (parts.ErrorLine, "the error line"), (parts.Candidates, "the candidates card"),
    })
        if (Shown(part, shell)) return what + " is shown";
    if (code.Input is not null || parts.Input is not null) return "an input is open (" + parts.Input?.GetType().Name + ")";
    if (VisualDescendants(shell.Live).Concat(Descendants(shell.Live)).OfType<ICodeInput>().FirstOrDefault() is { } input)
        return input.GetType().Name + " is in the live view";
    return shell.Live.Snapshot is { Entry: false, Draft: null } snap && snap.KnownCode == entry.Code
        ? null : "the island's snapshot is " + shell.Live.Snapshot;
}

// A soon text the panel draws trimmed (an ellipsis among its glyphs, IslandTrimmed) or outside its plate (a glyph run beyond the panel's
// box: a word too wide for the column, or more lines than the plate holds), or a plate outside the live page; else null.
static string? SoonTextProblem(ShellView shell)
{
    var panel = shell.Live.Code.Parts.NoCode;
    var live = BoxIn(shell.Live, shell);
    var plate = BoxIn(panel, shell);
    if (plate.Left < live.Left - 0.5 || plate.Top < live.Top - 0.5 || plate.Right > live.Right + 0.5 || plate.Bottom > live.Bottom + 0.5)
        return "the panel at " + plate + " leaves the live page " + live;
    foreach (var block in Descendants(panel).OfType<TextBlock>())
    {
        if (IslandTrimmed(block)) return "'" + block.Text + "' is trimmed";
        var toPanel = block.TransformToAncestor(panel);
        foreach (var glyphs in GlyphBoxes(VisualTreeHelper.GetDrawing(block), Matrix.Identity))
        {
            var box = toPanel.TransformBounds(glyphs);
            if (box.Left < -0.5 || box.Top < -0.5 || box.Right > panel.ActualWidth + 0.5 || box.Bottom > panel.ActualHeight + 0.5)
                return "'" + block.Text + "' draws at " + box + ", outside the panel's " + panel.ActualWidth + " x " + panel.ActualHeight;
        }
    }
    return null;
}

// The ink box of every glyph run in a drawing, in the drawing's own coordinates (each group's transform applied).
static IEnumerable<Rect> GlyphBoxes(System.Windows.Media.Drawing? drawing, Matrix outer)
{
    switch (drawing)
    {
        case System.Windows.Media.GlyphRunDrawing run:
            yield return Rect.Transform(run.Bounds, outer);
            break;
        case System.Windows.Media.DrawingGroup group:
            var inner = group.Transform?.Value ?? Matrix.Identity;
            var combined = Matrix.Multiply(inner, outer);
            foreach (var child in group.Children)
                foreach (var box in GlyphBoxes(child, combined)) yield return box;
            break;
    }
}

// The shell laid out at <scale> (a host whose root DPI is the screen's, as the window draws at 150 %), its design size.
static void LayOutAtDpi(ShellView shell, double scale)
{
    using var perMonitor = DpiScope.PerMonitor();
    var size = ShellSize(shell);
    var host = new Grid { Width = size.Width, Height = size.Height };
    VisualTreeHelper.SetRootDpi(host, new DpiScale(scale, scale));
    host.Children.Add(shell);
    host.Measure(size);
    host.Arrange(new Rect(size));
    host.UpdateLayout();
    host.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
}

// The element named <name> of type T that is shown in <root>'s trees (the active layout's), or null.
static T? ShownNamed<T>(DependencyObject root, string name) where T : FrameworkElement =>
    VisualDescendants(root).Concat(Descendants(root)).OfType<T>().FirstOrDefault(e => e.Name == name && Shown(e, root));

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
        var code = TruthEntry(s, "switch-mid-truth-entry-d7").Draft;
        foreach (var design in new[] { DesignId.Design7, DesignId.Design5, DesignId.Design7 })
        {
            s.Live.SetDesign(design);
            var input = TruthEntry(s, "switch-mid-truth-entry-d7");
            if (input.Draft != code || input.Round != 0 || input.Slot != 2)
                throw new InvalidOperationException("switch-mid-truth-entry-d7: after " + design + " the entry is " + input.Draft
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
            // The third device (Rabbit Bedroom only) completed: a partly filled device holds Kaydet back (2026-12-24).
            TruthEntry(s, "compact-header-returns").PickSign("book"); TruthEntry(s, "compact-header-returns").PickDigit(2);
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
        var shell = Shells.New();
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
        // A held Enter (the window's auto-repeat) saves nothing and a fresh press saves: an Enter held on the rail's Canlı durum
        // item reaches the code section as repeats once the item hands the keyboard to the window. Held digits and Backspace
        // still type.
        ("held-enter-needs-a-fresh-press", s =>
        {
            const string step = "held-enter-needs-a-fresh-press";
            var store = SeedlessStore();
            var saved = new List<AnswerEntry>();
            store.Saved += saved.Add;
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[10], store);
            foreach (var key in new[] { Key.D2, Key.D6, Key.D6 }) TypeKey(s, key, step, repeat: true);
            SeedlessExpect(s.Live.Code.Input?.Code == "266", step + ": held 2, 6 and 6 did not type 266.");
            TypeKey(s, Key.Back, step, repeat: true);
            SeedlessExpect(s.Live.Code.Input is { Code: null }, step + ": a held Backspace did not take the last digit back.");
            TypeKey(s, Key.D6, step);
            SeedlessExpect(!TypeHeldOnce(s, Key.Enter), step + ": the window's key path took a held Enter.");
            SeedlessExpect(saved.Count == 0 && s.Live.Code.Input?.Code == "266", step + ": a held Enter saved (Saved raised " + saved.Count + " time(s)).");
            TypeKey(s, Key.Enter, step);
            SeedlessExpect(saved.Count == 1 && saved[0].Code == "266", step + ": a fresh Enter did not save 266 (Saved raised " + saved.Count + " time(s)).");
        }),
        // A held Enter never clicks a button inside the live page either (final fix wave M5): a button there that the mouse focused keeps the
        // keyboard (only the chrome's buttons hand it back), so each auto-repeat would click it again. The window's key path takes the repeat
        // and does nothing; Enter on a rail item is still left to the item, and with no trial shown the path takes no key at all.
        ("held-enter-never-clicks-a-focused-button", s =>
        {
            const string step = "held-enter-never-clicks-a-focused-button";
            var store = SeedlessStore();
            var saved = new List<AnswerEntry>();
            store.Saved += saved.Add;
            ShowTrial(s, PreviewData.Cycle(Clock.Started)[10], store);
            foreach (var key in new[] { Key.D2, Key.D6, Key.D6 }) TypeKey(s, key, step);
            LayOut(s);
            var inner = s.Live.Code.Parts.ClearButton;
            var rail = (ButtonBase)s.FindName("TabStats");
            SeedlessExpect(s.Live.IsAncestorOf(inner) && !s.Live.IsAncestorOf(rail), step + ": Temizle is not inside the live page or the rail item is.");
            WaitForNoModifier(s, DateTime.Now.AddSeconds(60));
            SeedlessExpect(s.Live.TakesWindowKey(Key.Enter, true, inner), step + ": a held Enter is left to Temizle, which the mouse focused: each repeat would click it.");
            SeedlessExpect(saved.Count == 0 && s.Live.Code.Input?.Code == "266", step + ": the held Enter saved or changed the entry (Saved raised " + saved.Count + " time(s)).");
            SeedlessExpect(!s.Live.TakesWindowKey(Key.Enter, true, rail) && !s.Live.TakesWindowKey(Key.Enter, false, rail), step + ": Enter on a rail item is not left to the item.");
            Lobby(s, PreviewData.Last(null), store);
            LayOut(s);
            var lobbyButton = VisualReading.Descendants(s.Live).OfType<ButtonBase>().FirstOrDefault(b => VisualReading.Shown(b, s.Live))
                ?? throw new InvalidOperationException(step + ": the lobby shows no button in the live page.");
            SeedlessExpect(!s.Live.TakesWindowKey(Key.Enter, true, lobbyButton), step + ": with no trial shown the path took a held Enter from " + lobbyButton + ".");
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
        // B03 H12 N21, then H12 B03 N21 (same key, the pairs reordered: kept as B03 H12 N21), then E05 J15 O21: Own holds
        // E05 J15 O21 alone and Removed got B03 H12 N21.
        ("duzelt-respelled-then-replaced", s =>
        {
            var store = SeedlessStore();
            var removed = new List<AnswerEntry>();
            store.Removed += removed.Add;
            ShowTrial(s, Seedless(19), store);
            var code = s.Live.Code;
            void Enter(string text, string step)
            {
                code.Input!.Load(text);
                TypeKey(s, Key.Enter, "duzelt-respelled-then-replaced " + step);
                SeedlessExpect(code.Input is null, "duzelt-respelled-then-replaced: " + step + " did not save.");
            }
            Enter("B03 H12 N21", "B03 H12 N21");
            Click(s, WindowText.Edit);
            Enter("H12 B03 N21", "H12 B03 N21");
            SeedlessExpect(store.Own.Entries.Count(e => e.Trial == "TSR_MT01" && e.IsSeedless) == 1 && code.Runs.SavedFor(code.RunKey)?.Code == "B03 H12 N21",
                "duzelt-respelled-then-replaced: the run holds " + code.Runs.SavedFor(code.RunKey)?.Code + " of " + string.Join(", ", store.Own.Entries.Select(e => e.Trial + "/" + e.Seed + "/" + e.Code)) + ".");
            Click(s, WindowText.Edit);
            Enter("E05 J15 O21", "E05 J15 O21");
            var own = store.Own.Entries.Where(e => e.Trial == "TSR_MT01" && e.IsSeedless).ToList();
            SeedlessExpect(own.Count == 1 && own[0].Code == "E05 J15 O21" && own[0].IsSeedless, "duzelt-respelled-then-replaced: Own holds " + string.Join(", ", own.Select(e => e.Code)) + ".");
            SeedlessExpect(removed.Count == 1 && removed[0].Code == "B03 H12 N21", "duzelt-respelled-then-replaced: Removed got " + string.Join(", ", removed.Select(e => e.Code)) + ".");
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
        // Review Focus 1: a seedless Murder run: the last digit completes the code and brings Kaydet; the notepad keeps its
        // digits and its instance.
        ("kaydet-keeps-input", s =>
        {
            var store = SeedlessStore();
            ShowTrial(s, Seedless(10), store);
            var code = s.Live.Code;
            var input = code.Input ?? throw new InvalidOperationException("kaydet-keeps-input: no notepad.");
            SeedlessExpect(code.Parts.SaveButton.Visibility == Visibility.Collapsed, "kaydet-keeps-input: Kaydet shows for an empty notepad.");
            foreach (var key in new[] { Key.D2, Key.D6 }) TypeKey(s, key, "kaydet-keeps-input");
            SeedlessExpect(ReferenceEquals(code.Input, input) && input.Code is null && code.Parts.SaveButton.Visibility == Visibility.Collapsed,
                "kaydet-keeps-input: two digits changed the input or brought Kaydet.");
            TypeKey(s, Key.D6, "kaydet-keeps-input");
            SeedlessExpect(ReferenceEquals(code.Input, input) && input.Code == "266", "kaydet-keeps-input: the input or its digits changed.");
            SeedlessExpect(code.Parts.SaveButton.Visibility == Visibility.Visible, "kaydet-keeps-input: Kaydet is not shown for 266.");
            TypeKey(s, Key.Enter, "kaydet-keeps-input");
            SeedlessExpect(store.Own.Find(new AnswerEntry("RES_MT01", "", "266", null, Clock.Now)) is not null, "kaydet-keeps-input: Enter saved no seedless 266.");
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

// SEEDLESS-LAYOUT: the saved and the complete seedless Murder scenes and the REF scenes in every design (-m on a Modern shell) and
// language, each on a fresh shell. One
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
            var shell = Shells.New(ThemeOf(name));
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
            Shells.LetGo();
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
        // The Glass stamp is a pill, read by its own box.
        if (part is CodeStamp { Look: CodeLook.Glass } glass) box = Box(glass.Pill);
        else if (role == "stamp")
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
    yield return ("trial-candidates-decoder", s => ChimeraCandidates(s, "73648", 2, "trial-candidates-decoder"));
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
    var page = Descendants(shell.Live).OfType<FrameworkElement>().FirstOrDefault(e => e is Design5Layout or Design6Layout or Design7Layout or ModernLayout)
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

// The seedless Chimera Juvenile run (Decoder) with <digits> typed from the Skull box (digits after the third go into the Spiral box).
static void ChimeraCandidates(ShellView shell, string digits, int expected, string scene)
{
    ShowTrial(shell, Seedless(15));
    var input = shell.Live.Code.Input as DecoderInput ?? throw new InvalidOperationException(scene + ": no Decoder notepad.");
    // The Skull box is the second station now (Spiral, Skull, ...): its three digits first, the rest into the Spiral box.
    input.SelectBox(1);
    DecoderDigits(shell, digits[..Math.Min(3, digits.Length)]);
    if (digits.Length > 3)
    {
        input.SelectBox(0);
        DecoderDigits(shell, digits[3..]);
    }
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

// The candidate scenes in every design (-d6, -d7) and on a Modern shell (-m, WithModern).
static IEnumerable<(string Name, Action<ShellView> Build)> CandidateDesignScenes()
{
    return WithModern(InDesigns());

    static IEnumerable<(string Name, Action<ShellView> Build)> InDesigns()
    {
        foreach (var (name, build) in CandidateScenes())
        {
            yield return (name, build);
            yield return (name + "-d6", s => { s.Live.SetDesign(DesignId.Design6); build(s); });
            yield return (name + "-d7", s => { s.Live.SetDesign(DesignId.Design7); build(s); });
        }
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
            var shell = Shells.New(ThemeOf(name));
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
            Shells.LetGo();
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

// The seed row of a laid-out live page (design 7's header and seed row, design 5's info row, ModernLayout's seed tile text column), or null: the header never shows
// seed labels while candidates are shown (???), the row's value inside its row and clear of its label, the count or "seed yok"
// inside the trial card, and every text of the row inside it from top to bottom.
static string? SeedRowProblem(ShellView shell)
{
    var live = shell.Live;
    Rect Box(FrameworkElement element) => element.TransformToAncestor(live).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    bool Drawn(FrameworkElement element) => Shown(element, live) && element.ActualWidth > 0 && element.ActualHeight > 0;
    var page = VisualDescendants(live).OfType<UserControl>().FirstOrDefault(c => c is Design5Layout or Design6Layout or Design7Layout or ModernLayout);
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

// MODERN-CHECK ok|BAD <name>: the Modern Canlı durum (ModernLayout, spec 2026-12-23 section 7), each line on fresh Modern shells laid out
// at the design size (LayOut); the known murder is the Cycle's RES_MT01 978978 with its saved code. Returns the number of BAD lines.
//   geometry: the one ModernLayout, 1120 x 684 at the live page's (0, 0); Hero (8, 4, 1092, 220); the Zorluk, Bölge, Süre and Seed tiles at
//   (8 + 276 i, 236, 264, 68); CodeArea (8, 316, 1092, 348); the hero and its shade radius 14; each tile radius 14 on the theme's Glass with a
//   1 px GlassBorder and, inside it, the GlassTopLine (0, 1, 0, 0 at radius 13); the hero's text block left at 28 and bottom at 206 (0.5);
//   the same edge with no fill (HeroEdge, ruling P17) over the hero's whole box, drawn after its photo and its shade and not hit-testable,
//   on the photo hero and on the plain one (AET_MT02 has no photo: the theme's Glass).
//   photo-crop: the hero is an ImageBrush of the trial's photo, Viewbox (0.08, 0, 0.84, 1) relative, uniform to fill, centred; its shade a
//   gradient from (0, 1) to (0, 0), #BF000000 at 0 to clear at 0.6.
//   live-pill: the live run shows the pill (Canlı: UiFont SemiBold 11, the dot filled and the arcs stroked 2.4 round in the theme's Text,
//   #73000000 fill, 1 px #2EFFFFFF border), wider than it is high with every corner radius half its height (0.75: a larger one draws an oval),
//   in each of the five fonts (in Turkish) and in each of the ten languages; the last trial view shows none.
//   tiles-values: the known murder at Normal and 56 ms: variator_standard, the badge's title, 2 of 4 segments in #FFB300 (#29FFFFFF unlit),
//   the card's region with 56 ms, 4 bars in #EBFFFFFF, the card's time, the seed tile as Step 5 draws it.
//   difficulty-<Easy|Normal|Hard|Insane|none>: RES_MT01 at that difficulty (none: Undefined): LiveTiles.Level segments in the badge's
//   colour, variator_psychosurgery for Insane else variator_standard, the badge's title or WindowText.Unknown.
//   signal-<ms|none>: the known murder at that ping: LiveTiles.Bars lit, the ping text shown exactly with a ping.
//   scene-card: the lobby with its last trial: SceneCard (8, 4, 1092, 220) in the tiles' glass look, the scene text in SceneLabel (TitleFont
//   Bold 26), StripHost from y 236 holding Son imtihanı gör, no tile and no code area shown.
//   last-trial-view: Son imtihanı gör shows the trial without the pill and the back bar in BackHost 16, 14 from the hero's corner; Geri
//   shows the scene again.
//   live-takes-over: a live trial starts while the last trial view is open (design 5's last-trial-takeover): the trial with the pill, no
//   back bar.
//   ref-in-seed-tile: the seedless run's REF button inside the seed tile; the field opened, 0 and Enter: SeedLabel collapsed and every
//   REF part (the field, the red line) inside the tile.
//   seed-tile-seeded | -seedless | -candidates: the seed tile as Step 5 draws the card: a real short label is the value (17 Bold, tabular)
//   and SeedText is collapsed; otherwise SeedText (or the REF button in its place) is the value and the short label follows at 11 Dim.
//   title-whole-<lang>: the longest trial name whole in the hero (no ellipsis drawn, inside Hero).
//   tiles-fit-<lang>: the known murder, two Broadcast candidates and the known murder at Insane in the region whose name is the widest of
//   the region table in that language, at 999 ms: every shown text inside its tile and whole (no ellipsis) but the region's, and a trimmed
//   region has its whole text as its tooltip. Pictures modern-tiles-fit-<lang>.png (the known murder).
//   design-ignored: under Modern SetDesign(Design7) keeps the id and the same ModernLayout; an Outlast shell built before a Modern one
//   still draws Design5Layout and its Tasarım miniatures (built after the Modern shell) designs 5, 6 and 7.
//   under-bar-scales: under the update bar the layout is scaled down and nothing stands in for its page (FullPageHost empty).
//   glyphs: every LiveGlyphs figure is frozen, not empty and, stroked at 2.4 with round caps (the dot filled), inside its grid (Check 16,
//   the others 24).
static int ModernChecks(string outDir, string localesFolder)
{
    var bad = 0;
    var cycle = PreviewData.Cycle(Clock.Started);
    var knownMurder = cycle[2];
    string[] tiles = { "DifficultyTile", "RegionTile", "TimeTile", "SeedTile" };

    void Line(string name, Action check)
    {
        string? problem = null;
        try { check(); }
        catch (Exception e) { problem = e is InvalidOperationException ? e.Message : "threw " + e.GetType().Name + ": " + e.Message; }
        if (problem is not null) bad++;
        Console.WriteLine("MODERN-CHECK " + (problem is null ? "ok " : "BAD ") + name + (problem is null ? "" : " " + problem));
        Shells.LetGo();
    }

    // A fresh Modern shell in <language> after <build>, laid out, and its one ModernLayout.
    (ShellView Shell, ModernLayout Layout) Scene(Action<ShellView> build, string language = Locales.Turkish)
    {
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use(language);
        var shell = Shells.New(AppTheme.Modern);
        build(shell);
        return (shell, Laid(shell));
    }

    static ModernLayout Laid(ShellView shell)
    {
        LayOut(shell);
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
        var layouts = VisualDescendants(shell.Live).OfType<ModernLayout>().ToList();
        Need(layouts.Count == 1, layouts.Count + " ModernLayout(s) in the live page");
        return layouts[0];
    }

    static void Need(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static bool Near(double a, double b) => Math.Abs(a - b) <= 0.5;

    static bool Inside(Rect inner, Rect outer) =>
        inner.Left >= outer.Left - 0.5 && inner.Top >= outer.Top - 0.5 && inner.Right <= outer.Right + 0.5 && inner.Bottom <= outer.Bottom + 0.5;

    static string Describe(Rect box) => FormattableString.Invariant($"({box.Left:0.##}, {box.Top:0.##}, {box.Width:0.##} x {box.Height:0.##})");

    static T Part<T>(FrameworkElement layout, string name) where T : class =>
        layout.FindName(name) as T ?? throw new InvalidOperationException("ModernLayout has no " + typeof(T).Name + " " + name);

    static void At(FrameworkElement part, Visual root, double left, double top, double width, double height, string what)
    {
        var box = BoxIn(part, root);
        Need(Near(box.Left, left) && Near(box.Top, top) && Near(box.Width, width) && Near(box.Height, height),
            what + " is at " + Describe(box) + ", not " + Describe(new Rect(left, top, width, height)));
    }

    // The id of the region table (Region.<id>) whose name in the active language is the widest at the tiles' value style.
    static string WidestRegion(ShellView shell)
    {
        double Width(string id)
        {
            var text = new TextBlock { Text = RegionNames.Display(id), FontFamily = (FontFamily)shell.FindResource("UiFont"), FontSize = 17, FontWeight = FontWeights.Bold };
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return text.DesiredSize.Width;
        }
        const string prefix = "Region.";
        return EnglishText.All.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)).Select(key => key[prefix.Length..]).MaxBy(Width)!;
    }

    static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    static Color? ColourOf(object? brush) => (brush as SolidColorBrush)?.Color;

    static Color? Resource(ShellView shell, string key) => ColourOf(shell.FindResource(key));

    // A glass card: radius 14 on the theme's Glass, a 1 px GlassBorder and, inside it, the GlassTopLine along the top at radius 13.
    static void Glassy(ShellView shell, Border card, string what)
    {
        Need(ColourOf(card.Background) == Resource(shell, "Glass"), what + " is not on the theme's Glass (" + ColourOf(card.Background) + ")");
        Edged(shell, card, what, Resource(shell, "GlassBorder"));
    }

    // The glass cards' edge alone, whatever it lies on: the theme's GlassBorder (the edge summed over the glass) or, over a photo, the edge's
    // own colour.
    static void Edged(ShellView shell, Border card, string what, Color? edge)
    {
        Need(card.CornerRadius == new CornerRadius(14), what + "'s radius is " + card.CornerRadius);
        Need(ColourOf(card.BorderBrush) == edge && card.BorderThickness == new Thickness(1),
            what + "'s border is " + ColourOf(card.BorderBrush) + " at " + card.BorderThickness + ", not " + edge + " at 1");
        Need(card.Child is Border line && ColourOf(line.BorderBrush) == Resource(shell, "GlassTopLine") && line.BorderThickness == new Thickness(0, 1, 0, 0)
            && line.CornerRadius == new CornerRadius(13), what + " has no GlassTopLine inside its top edge");
    }

    // The hero's edge (ruling P17): the glass cards' edge with no fill over the hero's whole box, drawn after the photo and the shade (the
    // hero's grid draws its children in order) and not hit-testable.
    static void HeroEdge(ShellView shell, ModernLayout layout, string what)
    {
        var edge = Part<Border>(layout, "HeroEdge");
        At(edge, layout, 8, 4, 1092, 220, what + "'s edge");
        Edged(shell, edge, what + "'s edge", Hex("#17FFFFFF"));
        Need(edge.Background is null && Shown(edge, layout) && !edge.IsHitTestVisible, what + "'s edge is filled, hidden or hit-testable");
        var drawn = ((Panel)edge.Parent).Children;
        Need(drawn.IndexOf(edge) > drawn.IndexOf(Part<Border>(layout, "Hero")) && drawn.IndexOf(edge) > drawn.IndexOf(Part<Border>(layout, "HeroShade")),
            what + "'s edge is drawn under the photo or the shade");
    }

    // A pill: wider than it is high and every corner radius half its height (within 0.75; WPF scales a larger one per axis: an oval).
    static void Pill(Border pill, string what)
    {
        var radius = pill.CornerRadius;
        var half = pill.ActualHeight / 2;
        Need(pill.ActualWidth > pill.ActualHeight && half > 0, what + " is " + Describe(new Rect(pill.RenderSize)) + ", not wider than it is high");
        Need(new[] { radius.TopLeft, radius.TopRight, radius.BottomRight, radius.BottomLeft }.All(r => Math.Abs(r - half) <= 0.75),
            FormattableString.Invariant($"{what}'s radius {radius.TopLeft:0.##} is not half its height {pill.ActualHeight:0.##}"));
    }

    // The difficulty meter: four 16 x 4 segments of radius 2, the first <lit> in <colour>, the rest #29FFFFFF.
    static void Meter(ModernLayout layout, int lit, Color colour)
    {
        Need(layout.LitSegments == lit, "LitSegments is " + layout.LitSegments + ", not " + lit);
        var segments = Part<Panel>(layout, "DifficultyMeter").Children.OfType<Border>().ToList();
        Need(segments.Count == LiveTiles.Segments, "the meter has " + segments.Count + " segments");
        for (var i = 0; i < segments.Count; i++)
        {
            var expected = i < lit ? colour : Hex("#29FFFFFF");
            var segment = segments[i];
            Need(ColourOf(segment.Background) == expected && segment.Width == 16 && segment.Height == 4 && segment.CornerRadius == new CornerRadius(2),
                "segment " + (i + 1) + " is " + ColourOf(segment.Background) + " " + segment.Width + " x " + segment.Height + ", not " + expected + " 16 x 4");
        }
    }

    // The signal bars: bar i at (3 + 5 i, 16 - 4 i), 3.4 x (5 + 4 i), radius 1, the first <lit> #EBFFFFFF, the rest #2EFFFFFF.
    static void Bars(ModernLayout layout, int lit)
    {
        Need(layout.LitBars == lit, "LitBars is " + layout.LitBars + ", not " + lit);
        var bars = Part<Panel>(layout, "RegionIcon").Children.OfType<System.Windows.Shapes.Rectangle>().ToList();
        Need(bars.Count == LiveTiles.Segments, "the signal has " + bars.Count + " bars");
        for (var i = 0; i < bars.Count; i++)
        {
            var bar = bars[i];
            var expected = i < lit ? Hex("#EBFFFFFF") : Hex("#2EFFFFFF");
            Need(ColourOf(bar.Fill) == expected, "bar " + (i + 1) + " is " + ColourOf(bar.Fill) + ", not " + expected);
            Need(Canvas.GetLeft(bar) == 3 + 5 * i && Canvas.GetTop(bar) == 16 - 4 * i && bar.Width == 3.4 && bar.Height == 5 + 4 * i
                && bar.RadiusX == 1 && bar.RadiusY == 1, "bar " + (i + 1) + " is not at the 24 grid's place");
        }
    }

    // A tile's value: 17 Bold in the theme's Text with tabular numerals.
    static bool Value(ShellView shell, TextBlock text) =>
        text.FontSize == 17 && text.FontWeight == FontWeights.Bold
        && System.Windows.Documents.Typography.GetNumeralAlignment(text) == FontNumeralAlignment.Tabular
        && ColourOf(text.Foreground) == Resource(shell, "Text");

    // The seed tile as Step 5 draws <card> (<refShown>: the REF entry stands in SeedText's place): a real short label is the value and
    // SeedText (holding the seed) is collapsed; otherwise SeedText, or the REF button in its place, is the value and the short label follows
    // at 11 Dim, 6 px after it and 2 above the bottom.
    static void SeedTile(ShellView shell, ModernLayout layout, TrialCard card, bool refShown)
    {
        var seed = Part<TextBlock>(layout, "SeedText");
        var label = Part<TextBlock>(layout, "SeedShort");
        var refHost = Part<Border>(layout, "RefHost");
        Need(seed.Text == (card.Seed ?? WindowText.Unknown), "SeedText holds '" + seed.Text + "', not '" + (card.Seed ?? WindowText.Unknown) + "'");
        Need(refHost.Visibility == (refShown ? Visibility.Visible : Visibility.Collapsed) && refShown == refHost.Child is not null,
            "the REF host is " + refHost.Visibility + (refShown ? ", expected the REF entry" : ", expected none"));
        if (card.SeedShort is { } shortLabel && !card.SeedShortIsText && !refShown)
        {
            Need(seed.Visibility == Visibility.Collapsed, "SeedText shows beside the short label");
            Need(label.Visibility == Visibility.Visible && label.Text == shortLabel && Value(shell, label), "the short label '" + label.Text + "' is not the value");
            return;
        }
        if (refShown) Need(seed.Visibility == Visibility.Collapsed, "SeedText shows beside the REF entry");
        else Need(seed.Visibility == Visibility.Visible && Value(shell, seed), "SeedText '" + seed.Text + "' is not the value");
        if (card.SeedShort is null) Need(label.Visibility == Visibility.Collapsed, "a short label shows with none");
        else Need(label.Visibility == Visibility.Visible && label.Text == card.SeedShort && label.FontSize == 11
            && ColourOf(label.Foreground) == Resource(shell, "Dim") && label.Margin == new Thickness(6, 0, 0, 2) && label.VerticalAlignment == VerticalAlignment.Bottom,
            "the short label '" + label.Text + "' does not follow at 11 Dim (" + label.FontSize + ", " + label.Margin + ")");
    }

    try
    {
        Line("geometry", () =>
        {
            var (shell, layout) = Scene(s => ShowTrial(s, knownMurder));
            At(layout, shell.Live, 0, 0, 1120, 684, "the ModernLayout");
            var hero = Part<Border>(layout, "Hero");
            At(hero, layout, 8, 4, 1092, 220, "Hero");
            for (var i = 0; i < tiles.Length; i++) At(Part<Border>(layout, tiles[i]), layout, 8 + 276 * i, 236, 264, 68, tiles[i]);
            At(Part<FrameworkElement>(layout, "CodeArea"), layout, 8, 316, 1092, 348, "CodeArea");
            foreach (var round in new[] { hero, Part<Border>(layout, "HeroShade") })
                Need(round.CornerRadius == new CornerRadius(14), round.Name + "'s radius is " + round.CornerRadius);
            foreach (var name in tiles) Glassy(shell, Part<Border>(layout, name), name);
            var block = BoxIn((FrameworkElement)VisualTreeHelper.GetParent(Part<Border>(layout, "LivePill")), layout);
            Need(Near(block.Left, 28) && Near(block.Bottom, 206), "the hero's text block is at " + Describe(block) + ", not left 28 and bottom 206");
            HeroEdge(shell, layout, "the photo hero");
            var (plainShell, plain) = Scene(s => ShowTrial(s, PreviewData.Trial("AET_MT02", "Easy", "123123", Clock.Started)));
            Need(ColourOf(Part<Border>(plain, "Hero").Background) == Resource(plainShell, "Glass"), "AET_MT02's hero is not the plain one on the theme's Glass");
            HeroEdge(plainShell, plain, "the plain hero");
        });
        Line("photo-crop", () =>
        {
            var (_, layout) = Scene(s => ShowTrial(s, knownMurder));
            var photo = ArtNames.Photo(knownMurder.TrialId!) is { } name ? Art.Image(name) : null;
            Need(photo is not null, "the known murder's photo does not decode");
            var brush = Part<Border>(layout, "Hero").Background as ImageBrush ?? throw new InvalidOperationException("the hero is not an ImageBrush");
            Need(ReferenceEquals(brush.ImageSource, photo), "the hero shows another picture than the trial's photo");
            var box = brush.Viewbox;
            Need(brush.ViewboxUnits == BrushMappingMode.RelativeToBoundingBox && Math.Abs(box.X - 0.08) < 1e-9 && box.Y == 0 && Math.Abs(box.Width - 0.84) < 1e-9
                && box.Height == 1, "the photo's viewbox is " + box + " (" + brush.ViewboxUnits + "), not (0.08, 0, 0.84, 1) relative");
            Need(brush.Stretch == Stretch.UniformToFill && brush.AlignmentX == AlignmentX.Center && brush.AlignmentY == AlignmentY.Center,
                "the photo is " + brush.Stretch + " at " + brush.AlignmentX + ", " + brush.AlignmentY + ", not uniform to fill and centred");
            var shade = Part<Border>(layout, "HeroShade").Background as LinearGradientBrush ?? throw new InvalidOperationException("the hero's shade is not a linear gradient");
            Need(shade.StartPoint == new Point(0, 1) && shade.EndPoint == new Point(0, 0) && shade.GradientStops.Count == 2
                && shade.GradientStops[0].Color == Hex("#BF000000") && shade.GradientStops[0].Offset == 0
                && shade.GradientStops[1].Color == Hex("#00000000") && Math.Abs(shade.GradientStops[1].Offset - 0.6) < 1e-9,
                "the hero's shade is not #BF000000 at the bottom to clear at 60 %");
        });
        Line("live-pill", () =>
        {
            var (shell, layout) = Scene(s => ShowTrial(s, knownMurder));
            var pill = Part<Border>(layout, "LivePill");
            Need(layout.LiveShown && Shown(pill, layout), "the run played now shows no live pill");
            var text = VisualDescendants(pill).OfType<TextBlock>().SingleOrDefault() ?? throw new InvalidOperationException("the pill holds no one text");
            Need(text.Text == WindowText.LivePill, "the pill says '" + text.Text + "'");
            Need(Equals(text.FontFamily, shell.FindResource("UiFont")) && text.FontWeight == FontWeights.SemiBold && text.FontSize == 11,
                "the pill's text is " + text.FontFamily + " " + text.FontWeight + " " + text.FontSize + ", not UiFont SemiBold 11");
            var paths = VisualDescendants(pill).OfType<System.Windows.Shapes.Path>().ToList();
            Need(paths.Count == 2 && ReferenceEquals(paths[0].Data, LiveGlyphs.BroadcastDot) && ColourOf(paths[0].Fill) == Resource(shell, "Text")
                && ReferenceEquals(paths[1].Data, LiveGlyphs.BroadcastArcs) && ColourOf(paths[1].Stroke) == Resource(shell, "Text") && paths[1].StrokeThickness == 2.4
                && paths[1].StrokeStartLineCap == PenLineCap.Round && paths[1].StrokeEndLineCap == PenLineCap.Round,
                "the pill's icon is not the dot filled and the arcs stroked 2.4 round");
            // The edge is #2EFFFFFF summed over the pill's own fill.
            Need(ColourOf(pill.Background) == Hex("#73000000") && ColourOf(pill.BorderBrush) == Hex("#8C545454") && pill.BorderThickness == new Thickness(1),
                "the pill is " + ColourOf(pill.Background) + " with a " + ColourOf(pill.BorderBrush) + " border at " + pill.BorderThickness);
            Pill(pill, "the pill");
            // Its height is the text's line, which differs from font to font and from script to script.
            foreach (var font in FontChoices.All)
            {
                var other = Shells.New(AppTheme.Modern, font);
                ShowTrial(other, knownMurder);
                Pill(Part<Border>(Laid(other), "LivePill"), "the pill in " + font);
            }
            foreach (var language in Locales.All)
                Pill(Part<Border>(Scene(s => ShowTrial(s, knownMurder), language).Layout, "LivePill"), "the pill in " + language);
            var (_, last) = Scene(s =>
            {
                Lobby(s, PreviewData.Last("978978"));
                Click(s, WindowText.ShowLastTrial);
            });
            Need(last.ShowsTrial && !last.LiveShown, "the last trial view shows the live pill");
        });
        Line("tiles-values", () =>
        {
            // The known murder at Normal (Cycle[2] itself is Easy): 2 of 4 segments lit in Standart's amber.
            var state = knownMurder with { Difficulty = "Normal" };
            var (shell, layout) = Scene(s => ShowTrial(s, state));
            var card = TrialCard.From(state, PreviewData.Network, Clock.Now);
            Need(ReferenceEquals(Part<Image>(layout, "DifficultyIcon").Source, Art.Image(ArtNames.VariatorStandard)), "the difficulty icon is not variator_standard");
            Need(Part<TextBlock>(layout, "DifficultyText").Text == DifficultyBadge.For("Normal")!.Title, "the difficulty reads '" + Part<TextBlock>(layout, "DifficultyText").Text + "'");
            Meter(layout, 2, Hex("#FFB300"));
            Need(Part<TextBlock>(layout, "RegionText").Text == card.Region, "the region reads '" + Part<TextBlock>(layout, "RegionText").Text + "', not '" + card.Region + "'");
            var ping = Part<TextBlock>(layout, "PingText");
            Need(ping.Visibility == Visibility.Visible && ping.Text == "56 ms", "the ping reads '" + ping.Text + "' (" + ping.Visibility + ")");
            Bars(layout, 4);
            Need(Part<TextBlock>(layout, "TimeText").Text == card.TimeText, "the time reads '" + Part<TextBlock>(layout, "TimeText").Text + "', not '" + card.TimeText + "'");
            SeedTile(shell, layout, card, refShown: false);
        });
        foreach (var level in new[] { "Easy", "Normal", "Hard", "Insane", "none" })
            Line("difficulty-" + level, () =>
            {
                var log = level == "none" ? "Undefined" : level;
                var (_, layout) = Scene(s => ShowTrial(s, PreviewData.Trial("RES_MT01", log, "978978", Clock.Started)));
                var badge = DifficultyBadge.For(log);
                Meter(layout, LiveTiles.Level(log), badge is null ? Colors.Transparent : Hex(badge.Color));
                var icon = log == "Insane" ? ArtNames.VariatorPsychosurgery : ArtNames.VariatorStandard;
                Need(ReferenceEquals(Part<Image>(layout, "DifficultyIcon").Source, Art.Image(icon)), "the difficulty icon is not " + icon);
                var value = Part<TextBlock>(layout, "DifficultyText").Text;
                Need(value == (badge?.Title ?? WindowText.Unknown), "the difficulty reads '" + value + "', not '" + (badge?.Title ?? WindowText.Unknown) + "'");
            });
        foreach (var ping in new int?[] { 30, 59, 60, 99, 100, 149, 150, 400, null })
            Line("signal-" + (ping is { } named ? named.ToString(System.Globalization.CultureInfo.InvariantCulture) : "none"), () =>
            {
                var network = new NetworkInfo("eu-central-1", ping);
                var (_, layout) = Scene(s =>
                {
                    s.Live.Bind(PreviewData.CreateStore());
                    s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, knownMurder), knownMurder, network, Clock.Now);
                });
                Bars(layout, LiveTiles.Bars(ping));
                var text = Part<TextBlock>(layout, "PingText");
                if (ping is { } ms)
                    Need(text.Visibility == Visibility.Visible && text.Text == ms.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ms",
                        "the ping reads '" + text.Text + "' (" + text.Visibility + ")");
                else Need(text.Visibility == Visibility.Collapsed, "a ping text shows without a ping");
            });
        Line("scene-card", () =>
        {
            var (shell, layout) = Scene(s => Lobby(s, PreviewData.Last("978978")));
            Need(layout.ShowsScene && !layout.ShowsTrial, "the lobby does not show the scene");
            var card = Part<Border>(layout, "SceneCard");
            At(card, layout, 8, 4, 1092, 220, "SceneCard");
            Glassy(shell, card, "SceneCard");
            var label = Part<TextBlock>(layout, "SceneLabel");
            var scene = LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive).Text;
            Need(Shown(label, layout) && label.Text == scene, "SceneLabel reads '" + label.Text + "', not '" + scene + "'");
            Need(Equals(label.FontFamily, shell.FindResource("TitleFont")) && label.FontWeight == FontWeights.Bold && label.FontSize == 26,
                "SceneLabel is " + label.FontFamily + " " + label.FontWeight + " " + label.FontSize + ", not TitleFont Bold 26");
            var strip = Part<Border>(layout, "StripHost");
            Need(Shown(strip, layout) && Near(BoxIn(strip, layout).Top, 236), "StripHost is at " + Describe(BoxIn(strip, layout)) + ", not from y 236");
            Need(FindButton(strip, WindowText.ShowLastTrial) is { } open && Shown(open, layout), "the strip holds no Son imtihanı gör");
            foreach (var name in tiles.Append("CodeArea"))
                Need(!Shown(Part<FrameworkElement>(layout, name), layout), name + " shows in the lobby");
        });
        Line("last-trial-view", () =>
        {
            var (shell, layout) = Scene(s =>
            {
                Lobby(s, PreviewData.Last("978978"));
                Click(s, WindowText.ShowLastTrial);
            });
            Need(layout.ShowsTrial && !layout.LiveShown, "Son imtihanı gör does not show the trial without the pill");
            var hero = BoxIn(Part<Border>(layout, "Hero"), layout);
            var back = Part<Border>(layout, "BackHost");
            var at = BoxIn(back, layout);
            Need(Shown(back, layout) && Near(at.Left - hero.Left, 16) && Near(at.Top - hero.Top, 14),
                "BackHost is at " + Describe(at) + ", not 16, 14 from the hero's corner " + Describe(hero));
            Need(FindButton(back, WindowText.Back) is { } geri && Shown(geri, layout), "BackHost holds no Geri");
            Click(shell, WindowText.Back);
            var after = Laid(shell);
            Need(after.ShowsScene && !after.ShowsTrial, "Geri does not show the scene again");
        });
        Line("live-takes-over", () =>
        {
            var last = PreviewData.Last("296296");
            var (shell, layout) = Scene(s =>
            {
                Lobby(s, last);
                Click(s, WindowText.ShowLastTrial);
            });
            var back = Part<Border>(layout, "BackHost");
            Need(layout.ShowsTrial && !layout.LiveShown && FindButton(back, WindowText.Back) is { } geri && Shown(geri, layout), "the last trial view is not open");
            var live = cycle[3];
            shell.Live.Render(LiveScreen.For(true, true, GameScene.TrialLoading, live), live, PreviewData.Network, Clock.Now, last);
            layout = Laid(shell);
            back = Part<Border>(layout, "BackHost");
            Need(layout.ShowsTrial && layout.LiveShown, "the live trial shows without the pill");
            Need(FindButton(back, WindowText.Back) is not { } left || !Shown(left, layout), "Geri stays over the live trial");
            Need(Part<TextBlock>(layout, "DifficultyText").Text == DifficultyBadge.For(live.Difficulty)!.Title, "the hero shows another trial than the live one");
        });
        Line("ref-in-seed-tile", () =>
        {
            var (shell, layout) = Scene(s => ShowTrial(s, cycle[10]));
            var tile = Part<Border>(layout, "SeedTile");
            var prompt = FindButton(tile, WindowText.RefPrompt) ?? throw new InvalidOperationException("the seed tile holds no REF button");
            Need(Shown(prompt, layout) && Inside(BoxIn(prompt, layout), BoxIn(tile, layout)),
                "the REF button at " + Describe(BoxIn(prompt, layout)) + " leaves the seed tile " + Describe(BoxIn(tile, layout)));
            Click(shell, WindowText.RefPrompt);
            TypeKey(shell, Key.D0, "ref-in-seed-tile");
            TypeKey(shell, Key.Enter, "ref-in-seed-tile");
            layout = Laid(shell);
            Need(shell.Live.Ref.ShowsInvalid, "0 and Enter show no red line");
            Need(Part<TextBlock>(layout, "SeedLabel").Visibility == Visibility.Collapsed, "SeedLabel shows while the REF field is open");
            var tileBox = BoxIn(tile, layout);
            var parts = ((Panel)shell.Live.Ref.View).Children.OfType<FrameworkElement>().Where(part => Shown(part, layout) && part.ActualWidth > 0).ToList();
            Need(parts.Count == 2, parts.Count + " REF part(s) shown, not the field and the red line");
            foreach (var part in parts)
                Need(Inside(BoxIn(part, layout), tileBox), "the REF " + part.GetType().Name + " at " + Describe(BoxIn(part, layout)) + " leaves the seed tile " + Describe(tileBox));
        });
        Line("seed-tile-seeded", () =>
        {
            var (shell, layout) = Scene(s => ShowTrial(s, knownMurder));
            var card = TrialCard.From(knownMurder, PreviewData.Network, Clock.Now);
            Need(card.SeedShort is not null && !card.SeedShortIsText, "the known murder's seed has no short label");
            SeedTile(shell, layout, card, refShown: false);
        });
        Line("seed-tile-seedless", () =>
        {
            var (shell, layout) = Scene(s => ShowTrial(s, cycle[10], SeedlessStore()));
            var card = TrialCard.From(cycle[10], PreviewData.Network, Clock.Now).ForSeedless(cycle[10].TrialId!, null);
            Need(card.Seed == "???" && card.SeedShort == WindowText.NoSeed, "the seedless card reads " + card.Seed + " / " + card.SeedShort);
            SeedTile(shell, layout, card, refShown: true);
            Need(SeedRow(shell) == ("???", WindowText.NoSeed), "the seed row reads " + SeedRow(shell));
        });
        Line("seed-tile-candidates", () =>
        {
            var (shell, layout) = Scene(s => BroadcastCandidates(s, 2, "02", "M", "23"));
            var state = cycle[19];
            var card = TrialCard.From(state, PreviewData.Network, Clock.Now).ForSeedless(state.TrialId!, null) with { SeedShort = WindowText.Candidates(2) };
            SeedTile(shell, layout, card, refShown: true);
            Need(SeedRow(shell) == ("???", WindowText.Candidates(2)), "the seed row reads " + SeedRow(shell));
        });
        foreach (var language in Locales.All)
            Line("title-whole-" + language[..2], () =>
            {
                var (_, layout) = Scene(s => ShowTrial(s, LongestTitle()), language);
                var title = Part<TextBlock>(layout, "TrialTitle");
                Need(Shown(title, layout) && title.Text.Length > 0 && !title.Text.Contains('\u2026'), "the title is '" + title.Text + "'");
                Need(!VisualReading.Trimmed(title), "'" + title.Text + "' is drawn with an ellipsis");
                var hero = BoxIn(Part<Border>(layout, "Hero"), layout);
                Need(Inside(BoxIn(title, layout), hero), "'" + title.Text + "' at " + Describe(BoxIn(title, layout)) + " leaves the hero " + Describe(hero));
            });
        foreach (var language in Locales.All)
            Line("tiles-fit-" + language[..2], () =>
            {
                foreach (var (what, build) in new (string, Action<ShellView>)[]
                {
                    ("the known murder", s => ShowTrial(s, knownMurder)),
                    ("two Broadcast candidates", s => BroadcastCandidates(s, 2, "02", "M", "23")),
                    ("the widest region at Insane", s =>
                    {
                        var state = knownMurder with { Difficulty = "Insane" };
                        s.Live.Bind(PreviewData.CreateStore());
                        s.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, new NetworkInfo(WidestRegion(s), 999), Clock.Now);
                    }),
                })
                {
                    var (shell, layout) = Scene(build, language);
                    if (what == "the known murder")
                    {
                        var picture = "modern-tiles-fit-" + language[..2] + ".png";
                        Save(shell, Path.Combine(outDir, picture));
                        Console.WriteLine(picture);
                    }
                    foreach (var name in tiles)
                    {
                        var tile = BoxIn(Part<Border>(layout, name), layout);
                        foreach (var text in VisualDescendants(Part<Border>(layout, name)).OfType<TextBlock>().Where(t => t.Text.Length > 0 && t.ActualWidth > 0 && Shown(t, layout)).ToList())
                        {
                            Need(Inside(BoxIn(text, layout), tile), what + ": '" + text.Text + "' at " + Describe(BoxIn(text, layout)) + " leaves " + name + " " + Describe(tile));
                            Need(text.Name == "RegionText" || !VisualReading.Trimmed(text), what + ": '" + text.Text + "' in " + name + " is cut");
                            if (!(text.Name == "RegionText" && VisualReading.Trimmed(text))
                                && WidthShortfall(shell, layout, Part<Border>(layout, name), text) is { } shortfall)
                                Need(false, what + ": '" + text.Text + "' in " + name + " is clipped: " + shortfall);
                        }
                    }
                    var region = Part<TextBlock>(layout, "RegionText");
                    if (VisualReading.Trimmed(region))
                        Need(region.ToolTip as string == region.Text, what + ": the trimmed region '" + region.Text + "' has no tooltip with its whole text");
                }
            });
        Line("design-ignored", () =>
        {
            var (shell, layout) = Scene(s => ShowTrial(s, knownMurder));
            shell.Live.SetDesign(DesignId.Design7);
            Need(shell.Live.Design == DesignId.Design7, "Live.Design is " + shell.Live.Design + " after SetDesign(Design7)");
            Need(ReferenceEquals(Laid(shell), layout), "SetDesign replaced the ModernLayout");
            // Only under Modern: an Outlast shell keeps its designs, also where a Modern shell was built after it and before its Tasarım
            // (whose design miniatures are built the first time it shows).
            var outlast = Shells.New(AppTheme.Outlast);
            _ = Shells.New(AppTheme.Modern);
            Need(Descendants(outlast.Live).OfType<ILiveLayout>().SingleOrDefault() is Design5Layout, "the Outlast shell does not draw Design5Layout");
            outlast.ShowTab(ShellTab.Settings);
            // Pictures of three designs: a ModernLayout would draw every one the same.
            var drawn = outlast.Settings.Design.DesignPictures.Select(ArtChecks.Pixels).ToList();
            Need(drawn.Count == 3 && drawn.All(pixels => pixels.Length > 0), "the Outlast shell has " + drawn.Count + " design miniatures, or an empty one");
            Need(!drawn[0].SequenceEqual(drawn[1]) && !drawn[1].SequenceEqual(drawn[2]) && !drawn[0].SequenceEqual(drawn[2]),
                "two of the Outlast shell's design miniatures are the same picture");
        });
        Line("under-bar-scales", () =>
        {
            var (shell, _) = Scene(s =>
            {
                ShowTrial(s, knownMurder);
                s.Update.Show("1.4.0");
            });
            Need(shell.Live.LayoutScale < 1, "the layout is not scaled under the bar (" + shell.Live.LayoutScale + ")");
            Need(((Border)shell.Live.FindName("FullPageHost")).Child is null, "a full page stands in for ModernLayout's page under the bar");
        });
        // The match summary card (spec 2026-12-25, section 3).
        static MatchSummaryCard? Card(ModernLayout layout) => Part<Border>(layout, "SummaryHost").Child as MatchSummaryCard;
        static List<TextBlock> Texts(MatchSummaryCard card) => VisualDescendants(card).OfType<TextBlock>().ToList();
        foreach (var language in Locales.All)
            Line("summary-fits-" + language[..2], () =>
            {
                foreach (var teams in new[] { false, true })
                {
                    var (_, layout) = Scene(s => LobbySummary(s, PreviewData.Summary(teams, i => i + new string('W', 63))), language);
                    var card = Card(layout) ?? throw new InvalidOperationException("no summary card");
                    var box = BoxIn(card, layout);
                    var strip = BoxIn(Part<Border>(layout, "StripHost"), layout);
                    Need(Near(box.Height, MatchSummaryCard.FullHeight) && Near(box.Width, 1092) && Near(box.Top, strip.Bottom + 12) && box.Bottom <= 664.5,
                        "the card is at " + Describe(box) + " under the strip " + Describe(strip));
                    var rows = VisualDescendants(card).OfType<Grid>().Where(g => g.Height == MatchSummaryCard.RowHeight).ToList();
                    Need(rows.Count == (teams ? 8 : 4), rows.Count + " rows");
                    foreach (var text in Texts(card))
                    {
                        Need(Inside(BoxIn(text, layout), box), "'" + text.Text + "' at " + Describe(BoxIn(text, layout)) + " leaves the card");
                        // A name ends in an ellipsis; every other text is whole.
                        if (text.Text.Length >= 60) continue;
                        var width = text.ActualWidth;
                        text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        Need(text.DesiredSize.Width - text.Margin.Left - text.Margin.Right <= width + 0.5, "'" + text.Text + "' is cut");
                    }
                    foreach (var row in rows)
                    {
                        var parts = row.Children.OfType<FrameworkElement>().Where(p => p.ActualWidth > 0).Select(p => BoxIn(p, row)).OrderBy(b => b.Left).ToList();
                        for (var i = 1; i < parts.Count; i++) Need(parts[i].Left >= parts[i - 1].Right - 0.5, "a row's parts overlap");
                    }
                }
            });
        // lobby-summary-m.png (a trial: one table) and lobby-summary-teams-m.png (Hunt: two teams).
        Line("summary-pictures", () =>
        {
            foreach (var teams in new[] { false, true })
                Render(outDir, teams ? "lobby-summary-teams-m" : "lobby-summary-m", s => LobbySummary(s, PreviewData.Summary(teams)), localesFolder);
        });
        Line("summary-own-first", () =>
        {
            var (_, layout) = Scene(s => LobbySummary(s, PreviewData.Summary()));
            var card = Card(layout) ?? throw new InvalidOperationException("no summary card");
            TextBlock Read(string text) => Texts(card).FirstOrDefault(t => t.Text == text) ?? throw new InvalidOperationException("no '" + text + "'");
            Need(BoxIn(Read(WindowText.OwnTeam), layout).Left < BoxIn(Read(WindowText.RivalTeam), layout).Left, "the owner's team is not left");
            var own = Read("Player6");
            Need(own.FontWeight == FontWeights.SemiBold && BoxIn(own, layout).Right < 560, "the owner's row is not SemiBold in the left table");
            Need(Read("Player1").FontWeight == FontWeights.Normal, "another row is SemiBold");
            Need(VisualDescendants(card).OfType<Border>().Count(b => b.Width == 3 && ColourOf(b.Background) == Hex("#E5484D")) == 1, "not one accent mark");
        });
        Line("summary-under-bar", () =>
        {
            var (shell, layout) = Scene(s =>
            {
                LobbySummary(s, PreviewData.Summary());
                s.Update.Show("1.4.0");
            });
            Need(shell.Live.LayoutScale < 1, "the layout is not scaled under the bar");
            Need(Card(layout) is { } card && Shown(card, layout) && BoxIn(card, layout).Bottom <= 664.5, "the card is not in the scaled page");
        });
        Line("summary-gone-in-trial", () =>
        {
            var (shell, layout) = Scene(s => LobbySummary(s, PreviewData.Summary()));
            Need(Card(layout) is not null, "no summary card in the lobby");
            shell.Live.Render(LiveScreen.For(true, true, GameScene.TrialLoading, knownMurder), knownMurder, PreviewData.Network, Clock.Now,
                PreviewData.Last("978978"));
            Need(Card(Laid(shell)) is null, "the card stays in a trial");
        });
        Line("summary-gone-without-block", () =>
        {
            var (shell, layout) = Scene(s => Lobby(s, PreviewData.Last("978978")));
            Need(Card(layout) is null, "a card shows without a summary");
            shell.Live.ShowSummary(PreviewData.Summary() with { TrialId = "TSR_MT01" });
            Need(Card(Laid(shell)) is null, "another trial's summary shows");
            shell.Live.ShowSummary(PreviewData.Summary());
            Need(Card(Laid(shell)) is not null, "the last trial's summary does not show");
            shell.Live.ShowSummary(null);
            Need(Card(Laid(shell)) is null, "the card stays without a summary");
        });
        Line("summary-after-switch", () =>
        {
            var (shell, _) = Scene(s => LobbySummary(s, PreviewData.Summary()));
            var store = PreviewData.CreateStore();
            var drafts = PreviewData.CreateDrafts();
            foreach (var theme in new[] { AppTheme.Outlast, AppTheme.Modern })
                shell = ShellSetup.Rebuild(shell, AppSettings.Default with { Theme = theme }, Locales.Turkish, Shells.NullPicks,
                    s => Shells.PreviewBind(s, store, drafts));
            Lobby(shell, PreviewData.Last("978978"), store);
            shell.ShowTab(ShellTab.Live);
            Need(Card(Laid(shell)) is not null, "the card is gone after Modern, Outlast, Modern");
        });
        Line("summary-names", () =>
        {
            var summary = PreviewData.Summary();
            var (_, layout) = Scene(s => LobbySummary(s, summary));
            var card = Card(layout) ?? throw new InvalidOperationException("no summary card");
            var icons = VisualDescendants(card).OfType<Label>().ToList();
            var names = icons.Select(System.Windows.Automation.AutomationProperties.GetName).ToList();
            Need(icons.All(i => i.ToolTip as string == System.Windows.Automation.AutomationProperties.GetName(i)), "a tooltip is not the icon's name");
            var expected = summary.Players.SelectMany(p => p.Rigs.Select(WindowText.Rig).Concat(p.Rounds.Select(r => WindowText.Role(r.Role)))).ToList();
            Need(names.OrderBy(n => n).SequenceEqual(expected.OrderBy(n => n)), "the icons are named " + string.Join(", ", names));
        });
        Line("glyphs", () =>
        {
            string[] names =
            {
                "BroadcastDot", "BroadcastArcs", "Stopwatch", "Key", "Check",
                "RigStun", "RigBlind", "RigBarricade", "RigJammer", "RigHeal", "RigXRay", "RoleReagent", "RoleImposter",
                "RigStim", "RigSteelTrap", "RigMotionSensor", "RigDisguise", "RigLure",
            };
            Need(LiveGlyphs.All.Count == names.Length && names.All(LiveGlyphs.All.ContainsKey), "the figures are " + string.Join(", ", LiveGlyphs.All.Keys));
            var pen = new Pen(Brushes.Black, 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            foreach (var (name, figure) in LiveGlyphs.All)
            {
                var grid = name == "Check" ? 16 : 24;
                Need(figure.IsFrozen && !figure.IsEmpty(), name + " is not frozen or is empty");
                var bounds = name == "BroadcastDot" ? figure.Bounds : figure.GetRenderBounds(pen);
                Need(!bounds.IsEmpty && bounds.Width > 0 && bounds.Height > 0, name + " draws nothing");
                Need(bounds.Left >= -0.05 && bounds.Top >= -0.05 && bounds.Right <= grid + 0.05 && bounds.Bottom <= grid + 0.05,
                    name + "'s bounds " + bounds + " leave the " + grid + " grid");
            }
        });
    }
    finally
    {
        // What runs next reads Turkish and the Outlast theme in the application's resources.
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use(Locales.Turkish);
        Shells.New();
    }
    return bad;
}

// Why a tile's text does not get the width it asks for, or null: a clip its own layout slot puts on it, or an end beyond the tile's text
// column, the third of the columns of the grid directly under the tile (<card> holds its top line, which holds that grid; the seed row
// inside it has three columns of its own). A text with no ellipsis of its own is cut there unseen.
static string? WidthShortfall(ShellView shell, FrameworkElement layout, Border card, TextBlock text)
{
    if (card.Child is not Border { Child: Grid { ColumnDefinitions.Count: 3 } tile }) return "no text column in its tile";
    var column = tile.ColumnDefinitions[2];
    var columnRight = tile.TransformToAncestor(layout).Transform(new Point(column.Offset + column.ActualWidth, 0)).X;
    var clipped = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(text) is not null;
    var left = BoxIn(text, layout).Left;
    text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    var wanted = text.DesiredSize.Width - text.Margin.Left - text.Margin.Right;
    text.InvalidateMeasure();
    LayOut(shell);
    if (clipped) return "its slot cuts it (it asks for " + wanted.ToString("0.#") + ")";
    return left + wanted <= columnRight + 0.5 ? null
        : "it asks for " + wanted.ToString("0.#") + " from x " + left.ToString("0.#") + ", past its column's end " + columnRight.ToString("0.#");
}

// Each check on a fresh Turkish shell in <theme>; prints "<label> ok <name><suffix>".
static void RunChecks(string label, IEnumerable<(string Name, Action<ShellView> Check)> checks, string localesFolder,
    AppTheme theme = AppTheme.Outlast, string suffix = "")
{
    try
    {
        foreach (var (name, check) in checks)
        {
            Art.LocalesFolder = localesFolder;
            UiLanguage.Use(Locales.Turkish);
            var shell = Shells.New(theme);
            check(shell);
            Console.WriteLine(label + " ok " + name + suffix);
            Shells.LetGo();
        }
    }
    finally
    {
        // What runs next reads the Outlast theme in the application's resources.
        if (theme != AppTheme.Outlast) Shells.Start();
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

            DecoderMidEntry(s, 13, drafts);
            Again(cycle[13], "Triangle 123 · Skull 34_ · Sun ___", "Decoder (MHS)");
            DecoderMidEntry(s, 15, drafts);
            Again(cycle[15], "Spiral 736 · Skull 48_ · Triangle 139 · Sun ___ · Star ___", "Decoder (CHJ)");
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
                var typedShell = Shells.New();
                DecoderMidEntry(typedShell, index, drafts);
                var draft = drafts.Find(state.RunKey) ?? throw new InvalidOperationException("decoder-draft-draws-same: no draft for state " + index + ".");
                var typed = LiveBytes(typedShell);
                var restored = Shells.New();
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

// Release 1.3.0 (spec B, D): the source line and the vote row. Murder, broadcast and a raw (unparsable) code in each source state;
// Beguile and Win the Truth with an adder's badge; the gate closed; the cross pressed; and the last trial view.
static IEnumerable<(string Name, Action<ShellView> Build)> SourceScenes()
{
    foreach (var (format, index) in new[] { ("murder", 2), ("broadcast", 4), ("raw", 12) })
        foreach (var (state, meta) in Sources.States)
            yield return ("source-" + format + "-" + state, s => ShowSource(s, PreviewData.Cycle(Clock.Started)[index], meta, store: format == "raw" ? RawStore() : null));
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
static AnswerStore ShowSource(ShellView shell, TrialState state, CodeMeta? meta, bool gateOpen = true, AnswerStore? store = null)
{
    store = SourceStore(store ?? PreviewData.CreateStore(), state.TrialId!, state.Seed!, meta);
    shell.Live.UseVotes(() => gateOpen, (trial, seed, _, pressed) => store.ApplyVote(trial, seed, pressed));
    ShowTrial(shell, state, store);
    return store;
}

// The store's own code for (trial, seed) becomes the community code with <meta>, next to the preview contributors
// (null meta: the store as it is, the code stays the player's own).
static AnswerStore SourceStore(AnswerStore store, string trial, string seed, CodeMeta? meta)
{
    if (meta is not null && store.Table.Find(trial, seed) is { } shown)
        store.SetCommunity(CommunityCodes.Create("render", new (AnswerEntry, CodeMeta?)[] { (shown, meta) }, PreviewData.Contributors()));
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

// The İstatistik page over five trials' codes, then a codes sync brings <count> contributors (0: none); scrolled
// to the end, where the card is.
static AnswerStore StatsContributors(ShellView shell, int count)
{
    var store = new AnswerStore(StatsTable(("RES_MT01", 914), ("TSR_MT01", 916), ("CHJ_MT02", 882), ("FPI_MT01", 793), ("MHS_MT01", 11)), _ => null);
    shell.Stats.Bind(store);
    shell.ShowTab(ShellTab.Stats);
    store.SetCommunity(CommunityCodes.Create("render", Array.Empty<(AnswerEntry, CodeMeta?)>(), PreviewData.Contributors(count)));
    shell.Stats.ScrollToEnd();
    return store;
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
        // Every design places the line and the row inside the live view for every format (Murder, Broadcast, Beguile, Win the Truth,
        // Decoder, and a stored code that does not parse, shown raw), design switches included.
        ("every-design-places-them", s =>
        {
            foreach (var (index, raw) in new[] { (2, false), (4, false), (6, false), (8, false), (14, false), (12, true) })
            {
                ShowSource(s, PreviewData.Cycle(Clock.Started)[index], Sources.ByUp, store: raw ? RawStore() : null);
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
        // The İstatistik card follows the store: a vote keeps the list (no rebuild), a sign-out hides the card.
        ("stats-follows-the-store", s =>
        {
            var store = ShowSource(s, murder, Sources.ByUp);
            s.Stats.Bind(store);
            var card = FindNamed(s.Stats, "ContributorsBlock");
            var before = FindLogical<PlayerBadge>(FindNamed(s.Stats, "LeftContributors"));
            Expect(card.Visibility == Visibility.Visible && before is not null, "stats-follows-the-store: the card does not show the contributors.");
            Click(s, WindowText.VoteDown);
            Expect(ReferenceEquals(before, FindLogical<PlayerBadge>(FindNamed(s.Stats, "LeftContributors"))),
                "stats-follows-the-store: a vote rebuilt the card.");
            store.SetCommunity(CommunityCodes.Empty);
            Expect(card.Visibility == Visibility.Collapsed, "stats-follows-the-store: the card stays after a sign-out.");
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

// A key through the code section's own key path (as from the window; <repeat>: the auto-repeat of a held key). That path
// ignores Ctrl/Alt combinations and reads the real keyboard: wait for a held modifier to be released, and fail rather than
// draw a wrong scene.
static void TypeKey(ShellView shell, Key key, string scene, bool repeat = false)
{
    // A person typing in another window can press a modifier between the wait and the key: a refused key is tried again.
    var deadline = DateTime.Now.AddSeconds(60);
    var taken = false;
    while (!taken && DateTime.Now < deadline)
    {
        WaitForNoModifier(shell, deadline);
        taken = shell.Live.HandleKey(key, repeat);
        if (!taken)
        {
            Thread.Sleep(50);
            shell.Dispatcher.Invoke(DispatcherPriority.Background, () => { });
        }
    }
    if (!taken)
        throw new InvalidOperationException(scene + ": the code section did not take " + key + " (a modifier key is held?).");
}

// The thread's key state only moves when it takes messages, so every wait turn lets the dispatcher run.
static void WaitForNoModifier(ShellView shell, DateTime deadline)
{
    while (Keyboard.Modifiers != ModifierKeys.None && DateTime.Now < deadline)
    {
        Thread.Sleep(50);
        shell.Dispatcher.Invoke(DispatcherPriority.Background, () => { });
    }
}

// The auto-repeat of a held <key> through the window's key path, once, with no modifier held: whether the path took it.
static bool TypeHeldOnce(ShellView shell, Key key)
{
    WaitForNoModifier(shell, DateTime.Now.AddSeconds(60));
    return shell.Live.HandleKey(key, repeat: true);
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
                // A Modern shell draws ModernLayout for every design: only there is design 7's SEED No. not on screen.
                if (design == DesignId.Design7 && !Descendants(s.Live).Any(e => e is ModernLayout)
                    && Descendants(s.Live).OfType<FrameworkElement>().First(e => e is Design7Layout).FindName("SeedNo") is TextBlock no)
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
    RunChecks("REF-CHECK", checks, localesFolder, AppTheme.Modern, "-m");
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
// a panel in the theme's window colour laid over the whole view, with the theme's own dictionary (Motion reads its colours).
static void ButtonsSheet(ShellView shell, AppTheme theme)
{
    string[] titles = { "Normal", "Üzerinde", "Basılı", "Klavye odağı", "Devre dışı" };
    var states = new[] { MotionState.Idle, MotionState.Hover, MotionState.Pressed, MotionState.Focused, MotionState.Disabled };
    var rows = new (string Label, string Style, string Text)[]
    {
        ("Birincil", "PrimaryButton", WindowText.Save), ("İkincil", "SecondaryButton", WindowText.ContactOwner), ("Tehlike", "DangerButton", WindowText.DeleteAll),
    };
    var dictionary = AppThemes.Load(theme);
    var grid = new Grid { Background = (Brush)dictionary["Bg"] };
    // Over the rail and the page area both (the shell's two columns, both rows).
    Grid.SetRowSpan(grid, 2);
    Grid.SetColumnSpan(grid, 2);
    grid.Resources.MergedDictionaries.Add(dictionary);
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

static void EntryWithError(ShellView shell)
{
    ShowTrial(shell, PreviewData.Cycle(Clock.Started)[3], PreviewData.CreateStore(_ => "disk dolu"));
    shell.Live.Code.Input!.Load("145");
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

// About as many community codes as the server starts with, on trials the own samples (Sample, Many) never use, so
// none of the own rows is dropped as equal to a community code.
static AnswerTable CommunitySample() =>
    StatsTable(("RES_MT01", 999), ("TSR_MT01", 999), ("FPI_MT02", 999), ("TSR_MT02", 457));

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

// The shell as a maximized window on a work area of <areaWidth> x <areaHeight> draws it (UseFrame), then the scene.
static void Maximized(ShellView shell, Action build, double areaWidth = WideAreaWidth, double areaHeight = WideAreaHeight)
{
    UseFrame(shell, areaWidth, areaHeight);
    build();
}

// What MainWindow.ApplyFrame does for a maximized window on that work area (no inset) at <scale> (Otomatik unless a check
// names a percent), through the same ShellFit: the restore glyph, the shell's design size from ShellFrame.Maximized and the
// chrome (rail, title bar, bars) drawn at its factor.
static MaximizedFrame UseFrame(ShellView shell, double areaWidth, double areaHeight, UiScale scale = UiScale.Auto)
{
    var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), areaWidth, areaHeight, scale);
    ShellFit.Maximize(shell, frame);
    return frame;
}

// What MainWindow.ApplyFrame does when the window is restored (ShellFit): the maximize glyph, the 1184 x 720 design size
// and the chrome at its design size.
static void Restore(ShellView shell) => ShellFit.Restore(shell);

// The shell's own design size: 1184 x 720, or the maximized frame's (UseFrame).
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

// The screens a scene is checked on: the three of IslandScreens, and for Klasik's scenes (no design prefix) also 1080p125 (1920 x 1080 px at
// scale 1.25), where the window's whole device pixels and the half-width cap round differently than at 100 and 150 %. The other designs
// skip it to keep the run's length (4 screens instead of 3 for every scene would be a third longer).
static (string Name, int Width, int Height, double Scale)[] IslandScreensFor(string scene) =>
    IslandDesignOf(scene) == IslandDesign.Classic ? IslandScreens().Append(("1080p125", 1920, 1080, 1.25)).ToArray() : IslandScreens();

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

// A Soon trial's code stored for the run's seed (the community's 4601 for PF_Trial 8008): the section shows it read-only, a Known snapshot.
static IslandInput IslandSoonKnown()
{
    var s = PreviewData.Trial("PF_Trial", "Normal", "8008", IslandNow().AddMinutes(-2));
    var table = PreviewData.CreateStore().Table.Put(IslandEntry("PF_Trial", "8008", "4601"));
    return IslandInputOf(s, IslandSnap(s, null, table, "4601"), table);
}

// A found code (folded onto the Compact pill) on a run with the given modifiers, optionally ended with a result.
static IslandInput IslandKnownWith(string trial, string seed, string code, System.Collections.Immutable.ImmutableList<string> mods, Func<TrialState, TrialState>? change = null)
{
    var known = IslandKnown(trial, seed, code) with { Folded = true, Info = true };
    var s = known.State with { Modifiers = mods };
    return known with { State = change is null ? s : change(s) };
}

// A run that joined in progress (the log's StageStarted came from another phase: no clock, NoClock) and ended with an outcome and a
// result: it has no time at all, and every design must still show the grade and the score.
static IslandInput IslandNoClockEnded()
{
    var s = IslandRun("RES_MT01", null) with
    {
        Modifiers = IslandMods("EasyMode", "LargeGiftsSecondaryObj", "Bleeding"), StartedAt = null, NoClock = true,
        EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("B+", 4200), Outcome = TrialOutcome.Success,
    };
    return IslandInputOf(s, IslandSnap(s, null, IslandMurder()), IslandMurder()) with { Info = true };
}

static bool IslandLongCodeScene(string name) =>
    name is "strip-live-code-long" or "strip-live-decoder-long" or "strip-saved-long" or "capsule-live-code-long" or "capsule-live-decoder-long" or "capsule-saved-long";

// A Decoder run's found code (five three-digit groups) with sixteen modifiers.
static IslandInput IslandDecoderKnown() =>
    IslandKnownWith("CHJ_MT02", "291291", "Skull 058 \u00B7 Spiral 946 \u00B7 Triangle 812 \u00B7 Star 295 \u00B7 Sun 294", IslandMods(IslandManyModifiers()));

// The saved card of a long raw code (it does not parse as a Decoder code), on a run with sixteen modifiers and the info row on.
static IslandInput IslandSavedLong()
{
    var s = IslandRun("MHS_MT01", null) with { Modifiers = IslandMods(IslandManyModifiers()) };
    return IslandInputOf(s, null, AnswerTable.Empty) with { Saved = IslandEntry("MHS_MT01", "", IslandLongRawCode()), Info = true };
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
    // The owner's two start cards (live test 2026-12-19): seedless, pre-start; in Turkish their titles were cut with room to spare.
    yield return ("start-chj2-tr-live", () =>
    {
        var s = PreviewData.Trial("CHJ_MT02", "Easy", null, IslandNow().AddSeconds(-1)) with { StartedAt = null };
        return IslandInputOf(s, null, PreviewData.CreateStore().Table) with { ShowsStart = true };
    });
    yield return ("start-fpc-tr-live", () =>
    {
        var s = PreviewData.Trial("FPC_MT01", "Insane", null, IslandNow().AddSeconds(-1)) with { StartedAt = null };
        return IslandInputOf(s, null, PreviewData.CreateStore().Table) with { ShowsStart = true };
    });
    // Spec 2026-12-22-season8-trials: a Season 8 trial's start card (Defile the Blood Bag, a soon trial on the new map): its name, map
    // and photo.
    yield return ("season8-bl", () =>
    {
        var s = PreviewData.Trial("BL_Trial", "Hard", null, IslandNow().AddSeconds(-1)) with { StartedAt = null };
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
    // Wave minor 4: a saved own raw code (one that does not parse in its trial's format) of the longest length; past the cap its
    // line ends in an ellipsis. The scene keeps its free-text name so --compare still pairs it.
    yield return ("saved-freetext-long", () =>
    {
        var s = IslandRun("MHS_MT01", null);
        return IslandInputOf(s, null, AnswerTable.Empty) with { Saved = IslandEntry("MHS_MT01", "", IslandLongRawCode()) };
    });
    yield return ("lobby", () => IslandInputOf(TrialState.Inactive, null, PreviewData.CreateStore().Table, PreviewData.Last("978978")));
    yield return ("found-decoder", () => IslandKnown("MHS_MT01", "282282", "Triangle 438 · Skull 345 · Sun 574"));
    yield return ("found-beguile", () => IslandKnown("FPI_MT01", "77077", "moon spades heart moon"));
    yield return ("found-freetext", () => IslandKnown("MHS_MT01", "396396", RawCode));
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
    yield return ("folded-found-freetext", () => IslandKnown("MHS_MT01", "396396", RawCode) with { Folded = true });
    yield return ("folded-found-long-title", () =>
    {
        var s = IslandRun(IslandLongest(), "512512");
        var snap = new CodeSnapshot(s.RunKey, s.TrialId!, s.Seed, false, null, "Taç 1, Kupa 5", null);
        return IslandInputOf(s, snap, AnswerTable.Empty) with { Folded = true };
    });
    // Wave minor 4: the one fold that draws symbol icons, and the longest own raw code (its line ends in an ellipsis past the cap).
    yield return ("folded-found-beguile", () => IslandKnown("FPI_MT01", "77077", "moon spades heart moon") with { Folded = true });
    yield return ("folded-found-freetext-long", () => IslandKnown("MHS_MT01", "396396", IslandLongRawCode()) with { Folded = true });
    // Final fix wave, ruling 1(b): a Soon trial's read-only code (PF_Trial, seed 8008, the community code 4601) is a found raw code like
    // found-freetext, folded like folded-found-freetext; never the quick keycap or quick entry.
    yield return ("soon-known", IslandSoonKnown);
    yield return ("folded-soon-known", () => IslandSoonKnown() with { Folded = true });
    yield return ("folded-candidates", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, IslandSnap(s, "62_", IslandMurder()), IslandMurder()) with { Folded = true };
    });
    // Quick entry (task 4): the open mode's states and the quick keycap.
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
        // The cursor is in Spiral (the first box): its frame is the selected box.
        return IslandInputOf(s, IslandSnap(s, "Spiral 38_ · Skull 4__ · Triangle ___ · Sun ___ · Star ___", AnswerTable.Empty) with { ActiveBox = 0 }, AnswerTable.Empty)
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
        return IslandInputOf(s, IslandSnap(s, "Spiral ___ · Skull ___ · Triangle 812 · Sun ___ · Star ___", IslandDecoder()), IslandDecoder())
            with { Quick = new QuickView(QuickKind.Ref, false, "29", false) };
    });
    yield return ("compact-f1", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, IslandSnap(s, null, IslandMurder()), IslandMurder()) with { OpenKey = KeyBindings.Default.Quick.Text };
    });
    // The widest chord a user can bind, measured in the keycap's face (LongChords.Island): every skin's keycap grows with it, never trims it.
    yield return ("keycap-long", () =>
    {
        var s = IslandRun("RES_MT01", null);
        return IslandInputOf(s, IslandSnap(s, null, IslandMurder()), IslandMurder()) with { OpenKey = LongChords.Island };
    });
    // The info row (the info key): the map, the difficulty and the result; the runs carry modifiers, which the island never draws (no-symbols).
    yield return ("info-run", () =>
    {
        var s = IslandRun("RES_MT01", null) with { Modifiers = IslandMods("Bleeding", "MirrorWorld", "TrappedDoors", "ExitRush", "LimitedIntel", "Jaeger") };
        return IslandInputOf(s, IslandSnap(s, null, IslandMurder()), IslandMurder()) with { Info = true };
    });
    yield return ("info-lobby", () =>
    {
        var last = PreviewData.Last("978978");
        last = last with { State = last.State with { Modifiers = IslandMods("Bleeding", "TrappedDoors", "ExitRush", "HudImmersion") } };
        return IslandInputOf(TrialState.Inactive, null, PreviewData.CreateStore().Table, last) with { Info = true };
    });
    // The start card already draws the map and the difficulty: with F2 on and modifiers on the run it still has no info row.
    yield return ("info-start", () =>
    {
        var s = PreviewData.Trial("SMC_MT01", "Easy", "396396", IslandNow().AddSeconds(-1)) with { StartedAt = null, Modifiers = IslandMods("Bleeding", "TrappedDoors", "ExitRush") };
        return IslandInputOf(s, null, PreviewData.CreateStore().Table) with { ShowsStart = true, Info = true };
    });
    // The tallest kinds with the info row under the Found / Candidates header (the run carries sixteen modifiers).
    yield return ("info-found", () =>
    {
        var s = IslandRun("RES_MT01", null) with { Modifiers = IslandMods(IslandManyModifiers()) };
        return IslandInputOf(s, IslandSnap(s, "6_5", IslandMurder()), IslandMurder()) with { Info = true };
    });
    yield return ("info-candidates", () =>
    {
        var s = IslandRun("RES_MT01", null) with { Modifiers = IslandMods(IslandManyModifiers()) };
        return IslandInputOf(s, IslandSnap(s, "62_", IslandMurder()), IslandMurder()) with { Info = true };
    });
    // The end-of-trial result chip under the map and the difficulty (a run at StageSuccess, and the lobby's last trial).
    yield return ("info-result-end", () =>
    {
        var s = IslandRun("RES_MT01", null) with
        {
            Modifiers = IslandMods("Bleeding", "MirrorWorld", "TrappedDoors", "ExitRush", "LimitedIntel", "Jaeger"),
            EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10150),
        };
        return IslandInputOf(s, IslandSnap(s, null, IslandMurder()), IslandMurder()) with { Info = true };
    });
    yield return ("info-result-lobby", () =>
    {
        var last = PreviewData.Last("978978");
        last = last with { State = last.State with { Modifiers = IslandMods("Bleeding", "TrappedDoors", "ExitRush", "HudImmersion"), Result = new TrialResult("B+", -1250) } };
        return IslandInputOf(TrialState.Inactive, null, PreviewData.CreateStore().Table, last) with { Info = true };
    });
    // A run that joined in progress (no clock) and ended with a result: the result chip shows whatever the clock says.
    yield return ("info-result-noclock", () => IslandNoClockEnded());
    // The longest trial name of the scene's language with the count chip of five candidates (the chip is set on the model:
    // the longest name is not always the name of a trial that has candidates), and the same name on the start card, where
    // the 28 px title is the one that reaches the cap on a small screen.
    yield return ("long-title", () => IslandInputOf(IslandRun(IslandLongest(), "512512"), null, AnswerTable.Empty));
    yield return ("long-title-start", () => IslandInputOf(IslandRun(IslandLongest(), "512512") with { StartedAt = null }, null, AnswerTable.Empty) with { ShowsStart = true });

    // Şerit (task 3): the design's scenes; the name's "strip-" prefix draws them in IslandDesign.Strip (IslandDesignOf).
    var stripMods = IslandMods("EasyMode", "LargeGiftsSecondaryObj");
    IslandInput StripStart(string trial, bool info) =>
        IslandInputOf(PreviewData.Trial(trial, "Easy", "396396", IslandNow().AddSeconds(-1)) with { StartedAt = null, Modifiers = stripMods },
            null, PreviewData.CreateStore().Table) with { ShowsStart = true, Info = info };
    IslandInput StripRun(string? code, bool info, System.Collections.Immutable.ImmutableList<string> mods, Func<TrialState, TrialState>? change = null)
    {
        var s = IslandRun("RES_MT01", null) with { Modifiers = mods };
        if (change is not null) s = change(s);
        return IslandInputOf(s, IslandSnap(s, code, IslandMurder()), IslandMurder()) with { Info = info };
    }
    IslandInput EndedSixteen() => StripRun("62_", true, IslandMods(IslandManyModifiers()),
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10150), Outcome = TrialOutcome.Success }) with { Folded = true };
    yield return ("strip-start", () => StripStart("SMC_MT01", true));
    yield return ("strip-start-noinfo", () => StripStart("SMC_MT01", false));
    yield return ("strip-start-long-title", () =>
        IslandInputOf(IslandRun(IslandLongest(), "512512") with { StartedAt = null, Modifiers = stripMods }, null, AnswerTable.Empty) with { ShowsStart = true, Info = true });
    yield return ("strip-live", () => StripRun(null, true, stripMods));
    yield return ("strip-live-noinfo", () => StripRun(null, false, stripMods));
    yield return ("strip-live-code", () => IslandKnown("RES_MT01", "978978", "266") with { Folded = true, Info = true });
    yield return ("strip-live-candidates-chip", () => StripRun("62_", true, stripMods) with { Folded = true });
    yield return ("strip-ended-result", () => StripRun(null, true, stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    yield return ("strip-ended-fail", () => StripRun(null, true, stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("C-", 4300), Outcome = TrialOutcome.Fail }));
    // A result with no modifiers: no separator or slot left over.
    yield return ("strip-ended-result-nomods", () => StripRun(null, true, IslandMods(),
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    yield return ("strip-lobby", () =>
    {
        var last = PreviewData.Last("978978");
        last = last with { State = last.State with { Modifiers = stripMods, Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success } };
        return IslandInputOf(TrialState.Inactive, null, PreviewData.CreateStore().Table, last) with { Info = true };
    });
    yield return ("strip-ended-noclock", () => IslandNoClockEnded());
    // A long folded code (and sixteen modifiers on the run): the code ends in an ellipsis first, the title last.
    yield return ("strip-live-code-long", () => IslandKnownWith("MHS_MT01", "396396", IslandLongRawCode(), IslandMods(IslandManyModifiers())));
    yield return ("strip-live-decoder-long", () => IslandDecoderKnown());
    yield return ("strip-saved-long", () => IslandSavedLong());
    // The owner's two start cards (see start-chj2-tr-live) in this design: the whole title in the window's box and on a morph's first frame.
    yield return ("strip-start-chj2-tr-live", () => IslandScenes().First(x => x.Name == "start-chj2-tr-live").Input());
    yield return ("strip-start-fpc-tr-live", () => IslandScenes().First(x => x.Name == "start-fpc-tr-live").Input());
    yield return ("strip-saved", () =>
    {
        var s = IslandRun("RES_MT01", null) with { Modifiers = stripMods };
        return IslandInputOf(s, null, IslandMurder()) with { Saved = IslandEntry("RES_MT01", "", "266"), Info = true };
    });
    // Eighty modifiers on the run: the bar draws none of them (no-symbols).
    yield return ("strip-info-long", () => StripRun(null, true, IslandMods(IslandOverflowModifiers())));
    // Found while expanded draws Klasik's content on Klasik's pill in every design.
    yield return ("strip-found-expanded", () => StripRun("6_5", true, stripMods));
    // An ended run with a result, a candidates chip and sixteen modifiers (720p100 picture).
    yield return ("strip-ended-sixteen", () => EndedSixteen());
    yield return ("strip-keycap-long", () => StripRun(null, true, stripMods) with { OpenKey = LongChords.Island });

    // Kapsül (task 4): the design's scenes; the name's "capsule-" prefix draws them in IslandDesign.Capsule (IslandDesignOf).
    yield return ("capsule-start", () => StripStart("SMC_MT01", true));
    yield return ("capsule-start-noinfo", () => StripStart("SMC_MT01", false));
    yield return ("capsule-start-long-title", () =>
        IslandInputOf(IslandRun(IslandLongest(), "512512") with { StartedAt = null, Modifiers = stripMods }, null, AnswerTable.Empty) with { ShowsStart = true, Info = true });
    yield return ("capsule-live", () => StripRun(null, true, stripMods));
    yield return ("capsule-live-noinfo", () => StripRun(null, false, stripMods));
    yield return ("capsule-live-code", () => IslandKnown("RES_MT01", "978978", "266") with { Folded = true, Info = true });
    yield return ("capsule-live-candidates-chip", () => StripRun("62_", true, stripMods) with { Folded = true });
    yield return ("capsule-ended-result", () => StripRun(null, true, stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    yield return ("capsule-ended-result-nomods", () => StripRun(null, true, IslandMods(),
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    yield return ("capsule-ended-fail", () => StripRun(null, true, stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("C-", 4300), Outcome = TrialOutcome.Fail }));
    yield return ("capsule-lobby", () =>
    {
        var last = PreviewData.Last("978978");
        last = last with { State = last.State with { Modifiers = stripMods, Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success } };
        return IslandInputOf(TrialState.Inactive, null, PreviewData.CreateStore().Table, last) with { Info = true };
    });
    yield return ("capsule-ended-noclock", () => IslandNoClockEnded());
    // The quick keycap is drawn whenever the model has an open key: after the result in the data pod, with a folded code line too.
    yield return ("capsule-live-f1", () => StripRun(null, true, stripMods) with { OpenKey = KeyBindings.Default.Quick.Text });
    yield return ("capsule-keycap-long", () => StripRun(null, true, stripMods) with { OpenKey = LongChords.Island });
    yield return ("capsule-ended-f1", () => StripRun(null, true, stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }) with { OpenKey = KeyBindings.Default.Quick.Text });
    yield return ("capsule-ended-keycap-long", () => StripRun(null, true, stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }) with { OpenKey = LongChords.Island });
    yield return ("capsule-live-code-f1", () => IslandKnown("RES_MT01", "978978", "266") with { Folded = true, Info = true, OpenKey = KeyBindings.Default.Quick.Text });
    yield return ("capsule-code-keycap-long", () => IslandKnown("RES_MT01", "978978", "266") with { Folded = true, Info = true, OpenKey = LongChords.Island });
    yield return ("capsule-live-code-long", () => IslandKnownWith("MHS_MT01", "396396", IslandLongRawCode(), IslandMods(IslandManyModifiers())));
    yield return ("capsule-live-decoder-long", () => IslandDecoderKnown());
    yield return ("capsule-saved-long", () => IslandSavedLong());
    yield return ("capsule-start-chj2-tr-live", () => IslandScenes().First(x => x.Name == "start-chj2-tr-live").Input());
    yield return ("capsule-start-fpc-tr-live", () => IslandScenes().First(x => x.Name == "start-fpc-tr-live").Input());
    yield return ("capsule-saved", () =>
    {
        var s = IslandRun("RES_MT01", null) with { Modifiers = stripMods };
        return IslandInputOf(s, null, IslandMurder()) with { Saved = IslandEntry("RES_MT01", "", "266"), Info = true };
    });
    // Eighty modifiers on the run: the pods draw none of them (no-symbols).
    yield return ("capsule-info-long", () => StripRun(null, true, IslandMods(IslandOverflowModifiers())));
    yield return ("capsule-found-expanded", () => StripRun("6_5", true, stripMods));
    yield return ("capsule-ended-sixteen", () => EndedSixteen());
    // The start card with eighty modifiers and F2 on: no line of symbols under the pods.
    yield return ("capsule-start-info-long", () =>
        IslandInputOf(IslandRun("SMC_MT01", "396396", "Easy") with { StartedAt = null, Modifiers = IslandMods(IslandOverflowModifiers()) }, null, PreviewData.CreateStore().Table) with { ShowsStart = true, Info = true });

    // Dosya (task 5): the design's scenes; the name's "dossier-" prefix draws them in IslandDesign.Dossier (IslandDesignOf).
    yield return ("dossier-start", () => StripStart("SMC_MT01", true));
    yield return ("dossier-start-noinfo", () => StripStart("SMC_MT01", false));
    yield return ("dossier-start-long-title", () =>
        IslandInputOf(IslandRun(IslandLongest(), "512512") with { StartedAt = null, Modifiers = stripMods }, null, AnswerTable.Empty) with { ShowsStart = true, Info = true });
    yield return ("dossier-live", () => StripRun(null, true, stripMods));
    yield return ("dossier-live-noinfo", () => StripRun(null, false, stripMods));
    yield return ("dossier-live-f1", () => StripRun(null, true, stripMods) with { OpenKey = KeyBindings.Default.Quick.Text });
    yield return ("dossier-keycap-long", () => StripRun(null, true, stripMods) with { OpenKey = LongChords.Island });
    yield return ("dossier-live-code", () => IslandKnown("RES_MT01", "978978", "266") with { Folded = true, Info = true });
    yield return ("dossier-live-symbols", () => IslandKnown("FPI_MT01", "77077", "moon spades heart moon") with { Folded = true, Info = true });
    yield return ("dossier-live-code-long", () => IslandKnown("MHS_MT01", "396396", IslandLongRawCode()) with { Folded = true, Info = true });
    // A long folded code with the time, the candidate cell and two modifiers (never drawn): at 720p100 the code cell ends in an ellipsis
    // where the captions are long (dossier-code-trims).
    yield return ("dossier-live-code-long-mods", () =>
    {
        var known = IslandKnown("MHS_MT01", "396396", IslandLongRawCode()) with { Folded = true, Info = true };
        return known with { State = known.State with { Modifiers = stripMods } };
    });
    yield return ("dossier-live-candidates-chip", () => StripRun("62_", true, stripMods) with { Folded = true });
    yield return ("dossier-ended-result", () => StripRun(null, true, stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    // A run that joined in progress ends with its grade and score and no time; a found code shows in the table (KOD) as Klasik shows it by the result chip.
    yield return ("dossier-ended-noclock", () => IslandNoClockEnded());
    yield return ("dossier-ended-result-code", () => IslandKnownWith("RES_MT01", "978978", "266", stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    yield return ("dossier-ended-result-decoder", () => IslandKnownWith("CHJ_MT02", "291291", "Skull 058 \u00B7 Spiral 946 \u00B7 Triangle 812 \u00B7 Star 295 \u00B7 Sun 294", stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    yield return ("dossier-ended-result-symbols", () => IslandKnownWith("FPI_MT01", "77077", "moon spades heart moon", stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    yield return ("dossier-ended-result-code-long", () => IslandKnownWith("MHS_MT01", "396396", IslandLongRawCode(), stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    yield return ("dossier-start-chj2-tr-live", () => IslandScenes().First(x => x.Name == "start-chj2-tr-live").Input());
    yield return ("dossier-start-fpc-tr-live", () => IslandScenes().First(x => x.Name == "start-fpc-tr-live").Input());
    yield return ("dossier-ended-fail", () => StripRun(null, true, stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("C-", 4300), Outcome = TrialOutcome.Fail }));
    // A result with no modifiers, and an ended run with no result (the info off): no empty rule, cell or separator.
    yield return ("dossier-ended-result-nomods", () => StripRun(null, true, IslandMods(),
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    yield return ("dossier-ended-noresult", () => StripRun(null, false, stripMods,
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Outcome = TrialOutcome.Success }));
    // Sixteen modifiers on an ended run with a result: no paper boxes, the table as wide as it needs.
    yield return ("dossier-info-16", () => StripRun(null, true, IslandMods(IslandManyModifiers()),
        s => s with { EndedAt = IslandNow().AddSeconds(-3), Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success }));
    yield return ("dossier-lobby", () =>
    {
        var last = PreviewData.Last("978978");
        last = last with { State = last.State with { Modifiers = stripMods, Result = new TrialResult("A-", 10200), Outcome = TrialOutcome.Success } };
        return IslandInputOf(TrialState.Inactive, null, PreviewData.CreateStore().Table, last) with { Info = true };
    });
    yield return ("dossier-saved", () =>
    {
        var s = IslandRun("RES_MT01", null) with { Modifiers = stripMods };
        return IslandInputOf(s, null, IslandMurder()) with { Saved = IslandEntry("RES_MT01", "", "266"), Info = true };
    });
    yield return ("dossier-saved-long", () =>
    {
        var s = IslandRun("MHS_MT01", null);
        return IslandInputOf(s, null, AnswerTable.Empty) with { Saved = IslandEntry("MHS_MT01", "", IslandLongRawCode()) };
    });
    // Eighty modifiers on the run: the sheet draws none of them (no-symbols).
    yield return ("dossier-info-long", () => StripRun(null, true, IslandMods(IslandOverflowModifiers())));
    yield return ("dossier-found-expanded", () => StripRun("6_5", true, stripMods));
}

static IslandDesign IslandDesignOf(string scene) =>
    scene.StartsWith("strip-", StringComparison.Ordinal) ? IslandDesign.Strip
    : scene.StartsWith("capsule-", StringComparison.Ordinal) ? IslandDesign.Capsule
    : scene.StartsWith("dossier-", StringComparison.Ordinal) ? IslandDesign.Dossier
    : IslandDesign.Classic;

static System.Collections.Immutable.ImmutableList<string> IslandMods(params string[] ids) => System.Collections.Immutable.ImmutableList.CreateRange(ids);

// Sixteen real modifiers, four of them with a translated game term.
static string[] IslandManyModifiers() => new[]
{
    "Insane_TrialMaker", "BurningBarrelSecondaryObjective", "StrongerEnemies1", "NoPlaceToHide2", "RollingGates_Sound", "Bleeding",
    "HudImmersion", "Jaeger", "MirrorWorld", "LimitedIntel", "BarricadedDoors", "Rigs_InfiniteCooldown", "NPCTraps", "Inventory_Minus2",
    "TrappedDoors", "ExitRush",
};

// Eighty distinct, visible modifiers (the island must draw none of them).
static string[] IslandOverflowModifiers() => ModifierIcons.Ids.Where(id => !ModifierNames.IsHidden(id)).Take(80).ToArray();

// A stored code of LongRawCodeLength characters that parses in no format (shown as its text: the island's long-code scenes).
static string IslandLongRawCode()
{
    const string code = "Ta\u00E7 1, Kupa 5, K\u0131l\u0131\u00E7 7, De\u011Fnek 3, Y\u0131ld\u0131z 9, Ay 2, G\u00FCne\u015F 4 ve";
    return code.Length == LongRawCodeLength ? code : throw new InvalidOperationException("the long raw code has " + code.Length + " characters.");
}

static string IslandLongest() =>
    TrialCatalog.Ids.OrderByDescending(i => TrialCatalog.TrialName(i).Length).ThenBy(i => i, StringComparer.Ordinal).First();

static IslandModel IslandModelOf(string scene, IslandInput input)
{
    var model = IslandView.For(input) ?? throw new InvalidOperationException("island " + scene + ": no model.");
    if (scene == "dossier-live-code-long-mods") return model with { Chip = WindowText.Candidates(5), Time = "12:34:56" };
    return scene == "long-title" ? model with { Chip = WindowText.Candidates(5) } : model;
}

// The pictures also drawn at 720p100 (where the order of giving room up shows): the long-code scenes and Dosya's end sheet with a code.
static bool IslandShot720(string scene) =>
    IslandLongCodeScene(scene) || scene is "dossier-ended-result-code" or "dossier-ended-result-code-long" or "dossier-ended-result-decoder" or "dossier-ended-result-symbols" or "capsule-ended-f1" or "capsule-live-code-f1"
        or "keycap-long" or "capsule-keycap-long" or "capsule-ended-keycap-long" or "capsule-code-keycap-long" or "dossier-keycap-long" or "strip-keycap-long";

// The keycap's problem in a drawn pill, or null: exactly one text block with the chord, as wide as its text needs (not clipped) and inside the body.
static string? KeycapProblem(IslandPill pill, string chord)
{
    var blocks = IslandVisuals(pill).OfType<TextBlock>().Where(t => t.Text == chord).ToList();
    if (blocks.Count != 1) return "the pill draws " + blocks.Count + " text blocks '" + chord + "', not one";
    var block = blocks[0];
    var needs = IslandNeeds(block);
    if (block.ActualWidth < needs - 0.5) return "the keycap '" + chord + "' is clipped: " + block.ActualWidth + " wide, its text needs " + needs;
    // WPF lays a squeezed text out at its full width and clips it, so the width above never fires for a keycap in a narrow cell: the layout clip does.
    if (System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(block) is { } clip && clip.Bounds.Width < needs - 0.5)
        return "the keycap '" + chord + "' is cut by the layout clip to " + clip.Bounds.Width + " of the " + needs + " its text needs";
    var bounds = block.TransformToAncestor(pill.Body).TransformBounds(new Rect(0, 0, block.ActualWidth, block.ActualHeight));
    if (bounds.Left < -0.5 || bounds.Top < -0.5 || bounds.Right > pill.Body.ActualWidth + 0.5 || bounds.Bottom > pill.Body.ActualHeight + 0.5)
        return "the keycap '" + chord + "' sits at " + bounds + ", outside the body " + pill.Body.ActualWidth + "x" + pill.Body.ActualHeight;
    return null;
}

static string IslandPng(string scene, string screen, string language) => scene switch
{
    "long-title" or "long-title-start" when screen == "720p100" => "island-" + scene + "-" + language[..2] + ".png",
    "long-title" or "long-title-start" => "island-" + scene + "-" + screen + "-" + language[..2] + ".png",
    "capsule-ended-sixteen" or "strip-ended-sixteen" when screen == "720p100" => "island-" + scene + "-720p100-" + language[..2] + ".png",
    _ when screen == "720p100" && IslandShot720(scene) => "island-" + scene + "-720p100-" + language[..2] + ".png",
    _ => "island-" + scene + "-" + language[..2] + ".png",
};

// The host the island is drawn on: the screen's DIP width, the pill's room under it (the whole screen for a place off the top), a
// flat backdrop. The pill sits in a box laid out the way OverlayWindow lays out its window: sized and placed on the screen's area by
// OverlayWindow.FrameOf for the pill's extent (whole device pixels with two to spare, HudFit.Place), the body aligned in it by the
// place's anchors (OverlayWindow.Align), so a morph grows from the anchor as it does on screen.
static (Grid Host, IslandPill Pill, double WidthDip, double Cap) BuildIsland(IslandModel model, (string Name, int Width, int Height, double Scale) screen, IslandDesign design = IslandDesign.Classic, HudPlace? place = null, double size = 1)
{
    var at = place ?? HudPlace.IslandDefault;
    var widthDip = screen.Width / screen.Scale;
    var cap = IslandFit.Cap(widthDip, size);
    var heightDip = at.Vertical == HudAnchor.Start ? HudFit.Edge + 300 * size : screen.Height / screen.Scale;
    var host = new Grid { Width = widthDip, Height = heightDip, Background = SpacedTextHex("#1C1F24") };
    Art.Apply(host.Resources);
    // The game draws at the screen's scale, and the pill rounds its layout to device pixels: so does the harness.
    VisualTreeHelper.SetRootDpi(host, new DpiScale(screen.Scale, screen.Scale));
    var window = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    var pill = new IslandPill { Cap = cap, Scale = size };
    OverlayWindow.Align(pill.Body, at);
    var area = new ScreenRect(0, 0, screen.Width, screen.Height);
    pill.ExtentChanged += extent =>
    {
        var frame = OverlayWindow.FrameOf(area, screen.Scale, at, extent);
        window.Width = frame.Width;
        window.Height = frame.Height;
        window.Margin = new Thickness(frame.Left, frame.Top, 0, 0);
    };
    window.Children.Add(pill);
    host.Children.Add(window);
    pill.ApplyLanguage();
    pill.Design = design;
    pill.Show(model, animate: false);
    IslandLayOut(host);
    return (host, pill, widthDip, cap);
}

static Brush SpacedTextHex(string color) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

// The host laid out, the dispatcher run (Loaded and above), then laid out again: a pill whose body joined the host at another DPI than its
// content was measured at draws again from the dispatcher (IslandPill), and the layout that redraw needs runs here, not whenever the
// render loop next gets to it.
static void IslandLayOut(Grid host)
{
    host.Measure(new Size(host.Width, host.Height));
    host.Arrange(new Rect(0, 0, host.Width, host.Height));
    host.UpdateLayout();
    host.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    host.UpdateLayout();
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

// Whether the block really draws an ellipsis: the text it drew (its glyph runs, a public API) holds U+2026. A width comparison cannot
// see a trim of less than a pixel, which is all the owner's two cut titles were. A block that drew no glyphs at all (the detector has
// nothing to read) is an error, never "not trimmed".
static bool IslandTrimmed(TextBlock block)
{
    var glyphs = 0;
    var ellipsis = false;
    void Walk(System.Windows.Media.Drawing? drawing)
    {
        switch (drawing)
        {
            case System.Windows.Media.GlyphRunDrawing run:
                glyphs++;
                if (run.GlyphRun.Characters?.Contains('\u2026') == true) ellipsis = true;
                break;
            case System.Windows.Media.DrawingGroup group:
                foreach (var child in group.Children) Walk(child);
                break;
        }
    }
    Walk(VisualTreeHelper.GetDrawing(block));
    if (glyphs == 0) throw new InvalidOperationException("the trim detector read no glyphs of '" + block.Text + "' (is the block laid out?)");
    return ellipsis;
}

// The pill laid out the way OverlayWindow does it: a box of the given width (the window's client area), the body centred in it, at the
// screen's DPI. Whether its title is trimmed; `box` gets the extent the pill reported and the box width it was given.
static bool IslandTitleTrimmedInWindow(IslandModel model, (string Name, int Width, int Height, double Scale) screen, bool wholePixelsWithSlack, out double extentWidth, out double boxWidth, IslandModel? from = null, IslandDesign design = IslandDesign.Classic)
{
    var cap = IslandFit.MaxWidth(screen.Width / screen.Scale);
    var pill = new IslandPill { Cap = cap };
    OverlayWindow.Align(pill.Body, HudPlace.IslandDefault);
    var extent = Size.Empty;
    pill.ExtentChanged += e => extent = e;
    var root = new Grid { Background = SpacedTextHex("#1C1F24") };
    Art.Apply(root.Resources);
    VisualTreeHelper.SetRootDpi(root, new DpiScale(screen.Scale, screen.Scale));
    root.Children.Add(pill);
    // The window has had its first layout (the pill's body in it at the screen's DPI) before the card is drawn and before any morph.
    root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    root.Arrange(new Rect(root.DesiredSize));
    pill.ApplyLanguage();
    pill.Design = design;
    pill.Show(from ?? model, animate: false);
    if (from is not null)
    {
        // The card arrives by a morph: the first frame, with the content pinned to its measured width (nothing ticks in the harness).
        pill.Show(model, animate: true);
        if (extent.IsEmpty) throw new InvalidOperationException("no extent");
    }
    extentWidth = extent.Width;
    boxWidth = wholePixelsWithSlack ? IslandFit.WindowSize(extent.Width, screen.Scale) : extent.Width;
    root.Width = boxWidth;
    root.Height = IslandFit.WindowSize(extent.Height, screen.Scale);
    root.Measure(new Size(root.Width, root.Height));
    root.Arrange(new Rect(0, 0, root.Width, root.Height));
    root.UpdateLayout();
    return pill.TitleBlock is { } title ? IslandTrimmed(title) : throw new InvalidOperationException("no title");
}

// What a modifier leaves on an island in any design (a SymbolCell and Şerit's pips and Dosya's boxes around one, the panel's cells): an
// element named after one of <labels> or "+N", a text that reads a label or "+N", or a glyph (a Viewbox over the 24 grid holding only
// stroke-2 paths, which no other island part draws). The island draws none since the modifiers moved to their own panel; the count is
// what it drew anyway.
static int IslandSymbolMarks(DependencyObject body, IReadOnlySet<string> labels) => IslandSymbolMarkPaths(body, labels).Values.Sum();

// The same count, per detection path: "name" (an element named after a label), "plus-name" (named "+N"), "label-text" (a text that reads a
// label), "plus-text" (a text "+N"), "glyph" (the Viewbox over the 24 grid) and "image" (an Image whose source is one of the game's modifier
// art, ArtNames.ModifierArt: the panel's cells, which the accessible name of the cell around them would otherwise be the only sign of).
static Dictionary<string, int> IslandSymbolMarkPaths(DependencyObject body, IReadOnlySet<string> labels)
{
    static bool Plus(string text) => text.Length > 1 && text[0] == '+' && text.Skip(1).All(char.IsAsciiDigit);
    var art = ArtNames.ModifierArt.Select(name => Art.Image(name)).OfType<System.Windows.Media.ImageSource>().ToList();
    var paths = new Dictionary<string, int>();
    void Add(string path) => paths[path] = paths.GetValueOrDefault(path) + 1;
    foreach (var node in IslandVisuals(body))
    {
        if (node is FrameworkElement element && AutomationProperties.GetName(element) is { Length: > 0 } name && (labels.Contains(name) || Plus(name))) Add(labels.Contains(name) ? "name" : "plus-name");
        else if (node is TextBlock text && (Plus(text.Text) || labels.Contains(text.Text))) Add(Plus(text.Text) ? "plus-text" : "label-text");
        else if (node is Viewbox { Child: Canvas { Width: 24, Height: 24 } canvas } && canvas.Children.Count > 0
            && canvas.Children.Cast<UIElement>().All(c => c is System.Windows.Shapes.Path { StrokeThickness: 2 })) Add("glyph");
        else if (node is Image { Source: { } source } && art.Contains(source)) Add("image");
    }
    return paths;
}

// The labels of every modifier an island input carries (the run's and the last trial's), as the symbol cells named them.
static IReadOnlySet<string> IslandModifierLabels(IslandInput input) =>
    input.State.Modifiers.Concat(input.Last?.State.Modifiers ?? System.Collections.Immutable.ImmutableList<string>.Empty)
        .Select(ModifierNames.Text).ToHashSet(StringComparer.Ordinal);

// An element's box in the body's own DIPs: its box in the host over the island's size (the design checks' constants are own DIPs).
static Rect IslandOwnBox(FrameworkElement e, Visual host, double scale)
{
    var r = e.TransformToAncestor(host).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
    return new Rect(r.X / scale, r.Y / scale, r.Width / scale, r.Height / scale);
}

// Şerit's own rules: one 34 DIP bar inside the pill's 4 DIP padding, no empty separator or slot, the result, the map and the badge where the
// kind puts them, the dot or clock before the time, left to right data.
static string? StripProblem(IslandModel model, Grid host, IslandPill pill)
{
    var body = pill.Body;
    var all = IslandVisuals(body).ToList();
    Rect At(FrameworkElement e) => IslandOwnBox(e, host, pill.Scale);
    var box = At(body);
    if (all.OfType<Grid>().FirstOrDefault(g => g.Height == 34) is not { } bar) return "the strip has no 34 DIP bar";
    var barBox = At(bar);
    if (Math.Abs(barBox.Height - 34) > 0.01) return "the bar is " + barBox.Height + " high, not 34";
    if (Math.Abs(barBox.Top - box.Top - IslandPill.VerticalPadding) > 0.5 || Math.Abs(box.Bottom - barBox.Bottom - IslandPill.VerticalPadding) > 0.5)
        return "the bar " + barBox + " does not sit inside the body " + box + " with " + IslandPill.VerticalPadding + " DIP above and below";
    if (Math.Abs(box.Height - 42) > 0.5) return "the strip's body is " + box.Height + " high, not 42 (34 + 4 + 4)";
    if (Math.Abs(barBox.Width - box.Width) > 0.5) return "the bar is " + barBox.Width + " wide, the body " + box.Width;
    var corners = all.OfType<Border>().Where(b => b.Child is null && b.CornerRadius.TopLeft > 0).ToList();
    if (corners.Count < 2 || corners.Any(b => Math.Abs(b.CornerRadius.TopLeft - 17) > 0.01)) return "the bar's ground and rim do not have radius 17";
    if (bar.Children.OfType<Border>().FirstOrDefault()?.Background is not SolidColorBrush { Color: var ground } || ground != Color.FromRgb(3, 3, 3)) return "the bar's ground is not #030303";

    // The cells of the row, in order: no separator first, last or next to another (an empty group leaves none behind).
    var row = bar.Children.OfType<Grid>().Single();
    var cells = row.Children.OfType<FrameworkElement>().OrderBy(c => Grid.GetColumn(c)).ToList();
    bool IsSep(FrameworkElement c) => c is System.Windows.Shapes.Rectangle { Width: 1, Height: 16 };
    for (var i = 0; i < cells.Count; i++)
        if (IsSep(cells[i]) && (i == 0 || i == cells.Count - 1 || IsSep(cells[i - 1]) || IsSep(cells[i + 1]))) return "an empty separator at cell " + i;
    // Cells keep the 10 DIP gap and one centre line.
    for (var i = 1; i < cells.Count; i++)
    {
        var gap = At(cells[i]).Left - At(cells[i - 1]).Right;
        if (Math.Abs(gap - 10) > 0.6) return "cell " + i + " is " + gap + " DIP from the one before, not 10";
    }
    foreach (var c in cells)
        if (Math.Abs((At(c).Top + At(c).Bottom) / 2 - (barBox.Top + barBox.Bottom) / 2) > 1) return "a cell is not centred in the bar";

    var texts = all.OfType<TextBlock>().ToList();

    // The grade and score: only on a Compact or Lobby bar whose info has a result, data (left to right).
    var result = model.Kind is IslandKind.Compact or IslandKind.Lobby ? model.Info?.Result : null;
    var grades = texts.Where(t => t.FontFamily.Equals(Art.TitleFont) && t.FontSize == 15 && result is not null && t.Text == result.Grade && t.Foreground is SolidColorBrush { Color: var gc } && gc == Color.FromRgb(0xF5, 0xA6, 0x23)).ToList();
    var scores = texts.Where(t => t.FontFamily.Equals(Art.MonoFont) && t.FontSize == 14).ToList();
    if (result is null)
    {
        if (scores.Count > 0) return "a score is drawn with no result";
    }
    else
    {
        if (grades.Count != 1 || scores.Count != 1 || scores[0].Text != IslandInfo.ScoreText(result.Score)) return "the bar does not say the result " + result.Grade + " " + IslandInfo.ScoreText(result.Score);
        if (grades[0].FlowDirection != FlowDirection.LeftToRight || scores[0].FlowDirection != FlowDirection.LeftToRight) return "the result is not left to right";
    }

    // The map and the difficulty: the badge of the info on a Compact bar, the model's own on Start, never on the others.
    var badge = model.Kind == IslandKind.Start ? model.Difficulty : model.Kind == IslandKind.Compact ? model.Info?.Difficulty : null;
    var badges = texts.Where(t => t.FontFamily.Equals(Art.SignFont) && t.FontSize == 12 && t.Foreground is SolidColorBrush { Color: var bc } && bc == Color.FromRgb(0x1B, 0x1B, 0x1B)).ToList();
    if (badge is null ? badges.Count != 0 : badges.Count != 1 || badges[0].Text != badge.Label) return "the difficulty badge is wrong (" + badges.Count + " drawn)";
    var maps = texts.Where(t => t.FontFamily.Equals(Art.SignFont) && t.FontSize == 12 && t.Foreground is SolidColorBrush { Color: var mc } && mc == Color.FromRgb(0xA9, 0xA9, 0xA9)).ToList();
    if (model.Kind == IslandKind.Start && model.MapName is { } map ? maps.Count != 1 || maps[0].Text != map.ToUpper(Strings.Current.Culture) : maps.Count != 0) return "the map is wrong (" + maps.Count + " drawn)";

    // The live dot of a running trial, the clock of an ended one (and of the lobby), the photo of the start card.
    var dots = all.OfType<Grid>().Where(g => g.Width == 7 && g.Height == 7).ToList();
    var clocks = all.OfType<Viewbox>().Where(v => v.Width == 14 && v.Height == 14).ToList();
    var wantDot = model.Kind == IslandKind.Compact && model.Time is not null && model.Live;
    var wantClock = model.Time is not null && model.Kind is IslandKind.Compact or IslandKind.Lobby && !model.Live;
    if (dots.Count != (wantDot ? 1 : 0)) return "the live dot is drawn " + dots.Count + " times, wanted " + (wantDot ? 1 : 0);
    if (clocks.Count != (wantClock ? 1 : 0)) return "the clock glyph is drawn " + clocks.Count + " times, wanted " + (wantClock ? 1 : 0);
    var photos = all.OfType<System.Windows.Shapes.Rectangle>().Where(r => r.Width == 44 && r.Height == 24).ToList();
    if (photos.Count != (model.Kind == IslandKind.Start ? 1 : 0)) return "the start photo is drawn " + photos.Count + " times";
    if (model.Kind == IslandKind.Start && (photos[0].RadiusX != 12 || photos[0].Fill is not ImageBrush { Stretch: Stretch.UniformToFill })) return "the start photo is not a 44 x 24 uniform fill with radius 12";
    var keys = texts.Where(t => t.FontSize == 10 && t.FontFamily.Equals(Art.UiFont)).ToList();
    if (keys.Count != (model.OpenKey is not null && model.Kind is IslandKind.Compact or IslandKind.Lobby ? 1 : 0)) return "the quick key's keycap is drawn " + keys.Count + " times";
    return null;
}

// Kapsül's own rules: up to three 36 DIP pods in one row (radius 18, #030303, rim), 7 DIP apart, centred, inside the pill's 4 DIP of air;
// the optional line 4 DIP under them; exactly the pods the model has something for (no empty pod, no empty line), the result after the
// title, the dot or clock before the time, left to right data.
static string? CapsuleProblem(IslandModel model, Grid host, IslandPill pill)
{
    var body = pill.Body;
    var all = IslandVisuals(body).ToList();
    Rect At(FrameworkElement e) => IslandOwnBox(e, host, pill.Scale);
    var box = At(body);
    if (((Grid)((Border)body).Child).Children[0] is not Border { Child: StackPanel column }) return "the capsule's content is not a padded column";
    if (column.Children[0] is not StackPanel row) return "the capsule has no row of pods";
    var under = column.Children.Count > 1 ? (FrameworkElement)column.Children[1] : null;
    var pods = row.Children.OfType<Grid>().ToList();
    if (pods.Count == 0 || pods.Count != row.Children.Count || pods.Any(p => p.Children.Count != 3)) return "the row does not hold pods only";
    var info = model.Info;

    // Exactly the pods the model has something for.
    var wantPhoto = model.Kind == IslandKind.Start;
    var wantRight = model.Kind switch
    {
        IslandKind.Compact => model.Symbols is { Count: > 0 } || model.CodeText is not null || model.Chip is not null || info?.Result is not null || model.OpenKey is not null,
        IslandKind.Start => model.Difficulty is not null,
        IslandKind.Lobby => model.Time is not null || model.SavedChip is not null || info?.Result is not null || model.OpenKey is not null,
        _ => false,
    };
    var want = (wantPhoto ? 1 : 0) + 1 + (wantRight ? 1 : 0);
    if (pods.Count != want) return "the row has " + pods.Count + " pods, wanted " + want + " (photo " + wantPhoto + ", data " + wantRight + ")";
    foreach (var pod in pods)
    {
        var content = pod.Children[1];
        var holds = content switch { Grid g => g.Children.Count, StackPanel s => s.Children.Count, System.Windows.Shapes.Ellipse => 1, _ => 0 };
        if (holds == 0) return "an empty pod is drawn";
    }

    // The shapes: height 36, radius 18, #030303 with its rim, 4 DIP below the body's top, 7 DIP apart, centred together.
    foreach (var pod in pods)
    {
        var at = At(pod);
        if (Math.Abs(at.Height - 36) > 0.01 || at.Width < 36 - 0.01) return "a pod is " + at.Width + " x " + at.Height + ", not at least 36 x 36";
        if (Math.Abs(at.Top - box.Top - IslandPill.VerticalPadding) > 0.5) return "a pod's top " + at.Top + " is not " + IslandPill.VerticalPadding + " DIP under the body's top " + box.Top;
        if (pod.Children[0] is not Border { CornerRadius.TopLeft: 18, Background: SolidColorBrush { Color: var ground } } || ground != Color.FromRgb(3, 3, 3)) return "a pod's ground is not #030303 with radius 18";
        if (pod.Children[2] is not Border { CornerRadius.TopLeft: 18, BorderBrush: SolidColorBrush { Color: var rim } } || rim != Color.FromArgb(0x0F, 255, 255, 255)) return "a pod's rim is not #0FFFFFFF with radius 18";
    }
    for (var i = 1; i < pods.Count; i++)
        if (Math.Abs(At(pods[i]).Left - At(pods[i - 1]).Right - 7) > 1.1) return "pod " + i + " is " + (At(pods[i]).Left - At(pods[i - 1]).Right) + " DIP from the one before, not 7 [" + string.Join(" ", pods.Select(p => At(p).Left.ToString("0.##") + ".." + At(p).Right.ToString("0.##") + " d" + p.DesiredSize.Width.ToString("0.##") + " m" + p.Margin.Left)) + "]";
    if (Math.Abs((At(pods[0]).Left + At(pods[^1]).Right) / 2 - (box.Left + box.Right) / 2) > 0.6) return "the pods are not centred in the body";
    if (Math.Abs(box.Width - (At(pods[^1]).Right - At(pods[0]).Left)) > 1.1 && under is null) return "the body is " + box.Width + " wide, the pods " + (At(pods[^1]).Right - At(pods[0]).Left);
    var podsBottom = At(pods[0]).Bottom;
    var wantUnder = model.Kind switch
    {
        IslandKind.Compact => info?.MapName is not null || info?.Difficulty is not null,
        IslandKind.Start => model.MapName is not null,
        _ => false,
    };
    if ((under is not null) != wantUnder) return "the line under the pods is " + (under is null ? "missing" : "drawn with nothing to show");
    if (under is null)
    {
        if (Math.Abs(box.Height - 44) > 0.5) return "the capsule's body is " + box.Height + " high, not 44 (36 + 4 + 4)";
    }
    else
    {
        var line = At(under);
        if (Math.Abs(line.Top - podsBottom - 4) > 0.5) return "the line under the pods is " + (line.Top - podsBottom) + " DIP below them, not 4";
        if (Math.Abs(box.Bottom - line.Bottom - IslandPill.VerticalPadding) > 0.5) return "the line under the pods does not end " + IslandPill.VerticalPadding + " DIP above the body's bottom";
        if (line.Width > box.Width + 0.5 || Math.Abs((line.Left + line.Right) / 2 - (box.Left + box.Right) / 2) > 0.6) return "the line under the pods is not centred inside the body";
        if (under is StackPanel items && items.Children.OfType<FrameworkElement>().Any(c => Math.Abs((At(c).Top + At(c).Bottom) / 2 - (line.Top + line.Bottom) / 2) > 1.5)) return "an item of the line under the pods is not centred on it";
        var podsSpan = At(pods[^1]).Right - At(pods[0]).Left;
        if (Math.Abs(box.Width - Math.Max(podsSpan, line.Width)) > 1.1) return "the body is " + box.Width + " wide, the pods " + podsSpan + " and the line under them " + line.Width;
    }

    // Language text (the title, the heading, the chips, the map) flows with the language (right to left in Arabic); data stays left to right.
    {
        var flow = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var language = new List<string?> { model.Title, model.Heading, model.Chip, model.SavedChip, model.NoSeedChip, model.MapName?.ToUpper(Strings.Current.Culture), info?.MapName?.ToUpper(Strings.Current.Culture) };
        if (model.Kind == IslandKind.Lobby && model.Heading is null) language.Add(WindowText.LastTrialLabel);
        foreach (var text in language.OfType<string>().Where(t => t.Length > 0).Distinct())
            foreach (var block in IslandVisuals(body).OfType<TextBlock>().Where(b => b.Text == text))
                if (block.FlowDirection != flow) return "the language text '" + text + "' flows " + block.FlowDirection + ", not " + flow;
        if (IslandVisuals(body).OfType<TextBlock>().Any(b => (b.Text == model.Time || b.Text == model.CodeText || b.Text == info?.Result?.Grade || b.Text == (info?.Result is { } r0 ? IslandInfo.ScoreText(r0.Score) : null)) && b.Text.Length > 0 && b.FlowDirection != FlowDirection.LeftToRight))
            return "a time, code, grade or score is not left to right";
    }

    // The order: the photo, the main pod (the title's), the data pod.
    var first = 0;
    if (wantPhoto)
    {
        if (pods[0].Children[1] is not System.Windows.Shapes.Ellipse) return "the first pod is not the photo pod";
        first = 1;
        if (Math.Abs(At(pods[0]).Width - 36) > 0.01 || pods[0].Width != 36) return "the photo pod is not a 36 DIP circle";
    }
    if (pill.TitleBlock is { } title && !IslandVisuals(pods[first]).Contains(title)) return "the title is not in the main pod";
    if (wantRight && pods[^1].Children[1] is not Grid) return "the last pod is not the data pod";

    var texts = all.OfType<TextBlock>().ToList();

    // The grade and score: on a Compact or Lobby when the info has a result, in the data pod (left to right).
    var result = model.Kind is IslandKind.Compact or IslandKind.Lobby ? info?.Result : null;
    var grades = texts.Where(t => t.FontFamily.Equals(Art.TitleFont) && t.FontSize == 17 && result is not null && t.Text == result.Grade && t.Foreground is SolidColorBrush { Color: var gc } && gc == Color.FromRgb(0xF5, 0xA6, 0x23)).ToList();
    var scores = texts.Where(t => t.FontFamily.Equals(Art.MonoFont) && t.FontSize == 14).ToList();
    if (result is null)
    {
        if (scores.Count > 0) return "a score is drawn with no result";
    }
    else
    {
        if (grades.Count != 1 || scores.Count != 1 || scores[0].Text != IslandInfo.ScoreText(result.Score)) return "the pods do not say the result " + result.Grade + " " + IslandInfo.ScoreText(result.Score);
        if (grades[0].FlowDirection != FlowDirection.LeftToRight || scores[0].FlowDirection != FlowDirection.LeftToRight) return "the result is not left to right";
        if (!IslandVisuals(pods[^1]).Contains(grades[0]) || !IslandVisuals(pods[^1]).Contains(scores[0])) return "the result is not in the last pod";
        if (At(grades[0]).Right > At(scores[0]).Left) return "the grade does not come before the score";
    }

    // The map and the difficulty: Compact's under line (the info's), Start's map under the pods and its badge in the data pod; never elsewhere.
    var badge = model.Kind == IslandKind.Start ? model.Difficulty : model.Kind == IslandKind.Compact ? info?.Difficulty : null;
    var badges = texts.Where(t => t.FontFamily.Equals(Art.SignFont) && t.FontSize == 12 && t.Foreground is SolidColorBrush { Color: var bc } && bc == Color.FromRgb(0x1B, 0x1B, 0x1B)).ToList();
    if (badge is null ? badges.Count != 0 : badges.Count != 1 || badges[0].Text != badge.Label) return "the difficulty badge is wrong (" + badges.Count + " drawn)";
    if (badge is not null && !IslandVisuals(model.Kind == IslandKind.Start ? pods[^1] : under!).Contains(badges[0])) return "the difficulty badge is not where the design puts it";
    var mapName = model.Kind == IslandKind.Start ? model.MapName : model.Kind == IslandKind.Compact ? info?.MapName : null;
    var maps = texts.Where(t => t.FontFamily.Equals(Art.SignFont) && t.FontSize == 12 && t.Foreground is SolidColorBrush { Color: var mc } && mc == Color.FromRgb(0xA9, 0xA9, 0xA9)).ToList();
    if (mapName is { } map ? maps.Count != 1 || maps[0].Text != map.ToUpper(Strings.Current.Culture) : maps.Count != 0) return "the map is wrong (" + maps.Count + " drawn)";
    if (maps.Count == 1 && under is not null && !IslandVisuals(under).Contains(maps[0])) return "the map is not on the line under the pods";

    // The live dot of a running trial, the clock of an ended one (and of the lobby), the photo of the start card.
    var dots = all.OfType<Grid>().Where(g => g.Width == 7 && g.Height == 7).ToList();
    var clocks = all.OfType<Viewbox>().Where(v => v.Width == 14 && v.Height == 14 && v.Child is Canvas { } cv && cv.Children.OfType<System.Windows.Shapes.Ellipse>().Any()).ToList();
    var wantDot = model.Kind == IslandKind.Compact && model.Time is not null && model.Live;
    var wantClock = model.Time is not null && model.Kind is IslandKind.Compact or IslandKind.Lobby && !model.Live;
    if (dots.Count != (wantDot ? 1 : 0)) return "the live dot is drawn " + dots.Count + " times, wanted " + (wantDot ? 1 : 0);
    if (clocks.Count != (wantClock ? 1 : 0)) return "the clock glyph is drawn " + clocks.Count + " times, wanted " + (wantClock ? 1 : 0);
    var photos = all.OfType<System.Windows.Shapes.Ellipse>().Where(e => e.Fill is ImageBrush or SolidColorBrush { Color.A: 255 } && e.Parent is Grid { Width: 36, Height: 36 }).ToList();
    if (photos.Count != (wantPhoto ? 1 : 0)) return "the start photo is drawn " + photos.Count + " times";
    var keys = texts.Where(t => t.FontSize == 10 && t.FontFamily.Equals(Art.UiFont)).ToList();
    // The quick keycap is always drawn when the model has an open key (after the result and the code in the data pod).
    var wantKey = model.OpenKey is not null && model.Kind is IslandKind.Lobby or IslandKind.Compact;
    if (keys.Count != (wantKey ? 1 : 0)) return "the quick key's keycap is drawn " + keys.Count + " times";
    return null;
}

// Şerit and Kapsül give room up in one order, as Dosya does: the folded code line first (an ellipsis, at its least 48 DIP), the title
// last. So a trimmed title means the code is already at its least. Only the title and the code line may hold an ellipsis.
static string? IslandGiveUpOrder(IslandModel model, IslandPill pill)
{
    if (pill.Design is not (IslandDesign.Capsule or IslandDesign.Strip) || model.Kind is not (IslandKind.Compact or IslandKind.Saved)) return null;
    if (pill.TitleBlock is { } title && IslandTrimmed(title) && pill.CodeLineBlock is { } line && line.ActualWidth > 48.5)
        return "the title '" + title.Text + "' is trimmed while the code line '" + line.Text + "' keeps " + line.ActualWidth + " DIP (its least is 48)";
    foreach (var block in IslandVisuals(pill.Body).OfType<TextBlock>())
        if (!ReferenceEquals(block, pill.TitleBlock) && !ReferenceEquals(block, pill.CodeLineBlock) && IslandNeeds(block) > block.ActualWidth + 0.5)
            return "the text '" + block.Text + "' ends in an ellipsis; only the title and the code line may";
    return null;
}

// Dosya's own rules (read through the skin's AutomationIds): the paper sheet (#E8E4DC, two stains, the torn bottom edge as its clip, at
// least 360 DIP wide, padding 10,12,12 or on the start card 12,14,14), the tape (70 x 14, six above the sheet, centred), the shadow
// (0,6 blur 18) and the turn kept inside the extent the pill reports (the body is exactly the turned frame: the sheet, the shadow's whole
// reach and the tape, so nothing of the drawing falls outside it), the header (title in mono bold 15, upper case; map and difficulty
// under it), the stamp (TAMAMLANDI / BAŞARISIZ by the outcome, never over the title), the table (the cells the kind has, no empty cell,
// 8 DIP under the header), the start photo, the language text flowing as the language does and the data left to right.
// The first run of ASCII digits (the skin's own definition of a count), or the whole text when it has none.
static string FirstDigits(string text)
{
    var start = text.IndexOfAny("0123456789".ToCharArray());
    if (start < 0) return text;
    var end = start;
    while (end < text.Length && char.IsAsciiDigit(text[end])) end++;
    return text[start..end];
}

static string? DossierProblem(IslandModel model, Grid host, IslandPill pill)
{
    var body = pill.Body;
    var all = IslandVisuals(body).ToList();
    // The extent is read in the body's own DIPs (IslandOwnBox); everything on the sheet is read in the sheet's own (the whole sheet is turned
    // half a degree, so neighbours that share a line differ by a DIP or more in the host's).
    Rect Abs(FrameworkElement e) => IslandOwnBox(e, host, pill.Scale);
    var box = Abs(body);
    List<FrameworkElement> Ids(string id) => all.OfType<FrameworkElement>().Where(e => AutomationProperties.GetAutomationId(e) == id).ToList();
    FrameworkElement? One(string id) => Ids(id).FirstOrDefault();
    var culture = Strings.Current.Culture;
    var rtl = Strings.Current.RightToLeft;
    var flow = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    var ink = Color.FromRgb(0x23, 0x22, 0x20);
    var red = Color.FromRgb(0xC6, 0x28, 0x28);
    bool Brushed(Brush? brush, Color want) => brush is SolidColorBrush { Color: var c } && c == want;
    var kind = model.Kind;
    var info = model.Info;

    // The sheet: paper, stains, the torn edge as its clip, the width and the padding.
    if (One("dossier-sheet") is not Grid sheet) return "the dossier has no sheet";
    var sheetBox = Abs(sheet);
    Rect At(FrameworkElement e) => e.TransformToVisual(sheet).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
    if (sheet.Children.Count != 4 || sheet.Children[0] is not System.Windows.Shapes.Rectangle { Fill: SolidColorBrush { Color: var paper } } || paper != Color.FromRgb(0xE8, 0xE4, 0xDC)) return "the sheet's paper is not #E8E4DC";
    if (sheet.Children[1] is not System.Windows.Shapes.Rectangle { Fill: RadialGradientBrush { GradientStops: { Count: 2 } redStops } } || redStops[0].Color != Color.FromArgb(0x1A, 0xC8, 0x3C, 0x3C)
        || sheet.Children[2] is not System.Windows.Shapes.Rectangle { Fill: RadialGradientBrush { GradientStops: { Count: 2 } greyStops } } || greyStops[0].Color != Color.FromArgb(0x1F, 0x78, 0x6E, 0x64))
        return "the sheet's two stains are not the red #1AC83C3C and the grey #1F786E64 radial gradients";
    if (sheet.ActualWidth < 359.5 && pill.Cap >= 399) return "the sheet is " + sheet.ActualWidth + " wide, under 360";
    var padding = ((Border)sheet.Children[3]).Padding;
    var wantPadding = kind == IslandKind.Start ? new Thickness(14, 12, 14, 14) : new Thickness(12, 10, 12, 12);
    if (padding != wantPadding) return "the sheet's padding is " + padding + ", not " + wantPadding;
    if (sheet.Clip is not { } clip) return "the sheet has no torn edge";
    var points = new List<Point>();
    foreach (var figure in clip.GetFlattenedPathGeometry().Figures)
    {
        points.Add(figure.StartPoint);
        foreach (var segment in figure.Segments.OfType<PolyLineSegment>()) points.AddRange(segment.Points);
    }
    if (points.Count > 1 && points[^1] == points[0]) points.RemoveAt(points.Count - 1);
    var edge = points.Where(p => p.Y > sheet.ActualHeight * 0.5).ToList();
    if (points.Count != 19 || Math.Abs(clip.Bounds.Height - sheet.ActualHeight) > 0.01 || edge.Count != 17) return "the torn edge is not the 19 point zigzag (" + points.Count + " points)";
    var depth = (edge.Max(p => p.Y) - edge.Where(p => p.X > 0 && p.X < sheet.ActualWidth).Min(p => p.Y)) / sheet.ActualHeight;
    if (depth < 0.02 || depth > 0.045) return "the torn edge is " + (depth * 100).ToString("0.0") + " % deep, not about 3";

    // The tape, the shadow and the turn.
    if (One("dossier-tape") is not System.Windows.Shapes.Rectangle tape || tape.ActualWidth != 70 || tape.Height != 14 || !Brushed(tape.Fill, Color.FromArgb(0xD9, 0xE6, 0xDE, 0xC8)) || tape.RenderTransform is not RotateTransform { Angle: 1 })
        return "the tape is not a 70 x 14 #D9E6DEC8 strip turned one degree";
    var tapeInSheet = tape.TransformToVisual(sheet).TransformBounds(new Rect(0, 0, tape.ActualWidth, tape.ActualHeight));
    if (Math.Abs(tapeInSheet.Top - -6) > 1 || Math.Abs((tapeInSheet.Left + tapeInSheet.Right) / 2 - sheet.ActualWidth / 2) > 1) return "the tape is not centred with its top six above the sheet (" + tapeInSheet + ")";
    if (sheet.Parent is not Grid { Effect: System.Windows.Media.Effects.DropShadowEffect { BlurRadius: 18, ShadowDepth: 6, Direction: 270 } shadow } || Math.Abs(shadow.Opacity - 0x8C / 255.0) > 0.002 || shadow.Color != Colors.Black)
        return "the sheet's shadow is not 0,6 blur 18 #8C000000";
    // The extent is the turned frame: sheet plus the shadow's reach (18 sideways, 12 above, 24 below) plus the tape; nothing falls outside it.
    var reach = new Rect(sheetBox.Left - 18, sheetBox.Top - 12, sheetBox.Width + 36, sheetBox.Height + 36);
    if (reach.Left < box.Left - 1 || reach.Right > box.Right + 1 || reach.Top < box.Top - 1 || reach.Bottom > box.Bottom + 1)
        return "the sheet's shadow " + reach + " falls outside the extent " + box;
    var tapeBox = Abs(tape);
    if (tapeBox.Top < box.Top || tapeBox.Left < box.Left || tapeBox.Right > box.Right) return "the tape " + tapeBox + " falls outside the extent " + box;
    var (cos, sin) = (Math.Cos(0.5 * Math.PI / 180), Math.Sin(0.5 * Math.PI / 180));
    double fw = sheet.ActualWidth + 36, fh = sheet.ActualHeight + 36;
    if (Math.Abs(box.Width - (fw * cos + fh * sin)) > 1 || Math.Abs(box.Height - (fh * cos + fw * sin + 2 * IslandPill.VerticalPadding)) > 1)
        return "the body " + box.Width + " x " + box.Height + " is not the turned frame " + (fw * cos + fh * sin) + " x " + (fh * cos + fw * sin + 2 * IslandPill.VerticalPadding);
    if (!sheet.RenderTransform.Value.IsIdentity) return "the sheet is turned by a render transform (the extent would not hold it)";

    // Texts: language text flows as the language does, data left to right.
    var texts = all.OfType<TextBlock>().ToList();
    var language = new List<TextBlock>();
    var data = new List<TextBlock>();

    // The header.
    if (kind != IslandKind.Saved)
    {
        if (pill.TitleBlock is not { } title || !ReferenceEquals(title, One("dossier-title"))) return "the dossier has no title block";
        if (title.Text != model.Title.ToUpper(culture)) return "the title reads '" + title.Text + "', not the upper case '" + model.Title.ToUpper(culture) + "'";
        if (!title.FontFamily.Equals(Art.MonoFont) || title.FontSize != 15 || title.FontWeight != FontWeights.Bold || !Brushed(title.Foreground, ink)) return "the title is not Courier Prime Bold 15 in ink";
        language.Add(title);
        var titleBox = At(title);
        var stamps = Ids("dossier-stamp");
        var wantStamp = kind is IslandKind.Compact or IslandKind.Lobby && model.Outcome != TrialOutcome.None;
        if (stamps.Count != (wantStamp ? 1 : 0)) return "the outcome stamp is drawn " + stamps.Count + " times, wanted " + (wantStamp ? 1 : 0);
        if (stamps.Count == 1)
        {
            var stamp = (Border)stamps[0];
            var word = model.Outcome == TrialOutcome.Success ? WindowText.IslandSheetDone : WindowText.IslandSheetFailed;
            if (stamp.Child is not TextBlock text || text.Text != word) return "the stamp does not say " + word;
            if (!text.FontFamily.Equals(Art.MonoFont) || text.FontSize != 10 || text.FontWeight != FontWeights.Bold || !Brushed(text.Foreground, red) || !Brushed(stamp.BorderBrush, red) || stamp.BorderThickness != new Thickness(1.5) || stamp.RenderTransform is not RotateTransform { Angle: -4 })
                return "the stamp is not mono bold 10 in red ink with a 1.5 DIP frame turned -4 degrees";
            language.Add(text);
            var stampBox = At(stamp);
            if (stampBox.IntersectsWith(titleBox)) return "the stamp " + stampBox + " covers the title " + titleBox;
            if (stampBox.Left < 0 || stampBox.Right > sheet.ActualWidth) return "the stamp leaves the sheet";
        }
        else if (texts.Any(t => t.Text == WindowText.IslandSheetDone || t.Text == WindowText.IslandSheetFailed)) return "a stamp is drawn for a run that has no outcome";
        var saved = Ids("dossier-saved");
        if (saved.Count != (kind == IslandKind.Lobby && model.SavedChip is not null ? 1 : 0)) return "the saved stamp is drawn " + saved.Count + " times";
        if (saved.Count == 1)
        {
            var chip = (Border)saved[0];
            if (chip.Child is not TextBlock text || text.Text != model.SavedChip || !Brushed(chip.BorderBrush, Color.FromRgb(0x2E, 0x7D, 0x32)) || !Brushed(text.Foreground, Color.FromRgb(0x2E, 0x7D, 0x32))) return "the saved chip is not a green ink stamp";
            language.Add(text);
            if (At(chip).IntersectsWith(titleBox)) return "the saved stamp covers the title";
        }
        var keys = texts.Where(t => t.FontSize == 10 && t.FontFamily.Equals(Art.UiFont)).ToList();
        var wantKey = model.OpenKey is not null && kind is IslandKind.Compact or IslandKind.Lobby;
        if (keys.Count != (wantKey ? 1 : 0)) return "the quick key's keycap is drawn " + keys.Count + " times";
        if (keys.Count == 1)
        {
            if (!Brushed(keys[0].Foreground, ink) || keys[0].Parent is not Border { BorderThickness.Left: 1 } cap || !Brushed(cap.BorderBrush, ink)) return "the quick key's keycap is not drawn in ink";
            data.Add(keys[0]);
            if (At(cap).IntersectsWith(titleBox)) return "the keycap covers the title";
        }
        // The map and the difficulty.
        var subs = texts.Where(t => t.FontFamily.Equals(Art.MonoFont) && t.FontSize == 12 && t.FontWeight == FontWeights.Normal && Brushed(t.Foreground, Color.FromRgb(0x55, 0x55, 0x55))).ToList();
        if (kind == IslandKind.Start)
        {
            if (model.MapName is { } map ? subs.Count != 1 || subs[0].Text != map.ToUpper(culture) : subs.Count != 0) return "the start card's map is wrong (" + subs.Count + " drawn)";
            var difficulty = Ids("dossier-difficulty");
            if (difficulty.Count != (model.Difficulty is null ? 0 : 1)) return "the difficulty stamp is drawn " + difficulty.Count + " times";
            if (difficulty.Count == 1)
            {
                var stamp = (Border)difficulty[0];
                if (stamp.Child is not TextBlock text || text.Text != model.Difficulty!.Label || text.FontSize != 11 || stamp.BorderThickness != new Thickness(1.5) || stamp.RenderTransform is not RotateTransform { Angle: -4 } || !Brushed(stamp.BorderBrush, ((SolidColorBrush)text.Foreground).Color))
                    return "the difficulty is not a small stamp in one ink";
                var badge = (SolidColorBrush)SpacedTextHex(model.Difficulty.Color);
                if (((SolidColorBrush)stamp.BorderBrush).Color.R >= badge.Color.R && badge.Color.R > 0) return "the difficulty stamp is not the badge colour darkened";
                language.Add(text);
            }
        }
        else
        {
            var want = new[] { info?.MapName?.ToUpper(culture), info?.Difficulty?.Label }.Where(p => !string.IsNullOrEmpty(p)).ToArray();
            var sub = want.Length == 0 ? null : string.Join(" – ", want);
            if (sub is null ? subs.Count != 0 : subs.Count != 1 || subs[0].Text != sub) return "the line under the title is wrong, wanted '" + sub + "' (" + subs.Count + " drawn)";
            if (subs.Count == 1 && At(subs[0]).Top < titleBox.Bottom - 1) return "the map line is not under the title";
        }
        var last = texts.Where(t => t.Text == WindowText.IslandSheetLast && t.FontSize == 9).ToList();
        if (last.Count != (kind == IslandKind.Lobby ? 1 : 0)) return "the 'last trial' label is drawn " + last.Count + " times";
        if (last.Count == 1)
        {
            if (!last[0].FontFamily.Equals(Art.MonoFont) || last[0].FontWeight != FontWeights.Bold || !Brushed(last[0].Foreground, Color.FromRgb(0x55, 0x55, 0x55))) return "the 'last trial' label is not mono bold 9 in the second ink";
            if (At(last[0]).Bottom > titleBox.Top + 1) return "the 'last trial' label is not above the title";
            language.Add(last[0]);
        }
    }
    else
    {
        if (pill.TitleBlock is not null) return "the saved card reports a title";
        var heading = texts.Where(t => t.FontSize == 13 && t.FontFamily.Equals(Art.MonoFont) && Brushed(t.Foreground, Color.FromRgb(0x2E, 0x7D, 0x32))).ToList();
        if (heading.Count != 1 || heading[0].Text != model.Heading || heading[0].FontWeight != FontWeights.Bold) return "the saved heading is not mono bold 13 in green ink";
        language.Add(heading[0]);
        var codes = texts.Where(t => t.FontSize == 15 && t.FontFamily.Equals(Art.MonoFont)).ToList();
        if (model.CodeText is { } codeText ? codes.Count != 1 || codes[0].Text != codeText || codes[0].FontWeight != FontWeights.Bold || !Brushed(codes[0].Foreground, ink) || !ReferenceEquals(codes[0], pill.CodeLineBlock) : codes.Count != 0)
            return "the saved code is not mono bold 15 in ink (" + codes.Count + " drawn)";
        if (codes.Count == 1) data.Add(codes[0]);
        var chip = Ids("dossier-chip");
        if (chip.Count != (model.NoSeedChip is null ? 0 : 1) || chip.Count == 1 && ((Border)chip[0]).Child is not TextBlock) return "the no-seed stamp is drawn " + chip.Count + " times";
        if (chip.Count == 1) language.Add((TextBlock)((Border)chip[0]).Child);
        if (Ids("dossier-table").Count != 0) return "the saved card draws a table";
    }

    // The table, 8 DIP under the header.
    var cellBorders = all.OfType<Border>().Where(b => AutomationProperties.GetAutomationId(b).StartsWith("dossier-cell-", StringComparison.Ordinal)).OrderBy(b => At(b).Left).ToList();
    var wantCells = new List<(string Key, string Label, string? Value)>();
    var result = kind is IslandKind.Compact or IslandKind.Lobby ? info?.Result : null;
    // The end sheet is read from what the model says about the end (an outcome, a result, a time), never from the clock alone: a run
    // that joined in progress has no time and still shows its grade and score.
    var hasCode = model.Symbols is { Count: > 0 } || model.CodeText is not null;
    var ended = kind == IslandKind.Compact && !model.Live && (model.Outcome != TrialOutcome.None || result is not null || model.Time is not null);
    if (kind == IslandKind.Compact && ended || kind == IslandKind.Lobby)
    {
        if (result is not null) wantCells.Add(("grade", WindowText.IslandSheetGrade, result.Grade));
        if (model.Time is not null) wantCells.Add(("time", WindowText.IslandSheetTime, model.Time));
        if (result is not null) wantCells.Add(("score", WindowText.IslandSheetScore, IslandInfo.ScoreText(result.Score)));
        // The code a run found is not hidden by its end (Klasik shows its code line next to the result chip): a KOD cell after the score.
        if (kind == IslandKind.Compact && hasCode) wantCells.Add(("code", WindowText.IslandSheetCode, model.Symbols is { Count: > 0 } ? null : model.CodeText));
    }
    else if (kind == IslandKind.Compact)
    {
        if (model.Time is not null) wantCells.Add(("time", WindowText.IslandSheetTime, model.Time));
        wantCells.Add(("code", WindowText.IslandSheetCode, model.Symbols is { Count: > 0 } ? null : model.CodeText ?? "—"));
        if (model.Chip is { } chipText) wantCells.Add(("candidates", WindowText.IslandSheetCandidates, FirstDigits(chipText)));
    }
    if (!cellBorders.Select(b => AutomationProperties.GetAutomationId(b)["dossier-cell-".Length..]).SequenceEqual(wantCells.Select(c => c.Key)))
        return "the table holds [" + string.Join(",", cellBorders.Select(b => AutomationProperties.GetAutomationId(b))) + "], wanted [" + string.Join(",", wantCells.Select(c => c.Key)) + "]";
    for (var i = 0; i < cellBorders.Count; i++)
    {
        var cell = cellBorders[i];
        var (key, label, value) = wantCells[i];
        if (cell.BorderThickness != new Thickness(1.5) || !Brushed(cell.BorderBrush, ink)) return "the " + key + " cell's rules are not 1.5 DIP ink";
        if (cell.Child is not Grid { Children.Count: 2 } stack || stack.Children[0] is not TextBlock caption || caption.Text != label) return "the " + key + " cell is not captioned '" + label + "'";
        if (!caption.FontFamily.Equals(Art.MonoFont) || caption.FontSize != 8 || caption.FontWeight != FontWeights.Bold || !Brushed(caption.Foreground, ink)) return "the " + key + " caption is not mono bold 8 in ink";
        language.Add(caption);
        var valueBox = At((FrameworkElement)stack.Children[1]);
        var cellBox = At(cell);
        if (Math.Abs((valueBox.Left + valueBox.Right) / 2 - (cellBox.Left + cellBox.Right) / 2) > 1.5) return "the " + key + " value is not centred in its cell";
        // Centred in the room under its caption (inside the rules and the 3 DIP bottom padding), clear of the caption.
        var under = (Top: At(caption).Bottom, Bottom: cellBox.Bottom - 1.5 - 3);
        if (valueBox.Top < under.Top + 0.5) return "the " + key + " value touches its caption";
        if (Math.Abs((valueBox.Top + valueBox.Bottom) / 2 - (under.Top + under.Bottom) / 2) > 1.5) return "the " + key + " value is not centred under its caption (" + valueBox + " in " + under + ")";
        if (key == "grade")
        {
            var holder = (Grid)stack.Children[1];
            var grade = holder.Children.OfType<TextBlock>().Single();
            if (grade.Text != value || !grade.FontFamily.Equals(Art.TitleFont) || grade.FontSize != 21 || !Brushed(grade.Foreground, red)) return "the grade is not Special Elite 21 in red ink";
            if (holder.Children.OfType<System.Windows.Shapes.Ellipse>().SingleOrDefault() is not { RenderTransform: RotateTransform { Angle: -12 } } pencil || pencil.StrokeThickness != 1.2 || !Brushed(pencil.Stroke, Color.FromArgb(0x8C, 0x46, 0x46, 0x46)))
                return "the grade has no pencil ellipse (1.2 DIP #8C464646, turned -12)";
            data.Add(grade);
        }
        else if (key == "code" && value is null)
        {
            var strip = (StackPanel)stack.Children[1];
            if (strip.Children.Count != model.Symbols!.Count) return "the code cell draws " + strip.Children.Count + " symbols, not " + model.Symbols.Count;
        }
        else
        {
            var text = (TextBlock)stack.Children[1];
            if (text.Text != value) return "the " + key + " value reads '" + text.Text + "', not '" + value + "'";
            var mono = key == "code";
            if (mono ? !text.FontFamily.Equals(Art.MonoFont) || text.FontSize != 12 || text.FontWeight != FontWeights.Bold : !text.FontFamily.Equals(Art.TitleFont) || text.FontSize != 17) return "the " + key + " value's font is wrong";
            if (!Brushed(text.Foreground, ink)) return "the " + key + " value is not in ink";
            data.Add(text);
        }
    }
    if (kind != IslandKind.Start && kind != IslandKind.Saved)
    {
        var tables = Ids("dossier-table");
        if (tables.Count != (wantCells.Count == 0 ? 0 : 1)) return "the table is drawn " + tables.Count + " times for " + wantCells.Count + " cells";
        if (tables.Count == 1)
        {
            var header = One("dossier-header") ?? throw new InvalidOperationException("no header");
            var gap = At(tables[0]).Top - At(header).Bottom;
            if (Math.Abs(gap - 8) > 1) return "the table is " + gap + " DIP under the header, not 8";
            if (tables[0].FlowDirection != FlowDirection.LeftToRight) return "the table is not left to right";
        }
    }
    else if (kind == IslandKind.Start)
    {
        if (cellBorders.Count > 0) return "the start card draws a table";
        if (One("dossier-photo") is not Border photo || photo.Child is not System.Windows.Shapes.Rectangle inner || photo.ActualWidth != 112 || photo.ActualHeight != 74 || inner.Width != 104 || inner.Height != 66
            || photo.BorderThickness != new Thickness(4) || !Brushed(photo.BorderBrush, Color.FromRgb(0xF6, 0xF3, 0xEC)) || photo.RenderTransform is not RotateTransform { Angle: -2 }
            || photo.Effect is not System.Windows.Media.Effects.DropShadowEffect { BlurRadius: 3, ShadowDepth: 1 } || inner.Fill is not (ImageBrush or SolidColorBrush))
            return "the start photo is not 104 x 66 in a 4 DIP #F6F3EC edge, turned -2 degrees with a small shadow";
        if (At(photo).Right > At(pill.TitleBlock!).Left + 0.5) return "the start photo is not left of the title";
    }
    // The grade, time and score come from the table; the result is never drawn anywhere else.
    if (result is null && texts.Any(t => t.FontSize == 21)) return "a grade is drawn with no result";

    // Language text flows as the language does (right to left in Arabic), data stays left to right.
    if (language.Count == 0) return "no language text was found to check";
    foreach (var block in language)
        if (block.FlowDirection != flow) return "the language text '" + block.Text + "' flows " + block.FlowDirection + ", not " + flow;
    foreach (var block in data)
        if (block.FlowDirection != FlowDirection.LeftToRight) return "the data '" + block.Text + "' does not read left to right";
    return null;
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

// The first thing wrong with one drawn island, or null; trimmed says whether the title ends in an ellipsis. Placed by <place> (null:
// the default, top centre), the body must sit where that place puts it.
static string? IslandProblem(IslandModel model, Grid host, IslandPill pill, double widthDip, double cap, out bool trimmed, HudPlace? place = null)
{
    trimmed = false;
    var body = pill.Body;
    var box = body.TransformToAncestor(host).TransformBounds(new Rect(0, 0, body.ActualWidth, body.ActualHeight));
    if (box.Width <= 0 || box.Height <= 0) return "the body has no size " + box;
    if (box.Left < -0.01 || box.Right > widthDip + 0.01) return "the body " + box + " leaves the screen (" + widthDip + " DIP wide)";
    if (place is null || place == HudPlace.IslandDefault)
    {
        if (Math.Abs(box.Top - HudFit.Edge) > 0.5) return "the body's top is " + box.Top + ", not " + HudFit.Edge;
        if (Math.Abs((box.Left + box.Right) / 2 - widthDip / 2) > 0.5 + 1e-6) return "the body " + box + " is not centred on " + widthDip / 2;
    }
    else if (IslandPlaceProblem(box, place, widthDip, host.Height) is { } misplaced) return misplaced;
    // The cap is in the body's own DIPs: the drawn body is the cap times the size, never over the screen's limit.
    var drawnCap = Math.Min(cap * pill.Scale, IslandFit.MaxWidth(widthDip)) + 0.5;
    if (box.Width > drawnCap) return "the body is " + box.Width + " wide, over the cap " + drawnCap;
    if (box.Height > 300 * pill.Scale) return "the body is " + box.Height + " high, over " + 300 * pill.Scale;
    // Every kind has 4 DIP of air above and below its content (round 2: the pill looked cramped).
    // The content root: the host grid's first child, the padded border itself or (Şerit's rich kinds) the grid that holds it first.
    var contentRoot = ((Grid)((Border)body).Child).Children[0];
    if ((contentRoot as Border ?? (contentRoot as Grid)?.Children[0] as Border) is not { Child: FrameworkElement inner } padded
        || padded.Padding != new Thickness(0, IslandPill.VerticalPadding, 0, IslandPill.VerticalPadding)
        || Math.Abs(padded.ActualHeight - inner.ActualHeight - 2 * IslandPill.VerticalPadding) > 0.5)
        return "the content has no " + IslandPill.VerticalPadding + " DIP of padding above and below";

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

    // Data reads left to right in every language and is its own text (a time, the code line).
    var data = model.Kind switch
    {
        IslandKind.Compact => new[] { model.Time, model.CodeText },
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
        trimmed = IslandTrimmed(title);
        // An ellipsis cuts at a character, so the body may end up to one glyph (the title's font size) short of the cap.
        if (trimmed && box.Width < (cap - title.FontSize) * pill.Scale) return "the title '" + title.Text + "' is trimmed while the body (" + box.Width + ") is under the cap " + cap;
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
        if (cut && box.Width < (cap - line.FontSize) * pill.Scale) return "the code '" + line.Text + "' is trimmed while the body (" + box.Width + ") is under the cap " + cap;
        // Klasik's title gives up its room first. Şerit and Kapsül trim the code before the title (IslandGiveUpOrder checks that), and Dosya's
        // code sits in the table, a row of its own: the title is on the header row and never gives the code room (and it trims last).
        if (cut && pill.Design == IslandDesign.Classic && pill.TitleBlock is { } first && IslandNeeds(first) <= first.ActualWidth + 0.5 && first.ActualWidth > 60)
            return "the code '" + line.Text + "' is trimmed while the title '" + first.Text + "' keeps " + first.ActualWidth + " DIP";
        trimmed |= cut;
    }

    // The info row (the info key): each design's own rules; Klasik's here (the map and the difficulty, then the result chip, a line between it and the card).
    var strip = pill.Design == IslandDesign.Strip && model.Kind is IslandKind.Compact or IslandKind.Start or IslandKind.Lobby or IslandKind.Saved;
    var capsule = pill.Design == IslandDesign.Capsule && model.Kind is IslandKind.Compact or IslandKind.Start or IslandKind.Lobby or IslandKind.Saved;
    var dossier = pill.Design == IslandDesign.Dossier && model.Kind is IslandKind.Compact or IslandKind.Start or IslandKind.Lobby or IslandKind.Saved;
    if (strip)
    {
        if (StripProblem(model, host, pill) is { } stripWrong) return stripWrong;
    }
    else if (capsule)
    {
        if (CapsuleProblem(model, host, pill) is { } capsuleWrong) return capsuleWrong;
    }
    else if (dossier)
    {
        if (DossierProblem(model, host, pill) is { } dossierWrong) return dossierWrong;
    }
    else if (model.Info is { } info)
    {
        if (IslandVisuals(body).OfType<Border>().Count(b => b.Height == 1 && b.Child is null) != 1) return "the info row has no single line above it";
        // The result chip: the grade in bold amber, then the score, left to right, never cut; under the map and the difficulty.
        Rect Bounds(FrameworkElement e) => e.TransformToAncestor(host).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        var resultChips = IslandVisuals(body).OfType<Border>().Where(b => b.Child is StackPanel { Children.Count: 2 } sp && sp.Children[0] is TextBlock tb && tb.FontWeight == FontWeights.ExtraBold).ToList();
        if (info.Result is { } result)
        {
            if (resultChips.Count != 1) return "the info row draws " + resultChips.Count + " result chips";
            var panel = (StackPanel)resultChips[0].Child;
            if (((TextBlock)panel.Children[0]).Text != result.Grade || ((TextBlock)panel.Children[1]).Text != IslandInfo.ScoreText(result.Score)) return "the result chip says '" + ((TextBlock)panel.Children[0]).Text + " " + ((TextBlock)panel.Children[1]).Text + "', not " + result.Grade + " " + IslandInfo.ScoreText(result.Score);
            if (panel.FlowDirection != FlowDirection.LeftToRight) return "the result chip is not left to right";
            var chipBox = Bounds(resultChips[0]);
            var heads = IslandVisuals(body).OfType<TextBlock>().Where(b => b.Text.Length > 0 && (b.Text == info.MapName?.ToUpper(Strings.Current.Culture) || b.Text == info.Difficulty?.Label && b.FontSize == 12)).ToList();
            if (heads.Any(h => Bounds(h).Bottom > chipBox.Top + 0.5)) return "the result chip is not under the map and the difficulty";
        }
        else if (resultChips.Count != 0) return "a result chip is drawn with no result";
        if (info.MapName is { } map && !IslandVisuals(body).OfType<TextBlock>().Any(b => b.Text == map.ToUpper(Strings.Current.Culture))) return "the info row does not draw the map '" + map + "'";
        if (info.Difficulty is { } badge && !IslandVisuals(body).OfType<TextBlock>().Any(b => b.Text == badge.Label && b.FontSize == 12)) return "the info row does not draw the difficulty '" + badge.Label + "'";
    }
    else if (IslandVisuals(body).OfType<Border>().Any(b => b.Height == 1 && b.Child is null)) return "a line is drawn with no info row";

    // A field cut from the start (a long typed draft) is at the cap's room, not at its content's width, like a trimmed title.
    trimmed |= pill.FieldTrimmed;
    // Sized to content: the same island with no cap is the width it needs; under the cap the body is exactly that. The reference is laid
    // out on the body's own device pixels: in a root at the host's DPI, laid out once before it draws, so its content is measured at that
    // DPI (a pill that never joins a tree measures at the DPI the process registered first, 1.5 in a run, and its width lands on that grid:
    // 454.67 DIP, 682 px at 1.5, against a body of 454 DIP at 100 %).
    var infinite = new Size(double.PositiveInfinity, double.PositiveInfinity);
    var wideRoot = new Grid();
    Art.Apply(wideRoot.Resources);
    VisualTreeHelper.SetRootDpi(wideRoot, VisualTreeHelper.GetDpi(host));
    var wide = new IslandPill { Cap = double.PositiveInfinity, Scale = pill.Scale };
    wideRoot.Children.Add(wide);
    wideRoot.Measure(infinite);
    wide.Design = pill.Design;
    wide.ApplyLanguage();
    wide.Show(model, animate: false);
    wideRoot.UpdateLayout();
    wide.Measure(infinite);
    // DesiredSize is the drawn size (the layout transform); the body's own width is it over the size.
    var needed = wide.DesiredSize.Width / pill.Scale;
    var expected = Math.Min(needed, cap);
    if (trimmed ? box.Width / pill.Scale > cap + 0.5 : Math.Abs(box.Width / pill.Scale - expected) > 0.5) return "the body is " + box.Width / pill.Scale + " wide, its content needs " + needed + " (cap " + cap + ")";
    return null;
}

// Every scene in all ten languages on the three screens: the PNGs (1440p150, long-title also at 720p100), ISLAND-CHECK, the
// settings card and the switch gates. Returns the number of BAD lines.
// ICON-CHECK: every glyph parses, is not empty and its stroked bounds lie inside the 24 grid; every table id names an existing glyph;
// icons-sheet.png draws every glyph on dark and on paper in every tint.
static int IconChecks(string outDir)
{
    var bad = 0;
    var pen = new Pen(Brushes.Black, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
    foreach (var glyph in ModifierGlyphs.Names)
    {
        string? problem = null;
        try
        {
            var figures = ModifierGlyphs.Figures(glyph);
            if (figures.Count == 0) problem = "no figures";
            foreach (var data in figures)
            {
                var geometry = Geometry.Parse(data);
                var bounds = geometry.GetRenderBounds(pen);
                if (geometry.IsEmpty() || bounds.IsEmpty || bounds.Width <= 0 && bounds.Height <= 0) problem ??= "an empty figure";
                else if (bounds.Left < -0.05 || bounds.Top < -0.05 || bounds.Right > 24.05 || bounds.Bottom > 24.05) problem ??= "stroked bounds " + bounds + " leave the 24 grid";
            }
        }
        catch (Exception e) { problem = "does not parse: " + e.Message; }
        if (problem is not null) bad++;
        Console.WriteLine("ICON-CHECK " + (problem is null ? "ok" : "BAD") + " " + glyph + (problem is null ? "" : " " + problem));
    }
    var names = new HashSet<string>(ModifierGlyphs.Names, StringComparer.Ordinal);
    foreach (var id in ModifierIcons.Ids)
    {
        var glyph = ModifierIcons.For(id).Glyph;
        var ok = names.Contains(glyph);
        if (!ok) bad++;
        Console.WriteLine("ICON-CHECK " + (ok ? "ok" : "BAD") + " id " + id + " " + glyph);
    }
    // Every game icon of the modifier table decodes from the assets folder (the modifier panel draws them).
    foreach (var art in ArtNames.ModifierArt)
    {
        var image = Art.Image(art) as BitmapSource;
        var ok = image is { PixelWidth: > 0, PixelHeight: > 0 };
        if (!ok) bad++;
        Console.WriteLine("ICON-CHECK " + (ok ? "ok" : "BAD") + " art " + art);
    }
    var tints = Enum.GetValues<SymbolTint>();
    const double Row = 30, Label = 190, Cell = 26, Tile = 40;
    var width = Label + 2 * tints.Length * Cell + 40;
    // Under the glyph rows: the game icons, then the same modifiers as fallback cells (a modifier per art, on the panel's dark plate).
    var perTileRow = (int)((width - 12) / Tile);
    var tileRows = (ArtNames.ModifierArt.Count + perTileRow - 1) / perTileRow;
    var glyphHeight = ModifierGlyphs.Names.Count * Row + 8;
    var tilesTop = glyphHeight + 8;
    var sheet = new Grid { Width = width, Height = tilesTop + 2 * (tileRows * Tile + 16), Background = Brushes.White };
    var dark = new Border { Background = new SolidColorBrush(Color.FromRgb(5, 5, 6)), Width = Label + tints.Length * Cell + 10, HorizontalAlignment = HorizontalAlignment.Left };
    sheet.Children.Add(dark);
    var canvas = new Canvas();
    sheet.Children.Add(canvas);
    var y = 4.0;
    foreach (var glyph in ModifierGlyphs.Names)
    {
        var name = new TextBlock { Text = glyph, FontFamily = Art.UiFont, FontSize = 12, Foreground = Brushes.White };
        Canvas.SetLeft(name, 6);
        Canvas.SetTop(name, y + 6);
        canvas.Children.Add(name);
        for (var t = 0; t < tints.Length; t++)
            foreach (var paper in new[] { false, true })
            {
                var cell = SymbolCell.Create(new ModifierSymbol(glyph, tints[t], t == 1 ? 2 : 0), glyph, 24, 15, paper, CellShape.Circle);
                Canvas.SetLeft(cell, paper ? Label + 10 + tints.Length * Cell + t * Cell : Label + t * Cell);
                Canvas.SetTop(cell, y + 1);
                canvas.Children.Add(cell);
            }
        y += Row;
    }
    // The paper half sits on a paper ground (above the glyph rows only).
    var paperGround = new Border { Background = new SolidColorBrush(Color.FromRgb(0xF1, 0xE9, 0xD8)), Margin = new Thickness(Label + 10 + tints.Length * Cell - 4, 0, 0, sheet.Height - glyphHeight) };
    sheet.Children.Insert(1, paperGround);
    var plates = new Border { Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x0B, 0x0B, 0x0C)), Margin = new Thickness(0, tilesTop, 0, 0) };
    sheet.Children.Insert(1, plates);
    var symbolsOfArt = ArtNames.ModifierArt.Select(art => ModifierIcons.Ids.Select(id => (Id: id, Symbol: ModifierIcons.For(id))).First(x => x.Symbol.Art == art)).ToArray();
    for (var section = 0; section < 2; section++)
        for (var i = 0; i < symbolsOfArt.Length; i++)
        {
            var (id, symbol) = symbolsOfArt[i];
            var tile = section == 0
                ? new Image { Source = Art.Image(symbol.Art!), Width = 36, Height = 36, Stretch = Stretch.Uniform }
                : SymbolCell.Fallback(symbol, id, 36);
            if (tile is Image picture) RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(tile, 6 + i % perTileRow * Tile);
            Canvas.SetTop(tile, tilesTop + 8 + section * (tileRows * Tile + 16) + i / perTileRow * Tile);
            canvas.Children.Add(tile);
        }
    File.WriteAllBytes(Path.Combine(outDir, "icons-sheet.png"), IslandBytes(sheet, 1));
    Console.WriteLine("icons-sheet.png");
    return bad;
}

static int IslandAll(string outDir, string localesFolder)
{
    // The island is drawn at a screen's DPI (BuildIsland, IslandTitleTrimmedInWindow), so the run tells WPF the process is per-monitor aware.
    using var perMonitor = DpiScope.PerMonitor();
    var bad = 0;
    var longTrimmed = 0;
    var controlTrimmed = 0;
    var emptySlots = 0;
    var capsuleEmpty = 0;
    var dossierEmpty = 0;
    // no-symbols, per design: the drawings, those whose run (or last trial) has modifiers, and those that drew a modifier mark anyway.
    var symbolDrawings = new Dictionary<IslandDesign, (int All, int WithModifiers, int Marked)>();
    var dossierRtl = 0;
    // Dosya's long-code scenes: the languages whose code cell reaches the ellipsis at 720p100, per scene (dossier-code-trims).
    var dossierCodeCut = new Dictionary<string, HashSet<string>>();
    var longCodeCut = new Dictionary<string, int>();
    var dossierRtlWanted = 0;
    Art.LocalesFolder = localesFolder;
    bad += IconChecks(outDir);
    var compactHeights = new Dictionary<string, double>();
    Art.LocalesFolder = localesFolder;
    foreach (var language in Locales.All)
    {
        UiLanguage.Use(language);
        foreach (var (name, build) in IslandScenes())
        {
            var input = build();
            var model = IslandModelOf(name, input);
            var labels = IslandModifierLabels(input);
            foreach (var screen in IslandScreensFor(name))
            {
                var (host, pill, widthDip, cap) = BuildIsland(model, screen, IslandDesignOf(name));
                // A folded card is the Compact pill: the same height, in every language on every screen.
                var heightKey = language + screen.Name;
                if (name == "compact") compactHeights[heightKey] = pill.Body.ActualHeight;
                else if (name.StartsWith("folded-", StringComparison.Ordinal) && compactHeights.TryGetValue(heightKey, out var compactHeight) && Math.Abs(pill.Body.ActualHeight - compactHeight) > 0.5)
                {
                    bad++;
                    Console.WriteLine("ISLAND-CHECK BAD " + name + " " + language[..2] + " " + screen.Name + " the folded pill is " + pill.Body.ActualHeight + " high, the Compact " + compactHeight);
                }
                var picture = screen.Name == "1440p150" || ((name.StartsWith("long-title", StringComparison.Ordinal) || name is "capsule-ended-sixteen" or "strip-ended-sixteen" || IslandShot720(name)) && screen.Name == "720p100");
                if (picture)
                {
                    var file = IslandPng(name, screen.Name, language);
                    File.WriteAllBytes(Path.Combine(outDir, file), IslandBytes(host, screen.Scale));
                    Console.WriteLine(file);
                }
                // Şerit: the bar is 34 DIP high with the pill's 4 DIP above and below it (found-expanded draws Klasik's pill).
                var pinned = name switch { "compact" => 54.0, "lobby" => 48.0, "saved" => 60.0, "strip-found-expanded" => (double?)null, _ when name.StartsWith("strip-", StringComparison.Ordinal) => 42.0, _ => (double?)null };
                if (pinned is { } want && Math.Abs(pill.Body.ActualHeight - want) > 0.5)
                {
                    bad++;
                    Console.WriteLine("ISLAND-CHECK BAD " + name + " " + language[..2] + " " + screen.Name + " the pill is " + pill.Body.ActualHeight + " high, not " + want + " (content + 4 + 4)");
                }
                var problem = IslandProblem(model, host, pill, widthDip, cap, out var trimmed);
                problem ??= IslandGiveUpOrder(model, pill);
                if (name.EndsWith("keycap-long", StringComparison.Ordinal)) problem ??= KeycapProblem(pill, LongChords.Island);
                if (name is "capsule-ended-sixteen" or "strip-ended-sixteen" && problem is null && (model.Kind != IslandKind.Compact || model.Chip is null || model.Info?.Result is null || input.State.Modifiers.Count != 16))
                    problem = name + " is not an ended run with a candidates chip, a result and sixteen modifiers";
                // no-symbols: the modifiers have their own panel; no island in any design draws a symbol, a "+N" cell or a modifier's label.
                var marks = IslandSymbolMarks(pill.Body, labels);
                var tally = symbolDrawings.GetValueOrDefault(pill.Design);
                symbolDrawings[pill.Design] = (tally.All + 1, tally.WithModifiers + (labels.Count > 0 ? 1 : 0), tally.Marked + (marks > 0 ? 1 : 0));
                if (marks > 0 && problem is null) problem = "the island draws " + marks + " modifier marks (a symbol, a +N cell or a label)";
                if (name is "strip-start-noinfo" or "strip-live-noinfo" or "strip-ended-result-nomods" && problem is null) emptySlots++;
                if (name is "capsule-start-noinfo" or "capsule-live-noinfo" or "capsule-ended-result-nomods" && problem is null) capsuleEmpty++;
                // The long-code scenes must really reach the ellipsis at 720p100 (counted per scene; GiveUpOrder checks the order itself).
                if (IslandLongCodeScene(name) && screen.Name == "720p100" && pill.CodeLineBlock is { } longLine && IslandNeeds(longLine) > longLine.ActualWidth + 0.5)
                    longCodeCut[name] = longCodeCut.GetValueOrDefault(name) + 1;
                if (name is "dossier-live-code-long-mods" or "dossier-ended-result-code-long" && screen.Name == "720p100" && pill.CodeLineBlock is { } cutLine && IslandNeeds(cutLine) > cutLine.ActualWidth + 0.5)
                {
                    if (!dossierCodeCut.TryGetValue(name, out var cutLanguages)) dossierCodeCut[name] = cutLanguages = new HashSet<string>();
                    cutLanguages.Add(language);
                }
                if (name is "dossier-start-noinfo" or "dossier-live-noinfo" or "dossier-ended-result-nomods" or "dossier-ended-noresult" && problem is null) dossierEmpty++;
                if (name.StartsWith("dossier-", StringComparison.Ordinal) && !name.EndsWith("found-expanded", StringComparison.Ordinal) && Strings.Current.RightToLeft)
                {
                    dossierRtlWanted++;
                    if (problem is null) dossierRtl++;
                }
                if (name == "long-title-start" && screen.Name == "720p100" && trimmed) longTrimmed++;
                // The owner's start cards: the whole title, never an ellipsis, on the two large screens (the 720p100 cap is the only place a name
                // may reach it), drawn in the host, in a box the way OverlayWindow lays it out (whole pixels with two to spare), and when the card
                // arrives by a morph from the Compact pill. The control: a box of exactly the extent, which must trim in at least one language.
                // Every design draws the same two cards (the scene's design prefix names the design, whose own Compact pill is the morph's start).
                var cardName = name.Contains("-start-", StringComparison.Ordinal) ? name[(name.IndexOf("-start-", StringComparison.Ordinal) + 1)..] : name;
                if (cardName is "start-chj2-tr-live" or "start-fpc-tr-live" && screen.Name != "720p100")
                {
                    var design = IslandDesignOf(name);
                    var compactName = design switch { IslandDesign.Strip => "strip-live", IslandDesign.Capsule => "capsule-live", IslandDesign.Dossier => "dossier-live", _ => "compact" };
                    var compact = IslandModelOf(compactName, IslandScenes().First(x => x.Name == compactName).Input());
                    if (problem is null && trimmed) problem = "the title '" + model.Title + "' is trimmed on " + screen.Name;
                    else if (problem is null && IslandTitleTrimmedInWindow(model, screen, true, out _, out _, null, design))
                        problem = "the title '" + model.Title + "' is trimmed in the window's box on " + screen.Name;
                    else if (problem is null && IslandTitleTrimmedInWindow(model, screen, true, out _, out _, compact, design))
                        problem = "the title '" + model.Title + "' is trimmed on the first frame of a morph on " + screen.Name;
                    if (screen.Name == "1440p150" && IslandTitleTrimmedInWindow(model, screen, false, out var extentWidth, out var boxWidth, null, design))
                    {
                        // Only Klasik's controls are counted; the other designs' are printed to show that the check can see a trim in their box.
                        if (design == IslandDesign.Classic) controlTrimmed++;
                        Console.WriteLine("ISLAND-CONTROL trims " + name + " " + language[..2] + " exact box " + boxWidth + " extent " + extentWidth);
                    }
                }
                if (problem is not null) bad++;
                Console.WriteLine("ISLAND-CHECK " + (problem is null ? "ok" : "BAD") + " " + name + " " + language[..2] + " " + screen.Name + (problem is null ? "" : " " + problem));
            }
        }
    }
    Console.WriteLine("ISLAND-INFO keycap-long draws the widest chord a user can bind: " + LongChords.Island);
    // The control for the keycap check: the keycap's border squeezed to half its width must be reported, by the layout-clip test's own reason.
    {
        var (name, build) = IslandScenes().First(x => x.Name == "keycap-long");
        var model = IslandModelOf(name, build());
        var screen = IslandScreens().First(x => x.Name == "1440p150");
        var (host, pill, _, _) = BuildIsland(model, screen);
        var cap = IslandVisuals(pill).OfType<TextBlock>().FirstOrDefault(t => t.Text == LongChords.Island);
        string? reason = null;
        if (cap is not null && VisualTreeHelper.GetParent(cap) is Border keycap)
        {
            keycap.Width = keycap.ActualWidth / 2;
            IslandLayOut(host);
            reason = KeycapProblem(pill, LongChords.Island);
        }
        if (reason is null || !reason.Contains("layout clip", StringComparison.Ordinal))
        {
            bad++;
            Console.WriteLine("ISLAND-CHECK BAD keycap-control a keycap border squeezed to half its width was reported as '" + reason + "', not by the layout clip");
        }
        else Console.WriteLine("ISLAND-CHECK ok keycap-control");
    }

    // The trim path is the one Review Focus 3 is about: at least one language must really reach it at 720p100.
    if (longTrimmed == 0)
    {
        bad++;
        Console.WriteLine("ISLAND-CHECK BAD long-title-start all 720p100 no language trims the title, so the trim is never drawn");
    }
    else Console.WriteLine("ISLAND-CHECK ok long-title-start-trims " + longTrimmed + "-of-10 720p100");

    // The control for the window check: a box of exactly the extent squeezes the owner's cards in at least one language, and the detector
    // reads it (the same detector read the long-title-start trims above as trimmed and the whole titles as whole).
    if (controlTrimmed == 0)
    {
        bad++;
        Console.WriteLine("ISLAND-CHECK BAD window-control no language trims its start card in a box of exactly the extent on 1440p150");
    }
    else Console.WriteLine("ISLAND-CHECK ok window-control " + controlTrimmed + "-of-20 1440p150");

    // Review Focus 5: F2 off, and a result with no modifiers, leave no separator or badge slot (StripProblem checks each; 3 scenes x 10 x 3).
    if (emptySlots != 90)
    {
        bad++;
        Console.WriteLine("ISLAND-CHECK BAD strip-no-empty-slots " + emptySlots + " of 90 drawings passed");
    }
    else Console.WriteLine("ISLAND-CHECK ok strip-no-empty-slots " + emptySlots + "-of-90");
    // Review Focus 5: F2 off, and a result with no modifiers, leave no empty pod or line (CapsuleProblem checks each; 3 scenes x 10 x 3).
    if (capsuleEmpty != 90)
    {
        bad++;
        Console.WriteLine("ISLAND-CHECK BAD capsule-no-empty-pods " + capsuleEmpty + " of 90 drawings passed");
    }
    else Console.WriteLine("ISLAND-CHECK ok capsule-no-empty-pods " + capsuleEmpty + "-of-90");
    // Dosya's code cell gives way in the table (the title is on the header row; DossierProblem and IslandProblem check every drawing).
    // In the live sheet with a result-less table and in the ended one the long code reaches the ellipsis at 720p100; every one of the
    // ten languages must trim it in at least one of the two scenes, so the trim is drawn in each language.
    var dossierTrimLanguages = Locales.All.Where(l => dossierCodeCut.Values.Any(set => set.Contains(l))).ToList();
    var dossierMissing = Locales.All.Where(l => !dossierTrimLanguages.Contains(l)).Select(l => l[..2]).ToList();
    var dossierPerScene = string.Join(", ", new[] { "dossier-live-code-long-mods", "dossier-ended-result-code-long" }.Select(n => n + " " + dossierCodeCut.GetValueOrDefault(n)?.Count + "-of-10"));
    if (dossierMissing.Count > 0)
    {
        bad++;
        Console.WriteLine("ISLAND-CHECK BAD dossier-code-trims no trim in " + string.Join(",", dossierMissing) + " at 720p100 (" + dossierPerScene + ")");
    }
    else Console.WriteLine("ISLAND-CHECK ok dossier-code-trims " + dossierTrimLanguages.Count + "-of-10 720p100 (" + dossierPerScene + ")");
    // Şerit and Kapsül: the long codes really reach the ellipsis at 720p100 in every language (IslandGiveUpOrder checks the code, then the title).
    foreach (var longName in new[] { "strip-live-code-long", "strip-live-decoder-long", "strip-saved-long", "capsule-live-code-long", "capsule-live-decoder-long", "capsule-saved-long" })
    {
        var cutIn = longCodeCut.GetValueOrDefault(longName);
        // The Decoder code is short: it reaches the ellipsis only where the bar is crowded, so it is counted but not required. The Saved
        // card's longest raw code (60 characters) fills the card in most languages, and in the ones with the shortest heading and chip
        // it just fits, so six of ten are required.
        var wanted = longName.Contains("decoder", StringComparison.Ordinal) ? 0 : longName.Contains("saved", StringComparison.Ordinal) ? 6 : 10;
        if (cutIn < wanted) bad++;
        Console.WriteLine("ISLAND-CHECK " + (cutIn < wanted ? "BAD" : "ok") + " " + longName + "-code-trims " + cutIn + "-of-10 720p100 (at least " + wanted + " wanted)");
    }
    // F2 off, a result with no modifiers and an ended run with no result leave no empty rule or cell (DossierProblem checks each; 4 scenes x 10 x 3).
    if (dossierEmpty != 120)
    {
        bad++;
        Console.WriteLine("ISLAND-CHECK BAD dossier-no-empty-cells " + dossierEmpty + " of 120 drawings passed");
    }
    else Console.WriteLine("ISLAND-CHECK ok dossier-no-empty-cells " + dossierEmpty + "-of-120");
    // Arabic: Dosya's language text (title, map line, captions, stamps, labels, saved heading) flows right to left, its data left to right.
    if (dossierRtlWanted == 0 || dossierRtl != dossierRtlWanted)
    {
        bad++;
        Console.WriteLine("ISLAND-CHECK BAD dossier-rtl-flow ar " + dossierRtl + " of " + dossierRtlWanted + " drawings flow right to left with their data left to right");
    }
    else Console.WriteLine("ISLAND-CHECK ok dossier-rtl-flow ar " + dossierRtl + "-of-" + dossierRtlWanted);
    bad += IslandNoSymbolsSummary(symbolDrawings);

    var morph = IslandMorphProblems().Concat(IslandDesignProblems()).Concat(IslandMorphClipProblems());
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
    bad += IslandDpiChecks();
    bad += IslandAnchorChecks(outDir);
    bad += IslandSizeChecks(outDir);
    IslandSettingChecks(outDir, localesFolder);
    bad += SettingsUnderBarChecks(outDir, localesFolder);
    bad += IslandFeedChecks(localesFolder);
    bad += QuickChecks(localesFolder);
    bad += CaretChecks(localesFolder);
    SwitchGatesIsland(outDir, localesFolder);
    return bad;
}

// ISLAND-CHECK dpi <scene> <screen> (on every screen of IslandScreensFor): every element of the island BuildIsland lays out, the host
// included, sits at the screen's DPI (VisualTreeHelper.GetDpi), as it would in the app. dpi-control: the harness must see an element at a
// DPI other than the screen's (a tree whose root is at DPI 1 read against 1.5).
static int IslandDpiChecks()
{
    var bad = 0;
    UiLanguage.Use(Locales.Turkish);
    var scenes = IslandScenes().ToDictionary(s => s.Name, s => s.Input);
    foreach (var scene in new[] { "compact", "found-decoder", "long-title" })
        foreach (var screen in IslandScreensFor(scene))
        {
            var (host, pill, _, _) = BuildIsland(IslandModelOf(scene, scenes[scene]()), screen);
            var stray = DpiScope.Stray(host, screen.Scale);
            var problem = stray is null ? null : stray.GetType().Name + " is laid out at DPI " + VisualTreeHelper.GetDpi((Visual)stray).DpiScaleX + ", not the screen's " + screen.Scale;
            if (problem is null && Math.Abs(VisualTreeHelper.GetDpi(pill.Body).DpiScaleX - screen.Scale) > 1e-9) problem = "the pill's body is at DPI " + VisualTreeHelper.GetDpi(pill.Body).DpiScaleX;
            if (problem is not null) bad++;
            Console.WriteLine("ISLAND-CHECK " + (problem is null ? "ok" : "BAD") + " dpi " + scene + " " + screen.Name + (problem is null ? " every element at DPI " + screen.Scale : " " + problem));
        }
    bad += IslandDpiMoveChecks(scenes);
    // The control: a tree at DPI 1 is not at 1.5, and Stray says so.
    var probe = new Grid();
    VisualTreeHelper.SetRootDpi(probe, new DpiScale(1, 1));
    probe.Children.Add(new Border());
    probe.Measure(new Size(10, 10));
    probe.Arrange(new Rect(0, 0, 10, 10));
    var control = DpiScope.Stray(probe, 1.5);
    if (control is null) bad++;
    Console.WriteLine("ISLAND-CHECK " + (control is null ? "BAD dpi-control a tree at DPI 1 passed as 1.5" : "ok dpi-control the reading sees an element at another DPI (" + control.GetType().Name + ")"));
    return bad;
}

// ISLAND-CHECK dpi-move <scene> 1440p150-to-<1080p125|720p100>: the island drawn and laid out on 1440p150, then its tree moved to DPI 1.25
// and to 1 (VisualTreeHelper.SetRootDpi calls OnDpiChanged down the tree, as a window moving to another monitor does): every element sits at
// the new DPI, every element's desired width is whole device pixels of the new DPI (one kept from the old DPI lies on the old grid: 39.33 DIP,
// 59 px at 1.5, is not whole pixels at 100 %), the title holds no ellipsis (the body is far under the cap) and no other text is narrower
// than it needs. Compact (the title), candidates (the digits) and the Şerit bar (its gaps).
static int IslandDpiMoveChecks(Dictionary<string, Func<IslandInput>> scenes)
{
    var bad = 0;
    var from = IslandScreens().First(s => s.Name == "1440p150");
    foreach (var scene in new[] { "compact", "candidates", "strip-live-noinfo" })
        foreach (var (target, scale) in new[] { ("1080p125", 1.25), ("720p100", 1.0) })
        {
            var model = IslandModelOf(scene, scenes[scene]());
            var (host, pill, _, _) = BuildIsland(model, from, IslandDesignOf(scene));
            VisualTreeHelper.SetRootDpi(host, new DpiScale(scale, scale));
            IslandLayOut(host);
            string? problem = null;
            if (DpiScope.Stray(host, scale) is { } stray) problem = stray.GetType().Name + " is at DPI " + VisualTreeHelper.GetDpi((Visual)stray).DpiScaleX + ", not " + scale;
            foreach (var element in IslandVisuals(pill.Body).OfType<FrameworkElement>().Prepend(pill.Body))
            {
                if (problem is not null) break;
                var pixels = element.DesiredSize.Width * scale;
                if (element.UseLayoutRounding && Math.Abs(pixels - Math.Round(pixels)) > 1e-6)
                    problem = "the " + element.GetType().Name + (element is TextBlock t ? " '" + t.Text + "'" : "") + " wants " + element.DesiredSize.Width + " DIP, not whole pixels at DPI " + scale + " (kept from the old DPI)";
            }
            if (problem is null && pill.TitleBlock is { } title && IslandTrimmed(title)) problem = "the title '" + title.Text + "' is trimmed in a body of " + pill.Body.ActualWidth + " (cap " + pill.Cap + ")";
            foreach (var block in IslandVisuals(pill.Body).OfType<TextBlock>())
            {
                if (problem is not null || ReferenceEquals(block, pill.TitleBlock) || ReferenceEquals(block, pill.CodeLineBlock) || block.TextWrapping != TextWrapping.NoWrap) continue;
                if (IslandNeeds(block) > block.ActualWidth + 0.5) problem = "the text '" + block.Text + "' needs " + IslandNeeds(block) + " but has " + block.ActualWidth;
            }
            if (problem is not null) bad++;
            Console.WriteLine("ISLAND-CHECK " + (problem is null ? "ok" : "BAD") + " dpi-move " + scene + " " + from.Name + "-to-" + target + (problem is null ? "" : " " + problem));
        }
    return bad;
}

// ISLAND-CHECK anchor-<left|right|bottom> <scene> <screen>: the island placed at the left (0, 0), the right (1, 0) and the bottom
// (0.5, 1) of the area, in Turkish, on 1440p150 and 720p100. Every IslandProblem check holds with the body where the place puts it
// (inside the area inset by HudFit.Edge, its anchored edges on the anchor), and the scene's card arrives by a morph whose every frame
// keeps the anchored edges within 0.5 DIP of the anchor (IslandAnchorMorph): found-decoder from compact (Compact to Found), compact from
// found-decoder (the way back) and long-title (the title at the cap at 720p100) from found-decoder. Pictures on 1440p150:
// island-anchor-<side>-<scene>.png, and island-anchor-<side>-morph.png, the Compact to Found morph at 150 ms.
static int IslandAnchorChecks(string outDir)
{
    var bad = 0;
    UiLanguage.Use(Locales.Turkish);
    var scenes = IslandScenes().ToDictionary(s => s.Name, s => s.Input);
    IslandModel Model(string name) => IslandModelOf(name, scenes[name]());
    var sides = new (string Name, HudPlace Place)[] { ("left", new HudPlace(0, 0)), ("right", new HudPlace(1, 0)), ("bottom", new HudPlace(0.5, 1)) };
    var morphFrom = new Dictionary<string, string> { ["compact"] = "found-decoder", ["found-decoder"] = "compact", ["long-title"] = "found-decoder" };
    int Anchor(string side, HudPlace place, (string Name, int Width, int Height, double Scale) screen, string scene, string tag, bool pictures)
    {
        var model = Model(scene);
        var (host, pill, widthDip, cap) = BuildIsland(model, screen, IslandDesign.Classic, place);
        var problem = IslandProblem(model, host, pill, widthDip, cap, out _, place);
        if (pictures && screen.Name == "1440p150")
        {
            var file = "island-anchor-" + side + "-" + scene + ".png";
            File.WriteAllBytes(Path.Combine(outDir, file), IslandBytes(host, screen.Scale));
            Console.WriteLine(file);
        }
        var frames = 0;
        var picture = pictures && screen.Name == "1440p150" && scene == "found-decoder" ? Path.Combine(outDir, "island-anchor-" + side + "-morph.png") : null;
        if (problem is null && Motion.Animates) problem = IslandAnchorMorph(Model(morphFrom[scene]), model, screen, place, picture, out frames);
        Console.WriteLine("ISLAND-CHECK " + (problem is null ? "ok" : "BAD") + " anchor-" + side + tag + " " + scene + " " + screen.Name
            + (problem is not null ? " " + problem : Motion.Animates ? " morph-frames " + frames : " (morph skipped: animations off)"));
        return problem is null ? 0 : 1;
    }
    foreach (var (side, place) in sides)
        foreach (var screen in IslandScreens().Where(s => s.Name is "1440p150" or "720p100"))
            foreach (var scene in new[] { "compact", "found-decoder", "long-title" })
                bad += Anchor(side, place, screen, scene, "", true);
    // Arabic: the right to left text flow only turns the text; a right anchor stays a right anchor and the morph keeps its edge.
    UiLanguage.Use("ar-SA");
    bad += Anchor("right", new HudPlace(1, 0), IslandScreens().First(s => s.Name == "1440p150"), "long-title", "-ar", false);
    UiLanguage.Use(Locales.Turkish);
    // The control: a right-anchored pill whose body is centred in its window (not aligned by the place) must fail the morph check, so a
    // pill that grew from its centre would not pass unseen.
    var control = IslandAnchorMorph(Model("compact"), Model("found-decoder"), IslandScreens()[0], new HudPlace(1, 0), null, out _,
        pill => pill.Body.HorizontalAlignment = HorizontalAlignment.Center);
    if (control is null) bad++;
    Console.WriteLine("ISLAND-CHECK " + (control is null ? "BAD anchor-control a centred body at a right anchor passed the morph check" : "ok anchor-control the check sees a centred body move (" + control + ")"));
    return bad;
}

// ISLAND-CHECK size-<50|150> <scene> <screen>: the island at the smallest and the largest size (Ayarlar > Düzen) in Turkish, on 1440p150,
// 720p100 and 4k150: IslandProblem holds (the drawn body within the screen's width limit, centred at the inset), the pill's Scale is the
// size and the drawn box is the body's own width times the size. size-<50|150>-anchor-<side> <scene> <screen>: the anchor places as
// IslandAnchorChecks, drawn at the size, with the morph (every frame's anchored edges within 0.5 DIP). size-control: a 150 % pill whose cap
// was not divided by the size (IslandFit.MaxWidth) must be reported by IslandProblem. size-switch-mid-morph: a size change while a morph
// runs ends it and draws the card at the new size, where a fresh pill at that size draws it. <strip|capsule|dossier>-code-room-<50|75>: on
// 1440p150 the long raw code in a cap that leaves the card's own layout half a DIP more than it needs is drawn whole, where nothing rounds
// (the pill rounds its layout only at 100 %, so the pixel a cell the Şerit bar keeps and the two DIP of the Kapsül pods and the Dosya table
// are not taken at another size); <strip|capsule|dossier>-code-room-control: at 100 % that half DIP is inside the allowance, and the code
// must be seen to trim. Pictures on 1440p150:
// island-size-<50|150>-compact.png and island-size-150-found-decoder.png.
static int IslandSizeChecks(string outDir)
{
    var bad = 0;
    UiLanguage.Use(Locales.Turkish);
    var scenes = IslandScenes().ToDictionary(s => s.Name, s => s.Input);
    IslandModel Model(string name) => IslandModelOf(name, scenes[name]());
    Rect Box(Grid host, IslandPill pill) => pill.Body.TransformToAncestor(host).TransformBounds(new Rect(0, 0, pill.Body.ActualWidth, pill.Body.ActualHeight));
    var sizes = new[] { 0.5, 1.5 };
    var names = new[] { "compact", "found-decoder", "long-title", "candidates-murder", "start-chj2-tr-live", "lobby", "saved-freetext-long", "strip-live", "capsule-live", "dossier-live", "dossier-start-long-title" };
    foreach (var size in sizes)
        foreach (var screen in IslandScreens())
            foreach (var scene in names)
            {
                var model = Model(scene);
                var (host, pill, widthDip, cap) = BuildIsland(model, screen, IslandDesignOf(scene), null, size);
                var problem = IslandProblem(model, host, pill, widthDip, cap, out _);
                if (problem is null && pill.Scale != size) problem = "the pill's Scale is " + pill.Scale + ", not " + size;
                if (problem is null && Math.Abs(Box(host, pill).Width - pill.Body.ActualWidth * size) > 0.5)
                    problem = "the drawn box is " + Box(host, pill).Width + " wide, not " + pill.Body.ActualWidth + " x " + size;
                if (screen.Name == "1440p150" && (scene == "compact" || (scene == "found-decoder" && size == 1.5)))
                {
                    var file = "island-size-" + (int)Math.Round(size * 100) + "-" + scene + ".png";
                    File.WriteAllBytes(Path.Combine(outDir, file), IslandBytes(host, screen.Scale));
                    Console.WriteLine(file);
                }
                Console.WriteLine("ISLAND-CHECK " + (problem is null ? "ok" : "BAD") + " size-" + (int)Math.Round(size * 100) + " " + scene + " " + screen.Name + (problem is null ? "" : " " + problem));
                if (problem is not null) bad++;
            }
    var sides = new (string Name, HudPlace Place)[] { ("left", new HudPlace(0, 0)), ("right", new HudPlace(1, 0)), ("bottom", new HudPlace(0.5, 1)) };
    var morphFrom = new Dictionary<string, string> { ["compact"] = "found-decoder", ["found-decoder"] = "compact", ["long-title"] = "found-decoder" };
    foreach (var size in sizes)
        foreach (var (side, place) in sides)
            foreach (var screen in IslandScreens().Where(s => s.Name is "1440p150" or "720p100"))
                foreach (var scene in new[] { "compact", "found-decoder", "long-title" })
                {
                    var model = Model(scene);
                    var (host, pill, widthDip, cap) = BuildIsland(model, screen, IslandDesign.Classic, place, size);
                    var problem = IslandProblem(model, host, pill, widthDip, cap, out _, place);
                    var frames = 0;
                    if (problem is null && Motion.Animates) problem = IslandAnchorMorph(Model(morphFrom[scene]), model, screen, place, null, out frames, null, size);
                    Console.WriteLine("ISLAND-CHECK " + (problem is null ? "ok" : "BAD") + " size-" + (int)Math.Round(size * 100) + "-anchor-" + side + " " + scene + " " + screen.Name
                        + (problem is not null ? " " + problem : Motion.Animates ? " morph-frames " + frames : " (morph skipped: animations off)"));
                    if (problem is not null) bad++;
                }
    // The control: the cap not divided by the size lets the 150 % body draw wider than the screen allows; IslandProblem must say so.
    {
        var screen = IslandScreens().First(s => s.Name == "720p100");
        var model = Model("long-title");
        var (host, pill, widthDip, _) = BuildIsland(model, screen, IslandDesign.Classic, null, 1.5);
        var undivided = IslandFit.MaxWidth(widthDip);
        pill.Cap = undivided;
        IslandLayOut(host);
        var reported = IslandProblem(model, host, pill, widthDip, undivided, out _);
        if (reported is null) bad++;
        Console.WriteLine("ISLAND-CHECK " + (reported is not null ? "ok" : "BAD") + " size-control "
            + (reported is not null ? "the check sees an undivided cap at 150 % (" + reported + ")" : "an undivided cap at 150 % passed IslandProblem"));
    }
    // A code with half a DIP to spare: whole where the pill does not round, trimmed at 100 % where the rounding slack is kept.
    foreach (var (scene, design, prefix) in new[] { ("strip-live-code-long", IslandDesign.Strip, "strip"), ("capsule-live-code-long", IslandDesign.Capsule, "capsule"), ("dossier-live-code-long", IslandDesign.Dossier, "dossier") })
        foreach (var size in new[] { 0.5, 0.75, 1.0 })
        {
            var screen = IslandScreens().First(s => s.Name == "1440p150");
            var model = Model(scene);
            var (host, pill, _, _) = BuildIsland(model, screen, design, null, size);
            TextBlock? Code() => IslandVisuals(pill.Body).OfType<TextBlock>().FirstOrDefault(t => model.CodeText is { } text && t.Text == text);
            pill.Cap = double.PositiveInfinity;
            IslandLayOut(host);
            var needs = pill.Body.ActualWidth;
            // The cap that leaves the layout half a DIP over its need: a Şerit bar and a Kapsül row are laid out in the cap itself; a Dosya sheet in the cap
            // less its frame's side room and the 3 DIP it keeps for its half-degree turn (DossierSkin.TurnSlack, a bound for the tallest
            // sheet: the turn itself takes h sin 0.5°, about 1.1 DIP here), so its cap is the unturned frame's width plus the 3 and the half.
            var frame = design == IslandDesign.Dossier ? IslandVisuals(pill.Body).OfType<Decorator>().FirstOrDefault(d => d.GetType().Name == "TurnedFrame")?.Child as FrameworkElement : null;
            var roomCap = design == IslandDesign.Dossier ? (frame?.DesiredSize.Width ?? double.NaN) + 3 + 0.5 : needs + 0.5;
            string? problem = null;
            if (Code() is not { } free) problem = "the card draws no code line";
            else if (IslandTrimmed(free)) problem = "the code trims with no cap (the card needs " + needs + " DIP, the limit is " + pill.Limit + ")";
            else if (double.IsNaN(roomCap)) problem = "the Dosya sheet has no turned frame";
            else
            {
                pill.Cap = roomCap;
                IslandLayOut(host);
                var trims = Code() is { } line && IslandTrimmed(line);
                if (size != 1 && trims) problem = "the code trims in a cap of " + pill.Cap + " DIP, half a DIP over its need (the card " + needs + " DIP), at " + size + " where nothing rounds";
                if (size == 1 && !trims) problem = "at 100 % a cap of " + pill.Cap + " DIP, half a DIP over its need (the card " + needs + " DIP), kept the code whole: the rounding slack is not taken, or the detector is blind";
            }
            if (problem is not null) bad++;
            Console.WriteLine("ISLAND-CHECK " + (problem is null ? "ok" : "BAD") + " " + prefix + "-code-room-" + (size == 1 ? "control" : ((int)Math.Round(size * 100)).ToString())
                + (problem is null ? " (the card " + needs + " DIP, cap " + roomCap + ")" : " " + problem));
        }
    // A size change while a morph runs: the morph ends, the card is drawn at the new size, top-centre at the inset.
    {
        var screen = IslandScreens().First(s => s.Name == "1440p150");
        string? problem = null;
        var skipped = !Motion.Animates;
        if (!skipped)
        {
            var (host, pill, widthDip, _) = BuildIsland(Model("compact"), screen);
            var (refHost, reference, _, _) = BuildIsland(Model("found-decoder"), screen, IslandDesign.Classic, null, 1.5);
            pill.Show(Model("found-decoder"), animate: true);
            if (double.IsNaN(pill.Body.Width)) problem = "no morph started";
            else
            {
                pill.SetSize(1.5, IslandFit.Cap(widthDip, 1.5));
                IslandLayOut(host);
                var box = Box(host, pill);
                var want = Box(refHost, reference);
                if (!double.IsNaN(pill.Body.Width)) problem = "the morph did not end (Body.Width " + pill.Body.Width + ")";
                else if (Math.Abs(box.Width - want.Width) > 0.5 || Math.Abs(box.Height - want.Height) > 0.5) problem = "the box is " + box.Size + ", a fresh pill at 150 % draws " + want.Size;
                else if (Math.Abs(box.Top - HudFit.Edge) > 0.5 || Math.Abs((box.Left + box.Right) / 2 - widthDip / 2) > 0.5) problem = "the box " + box + " is not top-centre at the inset";
            }
        }
        if (problem is not null) bad++;
        Console.WriteLine("ISLAND-CHECK " + (problem is null ? "ok" : "BAD") + " size-switch-mid-morph" + (skipped ? " (skipped: animations off)" : problem is not null ? " " + problem : ""));
    }
    return bad;
}

// Where a place puts the body, read without HudFit: inside the area inset by HudFit.Edge, a start anchor's left or top edge at the
// place's fraction of the area (at least the inset), an end anchor's right or bottom edge there (at most the inset), a centre anchor's
// middle there. The host is the area (a place off the top draws the whole screen; one at the top keeps the short backdrop, which only
// makes the inside check stricter).
static string? IslandPlaceProblem(Rect box, HudPlace place, double widthDip, double heightDip)
{
    const double Edge = HudFit.Edge;
    if (box.Left < Edge - 0.5 || box.Top < Edge - 0.5 || box.Right > widthDip - Edge + 0.5 || box.Bottom > heightDip - Edge + 0.5)
        return "the body " + box + " is not " + Edge + " DIP inside the " + widthDip + " x " + heightDip + " area";
    static double Want(HudAnchor anchor, double fraction, double size) => anchor switch
    {
        HudAnchor.Start => Math.Max(fraction * size, Edge),
        HudAnchor.End => Math.Min(fraction * size, size - Edge),
        _ => fraction * size,
    };
    var x = place.Horizontal switch { HudAnchor.Start => box.Left, HudAnchor.End => box.Right, _ => (box.Left + box.Right) / 2 };
    var y = place.Vertical switch { HudAnchor.Start => box.Top, HudAnchor.End => box.Bottom, _ => (box.Top + box.Bottom) / 2 };
    var wantX = Want(place.Horizontal, place.X, widthDip);
    var wantY = Want(place.Vertical, place.Y, heightDip);
    if (Math.Abs(x - wantX) > 0.5) return "the body " + box + " hangs at x " + x + ", not " + wantX + " (" + place.Horizontal + " anchor)";
    if (Math.Abs(y - wantY) > 0.5) return "the body " + box + " hangs at y " + y + ", not " + wantY + " (" + place.Vertical + " anchor)";
    return null;
}

// A kind-change morph from <from> to <to> at <place>: on every frame the anchored edges (a start anchor's left or top, an end anchor's
// right or bottom; a centre is not an edge) stay within 0.5 DIP of where the place puts them (IslandPlaceProblem's reading, the card's
// own place before the morph). Half a DIP is the rounding the window allows: the body's animated size is fractional and layout rounding
// moves only its offset to a whole pixel, so an end-anchored edge lands within half a device pixel of the anchor. The offscreen
// animation clock does not tick on a schedule (IslandMorphClip; driven by IslandPump it jumps to the end or never ends), so the frames
// are set by hand: the morph starts (the window at the larger extent), its animations stop, and the body takes the size the 300 ms
// ease-out curve gives at 0, 30 ... 270 ms; then a Cap change ends the morph the way the animation's end does (EndMorph, then the new
// extent). The control: the body took at least three sizes and its size changed. <picture> gets the frame at 150 ms; <spoil> (the
// anchor-control line only) changes the pill once the morph has started.
static string? IslandAnchorMorph(IslandModel from, IslandModel to, (string Name, int Width, int Height, double Scale) screen, HudPlace place, string? picture, out int frames, Action<IslandPill>? spoil = null, double size = 1)
{
    frames = 0;
    var (host, pill, widthDip, _) = BuildIsland(from, screen, IslandDesign.Classic, place, size);
    var (_, reference, _, _) = BuildIsland(to, screen, IslandDesign.Classic, place, size);
    // Drawn sizes (the boxes read through the host); the body's own Width and Height are these over the size.
    var end = new Size(reference.Body.ActualWidth * size, reference.Body.ActualHeight * size);
    Rect Box() => pill.Body.TransformToAncestor(host).TransformBounds(new Rect(0, 0, pill.Body.ActualWidth, pill.Body.ActualHeight));
    var first = Box();
    var begin = first.Size;
    // Where the anchored edges belong: a start anchor's at the inset, an end anchor's at the far inset (the places used here are 0 and 1).
    double? WantX = place.Horizontal switch { HudAnchor.Start => Math.Max(place.X * widthDip, HudFit.Edge), HudAnchor.End => Math.Min(place.X * widthDip, widthDip - HudFit.Edge), _ => null };
    double? WantY = place.Vertical switch { HudAnchor.Start => Math.Max(place.Y * host.Height, HudFit.Edge), HudAnchor.End => Math.Min(place.Y * host.Height, host.Height - HudFit.Edge), _ => null };
    if (WantX is null && WantY is null) return "the place " + place + " has no anchored edge";
    var sizes = new HashSet<(double, double)>();
    var read = 0;
    string? Read(string when)
    {
        IslandLayOut(host);
        var b = Box();
        read++;
        sizes.Add((Math.Round(b.Width, 2), Math.Round(b.Height, 2)));
        var x = place.Horizontal == HudAnchor.Start ? b.Left : b.Right;
        var y = place.Vertical == HudAnchor.Start ? b.Top : b.Bottom;
        if (WantX is { } wx && Math.Abs(x - wx) > 0.5 + 1e-6) return when + ": the anchored x edge is at " + x + ", not " + wx + " (body " + b + ")";
        if (WantY is { } wy && Math.Abs(y - wy) > 0.5 + 1e-6) return when + ": the anchored y edge is at " + y + ", not " + wy + " (body " + b + ")";
        return null;
    }
    if (Read("before the morph") is { } before) return before;
    pill.Show(to, animate: true);
    if (double.IsNaN(pill.Body.Width)) return "no morph started";
    spoil?.Invoke(pill);
    pill.Body.BeginAnimation(FrameworkElement.WidthProperty, null);
    pill.Body.BeginAnimation(FrameworkElement.HeightProperty, null);
    for (var ms = 0; ms < 300; ms += 30)
    {
        var eased = 1 - Math.Pow(1 - ms / 300.0, 3);
        pill.Body.Width = (begin.Width + (end.Width - begin.Width) * eased) / size;
        pill.Body.Height = (begin.Height + (end.Height - begin.Height) * eased) / size;
        if (Read(ms + " ms") is { } moved) return moved;
        if (ms == 150 && picture is not null)
        {
            File.WriteAllBytes(picture, IslandBytes(host, screen.Scale));
            Console.WriteLine(Path.GetFileName(picture));
        }
    }
    // What the animation's end does: the morph ends (the body sized to its content again) and the window takes the new extent.
    pill.Cap = pill.Cap;
    if (!double.IsNaN(pill.Body.Width)) return "the morph did not end";
    if (Read("after the morph") is { } after) return after;
    var last = Box();
    if (Math.Abs(last.Width - end.Width) > 0.5 || Math.Abs(last.Height - end.Height) > 0.5) return "the morph ended at " + last.Size + ", not " + end;
    frames = read;
    if (sizes.Count < 3) return "the body took only " + sizes.Count + " sizes over " + read + " frames";
    if (Math.Abs(end.Width - begin.Width) + Math.Abs(end.Height - begin.Height) < 2) return "the morph did not change the body's size";
    return null;
}

// no-symbols, one line per design: every scene in every language on every screen drew no modifier mark, and enough of them carry
// modifiers for that to mean something. The control: the detector finds a real symbol cell and a real "+N" cell (the panel's), so a
// mark an island did draw would not pass unseen.
static int IslandNoSymbolsSummary(Dictionary<IslandDesign, (int All, int WithModifiers, int Marked)> drawings)
{
    var bad = 0;
    var control = new StackPanel { Orientation = Orientation.Horizontal };
    var id = IslandManyModifiers()[0];
    var label = ModifierNames.Text(id);
    control.Children.Add(SymbolCell.Create(new IslandModifier(id, label), 24, 18, false, CellShape.Circle));
    control.Children.Add(SymbolCell.Plus(3, 24, false, CellShape.Circle));
    control.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    control.Arrange(new Rect(control.DesiredSize));
    // A game-art cell, built the way the panel builds it (ModifierPanel.Show; the plate holds the image in a named cell).
    var artId = "BadTrip1";
    var artLabel = ModifierNames.Text(artId);
    var artPanel = new ModifierPanel();
    artPanel.Show(new[] { new IslandModifier(artId, artLabel) }, HudAnchor.Start, HudAnchor.Start);
    artPanel.Body.Arrange(new Rect(artPanel.Body.DesiredSize));
    var labels = new HashSet<string>(StringComparer.Ordinal) { label, artLabel };
    var found = IslandSymbolMarkPaths(control, labels);
    foreach (var (path, count) in IslandSymbolMarkPaths(artPanel.Body, labels)) found[path] = found.GetValueOrDefault(path) + count;
    // Every path must see its own mark: a symbol cell's name and glyph, the "+N" cell's name and text, a game-art cell's image.
    var wantPaths = new[] { "name", "glyph", "plus-name", "plus-text", "image" };
    var missingPaths = wantPaths.Where(w => found.GetValueOrDefault(w) < 1).ToList();
    var seen = found.Values.Sum();
    if (missingPaths.Count > 0)
    {
        bad++;
        Console.WriteLine("ISLAND-CHECK BAD no-symbols-control the detector misses the path " + string.Join(", ", missingPaths) + " (" + string.Join(", ", found.Select(f => f.Key + " " + f.Value)) + ")");
    }
    else Console.WriteLine("ISLAND-CHECK ok no-symbols-control " + seen + " marks in a symbol cell, a +N cell and a game-art cell (" + string.Join(", ", found.OrderBy(f => f.Key).Select(f => f.Key + " " + f.Value)) + ")");
    foreach (var design in new[] { IslandDesign.Classic, IslandDesign.Strip, IslandDesign.Capsule, IslandDesign.Dossier })
    {
        var (all, withModifiers, marked) = drawings.GetValueOrDefault(design);
        var name = design switch { IslandDesign.Strip => "strip", IslandDesign.Capsule => "capsule", IslandDesign.Dossier => "dossier", _ => "classic" };
        var ok = all > 0 && withModifiers > 0 && marked == 0;
        if (!ok) bad++;
        Console.WriteLine("ISLAND-CHECK " + (ok ? "ok" : "BAD") + " no-symbols " + name + " " + (all - marked) + "-of-" + all + " (" + withModifiers + " with modifiers)");
    }
    return bad;
}

// How two PNGs of the same size differ: the pixels that differ and the largest channel step (for a failure message).
static (int Count, int Max, string Text) IslandPixelDiff(byte[] a, byte[] b)
{
    static (int W, int H, byte[] Px) Decode(byte[] png)
    {
        var frame = new PngBitmapDecoder(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        var px = new byte[frame.PixelWidth * frame.PixelHeight * 4];
        new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0).CopyPixels(px, frame.PixelWidth * 4, 0);
        return (frame.PixelWidth, frame.PixelHeight, px);
    }
    var (w, h, pa) = Decode(a);
    var (w2, h2, pb) = Decode(b);
    if (w != w2 || h != h2) return (int.MaxValue, 255, "sizes " + w + "x" + h + " and " + w2 + "x" + h2);
    int differing = 0, max = 0, minX = w, maxX = 0, minY = h, maxY = 0;
    for (var i = 0; i < pa.Length; i += 4)
    {
        var d = 0;
        for (var c = 0; c < 4; c++) d = Math.Max(d, Math.Abs(pa[i + c] - pb[i + c]));
        if (d == 0) continue;
        differing++;
        max = Math.Max(max, d);
        var x = i / 4 % w; var y = i / 4 / w;
        minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
    }
    return (differing, max, differing + " pixels differ (largest step " + max + ") within x " + minX + ".." + maxX + ", y " + minY + ".." + maxY);
}

// The pixel of a PNG (Pbgra32) at a DIP position of the host.
static (byte B, byte G, byte R) IslandPixel(byte[] png, double x, double y, double scale)
{
    var frame = new PngBitmapDecoder(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
    var px = new byte[4];
    new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0).CopyPixels(new Int32Rect((int)Math.Round(x * scale), (int)Math.Round(y * scale), 1, 1), px, 4, 0);
    return (px[0], px[1], px[2]);
}

// The kind-change morph, sampled at fixed moments (the offscreen animation clock does not tick on a schedule, so the pill is put in the
// state the animation has at 30, 60, 100, 150, 200 and 250 ms: the body's size on the ease-out curve between its start and end size, the
// old content's opacity fading out over 110 ms, the new one's fading in over 200 ms from 100 ms). At each moment the pill's shapes keep
// their rounded ends: a Şerit bar (and Klasik's rich pill inside Şerit) that shows at all must show its dark body at the middle of both
// ends while the pixel just outside each rounded corner stays the backdrop (a moving square clip would blank the ends); Klasik's body
// must stay a black rounded pill the same way.
static string? IslandMorphClip(string from, string to, IslandDesign design)
{
    var screen = IslandScreens()[0];
    var scenes = IslandScenes().ToDictionary(s => s.Name, s => s.Input);
    IslandModel Model(string name) => IslandModelOf(name, scenes[name]());
    var (host, pill, _, _) = BuildIsland(Model(from), screen, design);
    var backdrop = (B: (byte)0x24, G: (byte)0x1F, R: (byte)0x1C);
    bool Near((byte B, byte G, byte R) c, (byte B, byte G, byte R) t, int tol) => Math.Abs(c.B - t.B) <= tol && Math.Abs(c.G - t.G) <= tol && Math.Abs(c.R - t.R) <= tol;
    var start = new Size(pill.Body.ActualWidth, pill.Body.ActualHeight);
    pill.Show(Model(to), animate: true);
    if (double.IsNaN(pill.Body.Width)) return "no morph started";
    var (_, reference, _, _) = BuildIsland(Model(to), screen, design);
    var end = new Size(reference.Body.ActualWidth, reference.Body.ActualHeight);
    var content = ((Grid)((Border)pill.Body).Child).Children.OfType<FrameworkElement>().Where(c => c is not Border { Child: null }).ToList();
    if (content.Count != 2) return "a morph shows " + content.Count + " contents, not two";
    var (next, old) = (content[0], content[1]);
    // Stop the animations where they stand and hold the states by hand.
    pill.Body.BeginAnimation(FrameworkElement.WidthProperty, null);
    pill.Body.BeginAnimation(FrameworkElement.HeightProperty, null);
    next.BeginAnimation(UIElement.OpacityProperty, null);
    old.BeginAnimation(UIElement.OpacityProperty, null);
    var seen = 0;
    foreach (var ms in new[] { 30, 60, 100, 150, 200, 250 })
    {
        var t = ms / 300.0;
        var eased = 1 - Math.Pow(1 - t, 3);
        // A skin that draws its own shapes keeps the body at the larger of the two sizes (IslandPill.Slot); Klasik's body grows.
        pill.Body.Width = design == IslandDesign.Classic ? start.Width + (end.Width - start.Width) * eased : Math.Max(start.Width, end.Width);
        pill.Body.Height = design == IslandDesign.Classic ? start.Height + (end.Height - start.Height) * eased : Math.Max(start.Height, end.Height);
        old.Opacity = Math.Clamp(1 - ms / 110.0, 0, 1);
        next.Opacity = Math.Clamp((ms - 100) / 200.0, 0, 1);
        IslandLayOut(host);
        var png = IslandBytes(host, screen.Scale);
        Rect At(FrameworkElement e) => e.TransformToAncestor(host).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        double Opacity(DependencyObject e)
        {
            var o = 1.0;
            for (var n = e; n is not null && !ReferenceEquals(n, host); n = VisualTreeHelper.GetParent(n)) if (n is UIElement u) o *= u.Opacity;
            return o;
        }
        var shapes = new List<(string Name, Rect Box, double Opacity)>();
        if (design == IslandDesign.Classic) shapes.Add(("body", At(pill.Body), 1));
        foreach (var e in IslandVisuals(pill.Body).OfType<FrameworkElement>())
            if (e is Grid && AutomationProperties.GetAutomationId(e) == "dossier-sheet") shapes.Add(("sheet", At(e), Opacity(e)));
            else if (e is Grid { Height: 34 or 36 } || e is Border { Background: SolidColorBrush { Color: var bg }, CornerRadius.TopLeft: >= 17 } && bg == Color.FromRgb(5, 5, 6))
                shapes.Add((e is Grid { Height: 36 } ? "pod" : e is Grid ? "bar" : "rich pill", At(e), Opacity(e)));
        foreach (var (name, box, opacity) in shapes)
        {
            if (opacity < 0.12 || box.Width < 40 || box.Left < 2 || box.Top < 2 || box.Right > host.Width - 2 || box.Bottom > host.Height - 2) continue;
            seen++;
            var cy = (box.Top + box.Bottom) / 2;
            if (name != "sheet" && !Near(IslandPixel(png, box.Left + 1, box.Top + 1, screen.Scale), backdrop, 4)) return ms + " ms: the pixel outside the " + name + "'s rounded corner is not the backdrop";
            if (Near(IslandPixel(png, box.Left + 4, cy, screen.Scale), backdrop, 2)) return ms + " ms: the " + name + " " + box + " has no body at its left end (a hard cut edge)";
            if (Near(IslandPixel(png, box.Right - 4, cy, screen.Scale), backdrop, 2)) return ms + " ms: the " + name + " " + box + " has no body at its right end (a hard cut edge)";
        }
    }
    return seen < 5 ? "only " + seen + " shapes were sampled" : null;
}

static (string Name, string? Problem, bool Skipped)[] IslandMorphClipProblems()
{
    UiLanguage.Use(Locales.Turkish);
    var pairs = new[]
    {
        ("strip-morph-compact-to-saved", "strip-live", "strip-saved", IslandDesign.Strip),
        ("strip-morph-saved-to-compact", "strip-saved", "strip-live", IslandDesign.Strip),
        ("strip-morph-compact-to-entry", "strip-live", "entry-murder", IslandDesign.Strip),
        ("strip-morph-entry-to-compact", "entry-murder", "strip-live", IslandDesign.Strip),
        ("capsule-morph-compact-to-saved", "capsule-live", "capsule-saved", IslandDesign.Capsule),
        ("capsule-morph-saved-to-compact", "capsule-saved", "capsule-live", IslandDesign.Capsule),
        ("capsule-morph-compact-to-entry", "capsule-live", "entry-murder", IslandDesign.Capsule),
        ("capsule-morph-entry-to-compact", "entry-murder", "capsule-live", IslandDesign.Capsule),
        ("capsule-morph-start-to-compact", "capsule-start", "capsule-live", IslandDesign.Capsule),
        ("dossier-morph-compact-to-saved", "dossier-live", "dossier-saved", IslandDesign.Dossier),
        ("dossier-morph-saved-to-compact", "dossier-saved", "dossier-live", IslandDesign.Dossier),
        ("dossier-morph-compact-to-entry", "dossier-live", "entry-murder", IslandDesign.Dossier),
        ("dossier-morph-entry-to-compact", "entry-murder", "dossier-live", IslandDesign.Dossier),
        ("dossier-morph-start-to-compact", "dossier-start", "dossier-live", IslandDesign.Dossier),
        ("classic-morph-compact-to-found", "compact", "found", IslandDesign.Classic),
        ("classic-morph-found-to-compact", "found", "compact", IslandDesign.Classic),
    };
    return pairs.Select(p => (p.Item1, Motion.Animates ? IslandMorphClip(p.Item2, p.Item3, p.Item4) : null, !Motion.Animates)).ToArray();
}

// The design switch: during a morph (one final ExtentChanged at the final size, no stuck morph state), and during a rich kind (the
// Entry card keeps Klasik's drawing, byte for byte, in Şerit; the next kind is the bar).
static (string Name, string? Problem, bool Skipped)[] IslandDesignProblems()
{
    UiLanguage.Use(Locales.Turkish);
    var screen = IslandScreens()[0];
    var scenes = IslandScenes().ToDictionary(s => s.Name, s => s.Input);
    IslandModel Model(string name) => IslandModelOf(name, scenes[name]());

    string? Mid(IslandDesign design, string prefix)
    {
        var compact = Model("compact");
        var lobby = Model(prefix + "-lobby");
        var (host, pill, _, _) = BuildIsland(compact, screen);
        var extents = new List<Size>();
        pill.ExtentChanged += extents.Add;
        pill.Show(lobby, animate: true);
        if (double.IsNaN(pill.Body.Width)) return "no morph started on a kind change";
        extents.Clear();
        pill.Design = design;
        IslandLayOut(host);
        if (!double.IsNaN(pill.Body.Width) || !double.IsNaN(pill.Body.Height)) return "the body is still sized by the morph after the design switch";
        if (!Equals(pill.Model, lobby)) return "the model changed with the design";
        var (_, reference, _, _) = BuildIsland(lobby, screen, design);
        var want = reference.Body;
        if (extents.Count != 1) return extents.Count + " ExtentChanged after the switch, not exactly one";
        if (Math.Abs(extents[0].Width - want.ActualWidth) > 0.5 || Math.Abs(extents[0].Height - want.ActualHeight) > 0.5)
            return "the extent " + extents[0] + " is not the final size " + want.ActualWidth + " x " + want.ActualHeight;
        if (Math.Abs(pill.Body.ActualWidth - want.ActualWidth) > 0.5 || Math.Abs(pill.Body.ActualHeight - want.ActualHeight) > 0.5) return "the body did not take the final size";
        IslandPump(host, 450);
        if (extents.Count != 1) return "the old morph raised " + (extents.Count - 1) + " more ExtentChanged after the switch";
        // No stuck state, read without the clock: a same-kind update is drawn in place (a stuck morph would keep the body pinned and
        // retarget it), and the next kind change starts a morph of its own.
        var updated = lobby with { Heading = lobby.Heading + " !" };
        pill.Show(updated, animate: true);
        IslandLayOut(host);
        if (!double.IsNaN(pill.Body.Width)) return "a same-kind update after the switch pinned the body (a stuck morph state)";
        var (_, again, _, _) = BuildIsland(updated, screen, design);
        if (Math.Abs(pill.Body.ActualWidth - again.Body.ActualWidth) > 0.5) return "the same-kind update after the switch did not take its size";
        pill.Show(Model(prefix + "-start"), animate: true);
        return double.IsNaN(pill.Body.Width) ? "the next kind change did not start a morph" : null;
    }

    string? Entry(IslandDesign design, string prefix, int shapeHeight)
    {
        var entry = Model("entry-murder");
        var (classicHost, _, _, _) = BuildIsland(entry, screen);
        var reference = IslandBytes(classicHost, screen.Scale);
        var (host, pill, _, _) = BuildIsland(entry, screen);
        pill.Design = design;
        IslandLayOut(host);
        if (pill.TitleBlock is null || !Equals(pill.Model, entry)) return "the Entry card lost its drawing on the switch";
        // The same drawing: only the pill's edge anti-aliasing may differ (a few levels), the body and the content may not.
        var gotBytes = IslandBytes(host, screen.Scale);
        if (IslandPixelDiff(reference, gotBytes) is var seen && seen.Max > 8) return "the Entry card in " + prefix + " is not Klasik's drawing: " + seen.Text;
        // The next kind is the bar; switching back during a rich kind is Klasik again.
        var compact = Model(prefix + "-live");
        pill.Show(compact, animate: false);
        IslandLayOut(host);
        if (IslandVisuals(pill.Body).OfType<Grid>().All(g => shapeHeight > 0 ? g.Height != shapeHeight : AutomationProperties.GetAutomationId(g) != "dossier-sheet")) return "the next kind after the switch is not the bar";
        pill.Show(entry, animate: false);
        pill.Design = IslandDesign.Classic;
        IslandLayOut(host);
        return IslandBytes(host, screen.Scale).SequenceEqual(reference) ? null : "switching back to Klasik during the Entry card changed its drawing (Klasik's own drawing is not byte for byte the same)";
    }
    var mid = Motion.Animates ? Mid(IslandDesign.Strip, "strip") : null;
    var capsuleMid = Motion.Animates ? Mid(IslandDesign.Capsule, "capsule") : null;
    var dossierMid = Motion.Animates ? Mid(IslandDesign.Dossier, "dossier") : null;
    return new[]
    {
        ("design-switch-mid-morph", mid, !Motion.Animates), ("strip-switch-during-entry", Entry(IslandDesign.Strip, "strip", 34), false),
        ("capsule-design-switch-mid-morph", capsuleMid, !Motion.Animates), ("capsule-switch-during-entry", Entry(IslandDesign.Capsule, "capsule", 36), false),
        ("dossier-design-switch-mid-morph", dossierMid, !Motion.Animates), ("dossier-switch-during-entry", Entry(IslandDesign.Dossier, "dossier", 0), false),
    };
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
    // The design changes while a rich kind is drawn, then the next kind arrives: every design must keep the extent equal to the body and draw the next kind as a pill built in it.
    static void SwitchDesignDuring(string richScene, string nextScene)
    {
        var screen = IslandScreens()[0];
        var rich = IslandModelOf(richScene, IslandScenes().First(x => x.Name == richScene).Input());
        var next = IslandModelOf(nextScene, IslandScenes().First(x => x.Name == nextScene).Input());
        foreach (var design in Enum.GetValues<IslandDesign>())
        {
            var (host, pill, _, _) = BuildIsland(rich, screen);
            var extents = new List<Size>();
            pill.ExtentChanged += extents.Add;
            pill.Design = design;
            IslandLayOut(host);
            if (!Equals(pill.Model, rich) || !double.IsNaN(pill.Body.Width)) throw new InvalidOperationException(design + ": the switch lost the model or started a morph.");
            if (design != IslandDesign.Classic && (extents.Count == 0 || Math.Abs(extents[^1].Width - pill.Body.ActualWidth) > 0.5 || Math.Abs(extents[^1].Height - pill.Body.ActualHeight) > 0.5))
                throw new InvalidOperationException(design + ": the extent " + (extents.Count == 0 ? "(none)" : extents[^1].ToString()) + " is not the body " + pill.Body.ActualWidth + " x " + pill.Body.ActualHeight + ".");
            pill.Show(next, animate: false);
            var (direct, _, _, _) = BuildIsland(next, screen, design);
            if (!IslandBytes(host, screen.Scale).AsSpan().SequenceEqual(IslandBytes(direct, screen.Scale))) throw new InvalidOperationException(design + ": the next kind is not drawn as a pill built in " + design + ".");
        }
    }
    // What a mouse click does on a card button: the button's own click handling raises Click.
    static void ClickButton(System.Windows.Controls.Button button) =>
        typeof(System.Windows.Controls.Primitives.ButtonBase).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(button, null);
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
        // The island design picker (Ayarlar > Tasarım, spec "Settings"): default, pick, redraw and preview rules, and the row in ten languages.
        ("design-default-classic", s =>
        {
            if (AppSettings.Default.IslandDesign != IslandDesign.Classic) throw new InvalidOperationException("the default design is not Klasik.");
            foreach (var json in new[] { "{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6}", "{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"islandDesign\":\"nope\"}", "{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"islandDesign\":3}" })
                if (SettingsFile.Parse(System.Text.Encoding.UTF8.GetBytes(json)).IslandDesign != IslandDesign.Classic) throw new InvalidOperationException("a missing or invalid islandDesign is not Klasik: " + json);
            SettingsScene(s, Sample(), null, false, page: SettingsPage.Design);
            LayOut(s);
            var cards = s.Settings.Design.IslandCardButtons;
            if (cards.Count != 4 || s.Settings.Design.PickedIslandDesign != IslandDesign.Classic) throw new InvalidOperationException("the picker does not start with four cards and Klasik picked.");
            var pills = s.Settings.Design.IslandMiniatures;
            if (pills.Select(p => p.Design).SequenceEqual(new[] { IslandDesign.Classic, IslandDesign.Strip, IslandDesign.Dossier, IslandDesign.Capsule }) is false)
                throw new InvalidOperationException("the miniatures are not drawn in their own designs, in order.");
            var names = new[] { WindowText.IslandDesignClassic, WindowText.IslandDesignStrip, WindowText.IslandDesignDossier, WindowText.IslandDesignCapsule };
            for (var i = 0; i < 4; i++)
                if (System.Windows.Automation.AutomationProperties.GetName(cards[i]) != WindowText.DesignCardName(WindowText.IslandSetting + ", " + names[i])) throw new InvalidOperationException("card " + i + " has the accessible name '" + System.Windows.Automation.AutomationProperties.GetName(cards[i]) + "'.");
        }),
        ("design-pick-saves", s =>
        {
            var picks = new List<IslandDesign>();
            SettingsScene(s, Sample(), null, false, page: SettingsPage.Design, pickIslandDesign: d =>
            {
                picks.Add(d);
                return picks.Count == 2 ? "disk dolu" : null;
            });
            LayOut(s);
            var cards = s.Settings.Design.IslandCardButtons;
            ClickButton(cards[0]);
            if (picks.Count != 0) throw new InvalidOperationException("a click on the picked card called the pick.");
            ClickButton(cards[1]);
            if (!picks.SequenceEqual(new[] { IslandDesign.Strip }) || s.Settings.Design.PickedIslandDesign != IslandDesign.Strip) throw new InvalidOperationException("a click on Şerit did not pick it once: " + string.Join(",", picks));
            ClickButton(cards[3]);
            if (s.Settings.Design.PickedIslandDesign != IslandDesign.Capsule || s.Settings.Design.FindName("IslandDesignError") is not TextBlock { Visibility: Visibility.Visible } line || !line.Text.Contains("disk dolu", StringComparison.Ordinal))
                throw new InvalidOperationException("a failed save did not show under the row while the pick moved.");
            s.Settings.ClearSaveErrors();
            if (s.Settings.Design.FindName("IslandDesignError") is TextBlock { Visibility: Visibility.Visible }) throw new InvalidOperationException("a later successful save left the error up.");
            // Settings are saved whole: the pick keeps every other field.
            var before = AppSettings.Default with { Language = "de-DE", Island = true, IslandInfo = true };
            AppSettings? saved = null;
            var (next, error) = IslandDesignPick.Apply(before, IslandDesign.Strip, false, x => { saved = x; return null; });
            if (error is not null || saved != next || next != before with { IslandDesign = IslandDesign.Strip }) throw new InvalidOperationException("the pick did not save the settings with only the design changed.");
            var back = SettingsFile.Parse(SettingsFile.Serialize(next));
            if (back.IslandDesign != IslandDesign.Strip || back.Language != "de-DE") throw new InvalidOperationException("the saved file does not read back with the pick.");
        }),
        ("design-pick-redraws-now", s =>
        {
            var screen = IslandScreens()[0];
            var model = PreviewData.IslandSample();
            var (host, pill, _, _) = BuildIsland(model, screen);
            var before = IslandBytes(host, screen.Scale);
            SettingsScene(s, Sample(), null, false, page: SettingsPage.Design, pickIslandDesign: d => { pill.Design = d; return null; });
            LayOut(s);
            ClickButton(s.Settings.Design.IslandCardButtons[1]);
            var after = IslandBytes(host, screen.Scale);
            if (pill.Design != IslandDesign.Strip || before.AsSpan().SequenceEqual(after)) throw new InvalidOperationException("the pick did not redraw the pill at once.");
            var (direct, _, _, _) = BuildIsland(model, screen, IslandDesign.Strip);
            if (!after.AsSpan().SequenceEqual(IslandBytes(direct, screen.Scale))) throw new InvalidOperationException("the redrawn pill is not the one built in Şerit.");
            if (!Equals(pill.Model, model) || !double.IsNaN(pill.Body.Width)) throw new InvalidOperationException("the redraw morphed or lost the model.");
        }),
        ("design-preview-saves-nothing", s =>
        {
            var saves = 0;
            var (next, error) = IslandDesignPick.Apply(AppSettings.Default, IslandDesign.Capsule, true, _ => { saves++; return "never"; });
            if (saves != 0 || error is not null || next.IslandDesign != IslandDesign.Capsule) throw new InvalidOperationException("--preview saved or failed a pick (" + saves + " saves, " + error + ").");
            var (_, failed) = IslandDesignPick.Apply(AppSettings.Default, IslandDesign.Capsule, false, _ => "disk dolu");
            if (failed != "disk dolu") throw new InvalidOperationException("a normal run hid the save error.");
        }),
        ("design-row-in-ten-languages", s =>
        {
            foreach (var language in Locales.All)
            {
                UiLanguage.Use(language);
                s.ApplyLanguage();
                SettingsScene(s, Sample(), null, false, page: SettingsPage.Design, islandDesign: IslandDesign.Strip, pickIslandDesign: _ => "disk dolu");
                LayOut(s);
                var page = s.Settings.Design;
                var size = ShellSize(s);
                // The page ends 20 DIP above the window's bottom and starts at the page area's left edge (the rail's right edge): the
                // cards, the heading and an error line are drawn whole.
                var visible = size.Height - 20;
                ClickButton(page.IslandCardButtons[2]);
                LayOut(s);
                var pageLeft = PageAreaLeft(s);
                foreach (var part in page.IslandCardButtons.Cast<FrameworkElement>().Append((FrameworkElement)page.FindName("IslandLabel")).Append((FrameworkElement)page.FindName("IslandDesignError")))
                {
                    if (part.ActualWidth <= 0) throw new InvalidOperationException("a part of the island row has no size in " + language);
                    var box = part.TransformToAncestor(s).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));
                    if (box.Bottom > visible + 0.5 || box.Left < pageLeft - 0.5 || box.Right > size.Width + 0.5) throw new InvalidOperationException("a part of the island row " + box + " leaves the page (x " + pageLeft + " to " + size.Width + ", ends at " + visible + ") in " + language);
                }
                var width = page.IslandCardButtons[0].ActualWidth;
                foreach (var pill in page.IslandMiniatures)
                {
                    var box = pill.TransformToAncestor(s).TransformBounds(new Rect(0, 0, pill.ActualWidth, pill.ActualHeight));
                    if (box.Width > width || box.Height < 4) throw new InvalidOperationException("a miniature " + box + " does not fit its card (" + width + " wide) in " + language);
                }
            }
        }),
        // Two save errors at once (a persistent disk error): the window design's line and the island's both fit, the row stays whole.
        ("design-both-errors-in-ten-languages", s =>
        {
            foreach (var language in Locales.All)
            {
                UiLanguage.Use(language);
                s.ApplyLanguage();
                SettingsScene(s, Sample(), null, false, page: SettingsPage.Design, pickDesign: _ => "disk dolu", pickIslandDesign: _ => "disk dolu");
                LayOut(s);
                var page = s.Settings.Design;
                var size = ShellSize(s);
                ClickButton(page.DesignCardButtons[1]);
                ClickButton(page.IslandCardButtons[2]);
                LayOut(s);
                var cardsTop = page.DesignCardButtons[0].TransformToAncestor(s).TransformBounds(new Rect(0, 0, 1, 1)).Top;
                var rowBefore = page.IslandCardButtons[0].TransformToAncestor(s).TransformBounds(new Rect(0, 0, 1, 1)).Top;
                var pageLeft = PageAreaLeft(s);
                foreach (var part in page.IslandCardButtons.Cast<FrameworkElement>().Append((FrameworkElement)page.FindName("IslandLabel")).Append((FrameworkElement)page.FindName("IslandDesignError")).Append((FrameworkElement)page.FindName("DesignError")))
                {
                    if (part.ActualWidth <= 0 || part.Visibility != Visibility.Visible) throw new InvalidOperationException("a part is not shown with both errors in " + language);
                    var box = part.TransformToAncestor(s).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));
                    if (box.Bottom > size.Height - 20 + 0.5 || box.Left < pageLeft - 0.5 || box.Right > size.Width + 0.5) throw new InvalidOperationException("a part " + box + " leaves the page (x " + pageLeft + " to " + size.Width + ") with both errors in " + language);
                    if (part == page.FindName("DesignError") && box.Bottom > cardsTop + 0.5) throw new InvalidOperationException("the design error " + box + " covers the cards (top " + cardsTop + ") in " + language);
                }
                // The window design's error must not move the island row.
                SettingsScene(s, Sample(), null, false, page: SettingsPage.Design);
                LayOut(s);
                var rowAfter = s.Settings.Design.IslandCardButtons[0].TransformToAncestor(s).TransformBounds(new Rect(0, 0, 1, 1)).Top;
                if (Math.Abs(rowAfter - rowBefore) > 0.5) throw new InvalidOperationException("the errors moved the island row (" + rowBefore + " vs " + rowAfter + ") in " + language);
            }
        }),
        // A design switch with a rich card open (Review Focus 3): no exception, the extent follows the drawn content, and the next kind draws in the new design.
        ("design-switch-during-entry", s => SwitchDesignDuring("entry-taken", "compact")),
        ("design-switch-during-found-expanded", s => SwitchDesignDuring("found", "lobby")),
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
        // The info row (the info key): off unless the file says true; the info key toggles it and hands the new value to the save; the info
        // key lives and dies with the hide key.
        ("islandinfo-default-off", s =>
        {
            if (AppSettings.Default.IslandInfo) throw new InvalidOperationException("the default has the info row on.");
            foreach (var json in new[] { "{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6}", "{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"islandInfo\":\"true\"}", "{\"format\":\"trials-overlay-settings\",\"version\":1,\"design\":6,\"islandInfo\":1}" })
                if (SettingsFile.Parse(System.Text.Encoding.UTF8.GetBytes(json)).IslandInfo) throw new InvalidOperationException("a missing or invalid islandInfo is on: " + json);
            var back = SettingsFile.Parse(SettingsFile.Serialize(AppSettings.Default with { Island = true, IslandInfo = true }));
            if (!back.IslandInfo || !back.Island) throw new InvalidOperationException("the info row did not round-trip with the island switch.");
            var fake = new FakeHotkeys();
            if (new IslandPresence(fake, new QuickEntry(fake, s.Live), false).Info) throw new InvalidOperationException("a presence starts with the info row on.");
        }),
        ("f2-toggles-and-saves", s =>
        {
            var saved = new List<bool>();
            var fake = new FakeHotkeys();
            var presence = new IslandPresence(fake, new QuickEntry(fake, s.Live), false, false, on =>
            {
                saved.Add(on);
                return saved.Count == 3 ? "disk dolu" : null;
            });
            presence.Drawn = IslandKind.Lobby;
            var now = Clock.Now;
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, TrialState.Inactive, null, now);
            if (presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby) != PressResult.Handled || !presence.Info || !saved.SequenceEqual(new[] { true }))
                throw new InvalidOperationException("the first F2 did not turn the row on and save it: " + presence.Info + " " + string.Join(",", saved));
            if (presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby) != PressResult.Handled || presence.Info || !saved.SequenceEqual(new[] { true, false }))
                throw new InvalidOperationException("the second F2 did not turn the row off and save it.");
            // A failed save keeps the pick for the run.
            presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby);
            if (!presence.Info || saved.Count != 3) throw new InvalidOperationException("a failed save undid the pick.");
            // A press in the gap after the game left the front is dropped: nothing toggles, nothing saves.
            if (presence.Press(IslandKeys.InfoId, now, "Notepad", GameScene.Lobby) != PressResult.Dropped || !presence.Info || saved.Count != 3)
                throw new InvalidOperationException("F2 after the game left the front was taken.");
            // The model follows the presence: the row is in the island's model exactly while it is on.
            var run = PreviewData.Trial("RES_MT01", "Hard", null, now.AddMinutes(-2));
            IslandModel? Built(bool on) => IslandModels.Build(s.Live, new AnswerStore(IslandMurder(), _ => null), new IslandTimers(), null, run, PreviewData.Network, null, now, false, on);
            if (Built(true)?.Info is null || Built(false)?.Info is not null) throw new InvalidOperationException("the model's info row does not follow the switch.");
        }),
        // Review M5: F2 while the user hid the island (Ctrl+Shift+H) is taken but flips and saves nothing.
        ("f2-while-hidden-does-nothing", s =>
        {
            var saved = new List<bool>();
            var fake = new FakeHotkeys();
            var presence = new IslandPresence(fake, new QuickEntry(fake, s.Live), false, false, on => { saved.Add(on); return null; });
            presence.Drawn = IslandKind.Lobby;
            var now = Clock.Now;
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, TrialState.Inactive, null, now);
            if (presence.Press(IslandKeys.HideId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby) != PressResult.Handled || !presence.UserHidden) throw new InvalidOperationException("Ctrl+Shift+H did not hide the island.");
            if (presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby) != PressResult.Handled || presence.Info || saved.Count != 0)
                throw new InvalidOperationException("F2 while hidden flipped or saved the setting: " + presence.Info + " " + string.Join(",", saved));
            presence.Press(IslandKeys.HideId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby);
            if (presence.UserHidden || presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby) != PressResult.Handled || !presence.Info || !saved.SequenceEqual(new[] { true }))
                throw new InvalidOperationException("F2 after showing the island again did not toggle and save.");
        }),
        // Final review m3: F2 is never blind. With no model drawn, quick entry (Entry, RefEntry) open or the start card drawn, the info row
        // is not visible, so the press is taken but flips and saves nothing; every other kind toggles.
        ("f2-while-nothing-drawn-does-nothing", s =>
        {
            var saved = new List<bool>();
            var fake = new FakeHotkeys();
            var presence = new IslandPresence(fake, new QuickEntry(fake, s.Live), false, false, on => { saved.Add(on); return null; });
            var now = Clock.Now;
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, TrialState.Inactive, null, now);
            if (presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby) != PressResult.Handled || presence.Info || saved.Count != 0)
                throw new InvalidOperationException("F2 with nothing drawn flipped or saved: " + presence.Info + " " + string.Join(",", saved));
            presence.Drawn = IslandKind.Lobby;
            presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby);
            if (!presence.Info || !saved.SequenceEqual(new[] { true })) throw new InvalidOperationException("F2 with a card drawn did not toggle and save.");
            presence.Drawn = null;
            presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby);
            if (!presence.Info || saved.Count != 1) throw new InvalidOperationException("F2 after the island drew nothing again flipped or saved.");
        }),
        ("f2-in-quick-entry-does-nothing", s =>
        {
            foreach (var kind in new[] { IslandKind.Entry, IslandKind.RefEntry })
            {
                var saved = new List<bool>();
                var fake = new FakeHotkeys();
                var presence = new IslandPresence(fake, new QuickEntry(fake, s.Live), false, false, on => { saved.Add(on); return null; });
                var now = Clock.Now;
                presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, TrialState.Inactive, null, now);
                presence.Drawn = kind;
                if (presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby) != PressResult.Handled || presence.Info || saved.Count != 0)
                    throw new InvalidOperationException("F2 on " + kind + " flipped or saved: " + presence.Info + " " + string.Join(",", saved));
            }
        }),
        // The start card has no info row (the modifiers left the island for their own panel), so F2 on it is taken and does nothing; the
        // model of a start card with F2 on and modifiers on the run has no row either. The control: on the Compact pill F2 still toggles.
        ("f2-on-start-does-nothing", s =>
        {
            var saved = new List<bool>();
            var fake = new FakeHotkeys();
            var presence = new IslandPresence(fake, new QuickEntry(fake, s.Live), false, false, on => { saved.Add(on); return null; });
            var now = Clock.Now;
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, TrialState.Inactive, null, now);
            presence.Drawn = IslandKind.Start;
            if (presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby) != PressResult.Handled || presence.Info || saved.Count != 0)
                throw new InvalidOperationException("F2 on the start card flipped or saved: " + presence.Info + " " + string.Join(",", saved));
            presence.Drawn = IslandKind.Compact;
            if (presence.Press(IslandKeys.InfoId, now, OverlayVisibility.GameWindowClass, GameScene.Lobby) != PressResult.Handled || !presence.Info || !saved.SequenceEqual(new[] { true }))
                throw new InvalidOperationException("F2 on the Compact pill did not toggle and save: " + presence.Info + " " + string.Join(",", saved));
            var start = IslandScenes().First(x => x.Name == "capsule-start-info-long").Input();
            if (!start.Info || start.State.Modifiers.Count == 0 || IslandView.For(start) is not { Kind: IslandKind.Start } card || card.Info is not null)
                throw new InvalidOperationException("a start card with F2 on and modifiers on the run has an info row (or is not a start card).");
        }),
        ("f2-held-with-hide-key", s =>
        {
            static string Held(FakeHotkeys f) => string.Join(",", f.Held.Keys.OrderBy(k => k).Select(k => k.ToString("X")));
            var now = Clock.Now;
            var fake = new FakeHotkeys();
            var presence = new IslandPresence(fake, new QuickEntry(fake, s.Live), false);
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, TrialState.Inactive, null, now);
            if (!fake.Held.ContainsKey(IslandKeys.HideId) || !fake.Held.ContainsKey(IslandKeys.InfoId) || fake.Held[IslandKeys.InfoId] != 0x71) throw new InvalidOperationException("the game in front did not hold Ctrl+Shift+H and F2: [" + Held(fake) + "].");
            var call = fake.Calls.Single(c => c.Id == IslandKeys.InfoId);
            if (call.Modifiers != IslandKeys.ModNoRepeat || call.Key != 0x71) throw new InvalidOperationException("F2 was registered with modifiers " + call.Modifiers.ToString("X") + ".");
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, TrialState.Inactive, null, now);
            presence.Update("Notepad", GameScene.Lobby, TrialState.Inactive, null, now);
            if (fake.Held.ContainsKey(IslandKeys.HideId) || fake.Held.ContainsKey(IslandKeys.InfoId)) throw new InvalidOperationException("the game left the front and a key stayed: [" + Held(fake) + "].");
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Closed, TrialState.Inactive, null, now);
            if (fake.Held.Count != 0) throw new InvalidOperationException("a closed scene held [" + Held(fake) + "].");
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, TrialState.Inactive, null, now);
            presence.ReleaseAll();
            if (fake.Held.Count != 0) throw new InvalidOperationException("ReleaseAll left [" + Held(fake) + "].");
            // A taken F2 does nothing: the hide key stays, F2 is tried once per arrival and never retried in a loop.
            var taken = new FakeHotkeys();
            taken.Taken.Add(0x71);
            var other = new IslandPresence(taken, new QuickEntry(taken, s.Live), false);
            for (var i = 0; i < 4; i++) other.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, TrialState.Inactive, null, now);
            if (!taken.Held.ContainsKey(IslandKeys.HideId) || taken.Held.ContainsKey(IslandKeys.InfoId) || taken.Calls.Count(c => c.Id == IslandKeys.InfoId) != 1)
                throw new InvalidOperationException("a taken F2 was held or retried: [" + Held(taken) + "], " + taken.Calls.Count(c => c.Id == IslandKeys.InfoId) + " tries.");
            // --preview holds it too, with no game.
            var preview = new FakeHotkeys();
            new IslandPresence(preview, new QuickEntry(preview, s.Live), true).Update(null, GameScene.Closed, TrialState.Inactive, null, now);
            if (!preview.Held.ContainsKey(IslandKeys.HideId) || !preview.Held.ContainsKey(IslandKeys.InfoId)) throw new InvalidOperationException("--preview did not hold F2 with the hide key: [" + Held(preview) + "].");
        }),
    };
    RunChecks("ISLAND-SETTING", checks, localesFolder);
    foreach (var language in new[] { Locales.Turkish, "de-DE", "ar-SA" })
        Render(outDir, "settings-general-island-" + language[..2], s => SettingsScene(s, Sample(), null, false, page: SettingsPage.General, island: true), localesFolder, language);
    // The Tasarım page with the island row, the second design picked: every language, everything inside the page.
    foreach (var language in Locales.All)
        Render(outDir, "settings-design-island-" + language[..2], s => SettingsScene(s, Sample(), null, false, DesignId.Design6, islandDesign: IslandDesign.Strip), localesFolder, language);
}

// ISLAND-SETTING under the update bar (final fix wave): the bar shows while an update downloads and, once one is staged, for the rest of the
// run, and a theme switch opens the new shell on Tasarım, so Ayarlar is often seen under it; a page that runs out of room scrolls (spec 9).
// design-row-under-bar-<theme>: in ten languages the last island card's name lies inside the page's scroll extent and, scrolled to the end,
// whole inside the page (under the bar, above the page's end 20 DIP above the window's bottom), and no card reaches up under the bar; the
// Turkish page is drawn at the top (settings-design-bar-<theme>.png) and, when it scrolls, at the end (-end.png). page-under-bar-<page>-<theme>:
// the other settings pages read the same way, each at its tallest (Düzen: a 5:4 screen and an error line; Genel: the account row and a profile
// error; Veriler: a broken file's notice). Prints ISLAND-SETTING ok|BAD <name>; returns the number of BAD lines.
static int SettingsUnderBarChecks(string outDir, string localesFolder)
{
    var bad = 0;
    void Report(string name, Func<string?> check)
    {
        string? problem;
        try { problem = check(); }
        catch (Exception e) { problem = e.GetType().Name + ": " + e.Message; }
        if (problem is not null) bad++;
        Console.WriteLine("ISLAND-SETTING " + (problem is null ? "ok " + name : "BAD " + name + " " + problem));
    }
    // One reading per language on one shell of <theme> under the bar; the first problem with its language, or null.
    static string? InTenLanguages(AppTheme theme, Func<ShellView, string, string?> read)
    {
        UiLanguage.Use(Locales.Turkish);
        var shell = Shells.New(theme);
        shell.Update.Show("1.4.0");
        foreach (var language in Locales.All)
        {
            UiLanguage.Use(language);
            shell.ApplyLanguage();
            if (read(shell, language) is { } problem) return problem + " in " + language;
        }
        return null;
    }
    Art.LocalesFolder = localesFolder;
    foreach (var theme in new[] { AppTheme.Outlast, AppTheme.Modern })
    {
        var name = theme.ToString().ToLowerInvariant();
        Report("design-row-under-bar-" + name, () => InTenLanguages(theme, (s, language) =>
        {
            SettingsScene(s, Sample(), null, false, page: SettingsPage.Design);
            LayOut(s);
            var page = s.Settings.Design;
            var cards = page.ThemeCardButtons.Concat(page.DesignCardButtons).Concat(page.IslandCardButtons).Cast<FrameworkElement>().ToList();
            var capsule = WindowText.IslandDesignName(IslandDesign.Capsule);
            var last = VisualReading.Descendants(page.IslandCardButtons[^1]).OfType<TextBlock>().FirstOrDefault(t => t.Text == capsule)
                ?? throw new InvalidOperationException("the last island card has no name '" + capsule + "'");
            var drawn = language == Locales.Turkish;
            if (drawn) Save(s, Path.Combine(outDir, "settings-design-bar-" + name + ".png"));
            return UnderBar(s, page, last, cards, scrolled => { if (drawn && scrolled) Save(s, Path.Combine(outDir, "settings-design-bar-" + name + "-end.png")); });
        }));
        Report("page-under-bar-layout-" + name, () => InTenLanguages(theme, (s, _) =>
        {
            var picks = LayoutChecks.Scene(s, area: (1280, 1024));
            LayOut(s);
            picks.PlacesError = "disk dolu";
            s.Settings.Layout.IslandBlock.HandleKey(Key.Right, ModifierKeys.None);
            var page = s.Settings.Layout;
            var root = (FrameworkElement)page.Content;
            return UnderBar(s, page, root, [root]);
        }));
        Report("page-under-bar-general-" + name, () => InTenLanguages(theme, (s, _) =>
        {
            SettingsScene(s, Sample(), null, false, page: SettingsPage.General);
            var page = s.Settings.General;
            page.SetAccount("Kadrxy");
            page.ShowProfileError(ProfileProblem.Invalid);
            var last = (FrameworkElement)page.FindName("FontGrid");
            return UnderBar(s, page, last, [(FrameworkElement)page.Content]);
        }));
        Report("page-under-bar-data-" + name, () => InTenLanguages(theme, (s, _) =>
        {
            SettingsScene(s, Sample(), "answers.json", false, page: SettingsPage.Data);
            var page = FindLogical<DataPage>(s) ?? throw new InvalidOperationException("no Veriler page");
            var last = (FrameworkElement)page.FindName("FootHost");
            return UnderBar(s, page, last, [(FrameworkElement)page.Content]);
        }));
    }
    // What runs next reads the Outlast theme in the application's resources.
    UiLanguage.Use(Locales.Turkish);
    Shells.New();
    return bad;
}

// <last> on <page> under the update bar: inside the page's scroll extent when a scroller holds it and, scrolled to the end, whole between the
// bar's bottom (or the scroller's top) and the page's end, 20 DIP above the window's bottom (or the scroller's bottom); the boxes of <parts>
// (those in the scroller clipped to it), at the top and at the end, never reach under the bar. <atEnd> runs at the end (true when it
// scrolled). The scroller is put back at its top. The problems, or null.
static string? UnderBar(ShellView s, FrameworkElement page, FrameworkElement last, IReadOnlyList<FrameworkElement> parts, Action<bool>? atEnd = null)
{
    LayOut(s);
    if (s.Update.Visibility != Visibility.Visible || s.Update.ActualHeight <= 0) return "the update bar is not shown";
    var bar = BoxIn(s.Update, s);
    var end = ShellSize(s).Height - 20;
    ScrollViewer? scroll = null;
    for (var at = VisualTreeHelper.GetParent(last); at is not null && !ReferenceEquals(at, page) && scroll is null; at = VisualTreeHelper.GetParent(at))
        scroll = at as ScrollViewer;
    var problems = new List<string>();
    void ClearOfBar(string when)
    {
        foreach (var part in parts)
        {
            if (part.ActualWidth <= 0 || part.ActualHeight <= 0)
            {
                problems.Add("a part has no size " + when);
                continue;
            }
            var box = BoxIn(part, s);
            if (scroll is not null && scroll.IsAncestorOf(part)) box.Intersect(BoxIn(scroll, s));
            if (box.IsEmpty) continue;
            box.Intersect(bar);
            if (!box.IsEmpty && box.Width > 0.5 && box.Height > 0.5) problems.Add("a part " + BoxIn(part, s) + " reaches under the bar " + bar + " " + when);
        }
    }
    ClearOfBar("at the top");
    if (scroll is not null)
    {
        var inExtent = last.TransformToAncestor(scroll).TransformBounds(new Rect(0, 0, last.ActualWidth, last.ActualHeight));
        if (inExtent.Bottom > scroll.ExtentHeight + 0.5) problems.Add("the last part ends at " + inExtent.Bottom.ToString("0.#") + ", past the scroll extent " + scroll.ExtentHeight.ToString("0.#"));
        scroll.ScrollToEnd();
        LayOut(s);
        if (Math.Abs(scroll.VerticalOffset - scroll.ScrollableHeight) > 0.5) problems.Add("the page did not scroll to its end");
        ClearOfBar("scrolled to the end");
    }
    var shown = BoxIn(last, s);
    var (top, bottom) = (bar.Bottom, end);
    if (scroll is not null && BoxIn(scroll, s) is var view)
        (top, bottom) = (Math.Max(top, view.Top), Math.Min(bottom, view.Bottom));
    if (last.ActualHeight <= 0 || shown.Top < top - 0.5 || shown.Bottom > bottom + 0.5)
        problems.Add("the last part " + shown + " is not whole between " + top.ToString("0.#") + " and " + bottom.ToString("0.#")
            + (scroll is null ? " and the page does not scroll" : " scrolled to the end"));
    atEnd?.Invoke(scroll is { ScrollableHeight: > 0 });
    if (scroll is not null)
    {
        scroll.ScrollToHome();
        LayOut(s);
    }
    return problems.Count == 0 ? null : string.Join("; ", problems);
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
        var shell = Shells.New();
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
    var pgDnChord = new KeyChord(0x22, KeyMods.Ctrl | KeyMods.Shift);
    var f6 = new KeyChord(0x75, KeyMods.None);
    var reboundKeys = new KeyBindings(new KeyChord(0x4B, KeyMods.Ctrl | KeyMods.Alt), new KeyChord(0x76, KeyMods.None), new KeyChord(0x77, KeyMods.None));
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
        const string Typed = "Spiral ___ · Skull ___ · Triangle 812 · Sun ___ · Star ___";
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
            const string Typed = "Spiral ___ · Skull ___ · Triangle 812 · Sun ___ · Star ___";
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
                    // The end screen starts with the first phase after StageEnding (the clock's end): at StageEnding the player is still
                    // in the exit capsule, so F1 still gives the code, never the REF.
                    Need(q.OpenKeyHeld, "StageEnding: F1 is not held.");
                    Need(q.Press(IslandKeys.OpenId, now, true) && q.View is { Kind: QuickKind.Code } && !s.Live.Ref.IsOpen,
                        "StageEnding: F1 opened " + (q.View?.Kind.ToString() ?? "nothing") + " (REF field open: " + s.Live.Ref.IsOpen + "), not the code.");
                    Need(q.Press(IslandKeys.OpenId, now, true) && q.View is null, "StageEnding: F1 did not close the mode.");
                    DraftStays("StageEnding, after F1");
                    Need(FoldedFound(model(), WindowText.Candidates(1)), "StageEnding: the island is " + Shown(model()) + ", not the folded found code.");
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
                if (held) Need(fake.Calls.Count == 1 && fake.Calls[0] == (IslandKeys.OpenId, KeyBindings.Default.Quick.Modifiers, KeyBindings.Default.Quick.Key, true), "F1 was registered as " + string.Join(";", fake.Calls) + ".");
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
        ("rebound-open-key-registered", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            var fake = new FakeHotkeys();
            var q = new QuickEntry(fake, s.Live);
            q.SetOpenKey(pgDnChord);
            q.Update(true, run, null, t0);
            Need(fake.Calls.Count == 1 && fake.Calls[0] == (IslandKeys.OpenId, 0x4006u, 0x22u, true), "Ctrl+Shift+PgDn was registered as " + string.Join(";", fake.Calls) + ".");
        }),
        ("rebound-keycap-text", s =>
        {
            var run = Seedless(10);
            var store = Murder();
            var (q, _) = Start(s, run, store);
            q.SetOpenKey(pgDnChord);
            Need(q.OpenKeyHeld, "the rebound key is not held.");
            Need(ModelOf(s, store, q, run).OpenKey == "Ctrl+Shift+PgDn", "the keycap says '" + ModelOf(s, store, q, run).OpenKey + "'.");
        }),
        ("rebind-while-held-reholds", s =>
        {
            var run = Seedless(10);
            var store = Murder();
            var (q, fake) = Start(s, run, store);
            fake.Calls.Clear();
            q.SetOpenKey(f6);
            Need(fake.Calls.Count == 1 && fake.Calls[0] == (IslandKeys.OpenId, 0x4000u, 0x75u, true), "F6 was registered as " + string.Join(";", fake.Calls) + ".");
            Need(fake.Held.TryGetValue(IslandKeys.OpenId, out var vk) && vk == 0x75 && q.OpenKeyHeld, "held [" + Held(fake) + "], OpenKeyHeld " + q.OpenKeyHeld + ".");
            Need(ModelOf(s, store, q, run).OpenKey == "F6", "the keycap says '" + ModelOf(s, store, q, run).OpenKey + "'.");
        }),
        ("rebind-while-held-taken", s =>
        {
            var run = Seedless(10);
            var store = Murder();
            var (q, fake) = Start(s, run, store, 0x75);
            q.SetOpenKey(f6);
            Need(!q.OpenKeyHeld && fake.Held.Count == 0 && ModelOf(s, store, q, run).OpenKey is null, "a taken F6 left held [" + Held(fake) + "], OpenKeyHeld " + q.OpenKeyHeld + ".");
            var calls = fake.Calls.Count;
            for (var i = 0; i < 3; i++) q.Update(true, run, null, t0);
            Need(fake.Calls.Count == calls, "a refused chord was retried (" + (fake.Calls.Count - calls) + " more calls).");
        }),
        ("rebind-while-not-held-waits", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            var fake = new FakeHotkeys();
            var q = new QuickEntry(fake, s.Live);
            q.SetOpenKey(f6);
            Need(fake.Calls.Count == 0, "SetOpenKey with nothing held made " + fake.Calls.Count + " calls.");
            q.Update(true, run, null, t0);
            q.Update(true, run, null, t0);
            Need(fake.Calls.Count == 1 && fake.Calls[0] == (IslandKeys.OpenId, 0x4000u, 0x75u, true), "the next Update registered " + string.Join(";", fake.Calls) + ".");
        }),
        ("rebind-after-a-refused-try-registers-once", s =>
        {
            var run = Seedless(10);
            var (q, fake) = Start(s, run, Murder(), 0x70);
            Need(!q.OpenKeyHeld && fake.Calls.Count == 1 && !fake.Calls[0].Ok, "F1 was not refused once: " + string.Join(";", fake.Calls) + ".");
            q.Update(true, run, null, t0);
            Need(fake.Calls.Count == 1, "the refused F1 was retried (" + fake.Calls.Count + " calls).");
            fake.Calls.Clear();
            q.SetOpenKey(f6);
            Need(fake.Calls.Count == 0, "SetOpenKey with nothing held made " + fake.Calls.Count + " calls.");
            q.Update(true, run, null, t0);
            q.Update(true, run, null, t0);
            Need(fake.Calls.Count == 1 && fake.Calls[0] == (IslandKeys.OpenId, 0x4000u, 0x75u, true), "the next Update registered " + string.Join(";", fake.Calls) + ".");
            Need(q.OpenKeyHeld && fake.Held[IslandKeys.OpenId] == 0x75, "held [" + Held(fake) + "], OpenKeyHeld " + q.OpenKeyHeld + ".");
        }),
        ("rebind-keeps-mode-keys", s =>
        {
            var (q, fake) = Start(s, Seedless(10));
            Need(q.Press(IslandKeys.OpenId, t0, true) && q.View is not null, "F1 did not open the mode.");
            var modeIds = fake.Held.Keys.Where(k => k >= 0x100).OrderBy(k => k).ToList();
            fake.Calls.Clear();
            q.SetOpenKey(f6);
            Need(fake.Calls.Count == 1 && fake.Calls[0] == (IslandKeys.OpenId, 0x4000u, 0x75u, true), "the rebind made " + string.Join(";", fake.Calls) + ", not just the open key's call.");
            Need(q.View is not null && fake.Held.Keys.Where(k => k >= 0x100).OrderBy(k => k).SequenceEqual(modeIds) && modeIds.Count > 0, "the rebind touched the mode: held [" + Held(fake) + "], view " + q.View + ".");
        }),
        ("presence-default-keys", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            var (presence, fake) = PresenceOf(s);
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            Need(fake.Calls.Contains((IslandKeys.HideId, 0x4006u, 0x48u, true)) && fake.Calls.Contains((IslandKeys.InfoId, 0x4000u, 0x71u, true)), "the default keys were " + string.Join(";", fake.Calls) + ".");
            presence.ReleaseAll();
        }),
        ("presence-rebound-hide-and-info", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            var (presence, fake) = PresenceOf(s);
            presence.SetKeys(reboundKeys);
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            Need(fake.Calls.Contains((IslandKeys.HideId, 0x4003u, 0x4Bu, true)) && fake.Calls.Contains((IslandKeys.InfoId, 0x4000u, 0x76u, true)), "the rebound keys were " + string.Join(";", fake.Calls) + ".");
            Need(fake.Calls.Contains((IslandKeys.OpenId, 0x4000u, 0x77u, true)), "the rebound quick key was " + string.Join(";", fake.Calls) + ".");
            presence.ReleaseAll();
        }),
        ("presence-rebind-while-held", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            var (presence, fake) = PresenceOf(s);
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            fake.Calls.Clear();
            var next = new KeyBindings(new KeyChord(0x4B, KeyMods.Ctrl | KeyMods.Alt), new KeyChord(0x76, KeyMods.None), new KeyChord(0x70, KeyMods.None));
            presence.SetKeys(next);
            Need(fake.Calls.SequenceEqual(new[] { (IslandKeys.HideId, 0x4003u, 0x4Bu, true), (IslandKeys.InfoId, 0x4000u, 0x76u, true) }), "the rebind made " + string.Join(";", fake.Calls) + ".");
            Need(fake.Held[IslandKeys.HideId] == 0x4B && fake.Held[IslandKeys.InfoId] == 0x76 && fake.Held[IslandKeys.OpenId] == 0x70, "held [" + Held(fake) + "].");
            fake.Calls.Clear();
            presence.SetKeys(next);
            Need(fake.Calls.Count == 0, "the same bindings made " + fake.Calls.Count + " calls.");
            presence.ReleaseAll();
        }),
        ("presence-rebind-moves-chords-between-ids", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            var (presence, fake) = PresenceOf(s);
            presence.SetKeys(new KeyBindings(new KeyChord(0x4B, KeyMods.Ctrl | KeyMods.Alt), new KeyChord(0x48, KeyMods.Ctrl | KeyMods.Shift), new KeyChord(0x70, KeyMods.None)));
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            Need(fake.Held.Count == 3 && fake.Calls.All(c => c.Ok), "before the reset: calls " + string.Join(";", fake.Calls) + ", held [" + Held(fake) + "].");
            fake.Calls.Clear();
            presence.SetKeys(KeyBindings.Default);
            Need(fake.Calls.Count == 2 && fake.Calls.All(c => c.Ok), "the reset made " + string.Join(";", fake.Calls) + ".");
            Need(fake.Held[IslandKeys.HideId] == 0x48 && fake.Held[IslandKeys.InfoId] == 0x71 && fake.Held[IslandKeys.OpenId] == 0x70, "after the reset held [" + Held(fake) + "].");
            // The quick key's old chord is the info key's new one (F2 <-> F1 swap), and the hide key moves onto the quick key's old chord.
            presence.SetKeys(new KeyBindings(new KeyChord(0x70, KeyMods.None), new KeyChord(0x71, KeyMods.None), new KeyChord(0x48, KeyMods.Ctrl | KeyMods.Shift)));
            Need(fake.Calls.All(c => c.Ok) && fake.Held[IslandKeys.HideId] == 0x70 && fake.Held[IslandKeys.InfoId] == 0x71 && fake.Held[IslandKeys.OpenId] == 0x48, "the rotation left calls " + string.Join(";", fake.Calls) + ", held [" + Held(fake) + "].");
            presence.ReleaseAll();
        }),
        ("presence-paused-holds-nothing", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            var (presence, fake) = PresenceOf(s);
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            Need(fake.Held.Count == 3, "before the pause held [" + Held(fake) + "].");
            presence.Paused = true;
            Need(fake.Held.Count == 0, "the pause left held [" + Held(fake) + "].");
            fake.Calls.Clear();
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            var (_, _, shown) = presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            Need(fake.Calls.Count == 0 && fake.Held.Count == 0, "a paused Update made " + fake.Calls.Count + " calls.");
            Need(shown, "a paused island stopped being shown.");
            Need(presence.Press(IslandKeys.HideId, t0, OverlayVisibility.GameWindowClass, GameScene.Lobby) == PressResult.Dropped && !presence.UserHidden, "a press while paused was taken.");
        }),
        ("presence-pause-closes-the-quick-mode", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            var (presence, fake) = PresenceOf(s);
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            Need(presence.Press(IslandKeys.OpenId, t0, OverlayVisibility.GameWindowClass, GameScene.Lobby) == PressResult.Handled && presence.Quick.View is not null, "the quick key did not open the mode.");
            Need(fake.Held.Keys.Any(k => k >= 0x100), "the open mode holds no mode keys.");
            presence.Paused = true;
            Need(fake.Held.Count == 0, "the pause left held [" + Held(fake) + "].");
            Need(presence.Quick.View is null, "the quick mode stayed open through the pause.");
        }),
        ("presence-pause-resume-new-keys", s =>
        {
            var run = Seedless(10);
            ShowTrial(s, run, Murder());
            var (presence, fake) = PresenceOf(s);
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            fake.Calls.Clear();
            presence.Paused = true;
            presence.SetKeys(reboundKeys);
            presence.Paused = false;
            presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, t0);
            Need(fake.Calls.Count == 3 && fake.Calls.All(c => c.Ok) && fake.Held[IslandKeys.HideId] == 0x4B && fake.Held[IslandKeys.InfoId] == 0x76 && fake.Held[IslandKeys.OpenId] == 0x77,
                "after the resume: calls " + string.Join(";", fake.Calls) + ", held [" + Held(fake) + "].");
            presence.ReleaseAll();
        }),
        // The host's own pause: a capture that started before the island was switched on still holds nothing. The real IslandHost on the
        // fake key manager, in --preview (present without the game) with no trial, so it draws no model and shows no window; the quick
        // key needs a code on the island and is left out (presence-paused-holds-nothing covers it on the presence).
        ("host-pause-holds-nothing", s =>
        {
            FakeHotkeys? made = null;
            using var host = new IslandHost(s.Live, Murder(), () => true, true, () => new ScreenRect(0, 0, 1920, 1080), keysOn: (_, _) => made = new FakeHotkeys());
            host.PauseKeys(true);
            host.SetEnabled(true);
            var fake = made ?? throw new InvalidOperationException("the host built no key manager.");
            host.Tick(TrialState.Inactive, PreviewData.Network, null, t0, GameScene.Lobby, MatchRoster.Empty);
            Need(fake.Calls.Count == 0 && fake.Held.Count == 0, "a draw while paused made calls " + string.Join(";", fake.Calls) + ", held [" + Held(fake) + "].");
            host.PauseKeys(false);
            WantHeld(fake, new[] { IslandKeys.HideId, IslandKeys.InfoId }, "after the pause");
            Need(fake.Held[IslandKeys.HideId] == KeyBindings.Default.Hide.Key && fake.Held[IslandKeys.InfoId] == KeyBindings.Default.Info.Key, "after the pause held [" + Held(fake) + "], not the default chords.");
        }),
        ("mode-keys-per-format", s =>
        {
            foreach (var (name, run) in new[] { ("RES_MT01", Seedless(10)), ("CHJ_MT02", Seedless(14)), ("TSR_MT01", Seedless(19)) })
            {
                var (q, fake) = Start(s, run);
                Need(q.Press(IslandKeys.OpenId, t0, true), name + ": F1 was not taken.");
                WantHeld(fake, ModeIds(QuickKind.Code, name), name);
                // Tab is a Decoder's key (the next box) and nobody else's; like every mode key it is a plain no-repeat key under id 0x100 + vk.
                Need(fake.Held.ContainsKey(Id(IslandKeys.Tab)) == (name == "CHJ_MT02"), name + ": Tab held " + fake.Held.ContainsKey(Id(IslandKeys.Tab)) + ".");
                if (name == "CHJ_MT02")
                    Need(fake.Calls.Where(c => c.Key == IslandKeys.Tab).All(c => c.Id == 0x109 && c.Modifiers == IslandKeys.ModNoRepeat), "Tab was registered under another id or with a modifier.");
                Need(q.Press(IslandKeys.OpenId, t0, true), name + ": the second F1 was not taken.");
                WantHeld(fake, new[] { IslandKeys.OpenId }, name + " closed");
            }
            var (rq, rfake, _) = StartRef(s);
            Need(rq.Press(IslandKeys.OpenId, t0, true), "REF: F1 was not taken.");
            WantHeld(rfake, ModeIds(QuickKind.Ref, "RES_MT01"), "REF");
            rq.Press(IslandKeys.OpenId, t0, true);
            WantHeld(rfake, new[] { IslandKeys.OpenId }, "REF closed");
        }),
        // Tab in a Decoder entry: the next box in box order, wrapping from the last box to the first; no digit changes.
        ("decoder-tab-moves-box", s =>
        {
            var run = Seedless(14);
            var store = new AnswerStore(AnswerTable.Empty, _ => null);
            var (q, fake) = Start(s, run, store);
            Need(q.Press(IslandKeys.OpenId, t0, true), "F1 was not taken.");
            Need(fake.Held.ContainsKey(Id(IslandKeys.Tab)), "Tab is not held in the Decoder's mode.");
            var boxes = ModelOf(s, store, q, run).Tiles!.Count;
            int Box() => s.Live.Snapshot?.ActiveBox ?? -1;
            var start = Box();
            Need(start >= 0 && boxes == 5, "the entry's active box is " + start + " of " + boxes + ".");
            var draft = s.Live.Code.Input?.Draft;
            var seen = new List<int> { start };
            for (var i = 0; i < boxes; i++)
            {
                Need(q.Press(Id(IslandKeys.Tab), t0, true), "Tab was not taken.");
                seen.Add(Box());
            }
            for (var i = 1; i < seen.Count; i++) Need(seen[i] == (seen[i - 1] + 1) % boxes, "Tab went from box " + seen[i - 1] + " to " + seen[i] + " (boxes " + boxes + "): " + string.Join(",", seen));
            Need(seen[^1] == start && seen.Take(boxes).Distinct().Count() == boxes, "Tab did not wrap round all " + boxes + " boxes: " + string.Join(",", seen));
            Need(s.Live.Code.Input?.Draft == draft, "Tab changed the draft to '" + s.Live.Code.Input?.Draft + "'.");
            // The next digit goes into the box Tab chose.
            Need(q.Press(Id(IslandKeys.Tab), t0, true) && q.Press(Id(F(Key.D7)), t0, true), "Tab or a digit was not taken.");
            var tiles = ModelOf(s, store, q, run).Tiles!;
            Need(tiles[(start + 1) % boxes].Text.StartsWith("7", StringComparison.Ordinal) && tiles.Count(t => t.Text.Contains('7')) == 1,
                "the digit did not go into box " + (start + 1) % boxes + ": " + string.Join(" ", tiles.Select(t => t.Text)) + ".");
            // The island redraws on a Tab: the quick entry raises Changed (the host redraws on it) and the snapshot changed.
            var changed = 0;
            q.Changed += () => changed++;
            q.Press(Id(IslandKeys.Tab), t0, true);
            Need(changed == 1, "a Tab raised Changed " + changed + " times.");
            // A Murder entry has no Tab at all.
            var (mq, mfake) = Start(s, Seedless(10));
            mq.Press(IslandKeys.OpenId, t0, true);
            Need(!mq.Press(Id(IslandKeys.Tab), t0, true) && !mfake.Held.ContainsKey(Id(IslandKeys.Tab)), "a Murder entry took Tab.");
        }),
        // The island's Entry card frames the box the next digit goes into: one 2 DIP red frame over that tile and no other.
        ("decoder-selected-box-framed", s =>
        {
            var run = Seedless(14);
            var store = new AnswerStore(AnswerTable.Empty, _ => null);
            var (q, _) = Start(s, run, store);
            q.Press(IslandKeys.OpenId, t0, true);
            var screen = IslandScreens()[0];
            (int Frames, int Box, int Tiles) Drawn(IslandModel model)
            {
                var (host, pill, _, _) = BuildIsland(model, screen);
                var red = Color.FromRgb(0xEF, 0x44, 0x44);
                var frames = IslandVisuals(pill.Body).OfType<Border>()
                    .Where(b => b.Child is null && b.BorderThickness == new Thickness(2) && b.CornerRadius == new CornerRadius(12) && b.BorderBrush is SolidColorBrush { Color: var c } && c == red).ToList();
                var tiles = IslandVisuals(pill.Body).OfType<Border>().Where(b => b.MinWidth == 62 && b.MinHeight == 66).ToList();
                Rect At(FrameworkElement e) => e.TransformToAncestor(host).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
                var box = frames.Count == 1 ? tiles.FindIndex(t => At(t) == At(frames[0])) : -1;
                return (frames.Count, box, tiles.Count);
            }
            void Want(string where, int active)
            {
                var model = ModelOf(s, store, q, run);
                Need(model.SelectedTile == active && s.Live.Snapshot?.ActiveBox == active, where + ": the model selects tile " + model.SelectedTile + ", the entry's box is " + s.Live.Snapshot?.ActiveBox + ", expected " + active + ".");
                var (frames, box, tiles) = Drawn(model);
                Need(frames == 1 && box == active && tiles == 5, where + ": " + frames + " frame(s) around tile " + box + " of " + tiles + ", expected one around " + active + ".");
            }
            var first = s.Live.Snapshot!.ActiveBox!.Value;
            Want("at the start", first);
            q.Press(Id(IslandKeys.Tab), t0, true);
            Want("after Tab", (first + 1) % 5);
            // A typed digit stays in the box; the third digit fills it and the cursor moves on.
            var here = (first + 1) % 5;
            q.Press(Id(F(Key.D4)), t0, true);
            Want("after one digit", here);
            q.Press(Id(F(Key.D5)), t0, true);
            q.Press(Id(F(Key.D6)), t0, true);
            var after = s.Live.Snapshot!.ActiveBox!.Value;
            Need(after != here, "a full box kept the cursor.");
            Want("after the box filled", after);
            // The other formats frame nothing.
            var (mq, _) = Start(s, Seedless(10), Murder());
            mq.Press(IslandKeys.OpenId, t0, true);
            Need(Drawn(ModelOf(s, Murder(), mq, Seedless(10))).Frames == 0, "a Murder entry drew a frame.");
            // The Found card of a Decoder (all boxes whole) frames nothing.
            Need(Drawn(IslandModelOf("found-decoder", IslandScenes().First(x => x.Name == "found-decoder").Input())).Frames == 0, "the Found Decoder card drew a frame.");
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
        // The quick keys type, erase and save a seedless murder code without the REF field taking the focus (the code section has no
        // focus seam left: nothing in it moves the focus).
        ("quick-never-focuses", s =>
        {
            var (q, fake) = Start(s, Seedless(10));
            s.Live.Ref.FocusTo = _ => throw new InvalidOperationException("the REF field moved the focus.");
            var saved = new List<AnswerEntry>();
            s.Live.CodeSaved += saved.Add;
            q.Press(IslandKeys.OpenId, t0, true);
            foreach (var key in new[] { Key.D2, Key.D7, Key.Back, Key.D6, Key.D6 }) Need(q.Press(Id(F(key)), t0, true), key + " was not taken.");
            Need(s.Live.Code.Input?.Code == "266", "the notepad holds '" + s.Live.Code.Input?.Draft + "', not 266.");
            q.Press(Id(IslandKeys.Enter), t0, true);
            Need(saved.Count == 1 && saved[0].Code == "266" && saved[0].IsSeedless, "Enter saved " + string.Join(",", saved.Select(e => e.Code)) + ".");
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
                Need(fake.Held.ContainsKey(IslandKeys.HideId) == want && fake.Held.ContainsKey(IslandKeys.OpenId) == want && fake.Held.ContainsKey(IslandKeys.InfoId) == want && fake.Held.Count == (want ? 3 : 0), scene + ": held [" + Held(fake) + "].");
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
        var shell = Shells.New();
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
        ("switch-island-info-ar", "info-run", "ar-SA"),
        ("switch-island-result-ar", "info-result-end", "ar-SA"),
        // A design other than Klasik switches language whole too (its own bar, chips, the end sheet).
        ("switch-island-design-ar", "strip-ended-result", "ar-SA"),
        ("switch-island-dossier-ar", "dossier-ended-result", "ar-SA"),
    };
    foreach (var (name, scene, language) in gates)
    {
        var make = IslandScenes().First(x => x.Name == scene).Input;
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use(Locales.Turkish);
        var design = IslandDesignOf(scene);
        var (host, pill, _, _) = BuildIsland(IslandModelOf(scene, make()), screen, design);
        UiLanguage.Use(language);
        pill.ApplyLanguage();
        pill.Show(IslandModelOf(scene, make()), animate: false);
        var switched = IslandBytes(host, screen.Scale);
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), switched);

        UiLanguage.Use(language);
        var (direct, _, _, _) = BuildIsland(IslandModelOf(scene, make()), screen, design);
        var reference = IslandBytes(direct, screen.Scale);
        File.WriteAllBytes(Path.Combine(outDir, name + "-ref.png"), reference);
        GateDiffs.Report(switched.AsSpan().SequenceEqual(reference), name);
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

// The widest chord a user can bind as the island's keycaps draw it (Klasik's face at 11 DIP; Şerit, Kapsül and Dosya draw the same face
// at 10): measured over every bindable chord, not named, so the keycap scenes follow a longer key name or a new modifier set.
static class LongChords
{
    static string? island;

    public static string Island => island ??= Measure();

    static string Measure()
    {
        var like = new TextBlock { FontFamily = Art.UiFont, FontSize = 11, FontWeight = FontWeights.Bold };
        System.Windows.Documents.Typography.SetNumeralAlignment(like, FontNumeralAlignment.Tabular);
        return KeysPage.WidestChord(like).Text;
    }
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
    readonly Dictionary<int, (uint Modifiers, uint Key)> chords = new();

    public bool Register(int id, uint modifiers, uint virtualKey)
    {
        var claim = ledger.Check(id, modifiers, virtualKey);
        var ok = claim switch
        {
            HotkeyClaim.Held => true,
            HotkeyClaim.Conflict => false,
            // A keystroke another id holds is refused, like RegisterHotKey on one window (no-repeat is not part of the keystroke).
            _ => !Taken.Contains(virtualKey) && !chords.Any(c => c.Key != id && c.Value.Key == virtualKey && (c.Value.Modifiers & ~0x4000u) == (modifiers & ~0x4000u)),
        };
        if (claim == HotkeyClaim.Free && ok)
        {
            ledger.Add(id, modifiers, virtualKey);
            chords[id] = (modifiers, virtualKey);
            Held[id] = virtualKey;
        }
        Calls.Add((id, modifiers, virtualKey, ok));
        return ok;
    }

    public void Unregister(int id)
    {
        if (ledger.Remove(id))
        {
            Held.Remove(id);
            chords.Remove(id);
        }
    }
}
