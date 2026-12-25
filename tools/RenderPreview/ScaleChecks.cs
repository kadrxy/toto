using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// SCALE-GATE: the UI scale (Ayarlar > Genel > Arayüz boyutu).
//   normal-<area>-<choice>: the normal window on the six FRAME-GATE work areas at each of the six choices. The window is the 1184 x 720
//   design times ShellFrame.NormalScale at UiScales.Factor, moved by ShellFrame.Recentred from a rectangle half off the area's corner,
//   and the shell is laid out as MainWindow does it (ShellFit.Restore under the app's Uniform Viewbox): the shell fills the window, the
//   title bar's bottom is the caption height 40 x the scale, the window lies inside the work area, and the scale is the spec table's
//   where the table has that area and choice.
//   maximized-<area>-<choice>: the maximized window on the six areas at each of the six choices (ShellFrame.Maximized through
//   ShellFit.Maximize under a top-aligned Viewbox), the rule written out (the live feedback of 2026-12-24: "bu % ler sadece navbarda
//   işliyor"): a fixed percent draws the whole shell at min(percent, fit), the chrome at its own size in it; Otomatik draws the chrome at
//   its step and fits the page right of it and under it, or the whole shell at the fit where the page does not reach the step. The shell
//   meets the area's four edges (the rail runs down to its bottom, the close button ends at its right edge), the rail is 64 and the title
//   bar 40 x the chrome's scale, and the page parts are their design size x the page's scale: the live layout (1120 x 684) and Ayarlar's
//   1000 px column, both centred in the page area.
//   shortcut-keys: MainWindow.ShortcutOf for each key of the mapping and the combinations that give nothing.
//   wheel-keys: MainWindow.WheelShortcutOf (Control and the wheel: up larger, down smaller; nothing without Control or with Alt or Windows).
//   outline-<theme>-<normal|maximized75>: the live feedback of 2026-12-24 ("kırmızı ile boyadığım kısımlar"): on Ayarlar > Genel the picked card's
//   2 px outline (the card's box grown by 2 on every side, in screen units) lies inside the scroll viewport's clip (the scroll viewer's
//   box cut by its content presenter's, PART_ScrollContentPresenter, and by every clipping ancestor) on all four sides, for
//   the first card of each of the four rows (Türkçe, Oyun imleci, Otomatik, Inter) and for the last (the page scrolled to put the card
//   mid-viewport), in both themes, in the normal window and maximized at 75 % on 1706.67 x 912. outline-pixels: the column of pixels just left
//   of the picked Türkçe card holds the outline's red (Modern, normal window).
//   row-<lang>: the row in the ten languages: six cards, whole labels inside their cards, one pick per click on another card, none on
//   the picked one, the save error on ScaleError, ShowScale moving the selection without a pick.
// Pictures: scale-16x9-150.png and scale-16x9-50.png (Ayarlar > Genel in the normal window on the 1920 x 1032 area at 150 % and 50 %).
// The harness is not per-monitor DPI aware, so every size is checked in device-independent pixels with a tolerance of 0.7.

/// <summary>The UI scale's checks.</summary>
static class ScaleChecks
{
    const double Tolerance = 0.7;

    // The six FRAME-GATE work areas (device-independent pixels).
    static readonly (string Name, double Width, double Height)[] Areas =
    {
        ("16x9", 1920, 1032),
        ("1440p100", 2560, 1368),
        ("1440p150", 2560 / 1.5, 1368 / 1.5),
        ("ultra", 3440, 1392),
        ("5x4", 1280, 984),
        ("portrait", 1080, 1872),
    };

    // The spec's table, for the areas and choices of Areas.
    static readonly (string Area, UiScale Choice, double Scale)[] Table =
    {
        ("16x9", UiScale.Auto, 1.0), ("16x9", UiScale.Percent150, 1.4333), ("16x9", UiScale.Percent50, 0.5),
        ("ultra", UiScale.Auto, 1.25), ("portrait", UiScale.Auto, 0.9122),
    };

    static string ChoiceName(UiScale choice) => choice == UiScale.Auto ? "auto" : ((int)Math.Round(UiScales.PercentOf(choice) * 100)).ToString();

    /// <summary>Runs every check (one <c>SCALE-GATE ok|BAD &lt;name&gt;</c> line each) and saves the two pictures; returns the number of BAD lines.</summary>
    public static int Run(string outDir, string localesFolder)
    {
        var bad = 0;
        var previousLocales = Art.LocalesFolder;
        try
        {
            Art.LocalesFolder = localesFolder;
            UiLanguage.Use(Locales.Turkish);
            foreach (var (area, width, height) in Areas)
                foreach (var choice in Enum.GetValues<UiScale>())
                    bad += Report("normal-" + area + "-" + ChoiceName(choice), () => Normal(area, width, height, choice));
            foreach (var (area, width, height) in Areas)
                foreach (var choice in Enum.GetValues<UiScale>())
                    bad += Report("maximized-" + area + "-" + ChoiceName(choice), () => Maximized(width, height, choice));
            bad += Report("shortcut-keys", ShortcutKeys);
            bad += Report("wheel-keys", WheelKeys);
            foreach (var language in Locales.All) bad += Report("row-" + language, () => Row(language));
            foreach (var theme in new[] { AppTheme.Modern, AppTheme.Outlast })
                foreach (var maximized in new[] { false, true })
                    bad += Report("outline-" + theme.ToString().ToLowerInvariant() + "-" + (maximized ? "maximized75" : "normal"), () => Outline(theme, maximized));
            bad += Report("outline-pixels", OutlinePixels);
            UiLanguage.Use(Locales.Turkish);
            foreach (var choice in new[] { UiScale.Percent150, UiScale.Percent50 })
                Picture(outDir, choice);
        }
        finally
        {
            Art.LocalesFolder = previousLocales;
            UiLanguage.Use(Locales.Turkish);
        }
        return bad;
    }

    // Runs one check and prints its line (the check returns the numbers to show); 1 for a BAD line.
    static int Report(string name, Func<string> check)
    {
        string? problem = null;
        var detail = "";
        try { detail = check(); }
        catch (Exception e) { problem = e is InvalidOperationException ? e.Message : e.GetType().Name + ": " + e.Message; }
        Console.WriteLine("SCALE-GATE " + (problem is null ? "ok " : "BAD ") + name + (problem is null ? (detail.Length == 0 ? "" : " (" + detail + ")") : " " + problem));
        return problem is null ? 0 : 1;
    }

    static void Need(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static bool Near(double a, double b, double tolerance = Tolerance) => Math.Abs(a - b) <= tolerance;

    // --- the normal window ---

    static string Normal(string area, double width, double height, UiScale choice)
    {
        var factor = UiScales.Factor(choice, height);
        var work = new ScreenRect(0, 0, width, height);
        // The window as the last size left it, half off the area's bottom right corner, then the new size around its centre
        // (ShellFrame.NormalWindow, the one rule MainWindow uses for the start, a pick and a restore).
        var placed = ShellFrame.NormalWindow(new ScreenRect(width - 300, height - 200, width - 300 + ShellFrame.DesignWidth, height - 200 + ShellFrame.DesignHeight), work, factor);
        var scale = placed.Scale;
        var moved = placed.Rect;
        var windowWidth = moved.Width;
        var windowHeight = moved.Height;
        Need(moved.Left >= -1e-6 && moved.Top >= -1e-6 && moved.Right <= width + 1e-6 && moved.Bottom <= height + 1e-6,
            $"the window {moved.Left:0.#},{moved.Top:0.#} {windowWidth:0.#} x {windowHeight:0.#} is outside the {width:0.#} x {height:0.#} area");
        foreach (var (tableArea, tableChoice, value) in Table)
            if (tableArea == area && tableChoice == choice)
                Need(Near(scale, value, 1e-4), $"the scale is {scale:0.####}, the spec table says {value}");

        var shell = NewShell();
        ShellFit.Restore(shell);
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        var root = new Grid { Width = windowWidth, Height = windowHeight };
        root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, Child = shell });
        LayOut(root);
        var shellBox = BoxIn(shell, root);
        var title = BoxIn((FrameworkElement)shell.FindName("TitleBar"), root);
        var caption = ShellFrame.CaptionHeight * scale;
        Need(Near(shellBox.Left, 0) && Near(shellBox.Top, 0) && Near(shellBox.Width, windowWidth) && Near(shellBox.Height, windowHeight),
            $"the shell {shellBox.Width:0.#} x {shellBox.Height:0.#} does not fill the window {windowWidth:0.#} x {windowHeight:0.#}");
        Need(Near(title.Bottom, caption), $"the title bar ends at {title.Bottom:0.##}, the caption height is {caption:0.##}");
        Need(Near(title.Top, 0), "the title bar does not start at the window's top");
        return $"factor {factor:0.###}, scale {scale:0.####}, window {windowWidth:0.#} x {windowHeight:0.#} at {moved.Left:0.#},{moved.Top:0.#}, caption {caption:0.##}";
    }

    // --- the maximized window ---

    static string Maximized(double width, double height, UiScale choice)
    {
        var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), width, height, choice);
        // The rule, written out: the page's scale and the chrome's.
        var fit = Math.Min(width / 1184, height / 720.0);
        double page, chrome;
        string rule;
        if (choice == UiScale.Auto)
        {
            var step = UiScales.AutoStep(height);
            var fitted = Math.Min((width - 64 * step) / 1120, (height - 36 * step) / 684);
            (page, chrome, rule) = fitted >= step ? (fitted, step, $"Otomatik, step {step}") : (fit, fit, $"Otomatik, step {step}, whole shell");
        }
        else
        {
            var percent = UiScales.PercentOf(choice);
            (page, chrome, rule) = (Math.Min(percent, fit), Math.Min(percent, fit), percent <= fit ? "the percent" : "capped at the fit");
        }
        // Every reading is checked, so a BAD line names each thing that is off (the frame, the chrome, the page parts, the edges).
        var problems = new List<string>();
        void Expect(bool ok, string message)
        {
            if (!ok) problems.Add(message);
        }
        Expect(Near(frame.Scale, page, 1e-6) && Near(frame.ChromeScale, chrome, 1e-6),
            $"the frame draws the page at {frame.Scale:0.####} and the chrome at {frame.ChromeScale:0.####}, the rule says {page:0.####} and {chrome:0.####} ({rule})");
        var shell = NewShell();
        ShellFit.Maximize(shell, frame);
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
        var root = new Grid { Width = width, Height = height };
        root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Child = shell });
        LayOut(root);
        var shellBox = BoxIn(shell, root);
        var rail = BoxIn((FrameworkElement)shell.FindName("Rail"), root);
        var title = BoxIn((FrameworkElement)shell.FindName("TitleBar"), root);
        var close = BoxIn((FrameworkElement)shell.FindName("CloseButton"), root);
        Expect(Near(shellBox.Left, 0) && Near(shellBox.Top, 0) && Near(shellBox.Right, width) && Near(shellBox.Bottom, height),
            $"the shell lies at {shellBox.Left:0.##},{shellBox.Top:0.##} to {shellBox.Right:0.##},{shellBox.Bottom:0.##}, the area is {width:0.##} x {height:0.##}");
        Expect(Near(rail.Left, 0) && Near(rail.Top, 0) && Near(rail.Width, 64 * chrome) && Near(rail.Bottom, height),
            $"the rail is {rail.Width:0.##} wide down to {rail.Bottom:0.##}, expected {64 * chrome:0.##} down to {height:0.##}");
        Expect(Near(title.Top, 0) && Near(title.Height, 40 * chrome) && Near(title.Bottom, frame.CaptionHeight) && Near(title.Right, width),
            $"the title bar is {title.Height:0.##} high, to x {title.Right:0.##}, expected {40 * chrome:0.##} to {width:0.##}");
        Expect(Near(close.Right, width) && Near(close.Width, 46 * chrome), $"the close button is {close.Width:0.##} wide to x {close.Right:0.##}");
        // The page parts at the page's scale, centred in the page area (right of the rail).
        var pageCentre = (rail.Right + width) / 2;
        var layout = BoxIn(Descendants(shell.Live).OfType<FrameworkElement>().First(e => e is ILiveLayout), root);
        Expect(Near(layout.Width, ShellFrame.PageWidth * page) && Near(layout.Height, ShellFrame.PageHeight * page),
            $"the live layout is {layout.Width:0.#} x {layout.Height:0.#} on screen, expected {ShellFrame.PageWidth * page:0.#} x {ShellFrame.PageHeight * page:0.#}");
        Expect(Near((layout.Left + layout.Right) / 2, pageCentre), $"the live layout's centre is at {(layout.Left + layout.Right) / 2:0.#}, the page area's at {pageCentre:0.#}");
        shell.ShowTab(ShellTab.Settings);
        LayOut(root);
        var column = BoxIn((FrameworkElement)shell.Settings.Content, root);
        Expect(Near(column.Width, 1000 * page), $"Ayarlar's column is {column.Width:0.#} wide on screen, expected {1000 * page:0.#}");
        Expect(Near((column.Left + column.Right) / 2, pageCentre), $"Ayarlar's column's centre is at {(column.Left + column.Right) / 2:0.#}, the page area's at {pageCentre:0.#}");
        Need(problems.Count == 0, string.Join("; ", problems));
        return $"{rule}: page {page:0.####}, chrome {chrome:0.####}, design {frame.DesignWidth:0.#} x {frame.DesignHeight:0.#}, layout {layout.Width:0.#} x {layout.Height:0.#}, column {column.Width:0.#}";
    }

    // --- the shortcut keys ---

    static string ShortcutKeys()
    {
        var cases = new (Key Key, ModifierKeys Modifiers, ScaleShortcut? Expected)[]
        {
            (Key.OemPlus, ModifierKeys.Control, ScaleShortcut.Larger),
            (Key.Add, ModifierKeys.Control, ScaleShortcut.Larger),
            (Key.OemPlus, ModifierKeys.Control | ModifierKeys.Shift, ScaleShortcut.Larger),
            (Key.OemMinus, ModifierKeys.Control, ScaleShortcut.Smaller),
            (Key.Subtract, ModifierKeys.Control, ScaleShortcut.Smaller),
            (Key.D0, ModifierKeys.Control, ScaleShortcut.Reset),
            (Key.NumPad0, ModifierKeys.Control, ScaleShortcut.Reset),
            (Key.OemPlus, ModifierKeys.None, null),
            (Key.D0, ModifierKeys.None, null),
            (Key.OemMinus, ModifierKeys.Shift, null),
            (Key.OemPlus, ModifierKeys.Control | ModifierKeys.Alt, null),
            (Key.D0, ModifierKeys.Control | ModifierKeys.Alt, null),
            (Key.OemMinus, ModifierKeys.Control | ModifierKeys.Windows, null),
            (Key.A, ModifierKeys.Control, null),
            (Key.A, ModifierKeys.Control | ModifierKeys.Alt, null),
            (Key.D1, ModifierKeys.Control, null),
        };
        foreach (var (key, modifiers, expected) in cases)
        {
            var actual = MainWindow.ShortcutOf(key, modifiers);
            Need(actual == expected, $"{modifiers} + {key} gives {(actual?.ToString() ?? "nothing")}, expected {(expected?.ToString() ?? "nothing")}");
        }
        return cases.Length + " cases";
    }

    // The wheel steps with Control alone (Shift may be held).
    static string WheelKeys()
    {
        var wheel = new (int Delta, ModifierKeys Modifiers, ScaleShortcut? Expected)[]
        {
            (120, ModifierKeys.Control, ScaleShortcut.Larger),
            (-120, ModifierKeys.Control, ScaleShortcut.Smaller),
            (240, ModifierKeys.Control | ModifierKeys.Shift, ScaleShortcut.Larger),
            (120, ModifierKeys.None, null),
            (-120, ModifierKeys.Shift, null),
            (0, ModifierKeys.Control, null),
            (120, ModifierKeys.Control | ModifierKeys.Alt, null),
            (-120, ModifierKeys.Control | ModifierKeys.Windows, null),
        };
        foreach (var (delta, modifiers, expected) in wheel)
        {
            var actual = MainWindow.WheelShortcutOf(delta, modifiers);
            Need(actual == expected, $"wheel {delta} with {modifiers} gives {(actual?.ToString() ?? "nothing")}, expected {(expected?.ToString() ?? "nothing")}");
        }
        return wheel.Length + " cases";
    }

    // --- the Genel row ---

    static string Row(string language)
    {
        UiLanguage.Use(language);
        var shell = NewShell();
        var picks = new List<UiScale>();
        string? answer = null;
        BindGeneral(shell, language, UiScale.Percent100, scale =>
        {
            picks.Add(scale);
            return answer;
        });
        LayOut(shell);
        var general = shell.Settings.General;
        var buttons = general.ScaleCardButtons;
        Need(buttons.Count == 6, $"{buttons.Count} cards, expected 6");
        var choices = new[] { UiScale.Auto }.Concat(UiScales.Percents).ToList();
        for (var i = 0; i < buttons.Count; i++)
        {
            var label = Descendants(buttons[i]).OfType<TextBlock>().FirstOrDefault(t => t.Text.Length > 0);
            Need(label is not null, $"card {i} has no label");
            var expected = UiScales.Label(choices[i], language);
            Need(label!.Text == expected, $"card {i} says \"{label.Text}\", expected \"{expected}\"");
            Need(AutomationProperties.GetName(buttons[i]) == expected, $"card {i} has the accessible name \"{AutomationProperties.GetName(buttons[i])}\"");
            var card = BoxIn(buttons[i], shell);
            var text = BoxIn(label, shell);
            Need(Math.Abs(card.Height - 44) < 0.5, $"card {i} is {card.Height:0.##} high, expected 44");
            Need(text.Left >= card.Left - 0.01 && text.Right <= card.Right + 0.01 && text.Top >= card.Top - 0.01 && text.Bottom <= card.Bottom + 0.01,
                $"the label \"{expected}\" is outside card {i}");
            // Whole: the label is as wide as its text wants (no trim) and on one line.
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Need(label.ActualWidth >= label.DesiredSize.Width - 0.5 && label.ActualHeight <= label.FontSize * 1.9,
                $"the label \"{expected}\" is cut or wrapped ({label.ActualWidth:0.#} of {label.DesiredSize.Width:0.#})");
            if (i > 0) Need(Near(card.Left - BoxIn(buttons[i - 1], shell).Right, 12, 0.5), $"the gap before card {i} is not 12");
        }
        Need(general.PickedScale == UiScale.Percent100, "the selection is not on 100 % at the start: " + general.PickedScale);
        var error = (TextBlock)general.FindName("ScaleError");
        Need(error.Visibility == Visibility.Collapsed, "the error line shows before any pick");

        Click(buttons[3]);
        Need(picks.Count == 0, "a click on the picked card called the pick");
        Click(buttons[1]);
        Need(picks.SequenceEqual(new[] { UiScale.Percent50 }), "a click on 50 % did not call the pick once with 50 %: " + string.Join(",", picks));
        Need(general.PickedScale == UiScale.Percent50, "the selection did not move to 50 %");
        Need(error.Visibility == Visibility.Collapsed, "the error line shows after a pick that saved");

        answer = "disk full";
        Click(buttons[5]);
        Need(picks.Count == 2 && picks[1] == UiScale.Percent150, "a click on 150 % did not call the pick");
        LayOut(shell);
        Need(error.Visibility == Visibility.Visible && error.Text == WindowText.SaveFailed("disk full"), "the save error does not show on ScaleError");

        var before = picks.Count;
        general.ShowScale(UiScale.Percent125, null);
        Need(picks.Count == before, "ShowScale called the pick");
        Need(general.PickedScale == UiScale.Percent125, "ShowScale did not move the selection to 125 %");
        Need(error.Visibility == Visibility.Collapsed, "ShowScale with no error left the error line up");
        general.ShowScale(UiScale.Auto, "no space");
        Need(picks.Count == before && general.PickedScale == UiScale.Auto, "ShowScale to Otomatik moved wrongly or called the pick");
        Need(error.Visibility == Visibility.Visible && error.Text == WindowText.SaveFailed("no space"), "ShowScale does not show its error");
        // With the account row shown the page scrolls: at the end, the bar (10 px) must clear the last card and its picked check (8 px).
        general.SetAccount("Kadrxy");
        general.ShowProfileError(ProfileProblem.Invalid);
        general.ShowScale(UiScale.Percent150, null);
        LayOut(shell);
        var scroll = Descendants(general).OfType<ScrollViewer>().First();
        scroll.ScrollToEnd();
        LayOut(shell);
        var bar = (System.Windows.Controls.Primitives.ScrollBar)scroll.Template.FindName("PART_VerticalScrollBar", scroll);
        Need(bar.Visibility == Visibility.Visible && scroll.ScrollableHeight > 0, $"the page does not scroll with the account row shown (extent {scroll.ExtentHeight:0.#}, viewport {scroll.ViewportHeight:0.#}, bar {bar.Visibility})");
        var last = BoxIn(buttons[5], shell);
        var barBox = BoxIn(bar, shell);
        Need(last.Right + 8 <= barBox.Left + 0.5, $"the last card's check (to {last.Right + 8:0.#}) reaches the scroll bar (from {barBox.Left:0.#})");
        Need(last.Bottom <= barBox.Bottom + 0.5, "the last card lies below the scroll bar's end");
        return "6 cards, bar clear";
    }

    // --- the picked card's outline at the edge of the scroll area ---

    // Genel in <theme>, the normal window at the design size (scale 1) or maximized at 75 % on 1706.67 x 912, with the first or the last
    // card of every row picked; the shell is laid out as MainWindow does it.
    static (ShellView Shell, Grid Root) OutlineShell(AppTheme theme, bool maximized, bool last)
    {
        var shell = Shells.New(theme);
        var language = last ? Locales.All[^1] : Locales.All[0];
        shell.Settings.BindGeneral(language, last ? CursorChoice.System : CursorChoice.Game, false, _ => null, _ => null, _ => null);
        shell.Settings.BindScale(last ? UiScale.Percent150 : UiScale.Auto, _ => null);
        shell.Settings.BindFont(last ? FontChoices.All[^1] : FontChoices.All[0], _ => null);
        shell.Settings.ShowPage(SettingsPage.General);
        shell.ShowTab(ShellTab.Settings);
        Grid root;
        if (maximized)
        {
            const double width = 1706.67, height = 912;
            ShellFit.Maximize(shell, ShellFrame.Maximized(new Edges(0, 0, 0, 0), width, height, UiScale.Percent75));
            root = new Grid { Width = width, Height = height };
            root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Child = shell });
        }
        else
        {
            ShellFit.Restore(shell);
            root = new Grid { Width = ShellFrame.DesignWidth, Height = ShellFrame.DesignHeight };
            root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, Child = shell });
        }
        LayOut(root);
        return (shell, root);
    }

    // The four rows' card buttons, in order.
    static List<(string Row, List<Button> Cards)> GeneralRows(GeneralPage general) =>
        new[] { "LanguageGrid", "CursorGrid", "ScaleGrid", "FontGrid" }
            .Select(name => (name, ((Grid)general.FindName(name)).Children.OfType<Button>().ToList())).ToList();

    // The scroll viewport's clip in <root>: its own box cut by its template's PART_ScrollContentPresenter (which clips the content to
    // itself: narrower than the viewer on the right while the bar shows; review Minor 6) and by every ancestor that clips to its bounds.
    static Rect ClipOf(ScrollViewer scroll, Visual root)
    {
        var presenter = scroll.Template?.FindName("PART_ScrollContentPresenter", scroll) as FrameworkElement
            ?? throw new InvalidOperationException("the page's scroll viewer has no PART_ScrollContentPresenter to clip by");
        var clip = BoxIn(scroll, root);
        clip.Intersect(BoxIn(presenter, root));
        for (var node = VisualTreeHelper.GetParent(scroll); node is not null; node = VisualTreeHelper.GetParent(node))
            if (node is FrameworkElement { ClipToBounds: true } parent)
                clip.Intersect(BoxIn(parent, root));
        return clip;
    }

    // Scrolls the page so <card> is in the middle of the viewport, and returns its box in <root> and the screen size of 1 DIP.
    static (Rect Box, double Unit) CentreCard(ScrollViewer scroll, Button card, Grid root)
    {
        var box = BoxIn(card, root);
        var unit = box.Width / card.ActualWidth;
        var viewport = BoxIn(scroll, root);
        scroll.ScrollToVerticalOffset(scroll.VerticalOffset + ((box.Top + box.Bottom) / 2 - (viewport.Top + viewport.Bottom) / 2) / unit);
        LayOut(root);
        return (BoxIn(card, root), unit);
    }

    static string Outline(AppTheme theme, bool maximized)
    {
        var problems = new List<string>();
        var cases = 0;
        string detail = "";
        foreach (var last in new[] { false, true })
        {
            var (shell, root) = OutlineShell(theme, maximized, last);
            var general = shell.Settings.General;
            var scroll = Descendants(general).OfType<ScrollViewer>().First();
            foreach (var (row, cards) in GeneralRows(general))
            {
                Need(cards.Count > 1, row + " has " + cards.Count + " cards");
                // The picked card: the first of the row, or the last. (The cursor row's two cards are both in its edge columns.)
                var picked = last ? cards[^1] : cards[0];
                var (box, unit) = CentreCard(scroll, picked, root);
                var clip = ClipOf(scroll, root);
                var outline = new Rect(box.Left - 2 * unit, box.Top - 2 * unit, box.Width + 4 * unit, box.Height + 4 * unit);
                cases++;
                const double slack = 0.05;
                var cut = new List<string>();
                if (outline.Left < clip.Left - slack) cut.Add($"left by {clip.Left - outline.Left:0.##}");
                if (outline.Right > clip.Right + slack) cut.Add($"right by {outline.Right - clip.Right:0.##}");
                if (outline.Top < clip.Top - slack) cut.Add($"top by {clip.Top - outline.Top:0.##}");
                if (outline.Bottom > clip.Bottom + slack) cut.Add($"bottom by {outline.Bottom - clip.Bottom:0.##}");
                if (cut.Count > 0) problems.Add($"{(last ? "last" : "first")} card of {row}: the outline ({outline.Left:0.##},{outline.Top:0.##} to {outline.Right:0.##},{outline.Bottom:0.##}) is cut {string.Join(", ", cut)} by the clip ({clip.Left:0.##},{clip.Top:0.##} to {clip.Right:0.##},{clip.Bottom:0.##})");
                detail = $"room left of the card {box.Left - clip.Left:0.##}, right {clip.Right - box.Right:0.##}";
            }
        }
        Need(problems.Count == 0, string.Join("; ", problems));
        return cases + " outlines whole, " + detail;
    }

    // The pixel proof, Modern in the normal window (scale 1, so a DIP is a pixel): the first column of the picked Türkçe card's box, where
    // Modern's outline lies (PickLook.FrameInset 0), is the outline's red (E5484D) over the card's height less its corners.
    static string OutlinePixels()
    {
        var (shell, root) = OutlineShell(AppTheme.Modern, false, false);
        var general = shell.Settings.General;
        var scroll = Descendants(general).OfType<ScrollViewer>().First();
        var card = GeneralRows(general)[0].Cards[0];
        var (box, _) = CentreCard(scroll, card, root);
        var width = (int)Math.Round(root.Width);
        var height = (int)Math.Round(root.Height);
        var bmp = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(root);
        var x = (int)Math.Floor(box.Left);
        var top = (int)Math.Ceiling(box.Top) + 12;
        var bottom = (int)Math.Floor(box.Bottom) - 12;
        Need(x >= 0 && bottom > top, $"the card is at {box.Left:0.#},{box.Top:0.#}, {box.Width:0.#} x {box.Height:0.#}");
        var pixels = new byte[(bottom - top) * 4];
        bmp.CopyPixels(new Int32Rect(x, top, 1, bottom - top), pixels, 4, 0);
        var notRed = 0;
        string first = "";
        for (var i = 0; i < bottom - top; i++)
        {
            byte b = pixels[i * 4], g = pixels[i * 4 + 1], r = pixels[i * 4 + 2];
            if (r >= 0xC0 && g <= 0x90 && b <= 0x90) continue;
            if (notRed++ == 0) first = $"y {top + i}: rgb {r},{g},{b}";
        }
        Need(notRed == 0, $"the column x {x} of the card's edge (box from {box.Left:0.##}) is not the outline's red in {notRed} of {bottom - top} pixels, first {first}");
        return $"column x {x}, y {top} to {bottom}, red";
    }

    static void BindGeneral(ShellView shell, string language, UiScale current, Func<UiScale, string?> pick)
    {
        shell.Settings.BindGeneral(language, CursorChoice.Game, false, _ => null, _ => null, _ => null);
        shell.Settings.BindScale(current, pick);
        shell.Settings.BindFont(FontChoice.Inter, _ => null);
        shell.Settings.ShowPage(SettingsPage.General);
        shell.ShowTab(ShellTab.Settings);
    }

    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    // --- the pictures ---

    // Ayarlar > Genel in the normal window on the 1920 x 1032 area at <choice>, the window where Recentred puts it after the scale change.
    static void Picture(string outDir, UiScale choice)
    {
        var (_, width, height) = Areas[0];
        // The window as the start left it: the design size, centred.
        var left = (width - ShellFrame.DesignWidth) / 2;
        var top = (height - ShellFrame.DesignHeight) / 2;
        var moved = ShellFrame.NormalWindow(new ScreenRect(left, top, left + ShellFrame.DesignWidth, top + ShellFrame.DesignHeight),
            new ScreenRect(0, 0, width, height), UiScales.Factor(choice, height)).Rect;
        var windowWidth = moved.Width;
        var windowHeight = moved.Height;
        var shell = NewShell();
        ShellFit.Restore(shell);
        BindGeneral(shell, Locales.Turkish, choice, _ => null);
        var window = new Border { Width = windowWidth, Height = windowHeight, Child = new Viewbox { Stretch = Stretch.Uniform, Child = shell },
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(moved.Left, moved.Top, 0, 0) };
        var root = new Grid { Width = width, Height = height, Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2D, 0x36)) };
        root.Children.Add(window);
        LayOut(root);
        var bmp = new RenderTargetBitmap((int)Math.Round(width), (int)Math.Round(height), 96, 96, PixelFormats.Pbgra32);
        bmp.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        var file = "scale-16x9-" + ChoiceName(choice) + ".png";
        using (var stream = File.Create(Path.Combine(outDir, file))) encoder.Save(stream);
        Console.WriteLine(file);
    }

    // --- helpers ---

    static ShellView NewShell() => Shells.New();

    static void LayOut(FrameworkElement root)
    {
        var size = new Size(double.IsNaN(root.Width) ? ShellFrame.DesignWidth : root.Width, double.IsNaN(root.Height) ? ShellFrame.DesignHeight : root.Height);
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        root.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    }

    // <part>'s bounds in <ancestor>'s coordinates.
    static Rect BoxIn(FrameworkElement part, Visual ancestor) =>
        part.TransformToAncestor(ancestor).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));

    static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            yield return child;
            foreach (var inner in Descendants(child)) yield return inner;
        }
    }
}
