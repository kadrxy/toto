using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using static VisualReading;

// --pages, the sign-in gate and the two bars (update, consent) in Modern.
//   cards-access, textures-access, fits-access/update/consent-<lang>: the helpers' readings.
//   access-disabled: the login button before the consent is ticked has button-states' disabled look, ticked it is the accent.
//   bars: both bars are glass with a 1 px bottom line, a line icon (download, i) instead of the dot, and no effect.
//   bar-heights-<lang>: each bar is as high under Modern as under Outlast (the update bar 38), and the page below starts at the same y.
//   ambient-behind-bar: the shown ambient layer's box covers the bar's.

static partial class ModernPageChecks
{
    // The bar scenes and the figure each one's icon draws.
    static readonly (string Scene, Geometry Figure)[] Bars = { ("update-ready", PageGlyphs.Download), ("consent-bar", PageGlyphs.Info) };

    static partial void GatePages()
    {
        Cards("access", "access-login");
        Line("access-disabled", AccessDisabled);
        Line("bars", BarsLook);
        foreach (var language in Locales.All) Line("bar-heights-" + language[..2], () => BarHeights(language));
        Line("ambient-behind-bar", AmbientBehindBar);
        Fits("access", "access-login");
        Fits("update", "update-ready");
        Fits("consent", "consent-bar");
        Textures("access", "access-locked");
        foreach (var scene in new[] { "access-login", "access-waiting", "access-offline", "update-ready", "consent-bar" }) Budget(scene);
    }

    static void AccessDisabled()
    {
        var shell = Build("access-login", AppTheme.Modern, Locales.Turkish);
        var button = (Button)shell.Access.FindName("LoginButton");
        var part = (Border)button.Template.FindName("Feedback", button);
        Need(!button.IsEnabled, "the login button is enabled before the consent is ticked");
        Colour(part.Background, "#14FFFFFF", "disabled");
        Colour(part.BorderBrush, Over("#14FFFFFF", "#1FFFFFFF"), "disabled edge");
        Label(button, "#8CFFFFFF", "disabled label");
        Need(button.Opacity == 1, "disabled is opacity " + button.Opacity);
        ((CheckBox)shell.Access.FindName("ConsentCheck")).IsChecked = true;
        LayOut(shell);
        Need(button.IsEnabled, "the login button is disabled with the consent ticked");
        Colour(part.Background, "#E5484D", "ticked");
        Label(button, "#FFFFFF", "ticked label");
    }

    static void BarsLook()
    {
        var problems = new List<string>();
        foreach (var (scene, figure) in Bars)
        {
            var shell = Build(scene, AppTheme.Modern, Locales.Turkish);
            var bar = PageOf(shell, scene);
            var root = (Border)((UserControl)bar).Content;
            var parts = PageParts(bar).ToList();
            void Read(Action check)
            {
                try { check(); }
                catch (InvalidOperationException e) { problems.Add(scene + ": " + e.Message); }
            }
            Read(() => Colour(root.Background, GlassFill, "the bar"));
            Read(() => Colour(root.BorderBrush, Over(GlassFill, "#17FFFFFF"), "the bar's line"));
            Read(() => Need(root.BorderThickness == new Thickness(0, 0, 0, 1), "the line is " + root.BorderThickness));
            Read(() => Need(!parts.OfType<Ellipse>().Any(), "a dot is shown"));
            Read(() => Need(parts.All(p => p.Effect is null), "a part has an effect"));
            Read(() =>
            {
                var icons = parts.OfType<Image>().Where(i => i.Source is DrawingImage).ToList();
                Need(icons.Count == 1, icons.Count + " icons are shown");
                var icon = icons[0];
                Need(((DrawingGroup)((DrawingImage)icon.Source).Drawing).Children.OfType<GeometryDrawing>().Any(d => ReferenceEquals(d.Geometry, figure)),
                    "the icon draws another figure");
                var box = Bounds(icon, bar);
                var text = Bounds((FrameworkElement)bar.FindName("BarText"), bar);
                Need(Near(box.Width, 16) && Near(box.Height, 16), "the icon is " + Text(box));
                Need(Near(text.Left - box.Right, 10), "the icon " + Text(box) + " is not 10 before the text " + Text(text));
                Need(Near((box.Top + box.Bottom) / 2, (text.Top + text.Bottom) / 2, 1), "the icon " + Text(box) + " is not level with the text " + Text(text));
            });
        }
        Need(problems.Count == 0, string.Join("; ", problems.Take(6)));
    }

    static void BarHeights(string language)
    {
        var problems = new List<string>();
        foreach (var (scene, _) in Bars)
        {
            (double Height, double Page) Read(AppTheme theme)
            {
                var shell = Build(scene, theme, language);
                var read = (PageOf(shell, scene).ActualHeight, Bounds((FrameworkElement)shell.Access.Parent, shell).Top);
                Shells.LetGo();
                return read;
            }
            var outlast = Read(AppTheme.Outlast);
            var modern = Read(AppTheme.Modern);
            if (!Near(modern.Height, outlast.Height)) problems.Add(scene + " is " + modern.Height + " high, Outlast's " + outlast.Height);
            if (scene.StartsWith("update-", StringComparison.Ordinal) && !Near(modern.Height, 38)) problems.Add(scene + " is " + modern.Height + " high");
            if (!Near(modern.Page, outlast.Page)) problems.Add("under " + scene + " the page starts at " + modern.Page + ", Outlast's at " + outlast.Page);
        }
        Need(problems.Count == 0, string.Join("; ", problems));
    }

    static void AmbientBehindBar()
    {
        foreach (var (scene, _) in Bars)
        {
            var shell = Build(scene, AppTheme.Modern, Locales.Turkish);
            Need(shell.AmbientShown, scene + ": the ambient light is not shown");
            var light = Bounds(shell.Ambient, shell);
            light.Inflate(0.5, 0.5);
            var bar = Bounds(PageOf(shell, scene), shell);
            Need(bar.Height > 0 && light.Contains(bar), scene + ": the light " + Text(light) + " does not cover the bar " + Text(bar));
            Shells.LetGo();
        }
    }
}
