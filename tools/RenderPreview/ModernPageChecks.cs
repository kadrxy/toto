using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Path = System.IO.Path;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using static VisualReading;

// --pages: every page of the window in both themes (<outDir>/outlast/<scene>.png and <outDir>/modern/<scene>.png), so --compare of two
// outlast folders says whether Outlast kept every pixel; then PAGES-CHECK and EFFECT-BUDGET, one line each. Readings are within 0.5
// design px unless a check says otherwise. Writes only into the <outDir> it is given.
//   ink-steps: InkScale in both themes. top-line: PageCard's line inside its top edge, and the Border's own picture without one.
//   title-<page>, title-face-<face>: PageTitle in both themes, in Arabic and in the five faces.
//   strip-settings, strip-notes, strip-labels-<lang>, room: the segmented control and where it sits.
//   button-states: the site buttons' hover and disabled looks. glyphs: PageGlyphs' figures on the 24 grid.
//   textures-shell: the four page constructors, and a Modern shell shown tab by tab with nothing bound, ask for none of the page art; no
//   tab shows a wide bitmap.
//   edge-tokens: the theme's edges are the approved pictures' edge colours laid over their parts' own fills (VisualReading.Over).
//   EFFECT-BUDGET control-effect, control-mask, control-opacity: a large shadow, opacity mask and group at half opacity are reported, a
//   large shape filled at half opacity is not.
//   EFFECT-BUDGET pages-covered: every scene of this mode has its line (Rest reads the scenes no page file names).
// The page files add their lines through the five partial hooks, with the helpers of ModernPageChecks.Helpers.cs: Line, Budget, Build,
// Fits, Textures and Cards; ModernPageChecks.Switches.cs has the lines read on every page (the scroll bars, the keyboard focus, the
// theme and language switches). Effects runs EFFECT-BUDGET over the live page's scenes (--live and the full run).

/// <summary>The Modern pages' pictures and checks.</summary>
static partial class ModernPageChecks
{
    // The scenes taken from Program's own list, by name.
    static readonly string[] Shared =
    {
        "settings-design", "settings-general", "settings-general-error", "settings-general-account", "settings-list", "settings-empty",
        "settings-broken", "settings-list-codes", "settings-locked", "settings-list-community", "settings-list-community-result",
        "settings-list-many", "settings-list-many-result", "stats", "stats-empty", "stats-full", "stats-contributors-10",
        "stats-contributors-3", "stats-contributors-0", "stats-contributors-signout", "access-login", "access-waiting", "access-offline",
        "access-expired", "access-noserver", "access-locked", "access-locked-waiting", "update-bar", "update-downloading", "update-ready",
        "consent-bar", "consent-update-bars",
    };

    // The scenes drawn again in Arabic (right to left) and German (the widest words).
    static readonly string[] Again =
    {
        "settings-design", "settings-layout", "settings-general-account", "settings-keys", "settings-list", "stats-contributors-10",
        "notes-updates", "notes-roadmap", "notes-murkoff", "access-login", "update-ready", "consent-bar",
    };

    static Dictionary<string, Action<ShellView>> all = new(StringComparer.Ordinal);
    static int bad;

    static readonly string[] SettingsTabs = { "SegDesign", "SegLayout", "SegGeneral", "SegKeys", "SegData" };
    static readonly string[] NotesTabs = { "SegUpdates", "SegRoadmap", "SegMurkoff" };

    static partial void ChoicePages();
    static partial void ToolPages();
    static partial void StatsPages();
    static partial void NotePages();
    static partial void GatePages();
    static partial void ToolPictures(string outDir);

    /// <summary>
    /// Draws every scene (Outlast's pictures only with <paramref name="outlast"/>) and returns the number of BAD lines.
    /// </summary>
    public static int Run(string outDir, string localesFolder, string notesFolder, IReadOnlyDictionary<string, Action<ShellView>> scenes, bool outlast)
    {
        var watch = Stopwatch.StartNew();
        var previousLocales = Art.LocalesFolder;
        var previousNotes = Art.NotesFolder;
        try
        {
            Art.LocalesFolder = localesFolder;
            Art.NotesFolder = notesFolder;
            all = Scenes(scenes);
            bad = 0;
            budgeted.Clear();
            Pictures(outDir, outlast);
            ToolPictures(outDir);
            SharedChecks();
            ChoicePages();
            ToolPages();
            StatsPages();
            NotePages();
            GatePages();
            Rest();
            SwitchPages(outDir);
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
        using var process = Process.GetCurrentProcess();
        Console.WriteLine($"pages: {watch.Elapsed.TotalSeconds:0} s, peak {process.PeakWorkingSet64 / (1024 * 1024)} MB");
        return bad;
    }

    static void SharedChecks()
    {
        Line("ink-steps", InkSteps);
        Line("top-line", TopLine);
        foreach (var page in new[] { "settings", "notes", "stats", "access" }) Line("title-" + page, () => Title(page));
        foreach (var face in Enum.GetValues<FontChoice>()) Line("title-face-" + face.ToString().ToLowerInvariant(), () => TitleFace(face));
        Line("strip-settings", () => Strip("settings-general", SettingsTabs));
        Line("strip-notes", () => Strip("notes-updates", NotesTabs));
        foreach (var language in Locales.All) Line("strip-labels-" + language[..2], () => StripLabels(language));
        Line("room", Room);
        Line("button-states", ButtonStates);
        Line("edge-tokens", EdgeTokens);
        Line("glyphs", Glyphs);
        Line("textures-shell", TexturesShell);
        BudgetControls();
        foreach (var teams in new[] { false, true })
            Report("EFFECT-BUDGET", (teams ? "lobby-summary-teams" : "lobby-summary") + "-m", () =>
            {
                UiLanguage.Use(Locales.Turkish);
                var shell = Shells.New(AppTheme.Modern);
                PageScenes.LobbySummary(shell, PreviewData.Summary(teams));
                LayOut(shell);
                var problems = EffectProblems(shell);
                Need(problems.Count == 0, string.Join("; ", problems.Take(6)));
            });
    }

    /// <summary>
    /// What software drawing pays for on every frame (the app draws in software): every shown element larger than 120 x 120 design px with a
    /// blur or a shadow, with an opacity mask, or drawn as a group at an opacity between 0 and 1. One text or one shape painted with one
    /// brush is no group.
    /// </summary>
    public static IReadOnlyList<string> EffectProblems(ShellView shell)
    {
        var problems = new List<string>();
        foreach (var element in VisualReading.Descendants(shell).OfType<FrameworkElement>())
        {
            var found = new List<string>();
            if (element.Effect is { } effect) found.Add("has a " + effect.GetType().Name);
            if (element.OpacityMask is not null) found.Add("has an opacity mask");
            if (element.Opacity is > 0 and < 1 && !OneBrush(element)) found.Add(FormattableString.Invariant($"is a group at opacity {element.Opacity:0.##}"));
            if (found.Count == 0 || !VisualReading.Shown(element, shell)) continue;
            var box = Bounds(element, shell);
            if (box.Width <= 120 || box.Height <= 120) continue;
            problems.AddRange(found.Select(what => element.GetType().Name + " '" + element.Name + "' " + Text(box) + " " + what));
        }
        return problems;
    }

    // A text, or a shape or an empty border that paints a fill or an edge and not both.
    static bool OneBrush(FrameworkElement element) => element switch
    {
        TextBlock => true,
        Shape shape => shape.Fill is null || shape.Stroke is null,
        Border border => border.Child is null && (border.Background is null || border.BorderBrush is null || border.BorderThickness == new Thickness(0)),
        _ => false,
    };

    static void BudgetControls()
    {
        BudgetControl("effect", new Border { Effect = new DropShadowEffect() }, "DropShadowEffect");
        BudgetControl("mask", new Border { Background = Brushes.Red, OpacityMask = Brushes.Black }, "opacity mask");
        BudgetControl("opacity", new Border { Opacity = 0.5, Child = new Rectangle { Fill = Brushes.Red } }, "group at opacity 0.5");
    }

    // The 200 x 200 <part> added to the lobby is reported, once and as <what>; beside it a filled shape at half opacity is not.
    static void BudgetControl(string name, FrameworkElement part, string what) => Report("EFFECT-BUDGET", "control-" + name, () =>
    {
        var shell = Lobby(AppTheme.Modern);
        var root = VisualReading.Descendants(shell).OfType<Grid>().First();
        (part.Width, part.Height) = (200, 200);
        root.Children.Add(part);
        root.Children.Add(new Rectangle { Width = 210, Height = 210, Fill = Brushes.Red, Opacity = 0.5 });
        LayOut(shell);
        var problems = EffectProblems(shell);
        Need(problems.Count(p => p.Contains("200x200")) == 1 && problems.Any(p => p.Contains("200x200") && p.Contains(what)),
            "the 200 x 200 part is reported as: " + string.Join("; ", problems));
        Need(!problems.Any(p => p.Contains("210x210")), "the filled shape at half opacity is reported: " + string.Join("; ", problems));
    });

    /// <summary>
    /// EFFECT-BUDGET over scenes of the live page, each on a Modern shell in Turkish under its own name, after the three control lines.
    /// Returns the number of BAD lines.
    /// </summary>
    public static int Effects(string localesFolder, IEnumerable<(string Name, Action<ShellView> Build)> scenes)
    {
        var previousLocales = Art.LocalesFolder;
        try
        {
            Art.LocalesFolder = localesFolder;
            bad = 0;
            BudgetControls();
            foreach (var (name, build) in scenes)
                Report("EFFECT-BUDGET", name, () =>
                {
                    UiLanguage.Use(Locales.Turkish);
                    var shell = Shells.New(AppTheme.Modern);
                    build(shell);
                    LayOut(shell);
                    InBudget(shell);
                });
        }
        finally
        {
            Art.LocalesFolder = previousLocales;
            UiLanguage.Use(Locales.Turkish);
            Shells.New();
            Shells.LetGo();
        }
        return bad;
    }

    // The scenes no page file read against the budget, then that none is left out.
    static void Rest()
    {
        foreach (var scene in all.Keys.Where(name => !budgeted.Contains(name)).ToList()) Budget(scene);
        Report("EFFECT-BUDGET", "pages-covered", () =>
        {
            var missing = all.Keys.Where(name => !budgeted.Contains(name)).ToList();
            Need(all.Count >= Shared.Length && missing.Count == 0, missing.Count + " of " + all.Count + " scenes have no line: " + string.Join(", ", missing));
        });
    }

    static ShellView Lobby(AppTheme theme)
    {
        UiLanguage.Use(Locales.Turkish);
        var shell = Shells.New(theme);
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        LayOut(shell);
        return shell;
    }

    // --- The shared parts ---

    static void InkSteps()
    {
        _ = Shells.New(AppTheme.Outlast);
        var outlast = InkScale.Active;
        Frozen(outlast.At(0xA6), "#A6FFFFFF", "Outlast At(A6)");
        Frozen(outlast.Red(0x38), "#38EF4444", "Outlast Red(38)");
        _ = Shells.New(AppTheme.Modern);
        var modern = InkScale.Active;
        foreach (var (alpha, colour) in new (byte, string)[]
        {
            (0xE0, "#ECECEF"), (0xFF, "#ECECEF"), (0x99, "#B8FFFFFF"), (0xD6, "#B8FFFFFF"), (0x66, "#8CFFFFFF"), (0x8C, "#8CFFFFFF"),
        })
            Frozen(modern.At(alpha), colour, "Modern At(" + alpha.ToString("X2") + ")");
        Frozen(modern.Red(0x38), "#38E5484D", "Modern Red(38)");
    }

    static void Frozen(Brush brush, string colour, string what)
    {
        Colour(brush, colour, what);
        Need(brush.IsFrozen, what + " is not frozen");
    }

    static void TopLine()
    {
        const int width = 200, height = 60;
        var pixels = Draw(new PageCard { Width = width, Height = height, CornerRadius = new CornerRadius(14), TopLine = Brushes.White }, width, height);
        int Lit(int x, int y) => pixels[(y * width + x) * 4 + 1];
        for (var x = 20; x <= 180; x++)
        {
            Need(Lit(x, 1) > 200, "row 1 is " + Lit(x, 1) + " at x " + x);
            Need(Lit(x, 3) == 0, "row 3 is lit at x " + x);
            Need(Lit(x, 58) == 0, "row 58 is lit at x " + x);
        }
        static void Fill(Border border)
        {
            border.Width = width;
            border.Height = height;
            border.Background = new SolidColorBrush(Color.FromRgb(0x30, 0x40, 0x50));
            border.BorderBrush = Brushes.Red;
            border.BorderThickness = new Thickness(1);
            border.CornerRadius = new CornerRadius(8);
        }
        var card = new PageCard();
        var plain = new Border();
        Fill(card);
        Fill(plain);
        Need(Draw(card, width, height).SequenceEqual(Draw(plain, width, height)), "without a top line the card is not the Border's picture");
    }

    // The element drawn on black at 96 DPI, as BGRA rows.
    static byte[] Draw(FrameworkElement element, int width, int height)
    {
        var host = new Grid { Width = width, Height = height, Background = Brushes.Black };
        host.Children.Add(element);
        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        host.UpdateLayout();
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(host);
        var pixels = new byte[width * height * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        return pixels;
    }

    // --- The title ---

    static FrameworkElement View(ShellView shell, string page) => page switch
    {
        "settings" => shell.Settings,
        "notes" => shell.Notes,
        "stats" => shell.Stats,
        _ => shell.Access,
    };

    static string Scene(string page) => page switch
    {
        "settings" => "settings-general",
        "notes" => "notes-updates",
        "stats" => "stats",
        _ => "access-login",
    };

    static PageTitle TitleOf(FrameworkElement view) => view.FindName("Title") as PageTitle ?? throw new InvalidOperationException("no Title");

    // The column the title starts in: the tab strip, İstatistik's rows card, the gate's card.
    static FrameworkElement Column(FrameworkElement view, string page) => page switch
    {
        "settings" or "notes" => (FrameworkElement)view.FindName("TabStrip"),
        "stats" => (FrameworkElement)view.FindName("RowsCard"),
        _ => (FrameworkElement)((Panel)TitleOf(view).Parent).Children[1],
    };

    // The box of what the element drew, in <ancestor>'s coordinates.
    static Rect Ink(FrameworkElement element, Visual ancestor)
    {
        var drawing = VisualTreeHelper.GetDrawing(element) ?? throw new InvalidOperationException("nothing drawn");
        return element.TransformToAncestor(ancestor).TransformBounds(drawing.Bounds);
    }

    static void Title(string page)
    {
        foreach (var (theme, language) in new[] { (AppTheme.Modern, Locales.Turkish), (AppTheme.Modern, "ar-SA"), (AppTheme.Outlast, Locales.Turkish) })
        {
            var shell = Build(Scene(page), theme, language);
            var view = View(shell, page);
            var title = TitleOf(view);
            var box = Bounds(title, view);
            if (theme == AppTheme.Outlast)
            {
                Need(title.HasPlate, "Outlast's title has no plate");
                Need(Near(box.Width, 360) && Near(box.Height, 96) && Near((box.Left + box.Right) / 2, view.ActualWidth / 2),
                    "Outlast's title is " + Text(box));
                continue;
            }
            var label = title.Label;
            Need(!title.HasPlate, "Modern's title has a plate");
            Need(label.FontFamily.Equals(shell.FindResource("TitleFont")) && label.FontWeight == FontWeights.Bold && label.FontSize == 26,
                "the label is " + label.FontFamily.Source + " " + label.FontWeight + " " + label.FontSize);
            Colour(label.Foreground, "#ECECEF", "the label");
            Need(label.Effect is null, "the label has an effect");
            Need(Near(box.Height, 32), "the title is " + box.Height + " high");
            var ink = Ink(label, view);
            var column = Bounds(Column(view, page), view);
            if (page == "access")
                Need(Near((ink.Left + ink.Right) / 2, (column.Left + column.Right) / 2, 3), language + ": the text " + Text(ink) + " is not centred on the card " + Text(column));
            else if (language == "ar-SA")
                Need(Near(ink.Right, column.Right, 3), "ar: the text ends at " + ink.Right.ToString("0.#") + ", the column at " + column.Right.ToString("0.#"));
            else
                Need(Near(ink.Left, column.Left, 3), "the text starts at " + ink.Left.ToString("0.#") + ", the column at " + column.Left.ToString("0.#"));
        }
    }

    // The tall letters and the descender of Turkish: inside the label's slot (the 32 px row and 4 px above and below it), unclipped.
    static void TitleFace(FontChoice face)
    {
        UiLanguage.Use(Locales.Turkish);
        var shell = Shells.New(AppTheme.Modern, face);
        all["settings-general"](shell);
        var title = TitleOf(shell.Settings);
        title.Text = "Ağırlık Ölçüsü";
        LayOut(shell);
        var label = title.Label;
        var ink = Ink(label, title);
        Need(ink.Top >= -4 && ink.Bottom <= 36, "the glyphs are " + Text(ink) + " in the 32 px row");
        var clip = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(label);
        Need(clip is null || clip.Bounds.Contains(Ink(label, label)), "the glyphs " + Text(Ink(label, label)) + " are clipped to " + (clip is null ? "" : Text(clip.Bounds)));
        var strip = Bounds((FrameworkElement)shell.Settings.FindName("TabStrip"), shell.Settings);
        Need(Ink(label, shell.Settings).Bottom <= strip.Top, "the glyphs reach the tab strip");
    }

    // --- The segmented control ---

    static void Strip(string scene, string[] tabs)
    {
        var shell = Build(scene, AppTheme.Modern, Locales.Turkish);
        var view = View(shell, scene.Split('-')[0]);
        var bar = view.FindName("SegBar") as PageCard ?? throw new InvalidOperationException("no SegBar");
        Colour(bar.Background, GlassFill, "the bar");
        Colour(bar.BorderBrush, Over(GlassFill, "#17FFFFFF"), "the bar's edge");
        Colour(bar.TopLine, "#14FFFFFF", "the bar's top line");
        Need(bar.CornerRadius.TopLeft == 14 && Near(bar.ActualHeight, 46), "the bar is radius " + bar.CornerRadius.TopLeft + ", " + bar.ActualHeight + " high");
        var fill = (Border)view.FindName("SegIndicator");
        var host = (FrameworkElement)view.FindName("SegHost");
        Colour(fill.Background, "#29FFFFFF", "the fill");
        Colour(fill.BorderBrush, Over("#29FFFFFF", "#33FFFFFF"), "the fill's edge");
        Need(fill.CornerRadius.TopLeft == 9 && fill.Effect is null, "the fill is radius " + fill.CornerRadius.TopLeft + ", effect " + fill.Effect);
        for (var i = 0; i < tabs.Length; i++)
        {
            if (view is SettingsView settings) settings.ShowPage((SettingsPage)i);
            else ((NotesView)view).ShowPage((NotesPage)i);
            LayOut(shell);
            var picked = (RadioButton)view.FindName(tabs[i]);
            var tab = Bounds(picked, host);
            var under = Bounds(fill, host);
            Need(Near(under.Left, tab.Left) && Near(under.Width, tab.Width), "the fill is at " + Text(under) + ", " + tabs[i] + " at " + Text(tab));
            foreach (var name in tabs)
            {
                var each = (RadioButton)view.FindName(name);
                Colour(VisualReading.Descendants(each).OfType<TextBlock>().Single().Foreground, name == tabs[i] ? "#ECECEF" : "#8CFFFFFF", name + " with " + tabs[i] + " picked");
                Need(each.Tag is DrawingImage, name + "'s icon is " + (each.Tag?.GetType().Name ?? "none"));
            }
        }
    }

    static void StripLabels(string language)
    {
        var problems = new List<string>();
        foreach (var (scene, tabs) in new[] { ("settings-general", SettingsTabs), ("notes-updates", NotesTabs) })
        {
            var view = View(Build(scene, AppTheme.Modern, language), scene.Split('-')[0]);
            foreach (var name in tabs)
            {
                var tab = (RadioButton)view.FindName(name);
                var label = VisualReading.Descendants(tab).OfType<TextBlock>().Single();
                if (Trimmed(label)) problems.Add(name + " is trimmed");
                var box = Bounds(label, tab);
                if (box.Left < -0.5 || box.Right > tab.ActualWidth + 0.5) problems.Add(name + "'s label " + Text(box) + " leaves its " + tab.ActualWidth.ToString("0.#") + " px tab");
            }
        }
        Need(problems.Count == 0, string.Join("; ", problems));
    }

    static void Room()
    {
        foreach (var (theme, want) in new[] { (AppTheme.Outlast, 170.0), (AppTheme.Modern, 106.0) })
        {
            var shell = Build("settings-general", theme, Locales.Turkish);
            var strip = Bounds((FrameworkElement)shell.Settings.FindName("TabStrip"), shell.Settings);
            Need(Near(strip.Bottom, want), theme + ": the strip ends at " + strip.Bottom + ", expected " + want);
        }
    }

    // --- Edges, buttons, glyphs, textures ---

    // The Modern dictionary's edges against the sum of the edge and the fill each approved picture has. An edge the dictionary holds alone
    // (Veriler's icon boxes, the consent box) is read against the fill its view gives it.
    static void EdgeTokens()
    {
        _ = Shells.New(AppTheme.Modern);
        var problems = new List<string>();
        static object Token(string key) => Application.Current.FindResource(key);
        void Read(string what, object? edge, string fill, string line)
        {
            var colour = edge switch { SolidColorBrush brush => brush.Color, Color plain => plain, _ => default };
            if (colour != Hex(Over(fill, line))) problems.Add(what + " is " + (edge?.ToString() ?? "nothing") + ", not " + line + " over " + fill);
        }
        static object? Focused(Style style) => style.Triggers.OfType<Trigger>()
            .Single(t => t.Property == UIElement.IsKeyboardFocusWithinProperty).Setters.OfType<Setter>().Single().Value;

        Read("GlassBorder", Token("GlassBorder"), GlassFill, "#17FFFFFF");
        Read("NewestRim", Token("NewestRim"), GlassFill, "#17FFFFFF");
        foreach (var name in new[] { "ChoiceLook", "CursorLook", "DesignLook" })
        {
            var look = PickLook.Of(name);
            Read(name + "'s edge", look.Edge, look.Idle.ToString(), "#17FFFFFF");
            Read(name + "'s hover edge", look.HoverEdge, look.Hover.ToString(), "#29FFFFFF");
        }
        foreach (var (key, fill, line) in new[]
        {
            ("FieldBox", "#40000000", "#24FFFFFF"), ("SegFill", "#29FFFFFF", "#33FFFFFF"), ("SegRowFill", "#29FFFFFF", "#33FFFFFF"),
            ("CursorTile", "#40000000", "#14FFFFFF"), ("StatChip", GlassFill, "#17FFFFFF"), ("NoticeBar", GlassFill, "#17FFFFFF"),
        })
        {
            var style = (Style)Token(key);
            if (Setting(style, Border.BackgroundProperty) is not SolidColorBrush back || back.Color != Hex(fill))
                problems.Add(key + " is filled " + Setting(style, Border.BackgroundProperty) + ", not " + fill);
            Read(key + "'s edge", Setting(style, Border.BorderBrushProperty), fill, line);
        }
        Read("FieldBox's edge with the focus", Focused((Style)Token("FieldBox")), "#40000000", "#80FFFFFF");
        // A line over a photo or over a drawn scene is no sum.
        Colour(Setting((Style)Token("StatThumb"), Border.BorderBrushProperty) as Brush, "#17FFFFFF", "StatThumb's line");
        Colour(Token("SceneEdge") as Brush, "#24FFFFFF", "Düzen's screen line");

        var shell = Build("settings-list", AppTheme.Modern, Locales.Turkish);
        // The 38 px boxes of the action rows; the delete row's is red (delete-red reads it).
        var boxes = PageParts(DataOf(shell)).OfType<Border>().Where(b => b.Width == 38 && b.Height == 38 && b.Name != "DeleteBox").ToList();
        if (boxes.Count == 0) problems.Add("Veriler shows no icon box");
        foreach (var box in boxes) Read("an icon box's edge", box.BorderBrush, ((SolidColorBrush)box.Background).Color.ToString(), "#17FFFFFF");
        var item = (RadioButton)shell.FindName("TabSettings");
        Need(item.IsChecked == true, "Ayarlar's rail item is not checked");
        var plate = (Border)item.Template.FindName("Plate", item);
        Read("the rail's checked plate", plate.BorderBrush, ((SolidColorBrush)plate.Background).Color.ToString(), "#29FFFFFF");
        Shells.LetGo();

        shell = Build("access-login", AppTheme.Modern, Locales.Turkish);
        var check = (CheckBox)shell.Access.FindName("ConsentCheck");
        var empty = (Border)check.Template.FindName("Box", check);
        var under = ((SolidColorBrush)empty.Background).Color.ToString();
        Read("the consent box's edge", empty.BorderBrush, under, "#40FFFFFF");
        Read("the consent box's edge under the mouse", Token("CheckHoverEdge"), under, "#80FFFFFF");
        Need(problems.Count == 0, string.Join("; ", problems.Take(8)));
    }


    static void ButtonStates()
    {
        foreach (var theme in new[] { AppTheme.Outlast, AppTheme.Modern })
        {
            _ = Shells.New(theme);
            foreach (var kind in new[] { "Primary", "Secondary", "Danger" })
            {
                var what = theme + " " + kind;
                var button = new Button { Style = (Style)Application.Current.FindResource(kind + "Button"), Content = "Ölçü" };
                var host = new Grid();
                host.Children.Add(button);
                host.Measure(new Size(300, 100));
                host.Arrange(new Rect(0, 0, 300, 100));
                Motion.Show(button, MotionState.Hover);
                var part = (Border)button.Template.FindName("Feedback", button);
                if (theme == AppTheme.Outlast) Need(part.Effect is DropShadowEffect { Opacity: > 0 }, what + ": hover has no shadow");
                else Need(part.Effect is null, what + ": hover has " + part.Effect);
                button.IsEnabled = false;
                Motion.Show(button, MotionState.Disabled);
                if (theme == AppTheme.Outlast)
                {
                    Need(button.Opacity == 0.5, what + ": disabled is opacity " + button.Opacity);
                    EnabledAgain(button, part, kind, what);
                    continue;
                }
                Colour(part.Background, "#14FFFFFF", what + " disabled");
                Colour(part.BorderBrush, Over("#14FFFFFF", "#1FFFFFFF"), what + " disabled edge");
                Colour(System.Windows.Documents.TextElement.GetForeground(part), "#8CFFFFFF", what + " disabled text");
                Need(button.Opacity == 1, what + ": disabled is opacity " + button.Opacity);
                Label(button, "#8CFFFFFF", what + " disabled string label");
                EnabledAgain(button, part, kind, what);
                TextBlockLabel(kind, what);
            }
        }
    }

    // Enabled again after disabled: the kind's idle colours are back, at full opacity.
    static void EnabledAgain(Button button, Border part, string kind, string what)
    {
        button.IsEnabled = true;
        Motion.Show(button, MotionState.Idle);
        string Idle(string name) => ((Color)Application.Current.FindResource(kind + name + "IdleColor")).ToString();
        Colour(part.Background, Idle("Back"), what + " enabled again");
        Colour(part.BorderBrush, Idle("Border"), what + " enabled again, edge");
        Colour(System.Windows.Documents.TextElement.GetForeground(part), Idle("Text"), what + " enabled again, text");
        Need(button.Opacity == 1, what + ": enabled again is opacity " + button.Opacity);
    }

    // A label that is a TextBlock takes its colour from the button, not from the Feedback part: disabled, then enabled again.
    static void TextBlockLabel(string kind, string what)
    {
        var button = new Button { Style = (Style)Application.Current.FindResource(kind + "Button"), Content = new TextBlock { Text = "Ölçü" }, IsEnabled = false };
        var host = new Grid();
        host.Children.Add(button);
        host.Measure(new Size(300, 100));
        host.Arrange(new Rect(0, 0, 300, 100));
        Label(button, "#8CFFFFFF", what + " disabled TextBlock label");
        button.IsEnabled = true;
        Motion.Show(button, MotionState.Idle);
        Label(button, ((Color)Application.Current.FindResource(kind + "TextIdleColor")).ToString(), what + " enabled TextBlock label");
    }

    // The colour of the text the button shows.
    static void Label(Button button, string colour, string what) =>
        Colour(VisualReading.Descendants(button).OfType<TextBlock>().Single().Foreground, colour, what);

    static void Glyphs()
    {
        Need(PageGlyphs.All.Count == 12, PageGlyphs.All.Count + " glyphs");
        foreach (var (name, figure) in PageGlyphs.All)
        {
            Need(figure.IsFrozen && !figure.IsEmpty(), name + " is not a frozen figure");
            var box = figure.Bounds;
            Need(box.Left >= 0 && box.Top >= 0 && box.Right <= 24 && box.Bottom <= 24, name + " is " + Text(box));
        }
    }

    static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    static void Colour(Brush? brush, string hex, string what) =>
        Need(brush is SolidColorBrush solid && solid.Color == Hex(hex), what + " is " + (brush?.ToString() ?? "nothing") + ", expected " + hex);

    static bool Near(double a, double b, double tolerance = 0.5) => Math.Abs(a - b) <= tolerance;

    static string Text(Rect rect) => FormattableString.Invariant($"{rect.Left:0.#},{rect.Top:0.#} {rect.Width:0.#}x{rect.Height:0.#}");

    static void Need(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    // Program's scenes of the list, then this mode's own.
    static Dictionary<string, Action<ShellView>> Scenes(IReadOnlyDictionary<string, Action<ShellView>> scenes)
    {
        var list = Shared.ToDictionary(name => name, name => scenes[name], StringComparer.Ordinal);
        list["settings-design-nopreview"] = shell =>
        {
            scenes["settings-design"](shell);
            HideModernPreview(shell);
        };
        list["settings-layout"] = shell => LayoutChecks.Scene(shell);
        list["settings-keys"] = KeysChecks.ErrorsScene;
        list["notes-updates"] = shell => NotesChecks.Page(shell, NotesPage.Updates);
        list["notes-roadmap"] = shell => NotesChecks.Page(shell, NotesPage.Roadmap);
        list["notes-murkoff"] = shell => NotesChecks.Page(shell, NotesPage.Murkoff);
        return list;
    }

    // The Modern theme card's picture (the first 112 x 56 canvas under the theme row), hidden in place.
    static void HideModernPreview(ShellView shell)
    {
        LayOut(shell);
        var cards = (Panel)shell.Settings.Design.FindName("ThemeCards");
        var picture = VisualReading.Descendants(cards).OfType<Canvas>()
            .First(c => c.Width == ThemePreview.Width && c.Height == ThemePreview.Height);
        picture.Visibility = Visibility.Hidden;
    }

    static void Pictures(string outDir, bool outlast)
    {
        var themes = outlast ? new[] { AppTheme.Outlast, AppTheme.Modern } : new[] { AppTheme.Modern };
        foreach (var theme in themes)
        {
            var folder = Path.Combine(outDir, theme.ToString().ToLowerInvariant());
            Directory.CreateDirectory(folder);
            foreach (var (scene, language, name) in all.Keys.Select(s => (s, Locales.Turkish, s))
                         .Concat(Again.SelectMany(s => new[] { (s, "ar-SA", s + "-ar"), (s, "de-DE", s + "-de") })))
            {
                var shell = Build(scene, theme, language);
                KeysChecks.Save(shell, folder, name);
                Shells.LetGo();
            }
        }
    }

    static void LayOut(ShellView shell)
    {
        var size = new Size(double.IsNaN(shell.Width) ? ShellFrame.DesignWidth : shell.Width,
            double.IsNaN(shell.Height) ? ShellFrame.DesignHeight : shell.Height);
        shell.Measure(size);
        shell.Arrange(new Rect(size));
        shell.UpdateLayout();
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    }
}
