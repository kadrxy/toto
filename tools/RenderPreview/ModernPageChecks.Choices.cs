using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using static VisualReading;

// Ayarlar > Tasarım and Genel (their pick cards, the account row and the theme pictures).
//   pick-card: every group of pick cards of both pages, a card before and after it is picked: no effect on it, the 1 px accent frame on
//   the card's box, the accent check disc with a clear ring, nothing moves, and the label's two colours.
//   account-split: the one line between the account row and the profile field. card-insets: every switch of both pages, and the account
//   card's two buttons, end the same distance inside their cards. previews-differ: the two theme pictures differ, and Modern's has its red glow at the top middle (none at the
//   bottom) and the picked rail item's pale plate.

static partial class ModernPageChecks
{
    static partial void ChoicePages()
    {
        Line("pick-card", PickCards);
        Line("account-split", AccountSplit);
        Line("card-insets", CardInsets);
        Line("previews-differ", PreviewsDiffer);
        // The Outlast theme card's picture is a picture of Outlast, in Outlast's own colours: cards-design reads the page without it.
        all["settings-design-cards"] = shell =>
        {
            all["settings-design"](shell);
            HideOutlastPreview(shell);
        };
        Cards("design", "settings-design-cards");
        Cards("general", "settings-general-account");
        all.Remove("settings-design-cards");
        foreach (var (page, scene) in new[] { ("design", "settings-design"), ("general", "settings-general-account") })
        {
            Fits(page, scene);
            Textures(page, scene);
        }
        foreach (var scene in new[] { "settings-design", "settings-general", "settings-general-error", "settings-general-account" }) Budget(scene);
    }

    // The second theme card's picture (Outlast's), hidden in place.
    static void HideOutlastPreview(ShellView shell)
    {
        LayOut(shell);
        var cards = (Panel)shell.Settings.Design.FindName("ThemeCards");
        VisualReading.Descendants(cards.Children[1]).OfType<Canvas>()
            .First(c => c.Width == ThemePreview.Width && c.Height == ThemePreview.Height).Visibility = Visibility.Hidden;
    }

    static void PickCards()
    {
        var problems = new List<string>();
        foreach (var (scene, groups) in new[]
        {
            ("settings-design", new[] { "ThemeCards", "IslandCards" }),
            ("settings-general", new[] { "LanguageGrid", "CursorGrid", "ScaleGrid", "FontGrid" }),
        })
        {
            var shell = Build(scene, AppTheme.Modern, Locales.Turkish);
            var view = PageOf(shell, scene);
            var page = (FrameworkElement)(scene == "settings-design" ? shell.Settings.Design : shell.Settings.General);
            foreach (var group in groups)
            {
                var cards = ((Panel)page.FindName(group)).Children.OfType<Button>().ToList();
                var picked = cards.Where(c => Badge(c).Visibility == Visibility.Visible).ToList();
                Need(picked.Count == 1, group + " has " + picked.Count + " picked cards");
                var card = cards.First(c => c != picked[0]);
                Picture(problems, group, card, false);
                var before = Places(card, view);
                KeysChecks.Click(card);
                LayOut(shell);
                Need(Badge(card).Visibility == Visibility.Visible, group + ": the click did not pick the card");
                Picture(problems, group, card, true);
                var after = Places(card, view);
                if (before.Count != after.Count || before.Zip(after).Any(p => !Near(p.First.X, p.Second.X) || !Near(p.First.Y, p.Second.Y)
                        || !Near(p.First.Width, p.Second.Width) || !Near(p.First.Height, p.Second.Height)))
                    problems.Add(group + ": the box or the content moves when picked");
            }
        }
        Need(problems.Count == 0, string.Join("; ", problems.Distinct().Take(8)));
    }

    static Grid Badge(Button card) => ((Grid)card.Content).Children.OfType<Grid>().Last();

    static Border Box(Button card) => ((Grid)card.Content).Children.OfType<PageCard>().SingleOrDefault()
        ?? throw new InvalidOperationException("a pick card's box is not a PageCard");

    // The card's box and its content.
    static List<Rect> Places(Button card, FrameworkElement view) =>
        new() { Bounds(Box(card), view), Bounds((FrameworkElement)((Grid)Box(card).Child).Children[0], view) };

    // The card's own elements: an island's miniature pill is not read.
    static IEnumerable<FrameworkElement> Own(DependencyObject node)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            if (child is IslandPill) continue;
            if (child is FrameworkElement element) yield return element;
            foreach (var deeper in Own(child)) yield return deeper;
        }
    }

    static void Picture(List<string> problems, string group, Button card, bool picked)
    {
        var name = group + (picked ? " picked" : " unpicked");
        foreach (var element in Own(card).Where(e => e.Effect is not null))
            problems.Add(name + ": " + element.GetType().Name + " has a " + element.Effect.GetType().Name);
        var label = Own(card).OfType<TextBlock>().Single(b => !string.IsNullOrWhiteSpace(b.Text));
        var ink = picked ? "#ECECEF" : "#B8FFFFFF";
        if (label.Foreground is not SolidColorBrush text || text.Color != Hex(ink)) problems.Add(name + ": the label is " + label.Foreground);
        var frame = ((Grid)card.Content).Children.OfType<Border>().Single(b => b is not PageCard && b.Background is null);
        var outline = (frame.BorderBrush as SolidColorBrush)?.Color;
        if (!picked)
        {
            if (outline is not { A: 0 }) problems.Add(name + ": the frame is " + outline);
            return;
        }
        if (outline != Hex("#E5484D") || frame.BorderThickness != new Thickness(1)) problems.Add(name + ": the frame is " + outline + " " + frame.BorderThickness);
        var on = Bounds(frame, card);
        var box = Bounds(Box(card), card);
        if (!Near(on.X, box.X) || !Near(on.Y, box.Y) || !Near(on.Width, box.Width) || !Near(on.Height, box.Height))
            problems.Add(name + ": the frame " + Text(on) + " is not on the box " + Text(box));
        var circles = Badge(card).Children.OfType<Ellipse>().ToList();
        if (circles.Count != 2 || circles[1].Fill is not SolidColorBrush disc || disc.Color != Hex("#E5484D")) problems.Add(name + ": the disc is not the accent");
        else if (circles[0].Fill is not SolidColorBrush { Color.A: 0 }) problems.Add(name + ": the disc's ring is " + circles[0].Fill);
    }

    static void AccountSplit()
    {
        var shell = Build("settings-general-account", AppTheme.Modern, Locales.Turkish);
        var page = shell.Settings.General;
        var card = (Border)page.FindName("AccountCard");
        var lines = VisualReading.Descendants(card).OfType<Rectangle>().Where(r => Near(r.ActualHeight, 1) && VisualReading.Shown(r, shell)).ToList();
        Need(lines.Count == 1, lines.Count + " 1 px lines in the account card");
        Colour(lines[0].Fill, "#14FFFFFF", "the line");
        var line = Bounds(lines[0], card);
        var inside = ((FrameworkElement)card.Child).ActualWidth;
        Need(Near(line.Width, inside), "the line is " + line.Width + " wide, the inside of the card " + inside);
        var box = (FrameworkElement)page.FindName("ProfileBox");
        var field = Bounds((FrameworkElement)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(box)), card);
        Need(Near(field.Top - line.Top, 10), "the line is " + (field.Top - line.Top) + " above the field");
        var signOut = Bounds((FrameworkElement)page.FindName("SignOutButton"), card);
        Need(signOut.Bottom <= line.Top + 0.5, "the line crosses the account row");
    }

    static void CardInsets()
    {
        var insets = new List<(string Name, double Inset)>();
        var shell = Build("settings-general-account", AppTheme.Modern, Locales.Turkish);
        var general = shell.Settings.General;
        insets.Add(Inset("island", general.IslandSwitch, general.IslandCard));
        insets.Add(Inset("background", general.BackgroundSwitch, general.BackgroundCard));
        insets.Add(Inset("startup", general.StartupSwitch, general.StartupCard));
        var account = (FrameworkElement)general.FindName("AccountCard");
        foreach (var button in new[] { "SignOutButton", "ProfileClearButton" })
            insets.Add(Inset(button, (FrameworkElement)general.FindName(button), account));
        shell = Build("settings-design", AppTheme.Modern, Locales.Turkish);
        insets.Add(Inset("ambient", shell.Settings.Design.AmbientSwitch, shell.Settings.Design.AmbientCard));
        Need(insets.All(i => i.Inset > 0) && insets.Max(i => i.Inset) - insets.Min(i => i.Inset) <= 0.5,
            "the switches and account buttons end " + string.Join(", ", insets.Select(i => FormattableString.Invariant($"{i.Name} {i.Inset:0.##}"))) + " inside their cards");

        static (string, double) Inset(string name, FrameworkElement control, FrameworkElement card) =>
            (name, card.ActualWidth - Bounds(control, card).Right);
    }

    static void PreviewsDiffer()
    {
        static byte[] Pixels(AppTheme theme)
        {
            var picture = ThemePreview.Create(theme);
            var size = new Size(ThemePreview.Width, ThemePreview.Height);
            picture.Measure(size);
            picture.Arrange(new Rect(size));
            picture.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(picture);
            var pixels = new byte[(int)size.Width * (int)size.Height * 4];
            bitmap.CopyPixels(pixels, (int)size.Width * 4, 0);
            return pixels;
        }
        var modern = Pixels(AppTheme.Modern);
        var outlast = Pixels(AppTheme.Outlast);
        var different = 0;
        for (var i = 0; i < modern.Length; i += 4)
            if (Enumerable.Range(i, 3).Any(c => Math.Abs(modern[c] - outlast[c]) > 12)) different++;
        var share = 100.0 * different / (modern.Length / 4);
        Need(share > 30, FormattableString.Invariant($"only {share:0.#} % of the pixels differ"));

        // Modern's own marks (the pixels are B, G, R, A).
        (int R, int G, int B) At(int x, int y)
        {
            var i = (y * (int)ThemePreview.Width + x) * 4;
            return (modern[i + 2], modern[i + 1], modern[i]);
        }
        var top = At(56, 3);
        var bottom = At(56, 53);
        Need(top.R - top.G > 30 && top.R - top.B > 30, "no red glow at the top middle: " + top);
        Need(bottom.R - bottom.G < 10, "the bottom is red too: " + bottom);
        // Two points of the picked item's 10 x 10 plate (one of them outside a 6 x 6 item) against the bare rail under the items.
        var bare = At(7, 40);
        foreach (var plate in new[] { At(3, 12), At(7, 12) })
            Need(plate.G - bare.G > 15 && plate.R - plate.G < 25, "the picked rail item is no pale plate: " + plate + " on " + bare);
    }
}
