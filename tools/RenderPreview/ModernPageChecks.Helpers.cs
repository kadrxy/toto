using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Globalization;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using Path = System.IO.Path;
using static VisualReading;

// ModernPageChecks' helpers for the page files (and the lines of its own that use them): PAGES-CHECK and EFFECT-BUDGET lines, a scene on
// a shell, and what Fits, Textures and Cards read.

static partial class ModernPageChecks
{
    // A Modern card's fill (the theme's Glass).
    const string GlassFill = "#610A0A0C";

    // The images a Modern page never asks for (the Outlast pages' art).
    static readonly string[] Textured =
    {
        ArtNames.BlackveilMedium, ArtNames.NewspaperPaper, ArtNames.Clip, ArtNames.Grain, ArtNames.PageBackground,
        ArtNames.ListBackgroundDouble, ArtNames.BaseMenuSlide, ArtNames.LevekupStamp, ArtNames.TagBase, ArtNames.StateDigitBase,
        ArtNames.BaseButton, ArtNames.PhotoFrame, ArtNames.TagInProgress,
    };

    // Outlast's card fills: none of them is drawn on a Modern page.
    static readonly Color[] OutlastFills = new[]
    {
        "#E816171C", "#EB16171C", "#E617181D", "#F0202128", "#E8241A1F", "#D916171C", "#E6101116", "#1C1D23", "#1C1F24", "#E61C1214",
    }.Select(Hex).ToArray();

    /// <summary>Runs <paramref name="check"/> and prints <c>PAGES-CHECK ok|BAD &lt;name&gt;</c>.</summary>
    static void Line(string name, Action check) => Report("PAGES-CHECK", name, check);

    // The scenes that have their EFFECT-BUDGET line.
    static readonly HashSet<string> budgeted = new(StringComparer.Ordinal);

    /// <summary>One <c>EFFECT-BUDGET ok|BAD &lt;scene&gt;-m</c> line: the scene on a Modern shell keeps to the budget (EffectProblems).</summary>
    static void Budget(string scene)
    {
        budgeted.Add(scene);
        Report("EFFECT-BUDGET", scene + "-m", () => InBudget(Build(scene, AppTheme.Modern, Locales.Turkish)));
    }

    static void InBudget(ShellView shell)
    {
        var problems = EffectProblems(shell);
        Need(problems.Count == 0, string.Join("; ", problems.Take(6)));
    }

    static void Report(string kind, string name, Action check)
    {
        string? problem = null;
        try { check(); }
        catch (Exception e) { problem = e is InvalidOperationException ? e.Message : e.GetType().Name + ": " + e.Message; }
        finally { Shells.LetGo(); }
        if (problem is not null) bad++;
        Console.WriteLine(kind + " " + (problem is null ? "ok " : "BAD ") + name + (problem is null ? "" : " " + problem));
    }

    /// <summary>A shell in <paramref name="theme"/> showing <paramref name="scene"/> in <paramref name="language"/>, laid out.</summary>
    static ShellView Build(string scene, AppTheme theme, string language)
    {
        UiLanguage.Use(language);
        var shell = Shells.New(theme);
        all[scene](shell);
        LayOut(shell);
        return shell;
    }

    // --- Textures ---

    static void TexturesShell()
    {
        UiLanguage.Use(Locales.Turkish);
        var problems = new List<string>();
        _ = Shells.New(AppTheme.Modern);
        Art.ClearImages();
        _ = new SettingsView();
        _ = new NotesView();
        _ = new StatsView();
        _ = new AccessView();
        Asked(problems, "the page constructors");
        var shell = Shells.New(AppTheme.Modern);
        foreach (var tab in new[] { ShellTab.Live, ShellTab.Stats, ShellTab.Notes, ShellTab.Settings })
        {
            Art.ClearImages();
            shell.ShowTab(tab);
            LayOut(shell);
            Asked(problems, "showing " + tab);
            Wide(problems, shell, tab.ToString());
        }
        Need(problems.Count == 0, string.Join("; ", problems.Take(6)));
    }

    // Nothing of the page art was asked for since the last ClearImages.
    static void Asked(List<string> problems, string when)
    {
        var asked = Textured.Where(Art.AskedImages.Contains).ToList();
        if (asked.Count > 0) problems.Add(when + " asked for " + string.Join(", ", asked));
    }

    // No shown bitmap is wider than 640 px.
    static void Wide(List<string> problems, ShellView shell, string where)
    {
        foreach (var element in VisualReading.Descendants(shell).OfType<FrameworkElement>().Where(e => VisualReading.Shown(e, shell)))
        {
            var source = element switch
            {
                Image image => image.Source,
                Border { Background: ImageBrush brush } => brush.ImageSource,
                Panel { Background: ImageBrush brush } => brush.ImageSource,
                Shape { Fill: ImageBrush brush } => brush.ImageSource,
                _ => null,
            };
            if (source is BitmapSource { PixelWidth: > 640 } wide)
                problems.Add(where + ": " + element.GetType().Name + " '" + element.Name + "' shows a bitmap " + wide.PixelWidth + " px wide");
        }
    }

    /// <summary>
    /// One <c>textures-&lt;page&gt;</c> line: running the scene on a built Modern shell asks for no page art and shows no wide bitmap.
    /// (The page constructors are read by textures-shell.)
    /// </summary>
    static void Textures(string page, string scene) => Line("textures-" + page, () =>
    {
        UiLanguage.Use(Locales.Turkish);
        var shell = Shells.New(AppTheme.Modern);
        // The locked gate's scenes draw the live lobby behind the gate. What the live view asks for while it first draws it is its own,
        // not the gate's, so the lobby is drawn once before the asks are counted; every name stays on the list.
        if (scene.StartsWith("access-locked", StringComparison.Ordinal))
            shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        Art.ClearImages();
        all[scene](shell);
        LayOut(shell);
        var problems = new List<string>();
        Asked(problems, scene);
        Wide(problems, shell, scene);
        Need(problems.Count == 0, string.Join("; ", problems.Take(6)));
    });

    // --- Fits ---

    /// <summary>Ten <c>fits-&lt;page&gt;-&lt;lang&gt;</c> lines: the scene's page (or bar) on a Modern shell holds its texts whole and apart.</summary>
    static void Fits(string page, string scene)
    {
        foreach (var language in Locales.All)
            Line("fits-" + page + "-" + language[..2], () =>
            {
                var shell = Build(scene, AppTheme.Modern, language);
                var view = PageOf(shell, scene);
                var problems = new List<string>();
                var texts = new List<(object Card, TextBlock Block, Rect Ink)>();
                foreach (var block in PageParts(view).OfType<TextBlock>().Where(b => !string.IsNullOrWhiteSpace(b.Text)))
                {
                    var name = "'" + Short(block.Text) + "'";
                    if (Trimmed(block))
                    {
                        if (!MayTrim(block, view)) problems.Add(name + " is trimmed");
                    }
                    else if (LayoutInformation.GetLayoutClip(block) is { } clip)
                    {
                        var within = clip.Bounds;
                        within.Inflate(0.5, 0.5);
                        if (!within.Contains(Ink(block, block))) problems.Add(name + " is clipped to " + Text(clip.Bounds));
                    }
                    var card = CardOf(block, view);
                    var box = Bounds(block, view);
                    var inside = card is FrameworkElement element && element != view ? Bounds(element, view) : ColumnOf(block, view, box);
                    // Above or below a card whose content scrolls is the scroll position's business: only its sides hold the text.
                    if (Scrolls(block, card)) inside = new Rect(inside.Left, box.Top, inside.Width, box.Height);
                    inside.Inflate(0.5, 0.5);
                    if (!inside.Contains(box)) problems.Add(name + " " + Text(box) + " leaves " + Text(inside));
                    texts.Add((card, block, Ink(block, view)));
                }
                Need(texts.Count > 0, "no text was read");
                for (var i = 0; i < texts.Count; i++)
                    for (var j = i + 1; j < texts.Count; j++)
                    {
                        if (!ReferenceEquals(texts[i].Card, texts[j].Card)) continue;
                        var cross = Rect.Intersect(texts[i].Ink, texts[j].Ink);
                        if (!cross.IsEmpty && cross.Width > 0.5 && cross.Height > 0.5)
                            problems.Add("'" + Short(texts[i].Block.Text) + "' crosses '" + Short(texts[j].Block.Text) + "'");
                    }
                Need(problems.Count == 0, string.Join("; ", problems.Distinct().Take(6)));
            });
    }

    // A scroll viewer lies between the text and its card.
    static bool Scrolls(DependencyObject node, object card)
    {
        for (var at = VisualTreeHelper.GetParent(node); at is not null && !ReferenceEquals(at, card); at = VisualTreeHelper.GetParent(at))
            if (at is ScrollViewer) return true;
        return false;
    }

    // Where a text outside every card may lie: across a bar's whole width, else across the 1000 px column it is in. The column is the
    // outermost element above it that is 1000 wide (a scroll bar's gutter moves İstatistik's off the view's centre; a text or a row that is
    // itself about 1000 wide is not the column), else the centred one.
    static Rect ColumnOf(DependencyObject node, FrameworkElement view, Rect box)
    {
        if (view is UpdateBar or TrialsOverlay.App.ConsentBar) return new Rect(0, box.Top, view.ActualWidth, box.Height);
        FrameworkElement? column = null;
        for (var at = VisualTreeHelper.GetParent(node); at is not null && !ReferenceEquals(at, view); at = VisualTreeHelper.GetParent(at))
            if (at is FrameworkElement element && Near(element.ActualWidth, 1000)) column = element;
        return new Rect(column is null ? (view.ActualWidth - 1000) / 2 : Bounds(column, view).Left, box.Top, 1000, box.Height);
    }

    // A trimmed text is allowed when it carries itself as a tooltip, or is a trial's or player's name in a column of fixed width.
    static bool MayTrim(TextBlock block, FrameworkElement view)
    {
        for (DependencyObject? at = block; at is not null && !ReferenceEquals(at, view); at = VisualTreeHelper.GetParent(at))
            if (at is FrameworkElement { ToolTip: string tip } && tip.Contains(block.Text)) return true;
        return IsName(block.Text) && InFixedColumn(block, view);
    }

    // A trial's name in the active language, or one of the scenes' contributors.
    static bool IsName(string text) =>
        TrialCatalog.Ids.Select(TrialCatalog.TrialName).Concat(PreviewData.Contributors().Select(c => c.Player.Name))
            .Any(name => Strings.Current.Culture.CompareInfo.Compare(name, text, CompareOptions.IgnoreCase) == 0);

    // The text's own cell (in the nearest Grid above it) is a column of fixed width.
    static bool InFixedColumn(DependencyObject node, FrameworkElement view)
    {
        for (var at = node; at is not null && !ReferenceEquals(at, view); at = VisualTreeHelper.GetParent(at))
            if (at is FrameworkElement element && VisualTreeHelper.GetParent(element) is Grid grid)
                return grid.ColumnDefinitions.Count > 0
                    && grid.ColumnDefinitions[Math.Min(Grid.GetColumn(element), grid.ColumnDefinitions.Count - 1)].Width.IsAbsolute;
        return false;
    }

    // --- Cards ---

    /// <summary>One <c>cards-&lt;page&gt;</c> line: the page's cards are glass and nothing under it is drawn as Outlast draws it.</summary>
    static void Cards(string page, string scene) => Line("cards-" + page, () =>
    {
        var shell = Build(scene, AppTheme.Modern, Locales.Turkish);
        var view = PageOf(shell, scene);
        var problems = new List<string>();
        var looks = new[] { "ChoiceLook", "CursorLook", "DesignLook" }.Select(PickLook.Of).ToList();
        foreach (var element in PageParts(view))
        {
            var fill = element switch { Border border => border.Background, Shape shape => shape.Fill, _ => null };
            if (fill is SolidColorBrush solid && OutlastFills.Contains(solid.Color))
                problems.Add(element.GetType().Name + " '" + element.Name + "' is filled " + solid.Color);
            if (element is Border or Shape && element.Effect is not null)
                problems.Add(element.GetType().Name + " '" + element.Name + "' has a " + element.Effect.GetType().Name);
            if (element is not PageCard card) continue;
            var name = "card '" + card.Name + "' " + Text(Bounds(card, view));
            if (card.Background is not SolidColorBrush back || back.Color != Hex(GlassFill)) problems.Add(name + " is filled " + card.Background);
            if (card.BorderBrush is not SolidColorBrush edge || edge.Color != Hex(Over(GlassFill, "#17FFFFFF"))) problems.Add(name + " has the edge " + card.BorderBrush);
            var radius = Setting(card.Style, Border.CornerRadiusProperty) is CornerRadius set ? set.TopLeft : 14;
            if (card.CornerRadius.TopLeft != radius && !(InPickCard(card, view) && looks.Any(l => l.Radius == card.CornerRadius.TopLeft)))
                problems.Add(name + " has radius " + card.CornerRadius.TopLeft + ", its style's is " + radius);
            if (card.TopLine is not SolidColorBrush line || line.Color != Hex("#14FFFFFF")) problems.Add(name + " has the top line " + card.TopLine);
        }
        Need(problems.Count == 0, string.Join("; ", problems.Distinct().Take(6)));
    });

    static object? Setting(Style? style, DependencyProperty property)
    {
        for (; style is not null; style = style.BasedOn)
            if (style.Setters.OfType<Setter>().LastOrDefault(s => s.Property == property) is { } setter) return setter.Value;
        return null;
    }

    // --- What Fits and Cards read ---

    // The bar of an update or consent scene (the consent bar waits behind the update bar), else the page on top: the gate, else the
    // shown tab's view.
    static FrameworkElement PageOf(ShellView shell, string scene)
    {
        FrameworkElement? bar = scene == "consent-update-bars" || scene.StartsWith("update-", StringComparison.Ordinal) ? shell.Update
            : scene.StartsWith("consent-", StringComparison.Ordinal) ? shell.Consent : null;
        if (bar is not null)
        {
            Need(bar.Visibility == Visibility.Visible, "the bar of " + scene + " is not shown");
            return bar;
        }
        return new FrameworkElement[] { shell.Access, shell.Settings, shell.Notes, shell.Stats }.FirstOrDefault(v => v.Visibility == Visibility.Visible)
            ?? shell.Live;
    }

    // The shown elements of the page; an overlay's own miniature is not read.
    static IEnumerable<FrameworkElement> PageParts(DependencyObject node)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child.GetType().Name is "IslandPill" or "ModifierPanel") continue;
            if (child is FrameworkElement element) yield return element;
            foreach (var deeper in PageParts(child)) yield return deeper;
        }
    }

    // The card a text sits in: the nearest PageCard or pick card, else the page's column (the view itself).
    static object CardOf(DependencyObject node, FrameworkElement view)
    {
        for (var at = VisualTreeHelper.GetParent(node); at is not null && !ReferenceEquals(at, view); at = VisualTreeHelper.GetParent(at))
            if (at is PageCard || IsPickCard(at, view)) return at;
        return view;
    }

    static bool IsPickCard(DependencyObject node, FrameworkElement view) =>
        node is Button button && ReferenceEquals(button.Style, view.TryFindResource("CardButton"));

    static bool InPickCard(DependencyObject node, FrameworkElement view)
    {
        for (var at = VisualTreeHelper.GetParent(node); at is not null && !ReferenceEquals(at, view); at = VisualTreeHelper.GetParent(at))
            if (IsPickCard(at, view)) return true;
        return false;
    }
}
