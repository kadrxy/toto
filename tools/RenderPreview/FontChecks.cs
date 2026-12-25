using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using static PageScenes;
using static VisualReading;

// The UI font (Ayarlar > Genel > Yazı tipi; Art.ChoiceFont, ShellFonts).
//   FONT-WIDTH resolves-<face>: "Ayarlar" drawn in the face's family draws every glyph from the face's own file (a scaled face is a
//   composite family: this proves its folder URI resolves). resolves-<face>-comma: the same from a copy of the fonts folder under
//   <outDir>/comma,path (a comma in the install path must not split the composite's family list).
//   FONT-WIDTH <face>: four sample lines (Turkish, German, Russian, digits) at 15 DIP, Normal and Bold. Each line in the face's family
//   (at its factor) is no wider than in Inter (+0.5 DIP); a face whose factor is below 1 draws the four lines together at least 0.9 x
//   Inter's width. The line prints each line's Inter / face width ratio at factor 1 (the face loaded as a fixed font), from which
//   FontChoices.Scale is set (the largest two-decimal value at or below the smallest ratio), and each line's face / Inter ratio at the
//   factor with the sums.
//   FONT-FIT <face> <lang> <page>: the four other faces in ten languages on Ayarlar's five pages, Notlar's three, İstatistik and Canlı
//   durum (the lobby and a trial), in the Outlast theme, then on a Modern shell (<page>-m, live-m-lobby and live-m-trial). Each page is
//   drawn in Inter first; under the face the same texts show (the
//   shown TextBlocks in visual-tree order, same count and text), none draws an ellipsis that Inter did not (its glyph runs,
//   VisualReading.Trimmed) and none leaves its holder: the nearest element above it that holds Inter's block (its parent where Inter's
//   stays inside it, else the first ancestor that holds it; inside = its box, else its glyphs' ink, within 0.7 DIP on every machine, and
//   within the text's own negative margin where the holder is its parent).
//   A text placed on a Canvas (which measures what it holds unbounded, so the element on it grows with its text) must stay inside that
//   Canvas too where Inter's does. The line counts the texts checked in a holder further up than their parent, those checked in their
//   Canvas too, and the exempt ones (Inter's outside every element above it up to the shell, or outside its Canvas).
//   FONT-FIT control: a text whole in Inter in a box of its Inter width trims in Special Elite at factor 1 (the reading sees a trim).
//   FONT-FIT holder-control: Special Elite at factor 1 is seen leaving the box above an unsized Canvas (outside its parent in Inter)
//   and the Canvas a panel of its text is placed on, both of Inter's width (the reading sees a holder further up and a Canvas).
//   FONT-FIT overlays-untouched: an island pill draws the same glyphs (Inter's among them) before and after a shell switched to Special
//   Elite.
//   SWITCH-GATE switch-font-se-lobby: the lobby built in Inter and switched to Special Elite as the pick does it (the shell's fonts
//   rewritten, then its re-text pass) equals the lobby built in Special Elite; switch-font-inter-genel: Genel's font cards clicked
//   from Inter to Special Elite and back equal Genel built in Inter.
// Writes only the four gate pictures and the fonts' copy (comma,path/fonts) into the <outDir> it is given.

/// <summary>The UI font's checks.</summary>
static class FontChecks
{
    const double SampleSize = 15;

    // The FONT-WIDTH sample: Turkish, German and Russian words, and digits.
    static readonly string[] SampleLines =
    {
        "Canlı durum İstatistik Ayarlar Notlar Kaydet Düzelt Yazı tipi",
        "Einstellungen Übersicht Größe Schriftart Speichern",
        "Настройки Статистика Сохранить Шрифт",
        "0123456789 12:45 %150",
    };

    // How far a text may reach past its holder, in DIPs, on every machine (ScaleChecks' tolerance): the shell rounds its layout to device
    // pixels, so on a 150 % screen an edge moves in steps of 0.67 DIP.
    const double Slack = 0.7;

    // One shown text of a page: the block, its text, whether it drew an ellipsis (null: it drew no glyphs), the elements above it up to
    // the shell (Holders[0] its parent), which of them is the nearest that holds it (1 its parent; 0 none) and where the nearest Canvas
    // is among them (-1 none).
    readonly record struct Seen(TextBlock Block, string Text, bool? Ellipsis, List<FrameworkElement> Holders, int Holder, int Canvas);

    /// <summary>Runs every check (one FONT-WIDTH, FONT-FIT or SWITCH-GATE line each); returns the number of BAD lines.</summary>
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
            UiLanguage.Use(Locales.Turkish);
            foreach (var face in FontChoices.All) bad += Report("FONT-WIDTH", "resolves-" + Slug(face), () => Resolves(face));
            var commaAssets = CommaAssets(outDir);
            foreach (var face in FontChoices.All) bad += Report("FONT-WIDTH", "resolves-" + Slug(face) + "-comma", () => ResolvesFrom(commaAssets, face));
            foreach (var face in FontChoices.All) bad += Report("FONT-WIDTH", Slug(face), () => Widths(face));
            bad += Report("FONT-FIT", "control", Control);
            bad += Report("FONT-FIT", "holder-control", HolderControl);
            bad += Report("FONT-FIT", "overlays-untouched", OverlaysUntouched);
            foreach (var language in Locales.All)
            {
                UiLanguage.Use(language);
                foreach (var (page, theme, build) in Pages())
                {
                    bad += Faces(language, page, theme, build);
                    Shells.LetGo();
                }
            }
            UiLanguage.Use(Locales.Turkish);
            Gates(outDir);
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

    // One page in the four other faces against itself in Inter (in a frame of its own: its shells go before the next page's come).
    static int Faces(string language, string page, AppTheme theme, Action<ShellView> build)
    {
        var bad = 0;
        var inter = Read(Built(build, theme, FontChoice.Inter));
        foreach (var face in FontChoices.All.Where(f => f != FontChoice.Inter))
            bad += Report("FONT-FIT", Slug(face) + " " + language + " " + page, () => Compare(inter, Read(Built(build, theme, face))));
        return bad;
    }

    // Runs one check and prints its line (the detail in brackets, the problems after a colon); 1 for a BAD line.
    static int Report(string label, string name, Func<(string Detail, List<string> Problems)> check)
    {
        string detail;
        List<string> problems;
        try
        {
            (detail, problems) = check();
        }
        catch (Exception e)
        {
            (detail, problems) = ("", new List<string> { e.GetType().Name + ": " + e.Message });
        }
        var shown = problems.Distinct().ToList();
        Console.WriteLine(label + (shown.Count == 0 ? " ok " : " BAD ") + name + (detail.Length == 0 ? "" : " (" + detail + ")")
            + (shown.Count == 0 ? "" : ": " + string.Join("; ", shown.Take(6)) + (shown.Count > 6 ? $"; +{shown.Count - 6} more" : "")));
        return shown.Count == 0 ? 0 : 1;
    }

    static string Slug(FontChoice face) => face.ToString().ToLowerInvariant();

    // --- FONT-WIDTH ---

    // The file a face's "Ayarlar" comes from.
    static string FaceFile(FontChoice face) => face switch
    {
        FontChoice.SegoeUi => "segoeui.ttf",
        FontChoice.Oswald => "Oswald-SemiBold.ttf",
        FontChoice.CourierPrime => "CourierPrime-Regular.ttf",
        FontChoice.SpecialElite => "SpecialElite-Regular.ttf",
        _ => "Inter-Regular.ttf",
    };

    static (string, List<string>) Resolves(FontChoice face)
    {
        var block = new TextBlock { Text = "Ayarlar", FontFamily = Art.ChoiceFont(face), FontSize = SampleSize };
        var root = new Border { Child = block };
        LayOut(root, new Size(400, 100));
        var files = Glyphs(block).Select(g => g.File).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var problems = new List<string>();
        if (files.Count == 0) problems.Add("no glyphs drawn");
        else if (files.Count != 1 || !string.Equals(files[0], FaceFile(face), StringComparison.OrdinalIgnoreCase))
            problems.Add("drawn from " + string.Join(", ", files) + ", not " + FaceFile(face));
        return (string.Join(", ", files), problems);
    }

    // A copy of the fonts folder in <outDir>/comma,path/fonts: an install path may hold a comma, which a family list splits at.
    static string CommaAssets(string outDir)
    {
        var assets = Path.Combine(outDir, "comma,path");
        var fonts = Path.Combine(assets, "fonts");
        Directory.CreateDirectory(fonts);
        foreach (var file in Directory.GetFiles(Path.Combine(Art.Folder, "fonts")))
            File.Copy(file, Path.Combine(fonts, Path.GetFileName(file)), true);
        return assets;
    }

    // Resolves with the assets folder at <assets> (the font cache is cleared on the way in and out).
    static (string, List<string>) ResolvesFrom(string assets, FontChoice face)
    {
        var previous = Art.Folder;
        try
        {
            Art.Folder = assets;
            return Resolves(face);
        }
        finally
        {
            Art.Folder = previous;
        }
    }

    static (string, List<string>) Widths(FontChoice face)
    {
        var inter = Art.ChoiceFont(FontChoice.Inter);
        var scaled = Art.ChoiceFont(face);
        var fixedFace = AtFactorOne(face);
        var factor = FontChoices.Scale(face);
        var problems = new List<string>();
        var atOne = new List<string>();
        var atFactor = new List<string>();
        foreach (var weight in new[] { FontWeights.Normal, FontWeights.Bold })
        {
            var tag = weight == FontWeights.Bold ? "B" : "N";
            var ones = new List<string>();
            var scaledRatios = new List<string>();
            double interSum = 0, faceSum = 0;
            for (var i = 0; i < SampleLines.Length; i++)
            {
                var interWidth = WidthOf(SampleLines[i], inter, weight);
                var faceWidth = WidthOf(SampleLines[i], scaled, weight);
                ones.Add((interWidth / WidthOf(SampleLines[i], fixedFace, weight)).ToString("0.0000", CultureInfo.InvariantCulture));
                scaledRatios.Add((faceWidth / interWidth).ToString("0.000", CultureInfo.InvariantCulture));
                if (faceWidth > interWidth + 0.5) problems.Add(Inv($"{tag} line {i + 1} is {faceWidth:0.0} wide at {factor:0.00}, Inter {interWidth:0.0}"));
                interSum += interWidth;
                faceSum += faceWidth;
            }
            if (factor < 1 && faceSum < 0.9 * interSum) problems.Add(Inv($"{tag} lines together {faceSum / interSum:0.000} x Inter, under 0.9"));
            atOne.Add(tag + " " + string.Join(" ", ones));
            atFactor.Add(tag + " " + string.Join(" ", scaledRatios) + " sum " + (faceSum / interSum).ToString("0.000", CultureInfo.InvariantCulture));
        }
        return (Inv($"factor {factor:0.00}; Inter/face at 1: {string.Join(", ", atOne)}; face/Inter at {factor:0.00}: {string.Join(", ", atFactor)}"), problems);
    }

    // The face as a fixed font, its factor 1: the family the fixed fonts load (the fonts folder, "./#family, fallback"); Segoe UI from
    // Windows.
    static FontFamily AtFactorOne(FontChoice face)
    {
        var name = FontChoices.Family(face) + ", " + FontChoices.Fallback(face);
        if (!FontChoices.Bundled(face)) return new FontFamily(name);
        var fonts = new Uri(Path.GetFullPath(Path.Combine(Art.Folder, "fonts")) + Path.DirectorySeparatorChar);
        return new FontFamily(fonts, "./#" + name);
    }

    static double WidthOf(string text, FontFamily family, FontWeight weight)
    {
        var block = new TextBlock { Text = text, FontFamily = family, FontSize = SampleSize, FontWeight = weight };
        block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return block.DesiredSize.Width;
    }

    // --- FONT-FIT ---

    // The pages: Ayarlar's five, Notlar's three (the sample server notes) and İstatistik (the sample codes) in both themes, with Canlı
    // durum's lobby and a trial under Outlast, and the Modern lobby with a last trial that has a code and a trial being entered.
    static IEnumerable<(string Name, AppTheme Theme, Action<ShellView> Build)> Pages()
    {
        foreach (var (name, build) in Shared()) yield return (name, AppTheme.Outlast, build);
        yield return ("lobby", AppTheme.Outlast, s => Lobby(s, PreviewData.Last(null)));
        yield return ("trial", AppTheme.Outlast, s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[2]));
        foreach (var (name, build) in Shared()) yield return (name + "-m", AppTheme.Modern, build);
        yield return ("live-m-lobby", AppTheme.Modern, s => Lobby(s, PreviewData.Last("978978")));
        yield return ("live-m-trial", AppTheme.Modern, s => ShowTrial(s, PreviewData.Cycle(Clock.Started)[3]));
    }

    static IEnumerable<(string Name, Action<ShellView> Build)> Shared() => new (string, Action<ShellView>)[]
    {
        ("design", s => SettingsScene(s, Sample(), null, false, page: SettingsPage.Design)),
        ("layout", s => LayoutChecks.Scene(s)),
        ("general", s => SettingsScene(s, Sample(), null, false, page: SettingsPage.General)),
        ("keys", KeysChecks.ErrorsScene),
        ("data", s => SettingsScene(s, Sample(), null, false, page: SettingsPage.Data)),
        ("updates", s => NotesChecks.Page(s, NotesPage.Updates)),
        ("roadmap", s => NotesChecks.Page(s, NotesPage.Roadmap)),
        ("murkoff", s => NotesChecks.Page(s, NotesPage.Murkoff)),
        ("stats", s => StatsScene(s, Sample())),
    };

    static ShellView Built(Action<ShellView> build, AppTheme theme, FontChoice face)
    {
        var shell = Shells.New(theme, face);
        build(shell);
        return shell;
    }

    static List<Seen> Read(ShellView shell) => Read(shell, new Size(ShellFrame.DesignWidth, ShellFrame.DesignHeight));

    // The shown texts under <root>, laid out at <size>, in visual-tree order, each with the elements above it up to <root>.
    static List<Seen> Read(FrameworkElement root, Size size)
    {
        LayOut(root, size);
        var seen = new List<Seen>();
        foreach (var block in VisualReading.Descendants(root).OfType<TextBlock>())
        {
            if (string.IsNullOrWhiteSpace(block.Text) || !VisualReading.Shown(block, root)) continue;
            bool? ellipsis;
            try { ellipsis = Trimmed(block); }
            catch (InvalidOperationException) { ellipsis = null; }
            var holders = new List<FrameworkElement>();
            for (var at = VisualTreeHelper.GetParent(block); at is not null; at = VisualTreeHelper.GetParent(at))
            {
                if (at is FrameworkElement element) holders.Add(element);
                if (ReferenceEquals(at, root)) break;
            }
            seen.Add(new Seen(block, block.Text, ellipsis, holders, holders.FindIndex(h => Inside(block, h)) + 1, holders.FindIndex(h => h is Canvas)));
        }
        return seen;
    }

    // A text is inside an element above it when its box is, or else its ink (its glyphs' bounds), within the slack: a face with a taller
    // line gap (Oswald) has a line box taller than a fixed cell, which layout clips to the cell, while its glyphs stay inside.
    static bool Inside(TextBlock block, FrameworkElement holder)
    {
        // A text's negative margin is room its parent gives it outside its own box (PageTitle: 4 px above and below, for a taller face).
        var own = ReferenceEquals(VisualTreeHelper.GetParent(block), holder) ? block.Margin : default;
        double Room(double margin) => Slack + Math.Max(0, -margin);
        bool Within(Rect r) => r.Left >= -Room(own.Left) && r.Top >= -Room(own.Top) && r.Right <= holder.ActualWidth + Room(own.Right) && r.Bottom <= holder.ActualHeight + Room(own.Bottom);
        if (Within(Bounds(block, holder))) return true;
        var content = VisualTreeHelper.GetContentBounds(block);
        return !content.IsEmpty && Within(block.TransformToAncestor(holder).TransformBounds(content));
    }

    // Where the text lies in an element above it (for a BAD line).
    static string Where(TextBlock block, FrameworkElement holder)
    {
        var box = Bounds(block, holder);
        var content = VisualTreeHelper.GetContentBounds(block);
        var ink = content.IsEmpty ? box : block.TransformToAncestor(holder).TransformBounds(content);
        return Inv($"box {Text(box)}, ink {Text(ink)} in {holder.GetType().Name} {holder.ActualWidth:0.#}x{holder.ActualHeight:0.#}");
    }

    static string Text(Rect r) => Inv($"{r.Left:0.#},{r.Top:0.#} {r.Width:0.#}x{r.Height:0.#}");

    // The face's texts against Inter's (the same trees, so an element above a text is the same number of steps up in both). Each is
    // checked in its holder; a text placed on a Canvas also in that Canvas, which measures what it holds unbounded: an element on it
    // grows with its text, so its parent alone never sees the text grow. The detail counts the texts checked in a holder further up
    // than their parent, those checked in their Canvas too, and the exempt ones (Inter's outside every element above it, or outside its
    // Canvas).
    static (string, List<string>) Compare(List<Seen> inter, List<Seen> face)
    {
        var problems = new List<string>();
        if (inter.Count != face.Count)
        {
            problems.Add($"{face.Count} texts shown, {inter.Count} in Inter");
            return ("", problems);
        }
        int higher = 0, onCanvas = 0, exempt = 0;
        for (var i = 0; i < inter.Count; i++)
        {
            var (a, b) = (inter[i], face[i]);
            if (a.Text != b.Text)
            {
                problems.Add($"text {i} reads '{Short(b.Text)}', '{Short(a.Text)}' in Inter");
                continue;
            }
            if (a.Ellipsis == false && b.Ellipsis != false) problems.Add($"'{Short(b.Text)}' " + (b.Ellipsis is null ? "draws no glyphs" : "is trimmed"));
            if (a.Holder == 0)
            {
                exempt++;
                continue;
            }
            if (a.Holder > 1) higher++;
            if (Leaves(a, b, a.Holder - 1, a.Holder == 1 ? "its parent" : $"its holder {a.Holder} steps up") is { } left) problems.Add(left);
            if (a.Canvas <= a.Holder - 1) continue;
            if (!Inside(a.Block, a.Holders[a.Canvas]))
            {
                exempt++;
                continue;
            }
            onCanvas++;
            if (Leaves(a, b, a.Canvas, "the Canvas it is placed on") is { } off) problems.Add(off);
        }
        return ($"{higher} checked further up, {onCanvas} checked in their Canvas too, {exempt} exempt", problems);
    }

    // Whether the face's text leaves the element <at> in its Holders that holds Inter's (the same type of element, or the trees differ).
    static string? Leaves(Seen a, Seen b, int at, string what)
    {
        if (b.Holders.Count <= at || b.Holders[at].GetType() != a.Holders[at].GetType())
            return $"'{Short(b.Text)}' has no {a.Holders[at].GetType().Name} {at + 1} steps up as in Inter";
        return Inside(b.Block, b.Holders[at]) ? null : $"'{Short(b.Text)}' leaves {what} ({Where(b.Block, b.Holders[at])}; in Inter {Where(a.Block, a.Holders[at])})";
    }

    // The trim reading's control: a text whole in Inter in a box of its Inter width, and the same box in Special Elite at factor 1.
    static (string, List<string>) Control()
    {
        const string text = "Canlı durum İstatistik Ayarlar";
        var width = Math.Ceiling(WidthOf(text, Art.ChoiceFont(FontChoice.Inter), FontWeights.Normal));
        var inter = Boxed(text, Art.ChoiceFont(FontChoice.Inter), width);
        var elite = Boxed(text, AtFactorOne(FontChoice.SpecialElite), width);
        var problems = new List<string>();
        if (Trimmed(inter)) problems.Add("Inter is trimmed in a box of its own width");
        if (!Trimmed(elite)) problems.Add("Special Elite at factor 1 is not trimmed in Inter's box");
        return (Inv($"box {width:0}, Special Elite at 1 wants {WidthOf(text, AtFactorOne(FontChoice.SpecialElite), FontWeights.Normal):0.0}"), problems);
    }

    // The holder reading's control: a text in a Canvas of no size inside a box of its Inter width (outside its parent in Inter, held by
    // the box) and a text in a panel on a Canvas of its Inter width (the panel grows with its text), each in Inter and in Special Elite
    // at factor 1. The reading must see the wider face leave the box and the Canvas, which neither text's parent shows.
    static (string, List<string>) HolderControl()
    {
        const string text = "Canlı durum İstatistik Ayarlar";
        var width = Math.Ceiling(WidthOf(text, Art.ChoiceFont(FontChoice.Inter), FontWeights.Normal)) + 1;
        TextBlock Block(FontFamily family) => new() { Text = text, FontFamily = family, FontSize = SampleSize };
        FrameworkElement Unsized(FontFamily family)
        {
            var canvas = new Canvas { Width = 0, Height = 0, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            canvas.Children.Add(Block(family));
            return new Border { Width = width, Height = 40, Child = canvas };
        }
        FrameworkElement Placed(FontFamily family)
        {
            var canvas = new Canvas { Width = width, Height = 40 };
            canvas.Children.Add(new StackPanel { Children = { Block(family) } });
            return new Border { Child = canvas };
        }
        var (inter, elite) = (Art.ChoiceFont(FontChoice.Inter), AtFactorOne(FontChoice.SpecialElite));
        var size = new Size(400, 100);
        var (_, held) = Compare(Read(Unsized(inter), size), Read(Unsized(elite), size));
        var (_, placed) = Compare(Read(Placed(inter), size), Read(Placed(elite), size));
        var seenHeld = held.Any(p => p.Contains("leaves its holder 2 steps up", StringComparison.Ordinal));
        var seenPlaced = placed.Any(p => p.Contains("leaves the Canvas", StringComparison.Ordinal));
        var problems = new List<string>();
        if (!seenHeld) problems.Add("Special Elite was not seen leaving the box that holds the unsized Canvas (" + string.Join("; ", held) + ")");
        if (!seenPlaced) problems.Add("Special Elite was not seen leaving the Canvas its panel is placed on (" + string.Join("; ", placed) + ")");
        return (Inv($"box and Canvas {width:0}; seen leaving: ") + string.Join(", ", new[] { seenHeld ? "the box 2 steps up" : null, seenPlaced ? "the Canvas" : null }.OfType<string>()), problems);
    }

    static TextBlock Boxed(string text, FontFamily family, double width)
    {
        var block = new TextBlock { Text = text, FontFamily = family, FontSize = SampleSize, TextTrimming = TextTrimming.CharacterEllipsis };
        LayOut(new Border { Width = width, Child = block }, new Size(width, 100));
        return block;
    }

    // The island keeps its own fonts: a pill draws the same glyphs before and after a shell switched to Special Elite.
    static (string, List<string>) OverlaysUntouched()
    {
        var before = PillGlyphs();
        var shell = Shells.New();
        Lobby(shell, PreviewData.Last(null));
        LayOut(shell);
        UseFont(shell, FontChoice.SpecialElite);
        LayOut(shell);
        var after = PillGlyphs();
        var problems = new List<string>();
        if (!Equals(shell.Resources["UiFont"], Art.ChoiceFont(FontChoice.SpecialElite))) problems.Add("the shell did not switch to Special Elite");
        var inter = before.Count(g => g.File.StartsWith("Inter-", StringComparison.OrdinalIgnoreCase));
        if (inter == 0) problems.Add("the pill draws no Inter glyphs: " + string.Join(", ", before.Select(g => g.File).Distinct()));
        if (!before.SequenceEqual(after)) problems.Add("the pill draws other glyphs after the switch: " + string.Join(", ", after.Except(before).Take(4)));
        return ($"{before.Count} glyph runs, {inter} from Inter", problems);
    }

    static List<(string Text, string File)> PillGlyphs()
    {
        var pill = new IslandPill { Cap = IslandFit.MaxWidth(1920) };
        var root = new Grid();
        root.Children.Add(pill);
        pill.ApplyLanguage();
        pill.Show(PreviewData.IslandSample(), false);
        LayOut(root, new Size(1920, 400));
        return VisualReading.Descendants(root).OfType<Visual>().SelectMany(Glyphs).ToList();
    }

    // --- the switch gates ---

    static void Gates(string outDir)
    {
        Gate(outDir, "switch-font-se-lobby", s =>
        {
            Lobby(s, PreviewData.Last(null));
            LayOut(s);
            UseFont(s, FontChoice.SpecialElite);
        }, FontChoice.SpecialElite, s => Lobby(s, PreviewData.Last(null)));
        Gate(outDir, "switch-font-inter-genel", s =>
        {
            SettingsScene(s, Sample(), null, false, page: SettingsPage.General, pickFont: font =>
            {
                UseFont(s, font);
                return null;
            });
            LayOut(s);
            var cards = s.Settings.General.FontCardButtons;
            Click(cards[FontChoices.All.ToList().IndexOf(FontChoice.SpecialElite)]);
            if (!Equals(s.Resources["UiFont"], Art.ChoiceFont(FontChoice.SpecialElite)))
                throw new InvalidOperationException("the Special Elite card did not switch the shell");
            LayOut(s);
            Click(cards[FontChoices.All.ToList().IndexOf(FontChoice.Inter)]);
        }, FontChoice.Inter, s => SettingsScene(s, Sample(), null, false, page: SettingsPage.General));
    }

    // <switched> on a shell built in Inter against <direct> on one built in <font>, both in Turkish and the Outlast theme.
    static void Gate(string outDir, string name, Action<ShellView> switched, FontChoice font, Action<ShellView> direct)
    {
        bool same;
        try
        {
            var a = Shells.New();
            switched(a);
            var bytesA = Png(a);
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), bytesA);
            var b = Shells.New(AppTheme.Outlast, font);
            direct(b);
            var bytesB = Png(b);
            File.WriteAllBytes(Path.Combine(outDir, name + "-ref.png"), bytesB);
            same = bytesA.AsSpan().SequenceEqual(bytesB);
        }
        catch (Exception e)
        {
            Console.WriteLine(name + ": " + e.GetType().Name + ": " + e.Message);
            same = false;
        }
        GateDiffs.Report(same, name);
    }

    // What the app's font pick does to the window: the shell's fonts rewritten, then the shell's re-text pass.
    static void UseFont(ShellView shell, FontChoice font)
    {
        ShellFonts.Apply(shell.Resources, AppTheme.Outlast, font);
        shell.ApplyLanguage();
    }

    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    // --- helpers ---

    // The glyph runs a visual drew: their characters and the file of their face.
    static IEnumerable<(string Text, string File)> Glyphs(Visual visual) =>
        GlyphRuns(visual).Select(run => (new string(run.Characters?.ToArray() ?? Array.Empty<char>()), Path.GetFileName(run.GlyphTypeface.FontUri.LocalPath)));

    static string Inv(FormattableString text) => FormattableString.Invariant(text);

    static void LayOut(ShellView shell) => LayOut(shell, new Size(ShellFrame.DesignWidth, ShellFrame.DesignHeight));

    static void LayOut(FrameworkElement root, Size size)
    {
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        root.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    }

    static byte[] Png(ShellView shell)
    {
        LayOut(shell);
        var bmp = new RenderTargetBitmap((int)Math.Round(ShellFrame.DesignWidth * 2), (int)Math.Round(ShellFrame.DesignHeight * 2), 192, 192, PixelFormats.Pbgra32);
        bmp.Render(shell);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
