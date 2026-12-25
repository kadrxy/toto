using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using static VisualReading;

// NOTES-CHECK: the Notlar tab (NotesView) in all ten languages, each on an Outlast and then a Modern shell (the Modern lines and pictures
// are named -m). Güncellemeler shows the repo's notes/updates.json; Yakında and
// Murkoff notları show SAMPLE notes built here, each marked "Örnek" / "Sample" (never shipped: the real ones come from the server). The parts
// are found by their AutomationIds and names. Writes only notes-updates|roadmap|murkoff|empty|offline[-m]-<lang>.png into the <outDir> it is given.

/// <summary>The Notlar tab's scenes and checks.</summary>
static class NotesChecks
{
    static readonly string[] CheckNames =
    {
        "seg-indicator-under-selected", "no-clipped-text", "long-note-scrolls-to-end", "language-pick", "empty-line", "offline-line", "rtl",
        "dates-in-culture", "disclaimer-on-murkoff",
    };

    // The app's own words follow the language's flow; the note texts (Turkish or English, versions) and the dates (data) stay left to right.
    static readonly string[] AppIds = { "notes-state", "roadmap-tag-text", "notes-disclaimer" };
    static readonly string[] NoteIds = { "notes-version", "notes-date", "notes-line", "roadmap-title", "roadmap-text", "memo-date", "memo-who", "memo-text", "memo-source" };

    // --- SAMPLE notes: for the pictures and the checks only, never shipped ---

    static readonly DateOnly SampleDay = new(2026, 12, 1);
    static readonly DateOnly SampleLongDay = new(2026, 11, 15);
    static readonly string SampleLongLine = Repeat("Örnek uzun satır, yalnızca taşma denemesi. ", 600);
    static readonly string SampleLongLineEn = Repeat("Sample long line, only an overflow test. ", 600);
    static readonly string SampleLongWho = Repeat("Örnek imza, uzun ad denemesi ", 80);
    static readonly string SampleLongStatement = string.Join("\n", Enumerable.Range(1, 40).Select(i => "Örnek not, satır " + i + ": yalnızca uzun metin denemesi."))[..1000];

    static readonly NoteItem[] SampleRoadmap =
    {
        new(1, NoteKind.Roadmap, "Örnek: ada için yeni bir görünüm", "Sample: a new look for the island",
            "Örnek satır: yalnızca görüntü denemesi.", "Sample line: only a look test.", NoteState.Planned, null, null, null),
        // No English: every language shows the Turkish title.
        new(2, NoteKind.Roadmap, "Örnek: daha hızlı açılış", null, "", null, NoteState.Doing, null, null, null),
        new(3, NoteKind.Roadmap, "Örnek: uzun satır", "Sample: a long line", SampleLongLine, SampleLongLineEn, NoteState.Planned, null, null, null),
    };

    static readonly NoteItem[] SampleMurkoff =
    {
        new(4, NoteKind.Murkoff, null, null, "Örnek not: bu kart yalnızca görüntü denemesidir.", "Sample note: this card only tests the look.",
            null, "Örnek imza", "Örnek kaynak: yalnızca deneme", SampleDay),
        // No English: every language shows the Turkish statement.
        new(5, NoteKind.Murkoff, null, null, SampleLongStatement, null, null, SampleLongWho, null, SampleLongDay),
    };

    static NoteList Sample() => new(SampleRoadmap, SampleMurkoff);

    static string Repeat(string part, int length)
    {
        var text = string.Concat(Enumerable.Repeat(part, length / part.Length + 1));
        return text[..length];
    }

    /// <summary>Draws every scene in every language and prints one NOTES-CHECK line per check; returns the number of BAD lines.</summary>
    public static int Run(string outDir, string localesFolder, string notesFolder)
    {
        var bad = 0;
        var previousLocales = Art.LocalesFolder;
        var previousNotes = Art.NotesFolder;
        try
        {
            Art.LocalesFolder = localesFolder;
            Art.NotesFolder = notesFolder;
            if (Art.ReleaseNotes().Count == 0) throw new InvalidOperationException("no release notes in " + notesFolder);
            foreach (var language in Locales.All)
                foreach (var (theme, suffix) in new[] { (AppTheme.Outlast, ""), (AppTheme.Modern, "-m") })
                {
                    UiLanguage.Use(language);
                    var problems = CheckNames.ToDictionary(name => name, _ => new List<string>());
                    Scenes(outDir, language, theme, suffix, problems);
                    Shells.LetGo();
                    foreach (var name in CheckNames)
                    {
                        var found = problems[name];
                        if (found.Count > 0) bad++;
                        Console.WriteLine("NOTES-CHECK " + (found.Count == 0 ? "ok " : "BAD ") + name + suffix + " " + language
                            + (found.Count == 0 ? "" : ": " + string.Join("; ", found.Distinct().Take(6))));
                    }
                }
        }
        finally
        {
            Art.LocalesFolder = previousLocales;
            Art.NotesFolder = previousNotes;
            UiLanguage.Use(Locales.Turkish);
            // What runs next reads the Outlast theme in the application's resources.
            Shells.New();
            Shells.LetGo();
        }
        return bad;
    }

    // One shell per language, Notlar shown, through its four states: the repo notes, the sample server notes, none, offline.
    static void Scenes(string outDir, string language, AppTheme theme, string suffix, Dictionary<string, List<string>> problems)
    {
        void Check(string name, Func<IEnumerable<string>> run)
        {
            try { problems[name].AddRange(run()); }
            catch (Exception e) { problems[name].Add(e.GetType().Name + ": " + e.Message); }
        }

        var shell = Shells.New(theme);
        shell.ShowTab(ShellTab.Notes);
        var view = shell.Notes;
        var turkish = language == Locales.Turkish;

        // Güncellemeler: the repo's file (the server pages are still blank).
        Show(shell, view, NotesPage.Updates);
        Save(shell, outDir, "notes-updates" + suffix + "-" + language + ".png");
        Check("no-clipped-text", () => Clipped(view));
        Check("language-pick", () => PickUpdates(view, turkish));
        Check("dates-in-culture", () => UpdateDates(view, language));

        // The sample server notes.
        Page(shell, NotesPage.Roadmap);
        Save(shell, outDir, "notes-roadmap" + suffix + "-" + language + ".png");
        Check("no-clipped-text", () => Clipped(view));
        Check("language-pick", () => PickRoadmap(view, turkish));
        Check("rtl", () => Directions(shell, view, language));
        Show(shell, view, NotesPage.Murkoff);
        Save(shell, outDir, "notes-murkoff" + suffix + "-" + language + ".png");
        Check("no-clipped-text", () => Clipped(view));
        Check("language-pick", () => PickMurkoff(view, turkish));
        Check("dates-in-culture", () => MemoDates(view));
        Check("disclaimer-on-murkoff", () => Disclaimer(shell, view));
        Check("rtl", () => Directions(shell, view, language));
        Show(shell, view, NotesPage.Updates);
        Check("rtl", () => Directions(shell, view, language));
        Check("seg-indicator-under-selected", () => Indicator(shell, view));
        Check("long-note-scrolls-to-end", () => ScrollsToEnd(shell, view));

        // No notes of either kind.
        view.ShowServer(new NoteList(Array.Empty<NoteItem>(), Array.Empty<NoteItem>()));
        Show(shell, view, NotesPage.Roadmap);
        Save(shell, outDir, "notes-empty" + suffix + "-" + language + ".png");
        Check("no-clipped-text", () => Clipped(view));
        Check("rtl", () => Directions(shell, view, language));
        Check("empty-line", () => EmptyLines(shell, view));
        Check("disclaimer-on-murkoff", () => Disclaimer(shell, view));

        // The server could not be reached.
        view.ShowServer(null);
        Show(shell, view, NotesPage.Murkoff);
        Save(shell, outDir, "notes-offline" + suffix + "-" + language + ".png");
        Check("no-clipped-text", () => Clipped(view));
        Check("rtl", () => Directions(shell, view, language));
        Check("offline-line", () => OfflineLines(shell, view));
        Check("disclaimer-on-murkoff", () => Disclaimer(shell, view));
    }

    /// <summary>
    /// Notlar on <paramref name="page"/>, laid out, with the sample server notes on Yakında and Murkoff notları (Güncellemeler shows
    /// the bundled notes of <see cref="Art.NotesFolder"/>).
    /// </summary>
    internal static void Page(ShellView shell, NotesPage page)
    {
        shell.ShowTab(ShellTab.Notes);
        shell.Notes.ShowServer(Sample());
        Show(shell, shell.Notes, page);
    }

    // --- The checks ---

    // The red fill sits exactly under the picked tab (its left and right edge, the control's full height), the picked tab is the only one
    // checked and its page the only one shown, for each of the three pages.
    static IEnumerable<string> Indicator(ShellView shell, NotesView view)
    {
        var problems = new List<string>();
        var host = Named<FrameworkElement>(view, "SegHost");
        var fill = Named<FrameworkElement>(view, "SegIndicator");
        foreach (var page in Enum.GetValues<NotesPage>())
        {
            Show(shell, view, page);
            if (view.Page != page) problems.Add("Page is " + view.Page + " after ShowPage(" + page + ")");
            foreach (var other in Enum.GetValues<NotesPage>())
            {
                var tab = Named<RadioButton>(view, SegName(other));
                if ((tab.IsChecked == true) != (other == page)) problems.Add(SegName(other) + " checked " + tab.IsChecked + " on " + page);
                if (VisualReading.Shown(view.ScrollArea(other), view) != (other == page)) problems.Add("the " + other + " page shown " + !(other == page) + " on " + page);
            }
            if (fill.Visibility != Visibility.Visible) problems.Add("the fill is hidden on " + page);
            var picked = Named<RadioButton>(view, SegName(page));
            var under = Bounds(fill, host);
            var over = Bounds(picked, host);
            if (Math.Abs(under.Left - over.Left) > 0.5 || Math.Abs(under.Right - over.Right) > 0.5)
                problems.Add($"the fill spans {under.Left:0.#}..{under.Right:0.#}, the {page} tab {over.Left:0.#}..{over.Right:0.#}");
            if (Math.Abs(under.Top - over.Top) > 0.5 || Math.Abs(under.Bottom - over.Bottom) > 0.5)
                problems.Add($"the fill is {under.Top:0.#}..{under.Bottom:0.#} high, the tab {over.Top:0.#}..{over.Bottom:0.#}");
        }
        var x = Enum.GetValues<NotesPage>().Select(p => Bounds(Named<RadioButton>(view, SegName(p)), host).Left).ToArray();
        if (!(x[0] < x[1] && x[1] < x[2])) problems.Add("the tabs are not Güncellemeler, Yakında, Murkoff notları from the left");
        return problems;
    }

    // Every shown text of the tab is whole: it gets the size it needs (measured as a detached copy) and no clip of itself or of an
    // ancestor cuts it. Inside a page's scroll area only the sides count at the viewport (scrolling cuts the top and bottom by design).
    static IEnumerable<string> Clipped(NotesView view)
    {
        var problems = new List<string>();
        var blocks = VisualReading.Descendants(view).OfType<TextBlock>().Where(b => b.Text.Length > 0 && VisualReading.Shown(b, view)).ToList();
        if (blocks.Count < 4) problems.Add("only " + blocks.Count + " texts shown on " + view.Page);
        foreach (var block in blocks)
        {
            var name = "'" + Short(block.Text) + "'" + (AutomationProperties.GetAutomationId(block) is { Length: > 0 } id ? " (" + id + ")" : "");
            var copy = new TextBlock
            {
                Text = block.Text, FontFamily = block.FontFamily, FontSize = block.FontSize, FontWeight = block.FontWeight, FontStyle = block.FontStyle,
                FontStretch = block.FontStretch, FlowDirection = block.FlowDirection, TextWrapping = block.TextWrapping, LineHeight = block.LineHeight,
                LineStackingStrategy = block.LineStackingStrategy, Padding = block.Padding, TextAlignment = block.TextAlignment,
            };
            // Modern's numbers are drawn with tabular digits (its MonoText), which are not as wide as the face's own.
            System.Windows.Documents.Typography.SetNumeralAlignment(copy, System.Windows.Documents.Typography.GetNumeralAlignment(block));
            // A wrapped copy gets one pixel more than the block: layout rounding (to device pixels) may have taken a fraction off a block
            // sized to its own text, which the detached, unrounded copy would answer with an extra line the block never drew.
            copy.Measure(new Size(block.TextWrapping == TextWrapping.NoWrap ? double.PositiveInfinity : block.ActualWidth + 1, double.PositiveInfinity));
            if (copy.DesiredSize.Width > block.ActualWidth + 1 || copy.DesiredSize.Height > block.ActualHeight + 0.5)
                problems.Add($"{name} needs {copy.DesiredSize.Width:0.#} x {copy.DesiredSize.Height:0.#}, has {block.ActualWidth:0.#} x {block.ActualHeight:0.#}");
            if (block.TextTrimming != TextTrimming.None && Trimmed(block)) problems.Add(name + " is trimmed");
            var box = Bounds(block, view);
            for (DependencyObject? at = block; at is not null && !ReferenceEquals(at, view); at = VisualTreeHelper.GetParent(at))
            {
                if (at is not FrameworkElement node) continue;
                var sidesOnly = node is ScrollContentPresenter;
                var clips = new List<Rect>();
                if (LayoutInformation.GetLayoutClip(node) is { } layoutClip) clips.Add(layoutClip.Bounds);
                if (node.ClipToBounds || sidesOnly) clips.Add(new Rect(0, 0, node.ActualWidth, node.ActualHeight));
                foreach (var clip in clips)
                {
                    var room = node.TransformToAncestor(view).TransformBounds(clip);
                    var cut = box.Left < room.Left - 0.5 || box.Right > room.Right + 0.5
                        || (!sidesOnly && (box.Top < room.Top - 0.5 || box.Bottom > room.Bottom + 0.5));
                    if (cut) problems.Add($"{name} at {Text(box)} is cut by {Text(room)} of {node.GetType().Name} {node.Name}".TrimEnd());
                }
            }
        }
        return problems;
    }

    // Each page scrolled to its end shows its last part whole inside the viewport; the long sample memo makes Murkoff notları scroll.
    static IEnumerable<string> ScrollsToEnd(ShellView shell, NotesView view)
    {
        var problems = new List<string>();
        foreach (var (page, lastId) in new[] { (NotesPage.Updates, "notes-release"), (NotesPage.Roadmap, "roadmap-card"), (NotesPage.Murkoff, "notes-disclaimer") })
        {
            Show(shell, view, page);
            view.ScrollToEnd();
            LayOut(shell);
            var area = view.ScrollArea(page);
            if (page == NotesPage.Murkoff && area.ScrollableHeight <= 0) problems.Add("Murkoff notları does not scroll with the 1000-character memo");
            if (Math.Abs(area.VerticalOffset - area.ScrollableHeight) > 0.5)
                problems.Add($"{page} stops at {area.VerticalOffset:0.#} of {area.ScrollableHeight:0.#}");
            var last = ById(area, lastId).LastOrDefault();
            if (last is null)
            {
                problems.Add(page + " has no " + lastId);
            }
            else
            {
                var box = Bounds(last, area);
                if (box.Bottom > area.ViewportHeight + 0.5 || box.Bottom < 0)
                    problems.Add($"the last {lastId} of {page} ends at {box.Bottom:0.#}, the viewport at {area.ViewportHeight:0.#}");
            }
            if (page == NotesPage.Murkoff && ById(area, "memo-text").LastOrDefault() is { } longest)
            {
                var box = Bounds(longest, area);
                if (box.Bottom > area.ViewportHeight + 0.5) problems.Add($"the long memo ends at {box.Bottom:0.#} below the viewport {area.ViewportHeight:0.#}");
            }
            area.ScrollToTop();
            LayOut(shell);
        }
        return problems;
    }

    // Turkish shows the Turkish texts; every other language the English ones, else the Turkish.
    static IEnumerable<string> PickUpdates(NotesView view, bool turkish)
    {
        var want = Art.ReleaseNotes().SelectMany(r => r.Lines).Select(line => turkish ? line.Tr : line.En).ToList();
        var shown = Texts(view.ScrollArea(NotesPage.Updates), "notes-line");
        return Same("release lines", want, shown);
    }

    static IEnumerable<string> PickRoadmap(NotesView view, bool turkish)
    {
        var area = view.ScrollArea(NotesPage.Roadmap);
        var problems = new List<string>();
        problems.AddRange(Same("titles", SampleRoadmap.Select(i => turkish ? i.Title! : i.TitleEn ?? i.Title!).ToList(), Texts(area, "roadmap-title")));
        problems.AddRange(Same("lines", SampleRoadmap.Select(i => turkish ? i.Text : i.TextEn ?? i.Text).Where(t => t.Length > 0).ToList(), Texts(area, "roadmap-text")));
        // No English: the Turkish title in every language.
        if (!Texts(area, "roadmap-title").Contains(SampleRoadmap[1].Title!)) problems.Add("the title without English is not shown in Turkish");
        return problems;
    }

    static IEnumerable<string> PickMurkoff(NotesView view, bool turkish)
    {
        var area = view.ScrollArea(NotesPage.Murkoff);
        var problems = new List<string>();
        problems.AddRange(Same("statements", SampleMurkoff.Select(i => turkish ? i.Text : i.TextEn ?? i.Text).ToList(), Texts(area, "memo-text")));
        problems.AddRange(Same("sources", SampleMurkoff.Where(i => i.Source is not null).Select(i => i.Source!).ToList(), Texts(area, "memo-source")));
        if (!Texts(area, "memo-text").Contains(SampleLongStatement)) problems.Add("the statement without English is not shown in Turkish");
        return problems;
    }

    // Dates are written as the language writes them (its culture's short date); the culture is the language's.
    static IEnumerable<string> UpdateDates(NotesView view, string language)
    {
        var problems = new List<string>();
        var culture = Strings.Current.Culture;
        if (culture.Name != language) problems.Add("the culture is " + culture.Name);
        var want = Art.ReleaseNotes().Where(r => r.Date is not null).Select(r => Locales.ShortDate(r.Date!.Value, culture)).ToList();
        if (want.Count == 0) problems.Add("no dated release in the repo file");
        var shown = Texts(view.ScrollArea(NotesPage.Updates), "notes-date");
        problems.AddRange(Same("release dates", want, shown));
        problems.AddRange(Marks(shown));
        problems.AddRange(LeftToRight(ById(view.ScrollArea(NotesPage.Updates), "notes-date")));
        // The undated release (the newest one in the repo file) shows no date.
        var releases = ById(view.ScrollArea(NotesPage.Updates), "notes-release");
        if (releases.Count != Art.ReleaseNotes().Count) problems.Add(releases.Count + " releases shown of " + Art.ReleaseNotes().Count);
        return problems;
    }

    static IEnumerable<string> MemoDates(NotesView view)
    {
        var culture = Strings.Current.Culture;
        var area = view.ScrollArea(NotesPage.Murkoff);
        var shown = Texts(area, "memo-date");
        return Same("memo dates", SampleMurkoff.Select(i => Locales.ShortDate(i.Date!.Value, culture)).ToList(), shown)
            .Concat(Same("memo names", SampleMurkoff.Select(i => i.Who!).ToList(), Texts(area, "memo-who")))
            .Concat(Marks(shown))
            .Concat(LeftToRight(ById(area, "memo-date")));
    }

    // A shown date holds no invisible format character (a direction mark): the bundled fonts draw those as boxes.
    static IEnumerable<string> Marks(IEnumerable<string> dates) =>
        dates.Where(d => d.Any(IsFormat)).Select(d => "'" + d + "' holds a format character");

    // Dates are data: left to right in every language (Veriler's dates too).
    static IEnumerable<string> LeftToRight(IEnumerable<FrameworkElement> dates) =>
        dates.Where(d => d.FlowDirection != FlowDirection.LeftToRight).Select(d => AutomationProperties.GetAutomationId(d) + " flows " + d.FlowDirection);

    static bool IsFormat(char c) => char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format;

    // The fan-project notice ends Murkoff notları in every state (below every memo or state line) and shows on no other page.
    static IEnumerable<string> Disclaimer(ShellView shell, NotesView view)
    {
        var problems = new List<string>();
        foreach (var page in new[] { NotesPage.Updates, NotesPage.Roadmap })
        {
            Show(shell, view, page);
            if (ById(view.ScrollArea(page), "notes-disclaimer").Count > 0) problems.Add("the notice shows on " + page);
        }
        Show(shell, view, NotesPage.Murkoff);
        var area = view.ScrollArea(NotesPage.Murkoff);
        var notices = ById(area, "notes-disclaimer").OfType<TextBlock>().ToList();
        if (notices.Count != 1) return problems.Append(notices.Count + " notices on Murkoff notları");
        var notice = notices[0];
        if (string.IsNullOrWhiteSpace(notice.Text) || notice.Text != WindowText.NotesDisclaimer || notice.Text == nameof(WindowText.NotesDisclaimer))
            problems.Add("the notice reads '" + Short(notice.Text) + "'");
        var top = Bounds(notice, area).Top;
        foreach (var part in ById(area, "memo-card").Concat(ById(area, "notes-state")))
            if (Bounds(part, area).Bottom > top + 0.5) problems.Add("the notice is not below every memo and line");
        return problems;
    }

    // No notes of a kind: that page shows the one empty line and nothing else; an empty Güncellemeler does the same.
    static IEnumerable<string> EmptyLines(ShellView shell, NotesView view)
    {
        var problems = new List<string>();
        problems.AddRange(OneLine(shell, view, NotesPage.Roadmap, WindowText.NotesEmpty, nameof(WindowText.NotesEmpty)));
        problems.AddRange(OneLine(shell, view, NotesPage.Murkoff, WindowText.NotesEmpty, nameof(WindowText.NotesEmpty)));
        view.ShowUpdates(Array.Empty<ReleaseNote>());
        problems.AddRange(OneLine(shell, view, NotesPage.Updates, WindowText.NotesEmpty, nameof(WindowText.NotesEmpty)));
        view.ShowUpdates(Art.ReleaseNotes());
        Show(shell, view, NotesPage.Updates);
        if (ById(view.ScrollArea(NotesPage.Updates), "notes-release").Count != Art.ReleaseNotes().Count) problems.Add("the releases do not come back");
        return problems;
    }

    // Offline: Yakında and Murkoff notları show the offline line and nothing else; Güncellemeler (bundled) keeps its releases.
    static IEnumerable<string> OfflineLines(ShellView shell, NotesView view)
    {
        var problems = new List<string>();
        problems.AddRange(OneLine(shell, view, NotesPage.Roadmap, WindowText.AccessOffline, nameof(WindowText.AccessOffline)));
        problems.AddRange(OneLine(shell, view, NotesPage.Murkoff, WindowText.AccessOffline, nameof(WindowText.AccessOffline)));
        Show(shell, view, NotesPage.Updates);
        var area = view.ScrollArea(NotesPage.Updates);
        if (ById(area, "notes-release").Count != Art.ReleaseNotes().Count || ById(area, "notes-state").Count > 0) problems.Add("offline changed Güncellemeler");
        return problems;
    }

    static IEnumerable<string> OneLine(ShellView shell, NotesView view, NotesPage page, string text, string key)
    {
        Show(shell, view, page);
        var area = view.ScrollArea(page);
        var lines = ById(area, "notes-state").OfType<TextBlock>().ToList();
        var problems = new List<string>();
        if (lines.Count != 1 || lines[0].Text != text) problems.Add(page + " shows " + lines.Count + " lines: " + string.Join(" | ", lines.Select(l => Short(l.Text))));
        if (string.IsNullOrWhiteSpace(text) || text == key) problems.Add("no text for " + key);
        foreach (var id in new[] { "notes-release", "roadmap-card", "memo-card" })
            if (ById(area, id).Count > 0) problems.Add(page + " still shows a " + id);
        return problems;
    }

    // The app's own texts flow as the language does (Arabic right to left); the note texts stay left to right; the layout never mirrors.
    static IEnumerable<string> Directions(ShellView shell, NotesView view, string language)
    {
        var problems = new List<string>();
        var want = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        if (language == "ar-SA" && want != FlowDirection.RightToLeft) problems.Add("ar-SA is not right to left");
        if (language != "ar-SA" && want != FlowDirection.LeftToRight) problems.Add(language + " is right to left");
        if (view.FlowDirection != FlowDirection.LeftToRight || shell.FlowDirection != FlowDirection.LeftToRight) problems.Add("the layout is mirrored");
        var title = Named<PageTitle>(view, "Title").Label;
        if (title.FlowDirection != want) problems.Add("the title flows " + title.FlowDirection);
        foreach (var page in Enum.GetValues<NotesPage>())
            foreach (var label in VisualReading.Descendants(Named<RadioButton>(view, SegName(page))).OfType<TextBlock>())
                if (label.FlowDirection != want) problems.Add(SegName(page) + " flows " + label.FlowDirection);
        var area = view.ScrollArea(view.Page);
        foreach (var id in AppIds)
            foreach (var block in ById(area, id))
                if (block.FlowDirection != want) problems.Add(id + " flows " + block.FlowDirection);
        foreach (var id in NoteIds)
            foreach (var block in ById(area, id))
                if (block.FlowDirection != FlowDirection.LeftToRight) problems.Add(id + " flows " + block.FlowDirection);
        return problems;
    }

    // --- Helpers ---

    static string SegName(NotesPage page) => page switch
    {
        NotesPage.Roadmap => "SegRoadmap",
        NotesPage.Murkoff => "SegMurkoff",
        _ => "SegUpdates",
    };

    static void Show(ShellView shell, NotesView view, NotesPage page)
    {
        view.ShowPage(page);
        LayOut(shell);
    }

    static IEnumerable<string> Same(string what, IReadOnlyList<string> want, IReadOnlyList<string> shown)
    {
        if (want.Count != shown.Count) return new[] { $"{shown.Count} {what} shown, {want.Count} wanted" };
        for (var i = 0; i < want.Count; i++)
            if (want[i] != shown[i]) return new[] { $"{what} #{i + 1} reads '{Short(shown[i])}', wanted '{Short(want[i])}'" };
        return Array.Empty<string>();
    }

    static List<string> Texts(DependencyObject root, string id) => ById(root, id).OfType<TextBlock>().Select(b => b.Text).ToList();

    // The shown elements under <root> with the AutomationId, in visual order.
    static List<FrameworkElement> ById(DependencyObject root, string id) =>
        VisualReading.Descendants(root).OfType<FrameworkElement>().Where(e => AutomationProperties.GetAutomationId(e) == id && VisualReading.Shown(e, root)).ToList();

    static T Named<T>(FrameworkElement scope, string name) where T : class =>
        scope.FindName(name) as T ?? throw new InvalidOperationException("no " + name);

    static string Text(Rect rect) => $"{rect.Left:0.#},{rect.Top:0.#} {rect.Width:0.#}x{rect.Height:0.#}";

    static void LayOut(FrameworkElement root) =>
        LayOut(root, new Size(double.IsNaN(root.Width) ? ShellFrame.DesignWidth : root.Width, double.IsNaN(root.Height) ? ShellFrame.DesignHeight : root.Height));

    static void LayOut(FrameworkElement root, Size size)
    {
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        root.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    }

    static void Save(ShellView shell, string outDir, string file)
    {
        LayOut(shell);
        var bmp = new RenderTargetBitmap((int)Math.Round(ShellFrame.DesignWidth * 2), (int)Math.Round(ShellFrame.DesignHeight * 2), 192, 192, PixelFormats.Pbgra32);
        bmp.Render(shell);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        File.WriteAllBytes(Path.Combine(outDir, file), stream.ToArray());
        Console.WriteLine(file);
    }
}
