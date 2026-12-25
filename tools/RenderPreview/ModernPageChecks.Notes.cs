using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using static VisualReading;

// Notlar's three pages under Modern (page and scene have one name).
//   newest-mark: the newest release is marked by its red node, halo and diamonds only; its card's edge is every card's; every version
//   number is in the UI face.
//   roadmap-mark: the pill of what is being done has a red disc, no game tag; every pill's edge lies over its own fill.
//   page-rise: a picked page rises and does not fade, in both themes.
//   column-stays-<page>: the cards' edges are the title's column's (the tab strip's), with a scroll bar and without.
//   memo: Murkoff's memos are glass cards as wide as the column, 14 apart, with no paper and no clip; their fonts, colours and rule, and
//   the fan-project notice's colour.
//   plain-<page>: nothing on the page has an opacity mask or an effect (the app draws in software).

static partial class ModernPageChecks
{
    static partial void NotePages()
    {
        Line("newest-mark", NewestMark);
        Line("memo", Memos);
        Line("roadmap-mark", RoadmapMark);
        Line("page-rise", PageRises);
        foreach (var page in new[] { "notes-updates", "notes-roadmap", "notes-murkoff" })
        {
            Line("plain-" + page, () => Plain(page));
            Line("column-stays-" + page, () => ColumnStays(page));
            Cards(page, page);
            Fits(page, page);
            Textures(page, page);
            Budget(page);
        }
    }

    static void NewestMark()
    {
        var shell = Build("notes-updates", AppTheme.Modern, Locales.Turkish);
        var releases = Ids(shell.Notes, "notes-release");
        Need(releases.Count > 1, releases.Count + " releases");
        var problems = new List<string>();
        for (var i = 0; i < releases.Count; i++)
        {
            var newest = i == 0;
            var parts = VisualReading.Descendants(releases[i]).ToList();
            var nodes = parts.OfType<Ellipse>().Select(e => ColourOf(e.Fill)).ToList();
            var diamonds = parts.OfType<Rectangle>().Where(r => r.Width == 6).Select(r => ColourOf(r.Fill)).ToList();
            var want = newest ? new[] { Hex("#38E5484D"), Hex("#E5484D") } : new[] { Hex("#1A1A1D") };
            if (!nodes.SequenceEqual(want)) problems.Add("release " + i + "'s node is " + string.Join(",", nodes));
            var diamond = Hex(newest ? "#E5484D" : "#73FFFFFF");
            if (diamonds.Count == 0 || diamonds.Any(c => c != diamond)) problems.Add("release " + i + "'s diamonds are " + string.Join(",", diamonds.Distinct()));
            var cards = parts.OfType<PageCard>().ToList();
            if (cards.Count != 1 || ColourOf(cards[0].BorderBrush) != Hex(Over(GlassFill, "#17FFFFFF")))
                problems.Add("release " + i + "'s card edge is " + (cards.Count == 1 ? cards[0].BorderBrush.ToString() : cards.Count + " cards"));
            var version = Ids(releases[i], "notes-version").OfType<TextBlock>().Single();
            if (!version.FontFamily.Equals(shell.FindResource("UiFont")) || version.FontSize != 20 || version.FontWeight != FontWeights.SemiBold
                    || System.Windows.Documents.Typography.GetNumeralAlignment(version) != FontNumeralAlignment.Tabular)
                problems.Add("release " + i + "'s version is " + version.FontFamily.Source + " " + version.FontSize + " " + version.FontWeight
                    + " " + System.Windows.Documents.Typography.GetNumeralAlignment(version));
        }
        Need(problems.Count == 0, string.Join("; ", problems.Take(6)));
    }

    static void Memos()
    {
        var updates = Build("notes-updates", AppTheme.Modern, Locales.Turkish);
        var release = Bounds(Ids(updates.Notes, "notes-release")[0], updates.Notes).Top;
        Shells.LetGo();

        var shell = Build("notes-murkoff", AppTheme.Modern, Locales.Turkish);
        var view = shell.Notes;
        var memos = Ids(view, "memo-card");
        Need(memos.Count == 2, memos.Count + " memos");
        var boxes = memos.Select(m => Bounds(m, view)).ToList();
        var problems = new List<string>();
        if (!Near(boxes[0].Top, release)) problems.Add("the first memo starts at " + boxes[0].Top + ", the first release at " + release);
        if (!Near(boxes[1].Top - boxes[0].Bottom, 14)) problems.Add("the memos are " + (boxes[1].Top - boxes[0].Bottom) + " apart");
        foreach (var memo in memos)
        {
            if (!Near(memo.ActualWidth, 1000)) problems.Add("a memo is " + memo.ActualWidth + " wide");
            if (memo is not PageCard card || card.Padding != new Thickness(22, 18, 22, 18)) problems.Add("a memo is not a card padded 22,18");
        }
        var title = (FontFamily)shell.FindResource("TitleFont");
        void Text(string id, double size, string colour)
        {
            var blocks = Ids(view, id).OfType<TextBlock>().ToList();
            if (blocks.Count == 0) problems.Add("no " + id);
            foreach (var block in blocks)
                if (!block.FontFamily.Equals(title) || block.FontSize != size || ColourOf(block.Foreground) != Hex(colour))
                    problems.Add(id + " is " + block.FontFamily.Source + " " + block.FontSize + " " + block.Foreground);
        }
        foreach (var id in new[] { "memo-date", "memo-dot", "memo-who", "memo-text" }) Text(id, 15, "#ECECEF");
        Text("memo-source", 12.5, "#B8FFFFFF");
        foreach (var statement in Ids(view, "memo-text").OfType<TextBlock>())
            if (statement.MaxWidth != 760 || statement.LineHeight != 23 || !Near(Bounds(statement, view).Left, boxes[0].Left + 23))
                problems.Add("a statement is at most " + statement.MaxWidth + " wide, lines " + statement.LineHeight + ", at " + Bounds(statement, view).Left);
        var parts = VisualReading.Descendants(view.ScrollArea(NotesPage.Murkoff)).ToList();
        var rules = memos.SelectMany(VisualReading.Descendants).OfType<Rectangle>().ToList();
        if (rules.Count != 2 || rules.Any(r => !Near(r.ActualHeight, 1) || ColourOf(r.Fill) != Hex("#14FFFFFF")))
            problems.Add("the rules are " + string.Join(",", rules.Select(r => r.ActualHeight + " " + r.Fill)));
        if (parts.Any(p => p is Border { Background: ImageBrush } or Shape { Fill: ImageBrush })) problems.Add("a part is filled with an image");
        if (Ids(view, "memo-clip").Count > 0) problems.Add("a memo has a clip");
        var notice = Ids(view, "notes-disclaimer").OfType<TextBlock>().Single();
        if (ColourOf(notice.Foreground) != Hex("#8CFFFFFF")) problems.Add("the notice is " + notice.Foreground);
        Need(problems.Count == 0, string.Join("; ", problems.Distinct().Take(8)));
    }

    static void RoadmapMark()
    {
        var shell = Build("notes-roadmap", AppTheme.Modern, Locales.Turkish);
        var tags = Ids(shell.Notes, "roadmap-tag").OfType<Border>().ToList();
        var pills = tags.Where(p => AutomationProperties.GetName(p) == WindowText.RoadmapDoing).ToList();
        Need(pills.Count == 1, pills.Count + " pills of what is being done");
        var parts = VisualReading.Descendants(pills[0]).ToList();
        var discs = parts.OfType<Ellipse>().ToList();
        Need(discs.Count == 1 && discs[0].Width == 8 && discs[0].Height == 8 && ColourOf(discs[0].Fill) == Hex("#E5484D"),
            "the pill has " + discs.Count + " discs" + (discs.Count == 1 ? ", " + discs[0].Width + " px " + discs[0].Fill : ""));
        Need(!parts.OfType<Image>().Any(), "the pill shows an image");
        Need(pills[0].Padding.Left == 10, "the pill is padded " + pills[0].Padding.Left + " on the left");
        Need(tags.Count > 1, tags.Count + " pills in all");
        foreach (var pill in tags)
        {
            var (fill, edge) = ReferenceEquals(pill, pills[0]) ? ("#2EE5484D", "#80E5484D") : ("#0FFFFFFF", "#26FFFFFF");
            var name = "the pill '" + AutomationProperties.GetName(pill) + "'";
            Colour(pill.Background, fill, name);
            Colour(pill.BorderBrush, Over(fill, edge), name + "'s edge");
        }
    }

    static void PageRises()
    {
        if (!Motion.Animates)
        {
            Console.WriteLine("page-rise not read: the system has animations off");
            return;
        }
        foreach (var theme in new[] { AppTheme.Outlast, AppTheme.Modern })
        {
            var shell = Build("notes-updates", theme, Locales.Turkish);
            KeysChecks.Click((RadioButton)shell.Notes.FindName("SegRoadmap"));
            var page = (UIElement)shell.Notes.FindName("RoadmapPageView");
            Need(page.RenderTransform is TranslateTransform { HasAnimatedProperties: true }, theme + ": the picked page does not rise");
            Need(!((FrameworkElement)page).HasAnimatedProperties && page.Opacity == 1,
                theme + ": the picked page fades");
        }
    }

    // The cards' edges against the tab strip's (the column the title starts in), on a page that scrolls and on one that does not, left
    // to right and right to left.
    static void ColumnStays(string scene)
    {
        var problems = new List<string>();
        var day = new DateOnly(2026, 12, 1);
        foreach (var language in new[] { Locales.Turkish, "ar-SA" })
            foreach (var count in new[] { 1, 40 })
            {
                var shell = Build(scene, AppTheme.Modern, language);
                var view = shell.Notes;
                var numbers = Enumerable.Range(1, count).ToList();
                if (scene == "notes-updates")
                    view.ShowUpdates(numbers.Select(i => new ReleaseNote("1.0." + i, day, new[] { new ReleaseLine("Örnek", "Sample") })).ToList());
                else
                    view.ShowServer(new NoteList(
                        numbers.Select(i => new NoteItem(i, NoteKind.Roadmap, "Örnek", "Sample", "", null, NoteState.Planned, null, null, null)).ToList(),
                        numbers.Select(i => new NoteItem(i, NoteKind.Murkoff, null, null, "Örnek", "Sample", null, "Örnek", null, day)).ToList()));
                LayOut(shell);
                var area = view.ScrollArea(view.Page);
                var what = language + " " + count + ": ";
                if (area.ScrollableHeight > 0 != count > 1) problems.Add(what + "scrolls by " + area.ScrollableHeight);
                var strip = Bounds((FrameworkElement)view.FindName("TabStrip"), view);
                var rows = Ids(area, scene switch { "notes-updates" => "notes-release", "notes-roadmap" => "roadmap-card", _ => "memo-card" });
                if (rows.Count != count) problems.Add(what + rows.Count + " cards");
                foreach (var box in rows.Select(r => Bounds(r, view)))
                    if (!Near(box.Left, strip.Left) || !Near(box.Right, strip.Right))
                        problems.Add(what + "a card spans " + box.Left + ".." + box.Right + ", the strip " + strip.Left + ".." + strip.Right);
                Shells.LetGo();
            }
        Need(problems.Count == 0, string.Join("; ", problems.Distinct().Take(6)));
    }

    static void Plain(string scene)
    {
        var shell = Build(scene, AppTheme.Modern, Locales.Turkish);
        var problems = VisualReading.Descendants(shell.Notes).OfType<UIElement>().Where(e => VisualReading.Shown((FrameworkElement)e, shell.Notes))
            .Where(e => e.OpacityMask is not null || e.Effect is not null)
            .Select(e => e.GetType().Name + " has " + (e.OpacityMask is not null ? "an opacity mask" : "an effect")).Distinct().ToList();
        Need(problems.Count == 0, string.Join("; ", problems));
    }

    static List<FrameworkElement> Ids(DependencyObject root, string id) =>
        VisualReading.Descendants(root).OfType<FrameworkElement>()
            .Where(e => AutomationProperties.GetAutomationId(e) == id && VisualReading.Shown(e, root)).ToList();

    static Color ColourOf(Brush? brush) => brush is SolidColorBrush solid ? solid.Color : default;
}
