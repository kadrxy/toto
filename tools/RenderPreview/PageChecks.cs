using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// PAGE-GATE: the pages in a maximized window's page area, which may be larger than 1120 x 684 design px (the live feedback of 2026-12-24).
// Every reading is on the owner's work area, 1706.67 x 912 DIP (2560 x 1440 at 150 %), laid out as MainWindow does it (ShellFrame.Maximized,
// ShellFit.Maximize, the shell in a top-aligned Uniform Viewbox on the theme's Bg) and drawn at 144 DPI (2560 x 1368 px); the art-fills lines
// also on FRAME-GATE's ultrawide and portrait areas, drawn at 96 DPI.
//   top-<page>: at 75 % (a page area of about 2212 x 1180 design px) each page keeps its top and is centred horizontally: every shown text and
//   image of the page whose top lies within the upper 260 design px of the page row in the normal window (1184 x 720, Modern) sits as far
//   below the page row's top as there, times 0.75 (within 3 design px: the normal window rounds its layout), and as far from its centre line
//   (within 2 design px, ruling L31: the normal window rounds its layout and the maximized one does not, so a row of Auto-width columns
//   sits up to about 1.5 px off; within 20 on the pages whose scroll bar the taller area no longer needs, Genel (also under the bar),
//   Güncellemeler and Murkoff notları, LosesScrollBar: the bar's 20 px gutter goes back to their content, so a card in its right half moves by up to that
//   (review Minor 3); a lost gutter is 10 px or more and a page that is not centred hundreds; matched by type, text or picture and
//   occurrence). Düzen (top-settings-layout, ruling L19) is read as a page whose screen grows with the page area (MiniatureFit): every
//   part outside the screen (the title, the tab strip, the controls column) keeps its top, only the title's and the tab strip's parts keep
//   their offset from the centre line, and the parts inside the screen are not read; LAYOUT-CHECK room-* asserts the screen, what is on it
//   and the controls' place exactly. The live page (the lobby and a trial: under Outlast in designs 5, 6 and 7, live-<d5|d6|d7>[-known|-entry]-outlast;
//   under Modern ModernLayout, which draws every design, live-m[-known|-entry]): its layout's top is the live page's top and
//   the layout is centred in it, unscaled, also under the update bar (the room under it is taller than the layout). The access view keeps
//   its place (top-aligned, centred). Pictures page-75-<page>.png.
//   art-fills-<d5|d6|d7>-outlast-<50|75|100|125|150|auto|ultra|portrait>[-bar] (the live feedback of 2026-12-24, ruling L21): the
//   lobby in design 5 and in design 6 and design 7's known trial on an Outlast shell, maximized on the owner's area at the five percents and at
//   Otomatik, on the ultrawide area (3440 x 1392) and on the portrait area (1080 x 1872) at Otomatik (96 DPI), each also under the update
//   bar (-bar). (A Modern shell draws ModernLayout, which has no page art of its own: the ambient light is its page, so these lines and
//   own-page-crop and bar-keeps-art are Outlast's only; bar-art-<d5|d6>-modern went with them.) Read with the layout's own content hidden
//   (every part of it but its page), so only the page behind it is seen:
//   (a, d) the art reaches the page area's left and right edges: its first and last whole device-pixel columns, from under the title bar
//   (and the bar) down to 200 design px under the page row's top, are the expected picture drawn alone (a mean channel difference of at most
//   ColumnTolerance levels): designs 5 and 6 the page art by the rule written out here (the art at 720 high up to its own width there, else
//   the page area's width at the art's aspect, centred, 36 design px above the page row, where the shell draws it), design 7 its full page
//   (the desk) over the live page; the expected column
//   itself must lie more than ColumnTolerance from the plain page colour (else the line could not tell art from none: it fails closed), and
//   where the art sits is read across the whole page area's width over the same rows (a mean channel difference of at most BandTolerance
//   against the expected page: another crop of the art, or a box off centre, fails there, the edge columns alone being near the page colour);
//   (b) no step where the layout's own page used to end: across each free side of the layout's box (left and right where the live page is
//   wider, the bottom where it goes on below it), at every 3rd device px along the side (from 20 design px under the box's top to 20 above
//   its bottom; across the bottom from 40 design px in from each end) the jump from a 3 px band just inside the box (2 to 4 px from its
//   edge) to one just outside, less the picture's own slope there (read from the bands 8 to 10 px in and out), is the step at that place; a
//   side's step is the median over the side per channel, at most MaxStep levels;
//   (c) designs 5 and 6: the live page adds nothing over the shell's art (the art behind the title bar goes on into the page with no step
//   at the page row): from 10 device px above the page row's top to 200 design px under it the picture equals the one drawn with the whole
//   live page hidden (a mean channel difference of at most 0.5);
//   (e) the layout at the live page's top and centred across it (PAGE-GATE's top-* lines read its content there).
//   Pictures page-art-<...>.png for 75 %, Otomatik, the ultrawide and the portrait area, and 75 % under the bar.
//   own-page-crop-<d5|d6>-outlast (ruling L30): in the normal window the design's own page is the same crop of the page art as what stands
//   in for it: with the layout's content hidden, from under the title bar to the page's bottom across the page area, the page equals the
//   shell drawn with the live page hidden (the shell's art), a mean channel difference of at most 0.5.
//   bar-keeps-art-<d5|d6>-outlast (ruling L30): the normal window's lobby under the update bar shows the art where it is without the bar,
//   in the same columns and rows (the shell's art); content hidden, a mean channel difference of at most 0.5.
// Owner pictures (no gate line): owner-genel-<auto|100|75|50>-<modern|outlast>.png (Ayarlar > Genel, the row on that choice),
// owner-live-m-nocode-<auto|75>.png and owner-live-d5-nocode-<auto|75>-outlast.png (a trial with no code: ModernLayout, design 5),
// owner-lobby-<auto|75>-<modern|outlast>.png (the lobby: ModernLayout, design 5) and owner-live-m-known-<auto|75>.png (ModernLayout's known
// trial), the maximized window on that area, and owner-normal-lobby-<modern|outlast>.png (the normal window's lobby on his screen, 1184 x
// 720 DIP at 144 DPI).

/// <summary>The pages in a maximized window's page area: their top, the page art across the live page and under a bar (Outlast).</summary>
static class PageChecks
{
    const double AreaWidth = 2560 / 1.5, AreaHeight = 1368 / 1.5, Dpi = 144;
    const double MaxStep = 4, ColumnTolerance = 2, BandTolerance = 1, OverArtTolerance = 0.5;
    const double Band = 260, TopTolerance = 3, GutterCentreTolerance = 20, Tolerance = 0.7;

    // Ruling L31: a top-* page that keeps its scroll bar keeps its parts' centres within 2 design px. The normal window lays out with
    // layout rounding on and the maximized window with it off, so a row of Auto-width columns (Tasarım's theme row: the label, then the
    // cards) can sit up to about one and a half design px from where the unrounded layout puts it; the worst page is Tasarım at 1.44,
    // every other at or under 0.84. A real centring slip (a lost gutter is 10 px or more) still fails.
    const double CentreTolerance = 2;

    // The top-* pages that lose their scroll bar in the taller page area: their parts may move across by the bar's gutter.
    static readonly HashSet<string> LosesScrollBar = ["settings-general", "settings-general-under-bar", "notes-updates", "notes-murkoff"];

    // The art-fills areas: the owner's at the five percents and at Otomatik, FRAME-GATE's ultrawide and portrait areas at Otomatik.
    static readonly (string Name, double Width, double Height, double Dpi, UiScale Choice)[] ArtAreas =
    [
        ("50", AreaWidth, AreaHeight, Dpi, UiScale.Percent50),
        ("75", AreaWidth, AreaHeight, Dpi, UiScale.Percent75),
        ("100", AreaWidth, AreaHeight, Dpi, UiScale.Percent100),
        ("125", AreaWidth, AreaHeight, Dpi, UiScale.Percent125),
        ("150", AreaWidth, AreaHeight, Dpi, UiScale.Percent150),
        ("auto", AreaWidth, AreaHeight, Dpi, UiScale.Auto),
        ("ultra", 3440, 1392, 96, UiScale.Auto),
        ("portrait", 1080, 1872, 96, UiScale.Auto),
    ];

    /// <summary>Runs every check (one <c>PAGE-GATE ok|BAD &lt;name&gt;</c> line each) and draws the pictures; returns the number of BAD lines.</summary>
    public static int Run(string outDir, string localesFolder, string notesFolder)
    {
        var bad = 0;
        var previousLocales = Art.LocalesFolder;
        var previousNotes = Art.NotesFolder;
        try
        {
            Art.LocalesFolder = localesFolder;
            Art.NotesFolder = notesFolder;
            UiLanguage.Use(Locales.Turkish);
            foreach (var (name, theme, build, page, reading) in Pages())
                bad += Report("top-" + name, () => page is null ? LiveTop(outDir, name, theme, build) : Top(outDir, name, theme, build, page, reading));
            // The page art behind a design's layout: Outlast's only (a Modern shell's ModernLayout has no page of its own).
            foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
                foreach (var area in ArtAreas)
                    foreach (var bar in new[] { false, true })
                        bad += Report($"art-fills-{Name(design)}-outlast-{area.Name}{(bar ? "-bar" : "")}", () => ArtFills(outDir, design, area, bar));
            foreach (var design in new[] { DesignId.Design5, DesignId.Design6 })
            {
                bad += Report($"own-page-crop-{Name(design)}-outlast", () => OwnPageCrop(design));
                bad += Report($"bar-keeps-art-{Name(design)}-outlast", () => BarKeepsArt(design));
            }
            OwnerPictures(outDir);
        }
        finally
        {
            Art.LocalesFolder = previousLocales;
            Art.NotesFolder = previousNotes;
            UiLanguage.Use(Locales.Turkish);
            // What runs next reads the Outlast theme in the application's resources.
            Shells.New();
        }
        return bad;
    }

    static int Report(string name, Func<string> check)
    {
        string? problem = null;
        var detail = "";
        try { detail = check(); }
        catch (Exception e) { problem = e is InvalidOperationException ? e.Message : e.GetType().Name + ": " + e.Message; }
        Console.WriteLine("PAGE-GATE " + (problem is null ? "ok " : "BAD ") + name + (problem is null ? (detail.Length == 0 ? "" : " (" + detail + ")") : " " + problem));
        return problem is null ? 0 : 1;
    }

    static void Need(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static string Name(DesignId design) => design switch { DesignId.Design6 => "d6", DesignId.Design7 => "d7", _ => "d5" };
    static string Name(AppTheme theme) => theme.ToString().ToLowerInvariant();
    static string Name(UiScale choice) => choice == UiScale.Auto ? "auto" : ((int)Math.Round(UiScales.PercentOf(choice) * 100)).ToString();

    static void Lobby(ShellView shell) => shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));

    // --- top-<page> ---

    // How one shown text or picture of a page is read: not at all, its top only, or its top and its offset from the centre line.
    enum PartReading { Skip, Top, TopAndCentre }

    // Düzen: the parts inside the screen are not read (they scale with it), the controls column's keep their top (the pair is centred in a
    // wider page area, so the column moves sideways), the title's and the tab strip's keep their top and centre.
    static PartReading LayoutReading(FrameworkElement view, FrameworkElement part)
    {
        var layout = ((SettingsView)view).Layout;
        if (part.IsDescendantOf((Visual)layout.FindName("Screen"))) return PartReading.Skip;
        return part.IsDescendantOf(layout) ? PartReading.Top : PartReading.TopAndCentre;
    }

    // The pages: how each is built, in which theme, the view whose texts and images are read (null: the live page, read by its layout) and
    // how a part of it is read (null: its top and centre).
    static IEnumerable<(string Name, AppTheme Theme, Action<ShellView> Build, Func<ShellView, FrameworkElement>? Page,
        Func<FrameworkElement, FrameworkElement, PartReading>? Reading)> Pages()
    {
        static void Trial(ShellView s, DesignId design, int state)
        {
            s.Live.SetDesign(design);
            PageScenes.ShowTrial(s, PreviewData.Cycle(Clock.Started)[state]);
        }
        // Modern: ModernLayout draws every design, so its lines are named by the layout (-m), not by a design.
        yield return ("live-m", AppTheme.Modern, s => Lobby(s), null, null);
        yield return ("live-m-known", AppTheme.Modern, s => Trial(s, DesignId.Design5, 2), null, null);
        yield return ("live-m-entry", AppTheme.Modern, s => Trial(s, DesignId.Design5, 3), null, null);
        yield return ("live-under-bar", AppTheme.Modern, s => { Lobby(s); s.Update.Show("1.4.0"); }, null, null);
        yield return ("live-m-known-under-consent", AppTheme.Modern, s => { Trial(s, DesignId.Design5, 2); s.Consent.ShowBar(); }, null, null);
        foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
        {
            yield return ($"live-{Name(design)}-outlast", AppTheme.Outlast, s => { s.Live.SetDesign(design); Lobby(s); }, null, null);
            yield return ($"live-{Name(design)}-known-outlast", AppTheme.Outlast, s => Trial(s, design, 2), null, null);
            yield return ($"live-{Name(design)}-entry-outlast", AppTheme.Outlast, s => Trial(s, design, 3), null, null);
        }
        yield return ("live-under-bar-outlast", AppTheme.Outlast, s => { Lobby(s); s.Update.Show("1.4.0"); }, null, null);
        yield return ("live-d7-known-under-consent-outlast", AppTheme.Outlast, s => { Trial(s, DesignId.Design7, 2); s.Consent.ShowBar(); }, null, null);
        yield return ("stats", AppTheme.Modern, s => PageScenes.StatsScene(s, PageScenes.Sample()), s => s.Stats, null);
        yield return ("stats-under-consent", AppTheme.Modern, s => { PageScenes.StatsScene(s, PageScenes.Sample()); s.Consent.ShowBar(); }, s => s.Stats, null);
        foreach (var page in Enum.GetValues<SettingsPage>().Where(p => p != SettingsPage.Layout))
            yield return ("settings-" + page.ToString().ToLowerInvariant(), AppTheme.Modern, s => PageScenes.SettingsScene(s, PageScenes.Sample(), null, false, page: page), s => s.Settings, null);
        yield return ("settings-layout", AppTheme.Modern, s => LayoutChecks.Scene(s), s => s.Settings, LayoutReading);
        yield return ("settings-design-outlast", AppTheme.Outlast, s => PageScenes.SettingsScene(s, PageScenes.Sample(), null, false, page: SettingsPage.Design), s => s.Settings, null);
        yield return ("settings-general-under-bar", AppTheme.Modern, s =>
        {
            PageScenes.SettingsScene(s, PageScenes.Sample(), null, false, page: SettingsPage.General);
            s.Update.Show("1.4.0");
        }, s => s.Settings, null);
        foreach (var page in Enum.GetValues<NotesPage>())
            yield return ("notes-" + page.ToString().ToLowerInvariant(), AppTheme.Modern, s => NotesChecks.Page(s, page), s => s.Notes, null);
        yield return ("access", AppTheme.Modern, s => { s.ShowTab(ShellTab.Settings); s.Lock(AccessState.Login); }, s => s.Access, null);
    }

    // One shown text or picture of a page: what it is, which of its kind, its box relative to the page row (the top and the offset of its
    // centre from the row's centre line) and whether that offset is compared.
    readonly record struct Part(string Key, double Top, double FromCentre, bool Centre);

    static List<Part> Parts(FrameworkElement page, FrameworkElement row, Visual root, Func<FrameworkElement, FrameworkElement, PartReading>? reading)
    {
        var rowBox = BoxIn(row, root);
        var seen = new Dictionary<string, int>();
        var parts = new List<Part>();
        foreach (var element in VisualReading.Descendants(page).OfType<FrameworkElement>())
        {
            var what = element switch
            {
                TextBlock text when text.Text.Length > 0 => "text:" + text.Text,
                Image image when image.Source is not null => "image:" + image.Source,
                _ => null,
            };
            if (what is null || element.ActualWidth <= 0 || element.ActualHeight <= 0 || !VisualReading.Shown(element, page)) continue;
            var how = reading?.Invoke(page, element) ?? PartReading.TopAndCentre;
            if (how == PartReading.Skip) continue;
            var count = seen.TryGetValue(what, out var n) ? n + 1 : 1;
            seen[what] = count;
            var box = BoxIn(element, root);
            parts.Add(new Part(what + "#" + count, box.Top - rowBox.Top, (box.Left + box.Right) / 2 - (rowBox.Left + rowBox.Right) / 2,
                how == PartReading.TopAndCentre));
        }
        return parts;
    }

    static string Top(string outDir, string name, AppTheme theme, Action<ShellView> build, Func<ShellView, FrameworkElement> page,
        Func<FrameworkElement, FrameworkElement, PartReading>? reading)
    {
        var normal = Shells.New(theme);
        ShellFit.Restore(normal);
        build(normal);
        var normalRoot = new Grid { Width = ShellFrame.DesignWidth, Height = ShellFrame.DesignHeight };
        normalRoot.Children.Add(normal);
        LayOut(normalRoot, ShellFrame.DesignWidth, ShellFrame.DesignHeight);
        var expected = Parts(page(normal), PageRow(normal), normalRoot, reading).Where(p => p.Top < Band).ToList();
        Need(expected.Count > 0, "no shown text or picture in the page's upper " + Band + " px in the normal window");

        var (shell, frame) = Maximized(theme, UiScale.Percent75);
        build(shell);
        var (root, bmp) = Draw(shell);
        Save(bmp, outDir, "page-75-" + name);
        var scale = frame.Scale;
        var found = Parts(page(shell), PageRow(shell), root, reading).ToDictionary(p => p.Key);
        var centreTolerance = LosesScrollBar.Contains(name) ? GutterCentreTolerance : CentreTolerance;
        double worstTop = 0, worstCentre = 0;
        foreach (var part in expected)
        {
            Need(found.TryGetValue(part.Key, out var at), "\"" + Short(part.Key) + "\" is not shown maximized");
            // Design px: the maximized offset over the scale against the normal window's.
            var dy = at.Top / scale - part.Top;
            var dx = part.Centre ? at.FromCentre / scale - part.FromCentre : 0;
            if (Math.Abs(dy) > Math.Abs(worstTop)) worstTop = dy;
            if (Math.Abs(dx) > Math.Abs(worstCentre)) worstCentre = dx;
            Need(Math.Abs(dy) <= TopTolerance && Math.Abs(dx) <= centreTolerance,
                $"\"{Short(part.Key)}\" is {at.Top / scale:0.##} design px below the page row's top and {at.FromCentre / scale:0.##} from its centre, in the normal window {part.Top:0.##} and {part.FromCentre:0.##} ({dy:0.##} down, {dx:0.##} across; within {TopTolerance} and {centreTolerance})");
        }
        var topOnly = expected.Count(p => !p.Centre);
        return $"{expected.Count} parts{(topOnly > 0 ? $" ({topOnly} by their top only)" : "")}, page area {frame.PageAreaWidth:0.#} x {frame.PageAreaHeight:0.#}, worst {worstTop:0.##} down, {worstCentre:0.##} across (design px, across within {centreTolerance})";
    }

    // The live page: its layout top-aligned in the live page, centred, unscaled (75 %: the room is taller than the layout, also under the bar).
    static string LiveTop(string outDir, string name, AppTheme theme, Action<ShellView> build)
    {
        var (shell, frame) = Maximized(theme, UiScale.Percent75);
        build(shell);
        var (root, bmp) = Draw(shell);
        Save(bmp, outDir, "page-75-" + name);
        var live = BoxIn(shell.Live, root);
        var layout = BoxIn(LiveLayout(shell), root);
        var row = BoxIn(PageRow(shell), root);
        var scale = frame.Scale;
        Need(Math.Abs(shell.Live.LayoutScale - 1) < 1e-9, $"the layout is scaled to {shell.Live.LayoutScale:0.###}");
        Need(Near(layout.Top, live.Top), $"the layout's top is {layout.Top - live.Top:0.##} below the live page's top");
        Need(Near((layout.Left + layout.Right) / 2, (live.Left + live.Right) / 2), $"the layout's centre is {(layout.Left + layout.Right) / 2 - (live.Left + live.Right) / 2:0.##} off the live page's");
        Need(Near(layout.Width, ShellFrame.PageWidth * scale) && Near(layout.Height, ShellFrame.PageHeight * scale), $"the layout is {layout.Width:0.#} x {layout.Height:0.#}");
        Need(Near(live.Bottom, AreaHeight) && Near(live.Left, row.Left) && Near(live.Right, row.Right), $"the live page {live} does not fill the page row {row} to the area's bottom");
        return $"live page {live.Width:0.#} x {live.Height:0.#} from {live.Top - row.Top:0.#}, layout {layout.Width:0.#} x {layout.Height:0.#} at its top";
    }

    // --- art-fills-<design>-outlast-<area>[-bar] ---

    // The page colour of the page art's picture (the shade's last stop, the Outlast shell's Bg, the live page's colour under the art).
    static readonly Color PageColour = Color.FromRgb(0x0D, 0x0E, 0x12);

    static string ArtFills(string outDir, DesignId design, (string Name, double Width, double Height, double Dpi, UiScale Choice) area, bool bar)
    {
        var (shell, frame) = Maximized(AppTheme.Outlast, area.Choice, area.Width, area.Height);
        shell.Live.SetDesign(design);
        if (design == DesignId.Design7) PageScenes.ShowTrial(shell, PreviewData.Cycle(Clock.Started)[2]);
        else Lobby(shell);
        if (bar) shell.Update.Show("1.4.0");
        var (root, drawn) = Draw(shell, area.Width, area.Height, area.Dpi);
        if ((area.Name is "75" or "auto" or "ultra" or "portrait") && (!bar || area.Name == "75"))
            Save(drawn, outDir, $"page-art-{Name(design)}-outlast-{area.Name}{(bar ? "-bar" : "")}");
        var px = area.Dpi / 96;
        var s = frame.Scale;
        var layout = LiveLayout(shell);
        var live = BoxIn(shell.Live, root);
        var row = BoxIn(PageRow(shell), root);
        var box = BoxIn(layout, root);

        // (e) The layout at the live page's top, centred across it.
        Need(Near(box.Top, live.Top) && Near((box.Left + box.Right) / 2, (live.Left + live.Right) / 2),
            $"the layout {box} is not at the top of the live page {live}, centred");

        // The page behind the layout: the shell drawn with the layout's own content hidden.
        var background = Pixels(WithoutContent(layout, () => Render(root, area.Width, area.Height, area.Dpi)));
        var width = (int)Math.Round(area.Width * px);

        // (a, d) The first and last whole device-pixel columns of the page area against the expected page drawn alone.
        var (expectedRoot, artDetail) = ExpectedPage(layout, design, live, row, s, px, area.Width, area.Height);
        LayOut(expectedRoot, area.Width, area.Height);
        var expected = Pixels(Render(expectedRoot, area.Width, area.Height, area.Dpi));
        var (left, right) = ((int)Math.Ceiling(live.Left * px - 0.01), (int)Math.Floor(live.Right * px + 0.01) - 1);
        var (top, bottom) = ((int)Math.Ceiling(Math.Max(live.Top, frame.CaptionHeight) * px) + 1, (int)Math.Floor((row.Top + 200 * s) * px) - 1);
        Need(bottom - top >= 20, $"no rows to read between {top} and {bottom}");
        var bg = ((SolidColorBrush)shell.FindResource("Bg")).Color;
        var columns = new[] { ("left", left), ("right", right) }.Select(column => (
            Side: column.Item1,
            Off: ColumnDifference(background, expected, width, column.Item2, top, bottom),
            Plain: Math.Min(ColumnFrom(expected, width, column.Item2, top, bottom, PageColour), ColumnFrom(expected, width, column.Item2, top, bottom, bg)))).ToList();
        // Where the art sits: the whole page area's width over the same rows against the expected page (the edge columns alone are near
        // the page colour and cannot tell one crop of the art from another).
        var band = AreaDifference(expected, background, width, left, right, top, bottom);
        var detail = artDetail + ", edges " + string.Join(", ", columns.Select(c => $"{c.Side} {c.Off:0.##} off (art {c.Plain:0.#} from plain)"))
            + $", band {band:0.###}, rows {top}..{bottom}, columns {left}..{right}";
        Need(columns.All(c => c.Plain > ColumnTolerance), "the expected edge columns are too near the plain page colour to tell art from none: " + detail);
        Need(columns.All(c => c.Off <= ColumnTolerance), "the art does not reach the page area's edges: " + detail);
        Need(band <= BandTolerance, "the art is not where the rule puts it: " + detail);

        // (b) No step across a free side of the layout's box (its own page used to end there).
        var boxScale = box.Width / ShellFrame.PageWidth;
        var sides = new List<(string Side, double Step)>();
        var (sideTop, sideBottom) = ((int)Math.Ceiling((box.Top + 20 * boxScale) * px), (int)Math.Floor((box.Bottom - 20 * boxScale) * px));
        if (box.Left > live.Left + 1) sides.Add(("left", Step(background, width, box.Left * px, -1, true, sideTop, sideBottom)));
        if (box.Right < live.Right - 1) sides.Add(("right", Step(background, width, box.Right * px, 1, true, sideTop, sideBottom)));
        if (box.Bottom < live.Bottom - 1)
            sides.Add(("bottom", Step(background, width, box.Bottom * px, 1, false,
                (int)Math.Ceiling((box.Left + 40 * boxScale) * px), (int)Math.Floor((box.Right - 40 * boxScale) * px))));
        Need(sides.Count > 0, $"no free side: the layout {box} fills the live page {live}");
        detail += ", steps " + string.Join(", ", sides.Select(side => $"{side.Side} {side.Step:0.#}"));
        Need(sides.All(side => side.Step <= MaxStep), "a seam where the layout's page ended (above " + MaxStep + " levels): " + detail);

        // (c) Designs 5 and 6: the live page adds nothing over the shell's art from the page row down.
        if (design != DesignId.Design7)
        {
            shell.Live.Visibility = Visibility.Hidden;
            var shellArt = Pixels(Render(root, area.Width, area.Height, area.Dpi));
            shell.Live.Visibility = Visibility.Visible;
            var over = AreaDifference(background, shellArt, width, left, right, (int)Math.Floor(row.Top * px) - 10, bottom);
            detail += $", over the shell's art {over:0.###}";
            Need(over <= OverArtTolerance, "the live page draws over the shell's art: " + detail);
        }
        return detail;
    }

    // The page behind the layout drawn alone, in the shell's units scaled as the shell is: designs 5 and 6 the page art by the rule written
    // out (up to the width the art has at 720 high, that box, 720 high; wider, the page area's width at the art's aspect; centred, with the
    // shade's three stops; 36 design px above the page row, where the shell draws it), design 7 its full page over the live page. Also the
    // art box and the scale it is drawn at.
    static (Grid Root, string Detail) ExpectedPage(FrameworkElement layout, DesignId design, Rect live, Rect row, double s, double px,
        double width, double height)
    {
        var root = new Grid { Width = width, Height = height, Background = new SolidColorBrush(PageColour) };
        var canvas = new Canvas();
        root.Children.Add(canvas);
        var page = new Canvas { Width = live.Width / s, Height = live.Height / s, RenderTransform = new ScaleTransform(s, s) };
        Canvas.SetLeft(page, live.Left);
        Canvas.SetTop(page, live.Top);
        canvas.Children.Add(page);
        if (design == DesignId.Design7)
        {
            var full = ((ILiveLayout)layout).CreateFullPage() ?? throw new InvalidOperationException("design 7 has no full page");
            full.Width = page.Width;
            full.Height = page.Height;
            page.Children.Add(full);
            return (root, $"desk {page.Width:0.#} x {page.Height:0.#}");
        }
        var art = Art.Image(ArtNames.PageBackground) as BitmapSource ?? throw new InvalidOperationException("no page art");
        var (boxWidth, boxHeight) = ArtBoxWrittenOut(page.Width, art);
        var box = new Grid { Width = boxWidth, Height = boxHeight };
        box.Children.Add(new Image { Source = art, Stretch = Stretch.Fill });
        var shade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(0x33, 0x0D, 0x0E, 0x12), 0));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(0x99, 0x0D, 0x0E, 0x12), 0.4));
        shade.GradientStops.Add(new GradientStop(PageColour, 0.75));
        box.Children.Add(new System.Windows.Shapes.Rectangle { Fill = shade });
        Canvas.SetLeft(box, (page.Width - boxWidth) / 2);
        Canvas.SetTop(box, (row.Top - live.Top) / s - ShellFrame.TitleHeight);
        page.Children.Add(box);
        return (root, $"art {boxWidth:0.##} x {boxHeight:0.##} design px, {boxWidth * s * px / art.PixelWidth:0.###} device px per art px");
    }

    /// <summary>
    /// The page art's box (design px) by the rule written out here, independently of ShellFrame.ArtBoxFor (ruling L21; FRAME-GATE's art box
    /// and art-fills both read it): up to the width the art has at 720 high, that box, 720 high; wider, the page area's width (at least
    /// 1120) at the art's aspect.
    /// </summary>
    internal static (double Width, double Height) ArtBoxWrittenOut(double pageWidth, BitmapSource art)
    {
        var natural = ShellFrame.DesignHeight * art.PixelWidth / art.PixelHeight;
        var width = Math.Max(Math.Max(ShellFrame.PageWidth, pageWidth), natural);
        return (width, width > natural ? width * art.PixelHeight / art.PixelWidth : ShellFrame.DesignHeight);
    }

    // <draw> with <layout>'s own content hidden: every part of it beside its page (PageHost) drawn at opacity 0, then put back.
    static RenderTargetBitmap WithoutContent(FrameworkElement layout, Func<RenderTargetBitmap> draw)
    {
        var pageHost = layout.FindName("PageHost") as FrameworkElement ?? throw new InvalidOperationException("the layout has no PageHost");
        var parts = ((Panel)pageHost.Parent).Children.OfType<UIElement>().Where(part => !ReferenceEquals(part, pageHost))
            .Select(part => (Part: part, part.Opacity)).ToList();
        foreach (var (part, _) in parts) part.Opacity = 0;
        try { return draw(); }
        finally { foreach (var (part, opacity) in parts) part.Opacity = opacity; }
    }

    // The step across one side of a box in <pixels> (<width> device px wide): <edge> is the box's edge in device px, <outward> the direction
    // out of the box (+1 or -1), <down> whether the side runs down (left, right: the bands are columns) or across (bottom: the bands are
    // rows), <from>..<to> the places along it. The worst channel's median over the side.
    static double Step(byte[] pixels, int width, double edge, int outward, bool down, int from, int to)
    {
        var at = (int)Math.Round(edge);
        double Mean(int along, int nearest, int farthest, int channel)
        {
            double sum = 0;
            for (var d = nearest; d <= farthest; d++)
            {
                var c = down ? Pixel(pixels, width, at + outward * d, along) : Pixel(pixels, width, along, at + outward * d);
                sum += channel == 0 ? c.R : channel == 1 ? c.G : c.B;
            }
            return sum / (farthest - nearest + 1);
        }
        var worst = 0.0;
        for (var channel = 0; channel < 3; channel++)
        {
            var excess = new List<double>();
            for (var along = from; along <= to; along += 3)
            {
                // Inside: distances -4..-2 (near) and -10..-8 (far); outside: 2..4 and 8..10 (the edge pixel itself is skipped).
                var (inNear, inFar) = (Mean(along, -4, -2, channel), Mean(along, -10, -8, channel));
                var (outNear, outFar) = (Mean(along, 2, 4, channel), Mean(along, 8, 10, channel));
                excess.Add(outNear - inNear - ((inNear - inFar) + (outFar - outNear)) / 2);
            }
            excess.Sort();
            worst = Math.Max(worst, Math.Abs(excess[excess.Count / 2]));
        }
        return worst;
    }

    // The mean channel difference between two pictures' column <x> over the rows <top>..<bottom>.
    static double ColumnDifference(byte[] a, byte[] b, int width, int x, int top, int bottom) => AreaDifference(a, b, width, x, x, top, bottom);

    // The mean channel difference between two pictures over the columns <left>..<right> and the rows <top>..<bottom>.
    static double AreaDifference(byte[] a, byte[] b, int width, int left, int right, int top, int bottom)
    {
        double sum = 0;
        var count = 0;
        for (var y = top; y <= bottom; y++)
            for (var x = left; x <= right; x++)
            {
                var (p, q) = (Pixel(a, width, x, y), Pixel(b, width, x, y));
                sum += Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B);
                count += 3;
            }
        return count == 0 ? double.NaN : sum / count;
    }

    // The mean channel difference of a picture's column <x> over the rows <top>..<bottom> from <colour>.
    static double ColumnFrom(byte[] pixels, int width, int x, int top, int bottom, Color colour)
    {
        double sum = 0;
        for (var y = top; y <= bottom; y++)
        {
            var c = Pixel(pixels, width, x, y);
            sum += Math.Abs(c.R - colour.R) + Math.Abs(c.G - colour.G) + Math.Abs(c.B - colour.B);
        }
        return sum / (3.0 * (bottom - top + 1));
    }

    // --- own-page-crop-<design>-outlast, bar-keeps-art-<design>-outlast (ruling L30) ---

    // The normal window (1184 x 720 at 96 DPI) of a <theme> shell, the lobby in <design>, under the update bar or not, on the theme's Bg.
    static (ShellView Shell, Grid Root) Normal(AppTheme theme, DesignId design, bool bar)
    {
        var shell = Shells.New(theme);
        ShellFit.Restore(shell);
        shell.Live.SetDesign(design);
        Lobby(shell);
        if (bar) shell.Update.Show("1.4.0");
        var root = new Grid { Width = ShellFrame.DesignWidth, Height = ShellFrame.DesignHeight, Background = (Brush)shell.FindResource("Bg") };
        root.Children.Add(shell);
        LayOut(root, ShellFrame.DesignWidth, ShellFrame.DesignHeight);
        return (shell, root);
    }

    // The normal window's page with its content hidden, at 96 DPI.
    static byte[] NormalPage(ShellView shell, Grid root) =>
        Pixels(WithoutContent(LiveLayout(shell), () => Render(root, ShellFrame.DesignWidth, ShellFrame.DesignHeight, 96)));

    // The design's own page, shown in the normal window, is the same picture as the page that stands in for it (one crop of the page art in
    // every window): under the title bar's bottom down to the page's bottom, across the page area, the page with the layout's content hidden
    // equals the shell with the whole live page hidden (its art; a mean channel difference of at most OverArtTolerance).
    static string OwnPageCrop(DesignId design)
    {
        var (shell, root) = Normal(AppTheme.Outlast, design, false);
        var layout = LiveLayout(shell);
        var live = BoxIn(shell.Live, root);
        Need(shell.Live.LayoutScale == 1 && ((FrameworkElement)layout.FindName("PageHost")).Visibility == Visibility.Visible,
            "the normal window does not show the layout's own page");
        var shown = NormalPage(shell, root);
        shell.Live.Visibility = Visibility.Hidden;
        var standIn = Pixels(Render(root, ShellFrame.DesignWidth, ShellFrame.DesignHeight, 96));
        shell.Live.Visibility = Visibility.Visible;
        var (left, right) = ((int)Math.Ceiling(live.Left), (int)Math.Floor(live.Right) - 1);
        var (top, bottom) = ((int)Math.Ceiling(ShellFrame.CaptionHeight) + 1, (int)Math.Floor(live.Bottom) - 1);
        var off = AreaDifference(standIn, shown, (int)ShellFrame.DesignWidth, left, right, top, bottom);
        var detail = $"own page against the shell's art {off:0.###}, {left}..{right} x {top}..{bottom}";
        Need(off <= OverArtTolerance, "the own page is another crop of the art: " + detail);
        return detail;
    }

    // The normal window's lobby under the update bar shows the page art where it shows without the bar: the layout is scaled under the bar
    // and the shell's art, which the bar does not move, stands in for its own page. From the live page's top (below the title bar's reach)
    // to its bottom, across the page area, the bar's page (content hidden) equals the page without the bar (a mean channel difference of at
    // most OverArtTolerance).
    static string BarKeepsArt(DesignId design)
    {
        var (plain, plainRoot) = Normal(AppTheme.Outlast, design, false);
        var (barred, barRoot) = Normal(AppTheme.Outlast, design, true);
        Need(barred.Live.LayoutScale < 1, $"the layout is not scaled under the bar ({barred.Live.LayoutScale:0.###})");
        var barLive = BoxIn(barred.Live, barRoot);
        var (left, right) = ((int)Math.Ceiling(barLive.Left), (int)Math.Floor(barLive.Right) - 1);
        var top = Math.Max((int)Math.Ceiling(barLive.Top) + 1, (int)Math.Ceiling(ShellFrame.CaptionHeight) + 1);
        var bottom = (int)Math.Floor(barLive.Bottom) - 1;
        var off = AreaDifference(NormalPage(plain, plainRoot), NormalPage(barred, barRoot), (int)ShellFrame.DesignWidth, left, right, top, bottom);
        var detail = $"under the bar against without it: {off:0.###}, {left}..{right} x {top}..{bottom}";
        Need(off <= OverArtTolerance, "the art moves when the bar shows: " + detail);
        return detail;
    }

    // --- the owner's pictures ---

    static void OwnerPictures(string outDir)
    {
        foreach (var theme in new[] { AppTheme.Modern, AppTheme.Outlast })
        {
            foreach (var choice in new[] { UiScale.Auto, UiScale.Percent100, UiScale.Percent75, UiScale.Percent50 })
            {
                var (shell, _) = Maximized(theme, choice);
                PageScenes.SettingsScene(shell, PageScenes.Sample(), null, false, page: SettingsPage.General);
                shell.Settings.General.ShowScale(choice, null);
                Save(Draw(shell).Bitmap, outDir, $"owner-genel-{Name(choice)}-{Name(theme)}");
            }
            foreach (var choice in new[] { UiScale.Auto, UiScale.Percent75 })
            {
                var (shell, _) = Maximized(theme, choice);
                PageScenes.ShowTrial(shell, PreviewData.Cycle(Clock.Started)[11]);
                // Modern draws ModernLayout (whatever the design), Outlast design 5.
                Save(Draw(shell).Bitmap, outDir, theme == AppTheme.Modern ? $"owner-live-m-nocode-{Name(choice)}" : $"owner-live-d5-nocode-{Name(choice)}-outlast");
                var (lobby, _) = Maximized(theme, choice);
                Lobby(lobby);
                Save(Draw(lobby).Bitmap, outDir, $"owner-lobby-{Name(choice)}-{Name(theme)}");
            }
        }
        foreach (var choice in new[] { UiScale.Auto, UiScale.Percent75 })
        {
            var (known, _) = Maximized(AppTheme.Modern, choice);
            PageScenes.ShowTrial(known, PreviewData.Cycle(Clock.Started)[2]);
            Save(Draw(known).Bitmap, outDir, $"owner-live-m-known-{Name(choice)}");
        }
        // The normal window's lobby on his screen (Otomatik is 1 there: 1184 x 720 DIP at 144 DPI).
        foreach (var theme in new[] { AppTheme.Modern, AppTheme.Outlast })
        {
            var (_, normalRoot) = Normal(theme, DesignId.Design5, false);
            Save(Render(normalRoot, ShellFrame.DesignWidth, ShellFrame.DesignHeight, Dpi), outDir, $"owner-normal-lobby-{Name(theme)}");
        }
    }

    // --- helpers ---

    // A new shell of <theme> laid out as a maximized window on the owner's area (or the one given) at <choice> (no inset), as
    // MainWindow.ApplyFrame does it.
    static (ShellView Shell, MaximizedFrame Frame) Maximized(AppTheme theme, UiScale choice, double width = AreaWidth, double height = AreaHeight)
    {
        var shell = Shells.New(theme);
        var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), width, height, choice);
        ShellFit.Maximize(shell, frame);
        return (shell, frame);
    }

    // The window: the theme's background, the shell in a top-aligned Uniform Viewbox, laid out on the area and drawn at its DPI (the
    // owner's area at 144 DPI).
    static (Grid Root, RenderTargetBitmap Bitmap) Draw(ShellView shell, double width = AreaWidth, double height = AreaHeight, double dpi = Dpi)
    {
        var root = new Grid { Width = width, Height = height, Background = (Brush)shell.FindResource("Bg") };
        root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Child = shell });
        LayOut(root, width, height);
        return (root, Render(root, width, height, dpi));
    }

    static RenderTargetBitmap Render(FrameworkElement root, double width, double height, double dpi)
    {
        var bmp = new RenderTargetBitmap((int)Math.Round(width * dpi / 96), (int)Math.Round(height * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
        bmp.Render(root);
        return bmp;
    }

    static void LayOut(FrameworkElement root, double width, double height)
    {
        var size = new Size(width, height);
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        root.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    }

    static void Save(BitmapSource bmp, string outDir, string name)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using (var stream = File.Create(Path.Combine(outDir, name + ".png"))) encoder.Save(stream);
        Console.WriteLine(name + ".png");
    }

    static byte[] Pixels(BitmapSource bmp)
    {
        var pixels = new byte[bmp.PixelWidth * bmp.PixelHeight * 4];
        bmp.CopyPixels(pixels, bmp.PixelWidth * 4, 0);
        return pixels;
    }

    static (int R, int G, int B) Pixel(byte[] pixels, int width, int x, int y)
    {
        var i = (y * width + x) * 4;
        return (pixels[i + 2], pixels[i + 1], pixels[i]);
    }

    static FrameworkElement LiveLayout(ShellView shell) =>
        VisualReading.Descendants(shell.Live).OfType<FrameworkElement>().FirstOrDefault(e => e is ILiveLayout)
        ?? throw new InvalidOperationException("no live layout");

    // The page row: the title row's bottom down to the shell's bottom (the bars' and the pages' dock).
    static FrameworkElement PageRow(ShellView shell) => (FrameworkElement)shell.Update.Parent;

    static Rect BoxIn(FrameworkElement part, Visual ancestor) =>
        part.TransformToAncestor(ancestor).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));

    static bool Near(double a, double b) => Math.Abs(a - b) <= Tolerance;

    static string Short(string key) => VisualReading.Short(key);
}
