using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// PANEL-CHECK: the modifier panel (ModifierPanel) drawn on three screens at the nine anchors HudFit.Place gives (in a box laid out as
// its OverlayWindow is, fitted to the screen's area as IslandHost fits it), in every shape (rows or columns, 1 to 8 per line, sizes 50 to
// 150: the shape sweep, also on 1080p150 and 1080p125), too big for its area (the fit checks), too big only once rounded to device pixels
// (the rounded fit at 150 and 125 %: drawn at 1 unrounded) and with the window clear between and around its plates; PNGs of the default
// anchor (panel-<scene>-<screen>.png, panel-shape-<flow>-<n>-<size>.png, panel-fit-720p100.png). SWITCH-GATE switch-panel-ar and
// switch-panel-columns-ar: a panel shown in Turkish and redrawn after a switch to Arabic equals one shown in Arabic (both drawings are
// checked too: <gate>-tr and <gate>). Writes only into the <outDir> it is given (its scratch assets copy included).

/// <summary>The panel scenes and their checks.</summary>
static class PanelChecks
{
    static readonly (string Name, int Width, int Height, double Scale)[] Screens =
    {
        ("1440p150", 2560, 1440, 1.5), ("720p100", 1280, 720, 1.0), ("4k150", 3840, 2160, 1.5),
    };

    // Two more screens for the shape sweep. Drawn at 100 % the panel rounds to their device pixels: a 1 DIP rim is 2 device pixels at
    // 150 % and 1 at 125 %, a 6 DIP gap 9 and 7.5. Problem checks the lengths inside a panel drawn so with a device pixel per snapped edge
    // at 125 %, where the gap is a fractional pixel count (the rounded slack, a decision in Problem), and its placement strictly.
    static readonly (string Name, int Width, int Height, double Scale)[] SweepScreens =
    {
        ("1080p150", 1920, 1080, 1.5), ("1080p125", 1920, 1080, 1.25),
    };

    static readonly HudAnchor[] Anchors = { HudAnchor.Start, HudAnchor.Center, HudAnchor.End };

    // The start of Problem's message for a window that leaves the area's inset (fit-control waits for it).
    const string FrameOff = "the window frame ";

    // The owner's trial (release2_congo_hard, 2026-12-22): the four modifiers of its log, in log order, as the game's ESC menu named them.
    static readonly string[] Owner = { "MirrorWorld", "Bundle_NPC2", "LimitedItems2", "Bundle_Traps2" };

    /// <summary>
    /// A scene: its name, language, the ids it shows, the art file its scratch assets folder leaves out (null: the real assets), and what
    /// it pins beyond the general checks: the exact labels, every cell the game's art, every label whole, the labels that must trim,
    /// at least one label shrunk below <see cref="ModifierPanel.LabelSize"/>, no word broken even at the floor.
    /// <see cref="LabelOf"/> overrides <see cref="ModifierNames.Text"/> (a label no locale file gives, as an unnamed id shows).
    /// </summary>
    sealed record Scene(string Name, string Language, string[] Ids, string? MissingArt = null, bool Pictures = true)
    {
        public string[]? Exact { get; init; }
        public bool AllArt { get; init; }
        public bool AllWhole { get; init; }
        public int[] Trimmed { get; init; } = Array.Empty<int>();
        public Func<string, string>? LabelOf { get; init; }
        public bool Shrinks { get; init; }
        public bool Unbroken { get; init; }
    }

    static readonly Regex PlusText = new(@"^\+\d+$", RegexOptions.CultureInvariant);

    /// <summary>Runs every panel check; returns the number of BAD lines (each is printed) and DIFF gates.</summary>
    public static int Run(string outDir, string localesFolder)
    {
        var bad = 0;
        var assets = Art.Folder;
        var previousLocales = Art.LocalesFolder;
        Art.LocalesFolder = localesFolder;
        using var perMonitor = DpiScope.PerMonitor();
        try
        {
            UiLanguage.Use(Locales.Turkish);
            var arabic = Locales.All.First(l => l.StartsWith("ar", StringComparison.Ordinal));
            // Distinct art, so every cell of a scene is a different picture.
            var withArt = ModifierIcons.Ids.Where(id => ModifierIcons.For(id).Art is not null && !ModifierNames.IsHidden(id))
                .GroupBy(id => ModifierIcons.For(id).Art).Select(g => g.First()).ToArray();
            string[] Take(int n) => withArt.Take(n).ToArray();
            const string LongId = "GenericFrequencyMatchSecondaryObjective";
            string LongLabel(string id) => id == LongId ? ModifierNames.Display(id) : ModifierNames.Text(id);
            var scenes = new List<Scene>
            {
                new("panel-1", Locales.Turkish, Take(1)),
                new("panel-4", Locales.Turkish, Take(4)),
                new("panel-5", Locales.Turkish, Take(5)),
                new("panel-16", Locales.Turkish, Take(16)),
                new("panel-17", Locales.Turkish, Take(17)),
                new("panel-sample", Locales.Turkish, PreviewData.PanelSample().Select(m => m.Id).ToArray()),
                new("panel-no-art", Locales.Turkish, new[] { "Ultimate2" }),
                new("panel-missing-art", Locales.Turkish, new[] { "BadTrip1", "ColdMines", "PrimeTime" }, ModifierIcons.For("ColdMines").Art),
                new("panel-owner", Locales.Turkish, Owner)
                {
                    Exact = new[] { "AYNA", "ARTAN TEHDİT II", "SINIRLI EŞYA II", "DAHA FAZLA VE ÖLÜMCÜL TUZAKLAR II" }, AllArt = true, AllWhole = true,
                },
                new("panel-owner-en", Locales.English, Owner)
                {
                    Exact = new[] { "MIRROR WORLD", "INCREASED THREAT II", "LIMITED ITEMS II", "MORE & DEADLY TRAPS II" }, AllArt = true, AllWhole = true,
                },
                new("panel-owner-ar", arabic, Owner) { AllArt = true, AllWhole = true },
                // No locale file names it this long; the id in words is what a modifier without a term shows (five lines in a column).
                new("panel-long-label", Locales.Turkish, new[] { LongId, "MirrorWorld" })
                {
                    LabelOf = LongLabel, Trimmed = new[] { 0 },
                },
                // Turkish words wider than the column at 10 DIP: TELEVİZYONLARI (14 letters) and HALÜSİNASYONLAR (15) shrink, never break.
                new("panel-long-words", Locales.Turkish, new[] { "BreakTVs", "PermanentHallucinations", "MirrorWorld", "Bleeding" })
                {
                    AllArt = true, AllWhole = true, Shrinks = true, Unbroken = true,
                },
                // Final fix wave, Minor 1: the real pipeline's longest name needs four lines at 10 DIP: the game's tr-TR HASAR ALMAK TEÇHİZATI
                // DEVRE DIŞI BIRAKIR (BURNING BARREL SECONDARY OBJECTIVE was the other until it got a name, 2026-12-23). It shrinks until three
                // lines hold it whole (panel-long-label keeps the one that still trims at the floor).
                new("panel-long-names", Locales.Turkish, new[] { "DamageDisableRigs" })
                {
                    Exact = new[] { "HASAR ALMAK TEÇHİZATI DEVRE DIŞI BIRAKIR" }, AllWhole = true, Shrinks = true, Unbroken = true,
                },
                // Final fix wave, Minor 3: in Arabic a name flows right to left only when it holds an Arabic letter. No locale file names a
                // modifier in Arabic yet, so one cell borrows an Arabic text of the window (WindowText.MirrorBadge); HALLUCINATIONS? and BURN
                // THE BARRELS (the English fallbacks) flow left to right, the "?" on the right.
                new("panel-flow-ar", arabic, new[] { "MirrorWorld", "PermanentHallucinations", "BurningBarrelSecondaryObjective" })
                {
                    LabelOf = id => id == "MirrorWorld" ? WindowText.MirrorBadge : ModifierNames.Text(id), AllWhole = true,
                },
            };
            // The grid reads left to right in Arabic too; a name flows right to left only with an Arabic letter in it.
            foreach (var name in new[] { "panel-sample", "panel-17" })
                scenes.Add(scenes.First(s => s.Name == name) with { Name = name + "-ar", Language = arabic, Pictures = false });
            foreach (var scene in scenes) bad += RunScene(outDir, assets, scene);
            bad += EmptyCheck();
            bad += SwitchGate(outDir, arabic);
            Scene Named(string name) => scenes.First(s => s.Name == name);
            bad += ShapeSweep(outDir, Named("panel-16"), Named("panel-sample"), Named("panel-17"), Named("panel-sample-ar"));
            // A column of eight cells as tall as a cell gets (the long label's three lines), then the game's art.
            var fit = new Scene("panel-fit", Locales.Turkish, new[] { LongId }.Concat(Take(7)).ToArray()) { LabelOf = LongLabel };
            bad += FitChecks(outDir, fit, Named("panel-16"));
            bad += RoundedFit(Named("panel-16"));
            bad += GapsControl(Named("panel-sample"));
            bad += WordsControl();
            foreach (var language in Locales.All) bad += WordsSweep(language);
            bad += RivalChecks.Run(outDir);
        }
        finally
        {
            Art.Folder = assets;
            Art.LocalesFolder = previousLocales;
            UiLanguage.Use(Locales.Turkish);
        }
        return bad;
    }

    // An empty list after a full panel (one modifier over the capacity, so a "+N" cell too): a collapsed body with no plate and no cell, a
    // natural size of 0 x 0 and one raise of 0 x 0.
    static int EmptyCheck()
    {
        var panel = new ModifierPanel();
        Size? raised = null;
        var raisedCount = 0;
        panel.ExtentChanged += size => { raised = size; raisedCount++; };
        var sample = PreviewData.PanelSample();
        panel.Show(Enumerable.Range(0, PanelGrid.Capacity + 1).Select(i => sample[i % sample.Count]).ToArray(), HudAnchor.Start, HudAnchor.End);
        panel.Show(Array.Empty<IslandModifier>(), HudAnchor.Start, HudAnchor.End);
        string? problem = null;
        if (panel.Body.Visibility == Visibility.Visible) problem = "the body shows for no modifiers";
        else if (panel.Plates.Count != 0 || Descendants<FrameworkElement>(panel.Body).Any()) problem = "the body still holds " + panel.Plates.Count + " plates";
        else if (panel.Arrangement is not { Shown: 0, Plus: 0 } || panel.Arrangement.Lines.Count != 0) problem = "the arrangement still shows " + panel.Arrangement?.Shown + " cells";
        else if (panel.Natural != new Size(0, 0)) problem = "the natural size is " + panel.Natural + " for no modifiers";
        else if (raisedCount != 2 || raised != new Size(0, 0)) problem = "ExtentChanged gave " + raised + " (" + raisedCount + " raises) for an empty list";
        return Report(problem, "panel-empty", "-", "-");
    }

    // The control of the broken-word check: the label of TELEVİZYONLARI KIR as the panel drew it before the shrink (fixed 10 DIP) must be
    // seen as broken. Its line count alone could not tell (TELEVİZYONLA / RI KIR and TELEVİZYONLARI / KIR are both two lines), so the
    // check compares the lines' texts under Wrap and WrapWithOverflow.
    static int WordsControl()
    {
        UiLanguage.Use(Locales.Turkish);
        var label = ModifierNames.Text("BreakTVs");
        var block = LabelBlock(label);
        string? problem = null;
        if (block is null) problem = "the panel drew no label for BreakTVs";
        else
        {
            var wrap = LineTexts(block, ModifierPanel.LabelSize, TextWrapping.Wrap);
            var overflow = LineTexts(block, ModifierPanel.LabelSize, TextWrapping.WrapWithOverflow);
            if (!Broken(block, ModifierPanel.LabelSize)) problem = "'" + label + "' at " + ModifierPanel.LabelSize + " DIP was not seen as broken (" + string.Join(" / ", wrap) + ")";
            else if (!(block.FontSize < ModifierPanel.LabelSize)) problem = "the panel draws '" + label + "' at " + block.FontSize + " DIP, no smaller than " + ModifierPanel.LabelSize;
            else Console.WriteLine("PANEL-CHECK ok words-control '" + label + "' at " + ModifierPanel.LabelSize + " DIP: Wrap " + string.Join(" / ", wrap) + " (" + wrap.Count
                + " lines), WrapWithOverflow " + string.Join(" / ", overflow) + " (" + overflow.Count + " lines); the panel draws it at " + block.FontSize + " DIP");
        }
        if (problem is not null) Console.WriteLine("PANEL-CHECK BAD words-control " + problem);
        return problem is null ? 0 : 1;
    }

    // Every modifier the table names and the panel shows, its label in <language> as the panel draws it: a size in the allowed steps, no
    // word broken and at most LabelLines lines above the floor, and a shrink only where the next size up would break a word or need more
    // lines. Informational: how many labels shrank, how many reached the floor with a word still broken, and which still trim (more lines
    // than LabelLines at the floor: an ellipsis ends them), by id.
    static int WordsSweep(string language)
    {
        UiLanguage.Use(language);
        var ids = ModifierIcons.Ids.Where(id => !ModifierNames.IsHidden(id)).ToArray();
        const int capacity = PanelGrid.Capacity;
        int labels = 0, shrank = 0, floorBroken = 0;
        var trimmed = new List<string>();
        var problems = new List<string>();
        for (var start = 0; start < ids.Length; start += capacity)
        {
            var shown = ids.Skip(start).Take(capacity).ToArray();
            var panel = new ModifierPanel();
            panel.Show(shown.Select(id => new IslandModifier(id, ModifierNames.Text(id))).ToArray(), HudAnchor.Start, HudAnchor.Start);
            var blocks = Descendants<TextBlock>(panel.Body).Where(t => !PlusText.IsMatch(t.Text)).ToArray();
            for (var i = 0; i < blocks.Length; i++)
            {
                var block = blocks[i];
                labels++;
                if (SizeProblem(block) is { } problem) problems.Add(problem);
                if (block.FontSize < ModifierPanel.LabelSize) shrank++;
                if (block.FontSize <= ModifierPanel.LabelFloor && Broken(block, block.FontSize)) floorBroken++;
                if (NaturalLines(block, block.FontSize) > ModifierPanel.LabelLines) trimmed.Add(i < shown.Length ? shown[i] : block.Text);
            }
        }
        if (labels != ids.Length) problems.Add(labels + " labels for " + ids.Length + " ids");
        Console.WriteLine("PANEL-CHECK " + (problems.Count == 0 ? "ok" : "BAD") + " words-sweep " + language + " " + labels + " labels, " + shrank + " shrank, "
            + floorBroken + " at the floor with a broken word, " + trimmed.Count + " trimmed" + (trimmed.Count == 0 ? "" : " (" + string.Join(", ", trimmed) + ")")
            + (problems.Count == 0 ? "" : ": " + string.Join("; ", problems)));
        UiLanguage.Use(Locales.Turkish);
        return problems.Count == 0 ? 0 : 1;
    }

    // A label's size rule: one of 10, 9.5 .. 8; above the floor no word broken and at most LabelLines lines; below 10 only because the next
    // size up breaks a word or needs more than LabelLines lines.
    static string? SizeProblem(TextBlock block)
    {
        var size = block.FontSize;
        var steps = (ModifierPanel.LabelSize - size) / ModifierPanel.LabelStep;
        if (size < ModifierPanel.LabelFloor - 1e-9 || size > ModifierPanel.LabelSize + 1e-9 || Math.Abs(steps - Math.Round(steps)) > 1e-9)
            return "'" + block.Text + "' is drawn at " + size + " DIP, not a step from " + ModifierPanel.LabelSize + " to " + ModifierPanel.LabelFloor;
        if (size > ModifierPanel.LabelFloor + 1e-9 && Broken(block, size))
            return "'" + block.Text + "' at " + size + " DIP breaks a word: " + string.Join(" / ", LineTexts(block, size, TextWrapping.Wrap));
        if (size > ModifierPanel.LabelFloor + 1e-9 && NaturalLines(block, size) > ModifierPanel.LabelLines)
            return "'" + block.Text + "' at " + size + " DIP needs " + NaturalLines(block, size) + " lines, more than " + ModifierPanel.LabelLines;
        var up = size + ModifierPanel.LabelStep;
        if (size < ModifierPanel.LabelSize - 1e-9 && !Broken(block, up) && NaturalLines(block, up) <= ModifierPanel.LabelLines)
            return "'" + block.Text + "' shrank to " + size + " DIP though " + up + " breaks no word and needs at most " + ModifierPanel.LabelLines + " lines";
        return null;
    }

    // The label as the panel draws it for one modifier (a one-cell panel in the active language).
    static TextBlock? LabelBlock(string label)
    {
        var panel = new ModifierPanel();
        panel.Show(new[] { new IslandModifier("BreakTVs", label) }, HudAnchor.Start, HudAnchor.Start);
        return Descendants<TextBlock>(panel.Body).FirstOrDefault();
    }

    // The owner's panel on 1440p150, at the default anchor and shape, and in two columns at 125 % at the bottom right: drawn in Turkish,
    // the language switched to Arabic and the panel drawn again (as IslandHost does on its next tick: the same shape and room), against the
    // same panel drawn in Arabic from the start. The same PNG bytes, or DIFF.
    static int SwitchGate(string outDir, string arabic) =>
        Gate(outDir, arabic, "switch-panel-ar", PanelShape.Default, HudAnchor.Start, HudAnchor.End)
        + Gate(outDir, arabic, "switch-panel-columns-ar", new PanelShape(125, 2, PanelFlow.Columns), HudAnchor.End, HudAnchor.End);

    static int Gate(string outDir, string arabic, string name, PanelShape shape, HudAnchor h, HudAnchor v)
    {
        var screen = Screens[0];
        var scene = new Scene(name, Locales.Turkish, Owner);
        UiLanguage.Use(Locales.Turkish);
        var (turkish, host, panel) = Check(Modifiers(scene), screen, h, v, scene, shape);
        var bad = Report(turkish, name + "-tr", screen.Name, AnchorName(h, v));
        UiLanguage.Use(arabic);
        panel.Show(Modifiers(scene), h, v, shape, new Size(screen.Width / screen.Scale, screen.Height / screen.Scale));
        var switched = Bytes(host, screen.Scale);
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), switched);
        var (problem, direct, _) = Check(Modifiers(scene), screen, h, v, scene with { Language = arabic }, shape);
        bad += Report(problem, name, screen.Name, AnchorName(h, v));
        var reference = Bytes(direct, screen.Scale);
        File.WriteAllBytes(Path.Combine(outDir, name + "-ref.png"), reference);
        UiLanguage.Use(Locales.Turkish);
        var same = switched.AsSpan().SequenceEqual(reference);
        Console.WriteLine("SWITCH-GATE " + (same ? "same" : "DIFF") + " " + name);
        return bad + (same ? 0 : 1);
    }

    // Every shape over the scenes that fill a panel (16 cells, 17 with "+2", the sample's 6 and its Arabic copy): rows and columns, 1 to 8
    // per line, sizes 50, 100 and 150 at five anchors on 1440p150, 720p100, 1080p150 and 1080p125 (the Arabic sample on 1440p150 only),
    // and 75 and 125 at the default anchor on 1440p150. Each failure prints its line, the sweep one count line;
    // panel-shape-<flow>-<n>-<size>.png draws four shapes of the sample at the default anchor on 1440p150.
    static int ShapeSweep(string outDir, Scene full, Scene sample, Scene over, Scene sampleArabic)
    {
        const HudAnchor S = HudAnchor.Start, C = HudAnchor.Center, E = HudAnchor.End;
        var five = new[] { (S, S), (C, C), (E, E), (S, E), (E, S) };
        var pictures = new[] { "rows-4-100", "columns-4-100", "rows-2-150", "columns-3-50" };
        var runs = new List<(Scene Scene, (string Name, int Width, int Height, double Scale) Screen, int[] Sizes, (HudAnchor, HudAnchor)[] At)>();
        foreach (var scene in new[] { full, sample, over })
        {
            foreach (var screen in new[] { Screens[0], Screens[1] }.Concat(SweepScreens)) runs.Add((scene, screen, new[] { 50, 100, 150 }, five));
        }
        runs.Add((sampleArabic, Screens[0], new[] { 50, 100, 150 }, five));
        foreach (var scene in new[] { full, sample, over, sampleArabic }) runs.Add((scene, Screens[0], new[] { 75, 125 }, new[] { (S, E) }));
        int all = 0, failed = 0;
        foreach (var (scene, screen, sizes, at) in runs)
        {
            UiLanguage.Use(scene.Language);
            var modifiers = Modifiers(scene);
            foreach (var flow in new[] { PanelFlow.Rows, PanelFlow.Columns })
                for (var perRow = PanelGrid.PerRowLeast; perRow <= PanelGrid.PerRowMost; perRow++)
                    foreach (var size in sizes)
                        foreach (var (h, v) in at)
                        {
                            var shape = new PanelShape(size, perRow, flow);
                            var (problem, host, _) = Check(modifiers, screen, h, v, scene, shape);
                            all++;
                            if (problem is not null)
                            {
                                failed++;
                                Report(problem, scene.Name + "." + ShapeName(shape), screen.Name, AnchorName(h, v));
                            }
                            if (scene.Name == sample.Name && screen.Name == Screens[0].Name && (h, v) == (S, E) && pictures.Contains(ShapeName(shape)))
                            {
                                var file = "panel-shape-" + ShapeName(shape) + ".png";
                                File.WriteAllBytes(Path.Combine(outDir, file), Bytes(host, screen.Scale));
                                Console.WriteLine(file);
                            }
                        }
        }
        UiLanguage.Use(Locales.Turkish);
        Console.WriteLine("PANEL-CHECK " + (failed == 0 ? "ok" : "BAD") + " shape-sweep " + (all - failed) + "-of-" + all);
        return failed == 0 ? 0 : failed + 1;
    }

    // A panel too big for its area at its size is drawn smaller, every cell kept: a column of eight 80 DIP cells is 696 DIP tall at 100 %,
    // 1044 at 150 %, and 1440p150 leaves 928 of its 960 (the 14 DIP inset and PanelFit's slack), so it is drawn at 928 / 696; sixteen rows of
    // one at 150 % fit 720p100 only below 100 % (panel-fit-720p100.png). The control: the same column shown with no room to fit must be
    // caught off the inset.
    static int FitChecks(string outDir, Scene fit, Scene full)
    {
        var bad = 0;
        var columns8 = new PanelShape(150, 8, PanelFlow.Columns);
        UiLanguage.Use(fit.Language);
        var (problem, _, panel) = Check(Modifiers(fit), Screens[0], HudAnchor.Start, HudAnchor.End, fit, columns8);
        if (problem is null && Math.Abs(panel.Natural.Height - 696) > 1) problem = "the column is " + panel.Natural.Height + " DIP tall at 100 %, not 696";
        else if (problem is null && Math.Abs(panel.Scale - 928.0 / 696) > 1e-9) problem = "the panel is drawn at " + panel.Scale + ", not 928 / 696 (" + 928.0 / 696 + ")";
        else if (problem is null && Cells(panel) != 8) problem = Cells(panel) + " cells drawn, not 8";
        bad += Line(problem, "fit-1440p150-columns-8-150", problem is null ? "natural " + panel.Natural + ", drawn at " + panel.Scale : "");

        UiLanguage.Use(full.Language);
        var rows1 = new PanelShape(150, 1, PanelFlow.Rows);
        var (tallProblem, tallHost, tall) = Check(Modifiers(full), Screens[1], HudAnchor.Start, HudAnchor.End, full, rows1);
        if (tallProblem is null && !(tall.Scale < 1)) tallProblem = "the panel is drawn at " + tall.Scale + ", not below 1";
        else if (tallProblem is null && Cells(tall) != 16) tallProblem = Cells(tall) + " cells drawn, not 16";
        bad += Line(tallProblem, "fit-720p100-rows-1-150", tallProblem is null ? "natural " + tall.Natural + ", drawn at " + tall.Scale : "");
        File.WriteAllBytes(Path.Combine(outDir, "panel-fit-720p100.png"), Bytes(tallHost, Screens[1].Scale));
        Console.WriteLine("panel-fit-720p100.png");

        UiLanguage.Use(fit.Language);
        var (unfitted, _, _) = Check(Modifiers(fit), Screens[0], HudAnchor.Start, HudAnchor.End, fit, columns8, fitted: false);
        var seen = unfitted?.StartsWith(FrameOff, StringComparison.Ordinal) == true;
        bad += Line(seen ? null : "the unfitted column was not caught off the inset (" + (unfitted ?? "no problem") + ")", "fit-control", seen ? unfitted! : "");
        UiLanguage.Use(Locales.Turkish);
        return bad;
    }

    // A panel whose unrounded size just fits at 100 %, on a screen of 1920 x 1080 device pixels but for one side, only as long as the
    // panel's unrounded side plus the inset and PanelFit's slack, to the device pixel. Drawn at 100 % it rounds: at 150 % each plate's 1 DIP
    // rim takes 2 device pixels (4/3 DIP), so sixteen cells in rows of two (eight plates) grow taller than that room; at 125 % the same
    // rows come out a little shorter (a rim is one device pixel, 0.8 DIP) and still fit, while a row of five 76 DIP cells (522.5 device
    // pixels of design) draws 524 wide and outgrows a room as wide as the unrounded row. Where its rounded body outgrows the room the panel
    // draws at 1 unrounded, where it fits rounded; Check pins the rest (the inset, the scale and rounding rules, the plates).
    static int RoundedFit(Scene full)
    {
        var bad = 0;
        UiLanguage.Use(full.Language);
        var modifiers = Modifiers(full);
        foreach (var (scale, perRow, wide, grows) in new[] { (1.5, 2, false, true), (1.25, 2, false, false), (1.25, 5, true, true) })
        {
            var shape = new PanelShape(HudSize.Default, perRow, PanelFlow.Rows);
            // Drawn with no room it rounds at 1: its unrounded size and its rounded body.
            var free = RoundedAt100(modifiers, ("free", 1920, 1080, scale), HudAnchor.Start, HudAnchor.End, full, shape);
            var (natural, rounded) = (free.Natural, free.Body.DesiredSize);
            int Tight(double side) => (int)Math.Ceiling((side + 2 * HudFit.Edge + PanelFit.Slack) * scale - 1e-9);
            var (width, height) = wide ? (Tight(natural.Width), 1080) : (1920, Tight(natural.Height));
            var (areaW, areaH) = (width / scale, height / scale);
            var name = "fit-rounded-" + (int)(scale * 100) + (wide ? "-wide-" : "-tight-") + ShapeName(shape);
            var roundedFits = PanelFit.Scale((rounded.Width, rounded.Height), (areaW, areaH), 1) == 1;
            var (problem, _, panel) = Check(modifiers, (name, width, height, scale), HudAnchor.Start, HudAnchor.End, full, shape);
            if (problem is null && PanelFit.Scale((natural.Width, natural.Height), (areaW, areaH), 1) != 1)
                problem = "the unrounded body " + natural + " does not fit at 1: the area is too small for the check";
            else if (problem is null && roundedFits == grows)
                problem = "the rounded body " + rounded + (roundedFits ? " fits at 1: the area leaves too much room" : " does not fit at 1: the area leaves too little room") + " for the check";
            else if (problem is null && (panel.Scale != 1 || panel.UseLayoutRounding != roundedFits))
                problem = "the panel draws at " + panel.Scale + (panel.UseLayoutRounding ? " rounded" : " unrounded") + " though its rounded body " + rounded
                    + (roundedFits ? " fits" : " does not fit") + " at 1";
            bad += Line(problem, name, problem is null
                ? "area " + areaW + " x " + areaH + ", natural " + natural + ", rounded " + rounded + ", drawn at " + panel.Scale + (panel.UseLayoutRounding ? " rounded" : " unrounded")
                : "");
        }
        UiLanguage.Use(Locales.Turkish);
        return bad;
    }

    // The control of the transparent gaps: the sample in rows of two (three plates, two gaps) with a black body must be seen in its gaps.
    static int GapsControl(Scene sample)
    {
        UiLanguage.Use(sample.Language);
        var screen = Screens[0];
        var (problem, host, panel) = Check(Modifiers(sample), screen, HudAnchor.Start, HudAnchor.End, sample, new PanelShape(HudSize.Default, 2, PanelFlow.Rows));
        string? gaps = null;
        if (problem is null)
        {
            ((Grid)panel.Body).Background = Brushes.Black;
            gaps = GapProblem(panel, host, screen.Scale);
        }
        UiLanguage.Use(Locales.Turkish);
        var ok = problem is null && gaps is not null;
        return Line(ok ? null : problem is not null ? "the sample itself fails: " + problem : "a black body was not seen between the plates", "gaps-control", gaps ?? "");
    }

    // One named line of the fit and gap checks: ok with what it saw, or BAD with the problem.
    static int Line(string? problem, string name, string seen)
    {
        Console.WriteLine("PANEL-CHECK " + (problem is null ? "ok " + name + (seen.Length == 0 ? "" : " " + seen) : "BAD " + name + " " + problem));
        return problem is null ? 0 : 1;
    }

    // The cells the panel's plates hold.
    static int Cells(ModifierPanel panel) => panel.Plates.Sum(p => (p.Child as Panel)?.Children.Count ?? 0);

    static string ShapeName(PanelShape shape) => (shape.Flow == PanelFlow.Columns ? "columns" : "rows") + "-" + shape.PerRow + "-" + shape.Size;

    static string AnchorName(HudAnchor h, HudAnchor v) => h.ToString().ToLowerInvariant() + "-" + v.ToString().ToLowerInvariant();

    static int Report(string? problem, string scene, string screen, string anchor)
    {
        Console.WriteLine("PANEL-CHECK " + (problem is null ? "ok" : "BAD") + " " + scene + " " + screen + " " + anchor + (problem is null ? "" : " " + problem));
        return problem is null ? 0 : 1;
    }

    // The scene's modifiers with their labels in the active language.
    static IslandModifier[] Modifiers(Scene scene) =>
        scene.Ids.Select(id => new IslandModifier(id, (scene.LabelOf ?? ModifierNames.Text)(id))).ToArray();

    static int RunScene(string outDir, string assets, Scene scene)
    {
        var bad = 0;
        var useAssets = assets;
        if (scene.MissingArt is { } missing) useAssets = Scratch(outDir, assets, missing);
        try
        {
            Art.Folder = useAssets;
            UiLanguage.Use(scene.Language);
            var modifiers = Modifiers(scene);
            foreach (var screen in Screens)
                foreach (var h in Anchors)
                    foreach (var v in Anchors)
                    {
                        var isDefault = h == HudAnchor.Start && v == HudAnchor.End;
                        var (problem, host, _) = Check(modifiers, screen, h, v, scene);
                        bad += Report(problem, scene.Name, screen.Name, AnchorName(h, v));
                        if (scene.Pictures && isDefault)
                        {
                            var file = scene.Name + "-" + screen.Name + ".png";
                            File.WriteAllBytes(Path.Combine(outDir, file), Bytes(host, screen.Scale));
                            Console.WriteLine(file);
                        }
                    }
        }
        finally
        {
            Art.Folder = assets;
            UiLanguage.Use(Locales.Turkish);
        }
        return bad;
    }

    // A copy of the assets' fonts and art without one art file: the panel must draw a fallback cell for it. Under <outDir>.
    static string Scratch(string outDir, string assets, string missingArt)
    {
        var root = Path.Combine(outDir, "panel-missing-assets");
        if (Directory.Exists(root)) Directory.Delete(root, true);
        Directory.CreateDirectory(Path.Combine(root, "art"));
        Directory.CreateDirectory(Path.Combine(root, "fonts"));
        foreach (var file in Directory.EnumerateFiles(Path.Combine(assets, "fonts")))
            File.Copy(file, Path.Combine(root, "fonts", Path.GetFileName(file)));
        foreach (var file in Directory.EnumerateFiles(Path.Combine(assets, "art")))
            if (!Path.GetFileNameWithoutExtension(file).Equals(missingArt, StringComparison.OrdinalIgnoreCase))
                File.Copy(file, Path.Combine(root, "art", Path.GetFileName(file)));
        return root;
    }

    // The panel shown as IslandHost shows it (the shape, the screen's area in DIPs as the room it fits in; with <fitted> false no room) in a
    // box laid out as its OverlayWindow is, then Problem and, on 1440p150 at the default anchor, GapProblem.
    static (string? Problem, Grid Host, ModifierPanel Panel) Check(IslandModifier[] modifiers, (string Name, int Width, int Height, double Scale) screen, HudAnchor h, HudAnchor v, Scene scene,
        PanelShape? shape = null, bool fitted = true)
    {
        shape ??= PanelShape.Default;
        var areaW = screen.Width / screen.Scale;
        var areaH = screen.Height / screen.Scale;
        var host = new Grid { Width = areaW, Height = areaH, Background = Hex("#26352B") };
        Art.Apply(host.Resources);
        var panel = new ModifierPanel();
        var place = new HudPlace(Value(h), Value(v));
        // The panel's window, laid out as OverlayWindow lays it out: sized and placed by OverlayWindow.FrameOf, the body aligned in it
        // by the place's anchors. Where the body must end up is read from HudFit's own DIP overload.
        OverlayWindow.Align(panel.Body, place);
        var window = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var area = new ScreenRect(0, 0, screen.Width, screen.Height);
        Size extent = default;
        var raises = 0;
        (double Left, double Top) at = default;
        Rect frame = default;
        panel.ExtentChanged += size =>
        {
            extent = size;
            raises++;
            at = HudFit.Place(0, 0, areaW, areaH, place, size.Width, size.Height, HudFit.Edge);
            frame = OverlayWindow.FrameOf(area, screen.Scale, place, size);
            window.Width = frame.Width;
            window.Height = frame.Height;
            window.Margin = new Thickness(frame.Left, frame.Top, 0, 0);
        };
        host.Children.Add(window);
        window.Children.Add(panel);
        // The DPI goes onto the finished tree, the panel's template built (a root set to the DPI it has already pushes nothing): once to
        // another value, then to the screen's. What Show adds later takes its parent's DPI, as in the app (DpiScope.PerMonitor).
        LayOut(host);
        VisualTreeHelper.SetRootDpi(host, new DpiScale(screen.Scale + 1, screen.Scale + 1));
        VisualTreeHelper.SetRootDpi(host, new DpiScale(screen.Scale, screen.Scale));
        panel.Show(modifiers, place.Horizontal, place.Vertical, shape, fitted ? new Size(areaW, areaH) : null);
        LayOut(host);
        // Drawn at 1 unrounded: the panel found its rounded body too big for the room. Problem checks that against the same panel drawn by
        // Check with no room, rounded at 1.
        Size? rounded = fitted && panel.Scale == 1 && !panel.UseLayoutRounding ? RoundedAt100(modifiers, screen, h, v, scene, shape).Body.DesiredSize : null;
        var problem = DpiScope.Stray(panel, screen.Scale) is Visual stray
            ? "the harness laid " + stray.GetType().Name + " out at DPI " + VisualTreeHelper.GetDpi(stray).DpiScaleX + ", not the screen's " + screen.Scale
            : Problem(panel, host, modifiers, areaW, areaH, place, shape, extent, raises, at, frame, scene, rounded);
        if (problem is null && screen.Name == Screens[0].Name && h == HudAnchor.Start && v == HudAnchor.End) problem = GapProblem(panel, host, screen.Scale);
        return (problem, host, panel);
    }

    // The panel drawn by Check at 100 % with no room on the screen, so rounded to its device pixels (its problem, a window off the inset
    // where the rounded body is too big, is not this drawing's concern).
    static ModifierPanel RoundedAt100(IslandModifier[] modifiers, (string Name, int Width, int Height, double Scale) screen, HudAnchor h, HudAnchor v,
        Scene scene, PanelShape shape)
    {
        var (_, _, free) = Check(modifiers, screen, h, v, scene, shape with { Size = HudSize.Default }, fitted: false);
        if (free.Scale != 1 || !free.UseLayoutRounding || DpiScope.Stray(free, screen.Scale) is not null)
            throw new InvalidOperationException("the panel drawn with no room is not rounded at 1 at DPI " + screen.Scale);
        return free;
    }

    static double Value(HudAnchor anchor) => anchor switch { HudAnchor.Start => 0, HudAnchor.Center => 0.5, _ => 1 };

    // A panel as Check drew it: raised once with the body's size, the grid PanelGrid gives for its count, shape and anchors, its window
    // inside the area's inset, the scale PanelFit gives for its unrounded size, rounded to device pixels exactly when drawn at 1 with a
    // rounded body that fits the room (drawn at 1 unrounded, its <rounded> body read with no room must not fit), the body where HudFit puts
    // it, one plate per line (each hugging its cells, the gap between neighbours, aligned across by the line anchor), then each cell's icon
    // and label. An own-DIP constant is drawn times the panel's scale; a plate's own size is read in its own DIPs.
    static string? Problem(ModifierPanel panel, Grid host, IslandModifier[] modifiers, double areaW, double areaH, HudPlace place, PanelShape shape,
        Size extent, int raises, (double Left, double Top) at, Rect frame, Scene scene, Size? rounded)
    {
        if (raises != 1) return "ExtentChanged was raised " + raises + " times for one Show";
        var body = panel.Body;
        if (Math.Abs(extent.Width - body.DesiredSize.Width) > 0.01 || Math.Abs(extent.Height - body.DesiredSize.Height) > 0.01)
            return "ExtentChanged said " + extent + ", the body's size is " + body.DesiredSize;
        if (panel.Arrangement is not { } grid) return "the panel has no arrangement";
        var want = PanelGrid.Of(modifiers.Length, shape.PerRow, shape.Flow, place.Horizontal, place.Vertical);
        if (grid.Shown != want.Shown || grid.Plus != want.Plus || grid.Columns != want.Columns || grid.LineAlign != want.LineAlign || !grid.Lines.SequenceEqual(want.Lines))
            return "the panel's grid is " + GridText(grid) + ", PanelGrid.Of gives " + GridText(want);
        const double Edge = HudFit.Edge;
        // The window (the extent in whole device pixels with two to spare) stays inside the inset: a panel too big for the area is drawn smaller.
        if (frame.Left < Edge - 1e-6 || frame.Top < Edge - 1e-6 || frame.Right > areaW - Edge + 1e-6 || frame.Bottom > areaH - Edge + 1e-6)
            return FrameOff + frame + " is not " + Edge + " DIP inside the " + areaW + " x " + areaH + " area (the panel drawn at " + panel.Scale + ")";
        var fit = PanelFit.Scale((panel.Natural.Width, panel.Natural.Height), (areaW, areaH), shape.Factor);
        if (Math.Abs(panel.Scale - fit) > 1e-12 || panel.Scale > shape.Factor)
            return "the panel is drawn at " + panel.Scale + ", PanelFit gives " + fit + " for " + panel.Natural + " at " + shape.Factor;
        var s = panel.Scale;
        // Rounding: drawn at 1 the panel snaps to device pixels unless its rounded body outgrows the room PanelFit leaves, where it draws at 1
        // unrounded (its unrounded size, which the fit read, fits); scaled it never rounds.
        var rounds = panel.UseLayoutRounding;
        if (panel.SnapsToDevicePixels != rounds) return "the panel rounds its layout " + rounds + " but snaps to device pixels " + panel.SnapsToDevicePixels;
        if (s != 1 && rounds) return "drawn at " + s + " the panel rounds to device pixels";
        if (s == 1 && rounds && PanelFit.Scale((extent.Width, extent.Height), (areaW, areaH), 1) < 1)
            return "drawn at 1 the rounded body " + extent + " outgrows the room PanelFit leaves (" + panel.Natural + " unrounded): it should draw unrounded";
        if (s == 1 && !rounds)
        {
            if (rounded is not { } r) return "drawn at 1 unrounded with no rounded body read to check it by";
            if (PanelFit.Scale((r.Width, r.Height), (areaW, areaH), 1) == 1) return "drawn at 1 unrounded though its rounded body " + r + " fits the room PanelFit leaves";
        }

        var box = BoundsIn(body, host);
        if (Math.Abs(box.Width - extent.Width) > 0.5 || Math.Abs(box.Height - extent.Height) > 0.5)
            return "the body is " + box.Width + " x " + box.Height + ", ExtentChanged said " + extent;
        if (Math.Abs(box.Left - at.Left) > 0.5 || Math.Abs(box.Top - at.Top) > 0.5) return "the body is at " + box.Left + "," + box.Top + ", HudFit.Place said " + at;
        if (box.Left < Edge - 0.5 || box.Top < Edge - 0.5 || box.Right > areaW - Edge + 0.5 || box.Bottom > areaH - Edge + 0.5)
            return "the body " + box + " is not " + Edge + " DIP inside the " + areaW + " x " + areaH + " area";
        // The anchor: the body touches the inset on its anchored side (centred: its middle is the area's).
        if (place.Horizontal == HudAnchor.Start && Math.Abs(box.Left - Edge) > 0.5) return "a left anchor is not at the inset";
        if (place.Horizontal == HudAnchor.End && Math.Abs(box.Right - (areaW - Edge)) > 0.5) return "a right anchor is not at the inset";
        if (place.Horizontal == HudAnchor.Center && Math.Abs(box.Left + box.Width / 2 - areaW / 2) > 0.5) return "a centre anchor is not centred";
        if (place.Vertical == HudAnchor.Start && Math.Abs(box.Top - Edge) > 0.5) return "a top anchor is not at the inset";
        if (place.Vertical == HudAnchor.End && Math.Abs(box.Bottom - (areaH - Edge)) > 0.5) return "a bottom anchor is not at the inset";
        if (place.Vertical == HudAnchor.Center && Math.Abs(box.Top + box.Height / 2 - areaH / 2) > 0.5) return "a middle anchor is not centred";

        // Drawn at 100 % the panel rounds to whole device pixels (UseLayoutRounding): at 150 % a DIP length may land up to one device pixel
        // off its DIP value (0.5 DIP at 100 %, where nothing rounds). Scaled it lays itself out unrounded; the slack still grows with the
        // scale, as a length drawn does.
        var pixel = VisualTreeHelper.GetDpi(host).DpiScaleX;
        var slack = (pixel > 1 ? 1 / pixel + 1e-6 : 0.5) * Math.Max(1, s);
        // Decision (hardening B, the rounded slack): drawn rounded on a screen where the panel's 6 DIP gap is not a whole number of device
        // pixels (125 %: 7.5; at 150 % it is 9 and the slack above holds), each edge in the panel snaps to a device pixel on its own, so a
        // length between two edges (a gap, a position across, the padding at a plate's end) may be off its DIP value by a device pixel for
        // each edge, and a plate's length along its line by one for each cell it holds: the 6 DIP gap draws as 7 to 9 device pixels, and a
        // row of five cells, 522.5 device pixels of design, draws 524. That unevenness is accepted: crisp one-pixel rims on 1080p at 125 %,
        // the most common laptop screen, are worth more than exact gaps. A single element's own size and place (a cell's at its line's
        // start, a row's height, an icon's top and centring, the label's gap under its icon) and a one-cell plate keep the slack above, and
        // the placement rules above (the window inside the inset, the scale and rounding rules, the body where HudFit.Place puts it, the
        // anchored edge) stay strict.
        var snapped = rounds && ModifierPanel.Gap * pixel != Math.Round(ModifierPanel.Gap * pixel);
        var between = snapped ? 2 / pixel + 1e-6 : slack;
        double Along(int cells) => snapped && cells > 1 ? cells / pixel + 1e-6 : slack;

        // The body: a clear grid holding one clear stack of the plates in drawing order (the window stays clear between and around them).
        if (body.Visibility != Visibility.Visible) return "the body is collapsed";
        if (body is not Grid { Background: null } clearBody || clearBody.Children.Count != 1 || clearBody.Children[0] is not StackPanel { Background: null } lines)
            return "the body is not a clear grid holding one clear stack of plates";
        var plates = panel.Plates;
        if (plates.Count != grid.Lines.Count || lines.Children.Count != plates.Count || !lines.Children.OfType<Border>().SequenceEqual(plates))
            return "the body holds " + lines.Children.Count + " plates, the panel names " + plates.Count + ", the grid has " + grid.Lines.Count + " lines";
        if (lines.Orientation != (grid.Columns ? Orientation.Horizontal : Orientation.Vertical))
            return "the plates do not stack " + (grid.Columns ? "side by side" : "one under the other");

        // Each plate: the panel's look, its line's cells in order, named by their modifiers (the "+N" the last cell when there are more).
        var overflow = modifiers.Length > PanelGrid.Capacity;
        var plusText = "+" + (modifiers.Length - (PanelGrid.Capacity - 1));
        var ordered = new FrameworkElement[grid.Shown];
        var stacks = new StackPanel[plates.Count];
        for (var i = 0; i < plates.Count; i++)
        {
            var plate = plates[i];
            if (plate.Background is not SolidColorBrush { Color: var ground } || ground != Color.FromArgb(0xB8, 0, 0, 0)
                || plate.BorderBrush is not SolidColorBrush { Color: var rim } || rim != Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF)
                || plate.BorderThickness != new Thickness(ModifierPanel.Rim) || plate.CornerRadius != new CornerRadius(12)
                || plate.Padding != new Thickness(ModifierPanel.Inset) || plate.FlowDirection != FlowDirection.LeftToRight)
                return "plate " + i + " is not the panel's plate (" + plate.Background + ", " + plate.BorderBrush + ", " + plate.BorderThickness + ", " + plate.CornerRadius
                    + ", " + plate.Padding + ", " + plate.FlowDirection + ")";
            var line = grid.Lines[i];
            if (plate.Child is not StackPanel stack || stack.Orientation != (grid.Columns ? Orientation.Vertical : Orientation.Horizontal))
                return "plate " + i + " does not hold its cells in a " + (grid.Columns ? "column" : "row");
            var cells = stack.Children.OfType<FrameworkElement>().ToList();
            if (cells.Count != stack.Children.Count || cells.Count != line.Count) return "plate " + i + " holds " + stack.Children.Count + " cells, its line " + line.Count;
            for (var j = 0; j < cells.Count; j++)
            {
                var index = line.First + j;
                var name = AutomationProperties.GetName(cells[j]);
                var wantName = overflow && index == grid.Shown - 1 ? plusText : modifiers[index].Label;
                if (name != wantName) return "plate " + i + "'s cell " + j + " is named '" + name + "', cell " + index + " is '" + wantName + "'";
                ordered[index] = cells[j];
            }
            stacks[i] = stack;
        }

        // Each plate hugs its line, in its own DIPs: a row n columns wide and as tall as its tallest cell, a column n slots tall (a slot is
        // the panel's tallest cell: every cell of a column is one) and one column wide, the inset and the rim on every side.
        var chrome = 2 * (ModifierPanel.Inset + ModifierPanel.Rim);
        var slot = grid.Columns ? ordered.Max(c => c.ActualHeight) : 0;
        for (var i = 0; i < plates.Count; i++)
        {
            var n = grid.Lines[i].Count;
            var tallest = stacks[i].Children.OfType<FrameworkElement>().Max(c => c.ActualHeight);
            var (wantW, wantH) = grid.Columns
                ? (ModifierPanel.Column + chrome, n * slot + (n - 1) * ModifierPanel.Gap + chrome)
                : (n * ModifierPanel.Column + (n - 1) * ModifierPanel.Gap + chrome, tallest + chrome);
            var (slackW, slackH) = grid.Columns ? (between, Along(n)) : (Along(n), between);
            if (Math.Abs(plates[i].ActualWidth - wantW) > slackW || Math.Abs(plates[i].ActualHeight - wantH) > slackH)
                return "plate " + i + " (" + n + " cells) is " + plates[i].ActualWidth + " x " + plates[i].ActualHeight + ", its line needs " + wantW + " x " + wantH;
        }

        // The plates as drawn: neighbours the gap apart along the flow, each at its line anchor across the body, together the body's box.
        var boxes = plates.Select(p => BoundsIn(p, host)).ToList();
        for (var i = 0; i < boxes.Count; i++)
        {
            var b = boxes[i];
            if (i > 0)
            {
                var gap = grid.Columns ? b.Left - boxes[i - 1].Right : b.Top - boxes[i - 1].Bottom;
                if (Math.Abs(gap - ModifierPanel.Gap * s) > between) return "plate " + i + " is " + gap + " DIP from plate " + (i - 1) + ", not " + ModifierPanel.Gap * s;
            }
            var (from, length, boxFrom, boxLength) = grid.Columns ? (b.Top, b.Height, box.Top, box.Height) : (b.Left, b.Width, box.Left, box.Width);
            var wantFrom = grid.LineAlign switch
            {
                HudAnchor.Start => boxFrom,
                HudAnchor.End => boxFrom + boxLength - length,
                _ => boxFrom + (boxLength - length) / 2,
            };
            if (Math.Abs(from - wantFrom) > between) return "plate " + i + " starts at " + from + " across, its " + grid.LineAlign + " line anchor wants " + wantFrom;
        }
        var union = boxes.Skip(1).Aggregate(boxes[0], Rect.Union);
        if (Math.Abs(union.Left - box.Left) > between || Math.Abs(union.Top - box.Top) > between || Math.Abs(union.Right - box.Right) > between
            || Math.Abs(union.Bottom - box.Bottom) > between)
            return "the plates cover " + union + ", the body is " + box;

        // Each line as drawn: its cells along it the gap apart, each one column wide at the line's start across (a row's cells top-aligned);
        // a row as tall as its tallest cell.
        for (var i = 0; i < stacks.Length; i++)
        {
            var line = BoundsIn(stacks[i], host);
            var cells = stacks[i].Children.OfType<FrameworkElement>().Select(c => BoundsIn(c, host)).ToList();
            for (var j = 0; j < cells.Count; j++)
            {
                var c = cells[j];
                var index = grid.Lines[i].First + j;
                if (Math.Abs(c.Width - ModifierPanel.Column * s) > slack) return "cell " + index + " is " + c.Width + " wide, not the " + ModifierPanel.Column * s + " DIP column";
                if (grid.Columns ? Math.Abs(c.Left - line.Left) > slack : Math.Abs(c.Top - line.Top) > slack)
                    return "cell " + index + " is not at the " + (grid.Columns ? "left" : "top") + " of its line";
                if (j == 0) continue;
                var gap = grid.Columns ? c.Top - cells[j - 1].Bottom : c.Left - cells[j - 1].Right;
                if (Math.Abs(gap - ModifierPanel.Gap * s) > between) return "cell " + index + " is " + gap + " DIP from the cell before it, not " + ModifierPanel.Gap * s;
            }
            if (!grid.Columns && Math.Abs(line.Height - cells.Max(c => c.Height)) > slack) return "row " + i + " is " + line.Height + " high, its tallest cell " + cells.Max(c => c.Height);
        }

        // Icons, names and labels, cell by cell in fill order.
        var labels = modifiers.Select(m => m.Label).ToHashSet(StringComparer.Ordinal);
        for (var i = 0; i < ordered.Length; i++)
        {
            var cell = ordered[i];
            var rect = BoundsIn(cell, host);
            var isPlus = overflow && i == grid.Shown - 1;
            if (cell is not StackPanel column || column.Children.Count == 0 || column.Children[0] is not FrameworkElement icon) return "cell " + i + " is not a column with an icon";
            var iconRect = BoundsIn(icon, host);
            if (Math.Abs(iconRect.Width - ModifierPanel.Icon * s) > slack || Math.Abs(iconRect.Height - ModifierPanel.Icon * s) > slack) return "cell " + i + "'s icon is " + iconRect.Width + " x " + iconRect.Height;
            if (Math.Abs(iconRect.Top - rect.Top) > slack) return "cell " + i + "'s icon is not at the top of its column";
            if (Math.Abs(iconRect.Left + iconRect.Width / 2 - (rect.Left + rect.Width / 2)) > slack) return "cell " + i + "'s icon is not centred in its column";
            var cellTexts = Descendants<TextBlock>(cell).ToList();
            if (isPlus)
            {
                if (column.Children.Count != 1 || cellTexts.Count != 1 || cellTexts[0].Text != plusText) return "the +N cell holds more than its circle";
                if (Descendants<System.Windows.Shapes.Ellipse>(cell).Count() != 1) return "the +N cell is not a circle";
                continue;
            }
            var label = modifiers[i].Label;
            if (string.IsNullOrWhiteSpace(AutomationProperties.GetName(cell))) return "cell " + i + " has no name";
            if (scene.Exact is { } exact && label != exact[i]) return "cell " + i + " (" + modifiers[i].Id + ") says '" + label + "', the game's menu says '" + exact[i] + "'";
            var symbol = ModifierIcons.For(modifiers[i].Id);
            var artOk = symbol.Art is { } art && Art.Image(art) is not null;
            var images = Descendants<Image>(cell).ToList();
            var discs = Descendants<System.Windows.Shapes.Ellipse>(cell).ToList();
            if (artOk)
            {
                if (images.Count != 1 || images[0] != icon || images[0].Source is null || discs.Count != 0) return "cell " + i + " (" + modifiers[i].Id + ") has art but its icon is not one image";
                if (RenderOptions.GetBitmapScalingMode(images[0]) != BitmapScalingMode.HighQuality) return "cell " + i + "'s image is not high quality";
            }
            else
            {
                if (images.Count != 0 || discs.Count != 1) return "cell " + i + " (" + modifiers[i].Id + ") has no art but its icon is not the fallback cell";
                if (!Descendants<System.Windows.Shapes.Path>(cell).Any()) return "the fallback cell " + i + " draws no glyph";
            }
            if (scene.AllArt && !artOk) return "cell " + i + " (" + modifiers[i].Id + ") draws no game art";
            if (scene.Name.StartsWith("panel-no-art", StringComparison.Ordinal) && artOk) return "panel-no-art found art for " + modifiers[i].Id;
            if (scene.MissingArt is not null && modifiers[i].Id == "ColdMines" && artOk) return "the missing art was found";
            if (scene.MissingArt is not null && modifiers[i].Id != "ColdMines" && !artOk) return "art of " + modifiers[i].Id + " is gone as well";

            // The one text of a cell is its label: no level digit, on art or on the fallback.
            if (cellTexts.Count != 1 || column.Children.Count != 2 || column.Children[1] != cellTexts[0])
                return "cell " + i + " (" + modifiers[i].Id + ") holds the texts [" + string.Join("|", cellTexts.Select(t => t.Text)) + "], expected its label alone under the icon";
            var block = cellTexts[0];
            if (block.Text != label) return "cell " + i + "'s label is '" + block.Text + "', expected '" + label + "'";
            if (!Equals(block.FontFamily, Art.MonoFont) || block.FontWeight != FontWeights.Bold)
                return "cell " + i + "'s label is " + block.FontFamily + " " + block.FontWeight + ", not " + Art.MonoFont + " Bold";
            // Its size: 10, or a step down to the floor where a word would otherwise break inside (between two letters).
            if (SizeProblem(block) is { } sizeProblem) return "cell " + i + ": " + sizeProblem;
            if (scene.Unbroken && Broken(block, block.FontSize)) return "cell " + i + "'s label '" + label + "' breaks a word at the floor";
            if (block.LineHeight != ModifierPanel.LabelLine || block.LineStackingStrategy != LineStackingStrategy.BlockLineHeight)
                return "cell " + i + "'s label has line height " + block.LineHeight + " " + block.LineStackingStrategy;
            if (block.TextWrapping != TextWrapping.Wrap || block.TextTrimming != TextTrimming.CharacterEllipsis || block.TextAlignment != TextAlignment.Center)
                return "cell " + i + "'s label is not wrapped, trimmed with an ellipsis and centred";
            if (block.Foreground is not SolidColorBrush { Color: var ink } || ink != Color.FromArgb(0xD9, 0xFF, 0xFF, 0xFF)) return "cell " + i + "'s label ink is " + block.Foreground;
            // Right to left only for a name with an Arabic letter (an English fallback in Arabic reads left to right, its "?" on the right).
            var flow = TextScript.HasArabicLetter(label) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            if (block.FlowDirection != flow) return "cell " + i + "'s label '" + label + "' flows " + block.FlowDirection + ", its text wants " + flow;
            var labelRect = BoundsIn(block, host);
            if (Math.Abs(labelRect.Top - (iconRect.Bottom + ModifierPanel.LabelGap * s)) > slack)
                return "cell " + i + "'s label starts at " + labelRect.Top + ", not " + ModifierPanel.LabelGap * s + " DIP under its icon (" + iconRect.Bottom + ")";
            if (labelRect.Left < rect.Left - between || labelRect.Right > rect.Right + between) return "cell " + i + "'s label " + labelRect + " leaves its column " + rect;
            // A row's cell ends with its label; a column's cell is a slot, its label ends inside it.
            if (grid.Columns ? labelRect.Bottom > rect.Bottom + between : Math.Abs(rect.Bottom - labelRect.Bottom) > between) return "cell " + i + " does not end with its label";

            // What the label drew: its lines (glyph-run baselines), its ink inside the column, an ellipsis exactly when it needs more lines.
            var drawn = Drawn(block, host);
            if (drawn.Runs == 0) return "cell " + i + "'s label drew no glyphs";
            if (drawn.Ink.Left < rect.Left - between || drawn.Ink.Right > rect.Right + between) return "cell " + i + "'s label draws at " + drawn.Ink + ", outside its column " + rect;
            var natural = NaturalLines(block, block.FontSize);
            var wantLines = Math.Min(natural, ModifierPanel.LabelLines);
            if (drawn.Lines != wantLines) return "cell " + i + "'s label '" + label + "' drew " + drawn.Lines + " lines, expected " + wantLines + " (" + natural + " unbounded)";
            if (Math.Abs(labelRect.Height - wantLines * ModifierPanel.LabelLine * s) > slack) return "cell " + i + "'s label is " + labelRect.Height + " high for " + wantLines + " lines";
            var mustTrim = natural > ModifierPanel.LabelLines;
            if (drawn.Ellipsis != mustTrim) return "cell " + i + "'s label '" + label + "' " + (drawn.Ellipsis ? "is trimmed though it fits" : "needs " + natural + " lines but draws no ellipsis");
            if (scene.AllWhole && drawn.Ellipsis) return "cell " + i + "'s label '" + label + "' is trimmed";
            if (scene.Trimmed.Contains(i) && !drawn.Ellipsis) return "cell " + i + "'s label '" + label + "' should trim to " + ModifierPanel.LabelLines + " lines with an ellipsis";
        }
        if (scene.Shrinks && !Descendants<TextBlock>(body).Any(t => !PlusText.IsMatch(t.Text) && t.FontSize < ModifierPanel.LabelSize))
            return "no label of " + scene.Name + " is drawn below " + ModifierPanel.LabelSize + " DIP";
        foreach (var text in Descendants<TextBlock>(body).Select(t => t.Text))
            if (!labels.Contains(text) && !PlusText.IsMatch(text)) return "the panel draws the text '" + text + "'; only the labels and +N are allowed";
        return null;
    }

    static string GridText(PanelGrid g) =>
        g.Shown + " cells (plus " + g.Plus + ") in " + (g.Columns ? "columns" : "rows") + " of " + g.PerRow + " aligned " + g.LineAlign + ", lines "
        + string.Join(" ", g.Lines.Select(l => l.Number + ":" + l.First + "+" + l.Count));

    // The window is clear between and around the plates: nothing is drawn at the centre of a gap between two neighbouring plates or of the
    // room beside a short line (wider than 2 DIP), and each plate's own ground is drawn (Rim + Inset / 2) * Scale inside its start edge.
    static string? GapProblem(ModifierPanel panel, Grid host, double scale)
    {
        if (panel.Arrangement is not { } grid) return "the panel has no arrangement";
        var box = BoundsIn(panel.Body, host);
        var boxes = panel.Plates.Select(p => BoundsIn(p, host)).ToList();
        var clear = new List<(string What, Point At)>();
        for (var i = 1; i < boxes.Count; i++)
        {
            var (a, b) = (boxes[i - 1], boxes[i]);
            clear.Add(("the gap between plates " + (i - 1) + " and " + i, grid.Columns
                ? new Point((a.Right + b.Left) / 2, (Math.Max(a.Top, b.Top) + Math.Min(a.Bottom, b.Bottom)) / 2)
                : new Point((Math.Max(a.Left, b.Left) + Math.Min(a.Right, b.Right)) / 2, (a.Bottom + b.Top) / 2)));
        }
        for (var i = 0; i < boxes.Count; i++)
        {
            var b = boxes[i];
            if (grid.Columns)
            {
                if (b.Top - box.Top > 2) clear.Add(("the room above plate " + i, new Point(b.Left + b.Width / 2, (box.Top + b.Top) / 2)));
                if (box.Bottom - b.Bottom > 2) clear.Add(("the room below plate " + i, new Point(b.Left + b.Width / 2, (b.Bottom + box.Bottom) / 2)));
            }
            else
            {
                if (b.Left - box.Left > 2) clear.Add(("the room left of plate " + i, new Point((box.Left + b.Left) / 2, b.Top + b.Height / 2)));
                if (box.Right - b.Right > 2) clear.Add(("the room right of plate " + i, new Point((b.Right + box.Right) / 2, b.Top + b.Height / 2)));
            }
        }
        var inside = (ModifierPanel.Rim + ModifierPanel.Inset / 2) * panel.Scale;
        var grounds = boxes.Select((b, i) => (What: "plate " + i + "'s ground", At: new Point(b.Left + inside, b.Top + b.Height / 2))).ToList();
        var alpha = Alpha(host, scale, clear.Select(c => c.At).Concat(grounds.Select(g => g.At)).ToList());
        for (var i = 0; i < clear.Count; i++)
            if (alpha[i] != 0) return clear[i].What + " at " + clear[i].At + " is drawn (alpha " + alpha[i] + ")";
        for (var i = 0; i < grounds.Count; i++)
            if (alpha[clear.Count + i] == 0) return grounds[i].What + " at " + grounds[i].At + " is not drawn";
        return null;
    }

    // The host drawn with no background and decoded: the alpha of the device pixel under each DIP point (one drawing for all of them).
    static byte[] Alpha(Grid host, double scale, IReadOnlyList<Point> points)
    {
        var background = host.Background;
        host.Background = null;
        try
        {
            LayOut(host);
            var width = (int)Math.Round(host.Width * scale);
            var height = (int)Math.Round(host.Height * scale);
            var bmp = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bmp.Render(host);
            var pixels = new byte[width * height * 4];
            bmp.CopyPixels(pixels, width * 4, 0);
            return points.Select(p => pixels[(Math.Clamp((int)(p.Y * scale), 0, height - 1) * width + Math.Clamp((int)(p.X * scale), 0, width - 1)) * 4 + 3]).ToArray();
        }
        finally
        {
            host.Background = background;
        }
    }

    // The label's glyph runs in the host's coordinates: how many runs, how many lines (distinct baselines), their ink box and whether
    // any of them holds U+2026 (the trim's ellipsis; a width comparison cannot see a trim of less than a pixel).
    static (int Runs, int Lines, Rect Ink, bool Ellipsis) Drawn(TextBlock block, Visual host)
    {
        var toHost = block.TransformToAncestor(host);
        var runs = 0;
        var ellipsis = false;
        var ink = Rect.Empty;
        var baselines = new List<double>();
        void Walk(Drawing? drawing, Matrix outer)
        {
            switch (drawing)
            {
                case GlyphRunDrawing run:
                    runs++;
                    if (run.GlyphRun.Characters?.Contains('\u2026') == true) ellipsis = true;
                    ink.Union(toHost.TransformBounds(Rect.Transform(run.Bounds, outer)));
                    var origin = toHost.Transform(outer.Transform(run.GlyphRun.BaselineOrigin));
                    if (!baselines.Any(b => Math.Abs(b - origin.Y) < 1)) baselines.Add(origin.Y);
                    break;
                case DrawingGroup group:
                    var combined = Matrix.Multiply(group.Transform?.Value ?? Matrix.Identity, outer);
                    foreach (var child in group.Children) Walk(child, combined);
                    break;
            }
        }
        Walk(VisualTreeHelper.GetDrawing(block), Matrix.Identity);
        return (runs, baselines.Count, ink, ellipsis);
    }

    // How many lines the label's text takes in its column at <size> with no limit: the same block, unbounded in height.
    static int NaturalLines(TextBlock block, double size)
    {
        var free = new TextBlock
        {
            Text = block.Text, FontFamily = block.FontFamily, FontWeight = block.FontWeight, FontSize = size, LineHeight = block.LineHeight,
            LineStackingStrategy = block.LineStackingStrategy, TextWrapping = block.TextWrapping, TextAlignment = block.TextAlignment,
            FlowDirection = block.FlowDirection, Width = ModifierPanel.Column,
        };
        free.Measure(new Size(ModifierPanel.Column, double.PositiveInfinity));
        return (int)Math.Round(free.DesiredSize.Height / ModifierPanel.LabelLine);
    }

    // Whether a word of the label breaks inside at <size>: Wrap breaks a word wider than the line between two letters, WrapWithOverflow
    // lets it run past the line, and they lay out the same lines exactly when no word is that wide.
    static bool Broken(TextBlock block, double size) =>
        !LineTexts(block, size, TextWrapping.Wrap).SequenceEqual(LineTexts(block, size, TextWrapping.WrapWithOverflow), StringComparer.Ordinal);

    // The label's text laid out alone in its column at <size> with <wrapping>, unbounded in height: each line's text, top to bottom (the
    // glyph runs it draws, grouped by baseline).
    static List<string> LineTexts(TextBlock block, double size, TextWrapping wrapping)
    {
        var free = new TextBlock
        {
            Text = block.Text, FontFamily = block.FontFamily, FontWeight = block.FontWeight, FontSize = size, LineHeight = block.LineHeight,
            LineStackingStrategy = block.LineStackingStrategy, TextWrapping = wrapping, TextAlignment = block.TextAlignment,
            FlowDirection = block.FlowDirection, Width = ModifierPanel.Column,
        };
        free.Measure(new Size(ModifierPanel.Column, double.PositiveInfinity));
        free.Arrange(new Rect(free.DesiredSize));
        var lines = new List<(double Baseline, StringBuilder Text)>();
        void Walk(Drawing? drawing, Matrix outer)
        {
            switch (drawing)
            {
                case GlyphRunDrawing run:
                    var y = outer.Transform(run.GlyphRun.BaselineOrigin).Y;
                    var line = lines.FirstOrDefault(l => Math.Abs(l.Baseline - y) < 1);
                    if (line.Text is null) lines.Add(line = (y, new StringBuilder()));
                    line.Text.Append(string.Concat(run.GlyphRun.Characters ?? Array.Empty<char>()));
                    break;
                case DrawingGroup group:
                    var combined = Matrix.Multiply(group.Transform?.Value ?? Matrix.Identity, outer);
                    foreach (var child in group.Children) Walk(child, combined);
                    break;
            }
        }
        Walk(VisualTreeHelper.GetDrawing(free), Matrix.Identity);
        if (lines.Count == 0) throw new InvalidOperationException("the line reader read no glyphs of '" + block.Text + "'");
        return lines.OrderBy(l => l.Baseline).Select(l => l.Text.ToString().Trim()).ToList();
    }

    static Rect BoundsIn(FrameworkElement element, Visual ancestor) =>
        element.TransformToAncestor(ancestor).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));

    static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T match) yield return match;
            foreach (var inner in Descendants<T>(child)) yield return inner;
        }
    }

    static Brush Hex(string color) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

    static void LayOut(Grid host)
    {
        host.Measure(new Size(host.Width, host.Height));
        host.Arrange(new Rect(0, 0, host.Width, host.Height));
        host.UpdateLayout();
        host.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    }

    internal static byte[] Bytes(Grid host, double scale)
    {
        LayOut(host);
        var bmp = new RenderTargetBitmap((int)Math.Round(host.Width * scale), (int)Math.Round(host.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render(host);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
