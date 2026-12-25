using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// --memory shadows [assetsDir]: the shadows held as pictures (SoftShadow), one SHADOW ok|BAD <case> line each; any BAD is exit 1. It creates
// no window and writes no file.
//   same-<w>x<h>: the card's shadow (#66000000, corners 8, blur 14) at 100, 150 and 200 % against the Border under a BlurEffect it took the
//   place of, on clear ground: no channel over 3 levels away.
//   shared: twenty cards of twenty sizes hold one picture.
//   no-effect: no shown element larger than 200 x 60 design px on an Outlast page that scrolls carries an Effect, which software drawing
//   computes again on every scroll frame; the line names the ones that do.
//   modern: no SoftShadow draws on a page of a Modern shell.

/// <summary>The checks of <see cref="SoftShadow"/> and of the pages it stands on.</summary>
static class ShadowChecks
{
    const int Levels = 3;
    static readonly (double Width, double Height)[] Boxes = { (1000, 120), (490, 300), (320, 64) };
    static readonly double[] Scales = { 1, 1.5, 2 };

    // The room around a box: the blur's reach and a little.
    const double Room = 40;

    static int bad;

    /// <summary>Runs every case; 0 = all ok, 1 = a BAD line or an exception outside a case.</summary>
    public static int Run(string assets)
    {
        bad = 0;
        var thread = new Thread(() =>
        {
            try
            {
                Shells.Start();
                Art.Folder = Path.GetFullPath(assets);
                Art.LocalesFolder = Path.Combine(MemoryChecks.RepoRoot(), "locales");
                Art.NotesFolder = Path.Combine(MemoryChecks.RepoRoot(), "notes");
                UiLanguage.Use(Locales.Turkish);
                Art.Apply(Application.Current.Resources);
                foreach (var (width, height) in Boxes) Line($"same-{width}x{height}", () => Same(width, height));
                Line("shared", OnePicture);
                Line("no-effect", NoEffect);
                Line("modern", Modern);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                bad++;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return bad == 0 ? 0 : 1;
    }

    static void Line(string name, Func<IEnumerable<string>> check)
    {
        List<string> problems;
        try { problems = check().ToList(); }
        catch (Exception e) { problems = new List<string> { e.GetType().Name + ": " + e.Message }; }
        finally { Shells.LetGo(); }
        if (problems.Count > 0) bad++;
        Console.WriteLine("SHADOW " + (problems.Count == 0 ? "ok " : "BAD ") + name + (problems.Count == 0 ? "" : ": " + string.Join("; ", problems)));
    }

    // --- The picture ---

    static SoftShadow CardShadow() => new() { Color = Color.FromArgb(0x66, 0, 0, 0), CornerRadius = 8, Radius = 14 };

    static IEnumerable<string> Same(double width, double height)
    {
        using var perMonitor = DpiScope.PerMonitor();
        foreach (var scale in Scales)
        {
            var live = Draw(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0)), CornerRadius = new CornerRadius(8), Effect = new BlurEffect { Radius = 14 },
            }, width, height, scale);
            var held = Draw(CardShadow(), width, height, scale);
            // Two empty pictures would be alike too.
            if (live.Max() < 0x60) yield return $"the blurred border's strongest pixel at {scale * 100:0} % is {live.Max()}";
            var worst = live.Zip(held, (a, b) => Math.Abs(a - b)).Max();
            if (worst > Levels) yield return $"{worst} levels away at {scale * 100:0} %";
        }
    }

    // The element's box at `scale` device px a unit, on clear ground with room for its shadow, pixel for pixel: the tree is told that a unit
    // of its root is one device pixel, and the scale stands above the box as the window's Viewbox does.
    static byte[] Draw(FrameworkElement box, double width, double height, double scale)
    {
        box.Width = width;
        box.Height = height;
        var page = new Grid { Width = width + 2 * Room, Height = height + 2 * Room };
        page.Children.Add(box);
        var root = new Border { Child = new Viewbox { Stretch = Stretch.Uniform, Child = page } };
        VisualTreeHelper.SetRootDpi(root, new DpiScale(1, 1));
        var size = new Size(page.Width * scale, page.Height * scale);
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        if (DpiScope.Stray(root, 1) is { } stray) throw new InvalidOperationException("a " + stray.GetType().Name + " is not at 100 % DPI");
        var picture = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(root);
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        return pixels;
    }

    static IEnumerable<string> OnePicture()
    {
        var cards = Enumerable.Range(0, 20).Select(i =>
        {
            var shadow = CardShadow();
            shadow.Width = 200 + 40 * i;
            shadow.Height = 60 + 13 * i;
            return shadow;
        }).ToList();
        var page = new StackPanel();
        foreach (var card in cards) page.Children.Add(card);
        page.Measure(new Size(1000, 10000));
        page.Arrange(new Rect(0, 0, 1000, 10000));
        page.UpdateLayout();
        if (cards.Any(card => card.Picture is null)) yield return cards.Count(card => card.Picture is null) + " of 20 shadows drew nothing";
        var pictures = cards.Select(card => card.Picture).OfType<object>().Distinct(ReferenceEqualityComparer.Instance).Count();
        if (pictures > 1) yield return pictures + " pictures for 20 shadows of one look";
        if (cards.Any(card => card.Effect is not null)) yield return "a shadow carries an Effect";
    }

    // --- The pages ---

    static IEnumerable<string> NoEffect()
    {
        foreach (var (name, page) in Pages(AppTheme.Outlast, scrollingOnly: true))
        {
            if (!Inside<SoftShadow>(page).Any(shadow => shadow.Picture is not null)) yield return name + " draws no SoftShadow";
            foreach (var element in Inside<FrameworkElement>(page).Where(e => e.Effect is not null))
            {
                var box = VisualReading.Bounds(element, page);
                if (box.Width > 200 && box.Height > 60)
                    yield return $"{name}: {element.GetType().Name} '{element.Name}' {box.Width:0}x{box.Height:0} has a {element.Effect.GetType().Name}";
            }
        }
    }

    static IEnumerable<string> Modern()
    {
        foreach (var (name, page) in Pages(AppTheme.Modern, scrollingOnly: false))
        {
            var drawn = Inside<SoftShadow>(page).Where(shadow => shadow.Picture is not null).ToList();
            if (drawn.Count > 0) yield return $"{name}: {drawn.Count} shadows, the first {drawn[0].ActualWidth:0}x{drawn[0].ActualHeight:0}";
        }
    }

    // The shown elements of a page.
    static IEnumerable<T> Inside<T>(FrameworkElement page) where T : FrameworkElement =>
        VisualReading.Descendants(page).OfType<T>().Where(e => VisualReading.Shown(e, page));

    // The window's pages, laid out one after the other on one shell. Düzen and Kısayollar do not scroll by design.
    static IEnumerable<(string Name, FrameworkElement Page)> Pages(AppTheme theme, bool scrollingOnly)
    {
        var shell = Shells.New(theme);
        foreach (var page in Enum.GetValues<SettingsPage>())
        {
            if (scrollingOnly && page is SettingsPage.Layout or SettingsPage.Keys) continue;
            PageScenes.SettingsScene(shell, PageScenes.Sample(), null, false, page: page);
            LayOut(shell);
            yield return ("settings-" + page.ToString().ToLowerInvariant(), shell.Settings);
        }
        // İstatistik with its rows and the contributors' card.
        var store = new AnswerStore(PageScenes.Sample(), _ => null);
        shell.Stats.Bind(store);
        store.SetCommunity(CommunityCodes.Create("render", Array.Empty<(AnswerEntry, CodeMeta?)>(), PreviewData.Contributors(10)));
        shell.ShowTab(ShellTab.Stats);
        LayOut(shell);
        yield return ("stats", shell.Stats);
        foreach (var page in Enum.GetValues<NotesPage>())
        {
            NotesChecks.Page(shell, page);
            yield return ("notes-" + page.ToString().ToLowerInvariant(), shell.Notes);
        }
    }

    static void LayOut(ShellView shell)
    {
        var size = new Size(ShellFrame.DesignWidth, ShellFrame.DesignHeight);
        shell.Measure(size);
        shell.Arrange(new Rect(size));
        shell.UpdateLayout();
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    }
}
