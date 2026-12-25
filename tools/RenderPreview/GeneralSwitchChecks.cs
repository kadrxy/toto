using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// Genel's switch cards (Ayarlar > Genel), run from KeysChecks.Run. BACKGROUND-CHECK and STARTUP-CHECK: the two cards at the page's end
// (plan 2026-12-23 keys and background), Kapatınca arka planda çalışsın (Task 4) and under it Windows açılınca başlasın (Task 5). One set
// of checks runs over each card (a SwitchCard), each line under the card's prefix, the cards in page order; the fits scene is built once
// per language and checks every card. Every shell is built as the app builds it (ShellSetup.Build with NullPicks and a recording pick for
// the card), so the switch goes through the app's own binding and its save-error wiring. No tray icon is built, no show event opened, no
// Run value read or written (the startup pick is a lambda), nothing saved.
//   fits-m-<lang>: the same scene on a Modern shell (settings-general-end-m-<lang>.png), and ISLAND-SETTING fits-m-<lang> for the island
//   switch's card on it: its label and hint whole inside it, the switch inside it and clear of both.
//   fits-<lang>: signed in, both switches toggled with picks answering "disk dolu", the page scrolled to its end at 1184 x 720: the card as
//   wide as the island card, its label whole inside it, the switch inside it and clear of the label, its error line SaveFailed("disk dolu"),
//   the two cards and their error lines one under the other in page order with no overlap (the startup card below the background card's
//   error line), and the card and its error line inside the page's view (settings-general-end-<lang>.png, one per scene).
//   switch-picks, bound-on-calls-nothing (Build, and a theme switch's Rebuild), save-error-on-card, preview-saves-nothing (the card's
//   SwitchPick), named, language-retexts; the startup card also run-value-only-after-save (SwitchPick.Startup hands the switch to the Run
//   value only after a save that worked, never in --preview).
// ISLAND-SETTING toggle-clears-stale-errors (RunIsland): Genel's first switch card, Yüzen ada, after a failed cursor save: an island toggle
//   that saves hides every save-error line (settings are saved whole), one that fails shows its own line and keeps the cursor's.
// Writes only into the <outDir> it is given (the twenty pictures).

/// <summary>Genel's switch cards and their checks.</summary>
static class GeneralSwitchChecks
{
    const string Full = "disk dolu";

    /// <summary>
    /// One switch card of Genel: the prefix of its lines, its switch, card, label and error line, its setting's text (with the Turkish and the
    /// English the checks expect), the card's pick in <see cref="ShellPicks"/>, its settings field and its <see cref="SwitchPick"/>.
    /// </summary>
    internal sealed record SwitchCard(
        string Prefix,
        Func<GeneralPage, ToggleSwitch> Switch,
        Func<GeneralPage, Border> Card,
        string LabelName,
        string ErrorName,
        Func<string> Setting,
        string Turkish,
        string English,
        Func<ShellPicks, Func<bool, string?>, ShellPicks> WithPick,
        Func<AppSettings, bool, AppSettings> WithOn,
        Func<AppSettings, bool, bool, Func<AppSettings, string?>, (AppSettings Settings, string? Error)> Pick);

    /// <summary>Kapatınca arka planda çalışsın.</summary>
    internal static readonly SwitchCard Background = new("BACKGROUND-CHECK", p => p.BackgroundSwitch, p => p.BackgroundCard, "BackgroundLabel",
        "BackgroundError", () => WindowText.BackgroundSetting, "Kapatınca arka planda çalışsın", "Keep running in the background when closed",
        (picks, pick) => picks with { Background = pick }, (settings, on) => settings with { Background = on }, SwitchPick.Background);

    /// <summary>Windows açılınca başlasın.</summary>
    internal static readonly SwitchCard Startup = new("STARTUP-CHECK", p => p.StartupSwitch, p => p.StartupCard, "StartupLabel",
        "StartupError", () => WindowText.StartupSetting, "Windows açılınca başlasın", "Start with Windows",
        (picks, pick) => picks with { Startup = pick }, (settings, on) => settings with { StartWithWindows = on },
        (settings, on, preview, save) => SwitchPick.Startup(settings, on, preview, save, _ => null));

    // The cards in page order: the fits scene toggles them all and checks each.
    static readonly SwitchCard[] Cards = { Background, Startup };

    /// <summary>
    /// Runs every check of both cards (one line each under its card's prefix, the background card's first), then ISLAND-SETTING
    /// toggle-clears-stale-errors; returns the number of BAD lines.
    /// </summary>
    public static int Run(string outDir, string localesFolder)
    {
        // One fits scene per language for both cards: each card's verdict waits for its card's lines.
        var fits = new Dictionary<(SwitchCard Card, string Name), string?>();
        var island = new List<(string Name, string? Problem)>();
        foreach (var theme in new[] { AppTheme.Outlast, AppTheme.Modern })
            foreach (var language in Locales.All)
            {
                var name = (theme == AppTheme.Modern ? "fits-m-" : "fits-") + language[..2];
                Art.LocalesFolder = localesFolder;
                UiLanguage.Use(language);
                try
                {
                    var (verdicts, islandProblem) = Fits(outDir, theme);
                    foreach (var (card, problem) in verdicts) fits[(card, name)] = problem;
                    if (theme == AppTheme.Modern) island.Add((name, islandProblem));
                }
                catch (Exception e)
                {
                    foreach (var card in Cards) fits[(card, name)] = e.Message;
                    if (theme == AppTheme.Modern) island.Add((name, e.Message));
                }
                finally
                {
                    Shells.Start();
                    Shells.LetGo();
                }
            }
        var bad = 0;
        foreach (var card in Cards) bad += Run(card, fits, localesFolder);
        foreach (var (name, problem) in island)
        {
            if (problem is null) Console.WriteLine("ISLAND-SETTING ok " + name);
            else
            {
                bad++;
                Console.WriteLine("ISLAND-SETTING BAD " + name + " " + problem);
            }
        }
        return bad + RunIsland(localesFolder);
    }

    // Every check of <card>: its fits lines from the shared scenes, then the rest, one line each under its prefix.
    static int Run(SwitchCard card, Dictionary<(SwitchCard Card, string Name), string?> fits, string localesFolder)
    {
        var checks = new List<(string Name, string Language, Action Check)>();
        foreach (var prefix in new[] { "fits-", "fits-m-" })
            foreach (var language in Locales.All)
            {
                var name = prefix + language[..2];
                checks.Add((name, language, () =>
                {
                    if (fits[(card, name)] is { } problem) throw new InvalidOperationException(problem);
                }));
            }
        checks.Add(("switch-picks", Locales.Turkish, () => SwitchPicks(card)));
        checks.Add(("bound-on-calls-nothing", Locales.Turkish, () => BoundOnCallsNothing(card)));
        checks.Add(("save-error-on-card", Locales.Turkish, () => SaveErrorOnCard(card)));
        checks.Add(("preview-saves-nothing", Locales.Turkish, () => PreviewSavesNothing(card)));
        checks.Add(("named", Locales.Turkish, () => Named(card)));
        checks.Add(("language-retexts", Locales.Turkish, () => LanguageRetexts(card)));
        if (card == Startup) checks.Add(("run-value-only-after-save", Locales.Turkish, RunValueOnlyAfterSave));

        var bad = 0;
        foreach (var (name, language, check) in checks)
        {
            Art.LocalesFolder = localesFolder;
            UiLanguage.Use(language);
            try
            {
                check();
                Console.WriteLine(card.Prefix + " ok " + name);
            }
            catch (Exception e)
            {
                bad++;
                Console.WriteLine(card.Prefix + " BAD " + name + " " + e.Message);
            }
            finally
            {
                // ShellSetup.Build installs the theme it builds in: the next check starts on Outlast again.
                Shells.Start();
            }
        }
        return bad;
    }

    // Runs ISLAND-SETTING toggle-clears-stale-errors (one line); returns the number of BAD lines.
    static int RunIsland(string localesFolder)
    {
        const string Name = "toggle-clears-stale-errors";
        Art.LocalesFolder = localesFolder;
        UiLanguage.Use(Locales.Turkish);
        try
        {
            IslandToggleClearsStaleErrors();
            Console.WriteLine("ISLAND-SETTING ok " + Name);
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("ISLAND-SETTING BAD " + Name + " " + e.Message);
            return 1;
        }
        finally
        {
            Shells.Start();
        }
    }

    // The cursor's pick answers "disk dolu", the island's what the check sets; both go through the app's binding (ShellSetup's wrapper hides
    // every save-error line when a pick returns null).
    static void IslandToggleClearsStaleErrors()
    {
        string? island = null;
        var shell = Genel(new AppSettings(DesignId.Design5, Cursor: CursorChoice.Game, Theme: AppTheme.Outlast),
            Shells.NullPicks with { Cursor = _ => Full, Island = _ => island });
        var page = shell.Settings.General;
        var cursorError = Part(page, "CursorError");
        var islandError = Part(page, "IslandError");
        KeysChecks.Click(CursorCard(page, CursorChoice.System));
        Up(cursorError, "after a failed cursor save");
        Toggle(page.IslandSwitch);
        Down(cursorError, "after an island toggle that saved");
        Down(islandError, "after an island toggle that saved");
        KeysChecks.Click(CursorCard(page, CursorChoice.Game));
        Up(cursorError, "after a second failed cursor save");
        island = Full;
        Toggle(page.IslandSwitch);
        Up(cursorError, "after an island toggle that failed");
        Up(islandError, "after an island toggle that failed");
    }

    // A cursor card of Genel, found by its accessible name.
    static Button CursorCard(GeneralPage page, CursorChoice choice)
    {
        var name = choice == CursorChoice.Game ? WindowText.CursorGame : WindowText.CursorSystem;
        var grid = page.FindName("CursorGrid") as Grid ?? throw new InvalidOperationException("the Genel page has no CursorGrid");
        return grid.Children.OfType<Button>().Single(button => AutomationProperties.GetName(button) == name);
    }

    // In the active language, signed in, every switch toggled on with a pick answering "disk dolu" and the page scrolled to its end: one
    // scene, each card checked on it (its problem, or null), then its picture.
    static (List<(SwitchCard Card, string? Problem)> Cards, string? Island) Fits(string outDir, AppTheme theme)
    {
        var shell = Genel(new AppSettings(DesignId.Design5, Theme: theme), Cards.Aggregate(Shells.NullPicks, (picks, c) => c.WithPick(picks, _ => Full)));
        var page = shell.Settings.General;
        foreach (var each in Cards) Toggle(each.Switch(page));
        KeysChecks.LayOut(shell);
        var viewer = (ScrollViewer)page.Content;
        viewer.ScrollToEnd();
        KeysChecks.LayOut(shell);
        Need(viewer.ScrollableHeight > 0 && Near(viewer.VerticalOffset, viewer.ScrollableHeight, 0.5),
            "the page is at " + viewer.VerticalOffset.ToString("0.#") + " of " + viewer.ScrollableHeight.ToString("0.#") + " after ScrollToEnd");
        var verdicts = new List<(SwitchCard, string?)>();
        foreach (var card in Cards)
        {
            try
            {
                Fits(card, shell, page, viewer);
                verdicts.Add((card, null));
            }
            catch (Exception e)
            {
                verdicts.Add((card, e.Message));
            }
        }
        KeysChecks.Save(shell, outDir, "settings-general-end-" + (theme == AppTheme.Modern ? "m-" : "") + Strings.Current.Language[..2]);
        string? island = null;
        try { IslandFits(page); }
        catch (Exception e) { island = e.Message; }
        return (verdicts, island);
    }

    // The island switch's card: its two texts whole inside it, the switch inside it and clear of them.
    static void IslandFits(GeneralPage page)
    {
        var box = page.IslandCard;
        var toggle = page.IslandSwitch;
        KeysChecks.Inside(toggle, box, "the island switch");
        var switchBox = VisualReading.Bounds(toggle, box);
        foreach (var name in new[] { "IslandLabel", "IslandHint" })
        {
            var text = Part(page, name);
            Need(text.Text.Length > 0 && !VisualReading.Trimmed(text), name + " '" + text.Text + "' is empty or trimmed");
            KeysChecks.Inside(text, box, name);
            var textBox = VisualReading.Bounds(text, box);
            Need(textBox.Right <= switchBox.Left + 0.5 || switchBox.Right <= textBox.Left + 0.5, "the switch " + switchBox + " covers " + name + " " + textBox);
        }
    }

    // <card> on the fits scene: its width, label, switch and error line, the cards' order and its place in the page's view.
    static void Fits(SwitchCard card, ShellView shell, GeneralPage page, ScrollViewer viewer)
    {
        var box = card.Card(page);
        var toggle = card.Switch(page);
        Need(box.ActualWidth > 0 && Near(box.ActualWidth, page.IslandCard.ActualWidth, 0.5),
            "the card is " + box.ActualWidth.ToString("0.#") + " wide, the island card " + page.IslandCard.ActualWidth.ToString("0.#"));
        var label = Part(page, card.LabelName);
        Need(label.Text == card.Setting() && !VisualReading.Trimmed(label), "the label '" + label.Text + "' is not the setting's text or is trimmed");
        KeysChecks.Inside(label, box, "the label '" + label.Text + "'");
        KeysChecks.Inside(toggle, box, "the switch");
        var labelBox = VisualReading.Bounds(label, box);
        var switchBox = VisualReading.Bounds(toggle, box);
        Need(labelBox.Right <= switchBox.Left + 0.5 || switchBox.Right <= labelBox.Left + 0.5, "the switch " + switchBox + " covers the label " + labelBox);
        var error = Part(page, card.ErrorName);
        Need(error.Visibility == Visibility.Visible && error.Text == WindowText.SaveFailed(Full), "the error line is " + error.Visibility + " '" + error.Text + "'");
        // The cards and their error lines one under the other in page order, none over the one before it.
        FrameworkElement? above = null;
        foreach (var each in Cards)
            foreach (var part in new FrameworkElement[] { each.Card(page), Part(page, each.ErrorName) })
            {
                if (above is not null)
                {
                    var upper = VisualReading.Bounds(above, page);
                    var lower = VisualReading.Bounds(part, page);
                    Need(lower.Top >= upper.Bottom - 0.5, part.Name + " at " + lower + " overlaps " + above.Name + " at " + upper);
                }
                above = part;
            }
        // The page's view: the scroll viewer's height, the page's width, within the room the pages have (the shell less the Ayarlar frame's
        // bottom margin, right of the rail).
        var frameBottom = ((FrameworkElement)shell.Settings.Content).Margin.Bottom;
        var view = VisualReading.Bounds(viewer, shell);
        var pageBox = VisualReading.Bounds(page, shell);
        var visible = Rect.Intersect(new Rect(pageBox.Left, view.Top, pageBox.Width, view.Height),
            new Rect(ShellFrame.RailWidth, 0, ShellFrame.PageWidth, ShellFrame.DesignHeight - frameBottom));
        foreach (var (what, part) in new (string, FrameworkElement)[] { ("the card", box), ("the error line", error) })
        {
            var shown = VisualReading.Bounds(part, shell);
            Need(!visible.IsEmpty && shown.Left >= visible.Left - 0.5 && shown.Top >= visible.Top - 0.5 && shown.Right <= visible.Right + 0.5 && shown.Bottom <= visible.Bottom + 0.5,
                what + " at " + shown + " leaves the page's view " + visible);
        }
    }

    // Bound off, the bind calls nothing; a click picks true once, a second click false once.
    static void SwitchPicks(SwitchCard card)
    {
        var picks = new List<bool>();
        var shell = Genel(card, false, on =>
        {
            picks.Add(on);
            return null;
        });
        var toggle = card.Switch(shell.Settings.General);
        Need(toggle.IsChecked == false && picks.Count == 0, "bound off: the switch is " + toggle.IsChecked + ", picks " + Picks(picks));
        Toggle(toggle);
        Need(toggle.IsChecked == true && picks.SequenceEqual(new[] { true }), "a click: the switch is " + toggle.IsChecked + ", picks " + Picks(picks));
        Toggle(toggle);
        Need(toggle.IsChecked == false && picks.SequenceEqual(new[] { true, false }), "a second click: the switch is " + toggle.IsChecked + ", picks " + Picks(picks));
    }

    // Saved on, the built shell shows the switch on with no pick; a theme switch builds the next shell through the same Build, whose
    // switch shows the saved state again with no pick.
    static void BoundOnCallsNothing(SwitchCard card)
    {
        var picks = new List<bool>();
        string? Pick(bool on)
        {
            picks.Add(on);
            return null;
        }
        var shell = Genel(card, true, Pick);
        Need(card.Switch(shell.Settings.General).IsChecked == true && picks.Count == 0,
            "bound on: the switch is " + card.Switch(shell.Settings.General).IsChecked + ", picks " + Picks(picks));
        var store = PreviewData.CreateStore();
        var drafts = PreviewData.CreateDrafts();
        Shells.PreviewBind(shell, store, drafts);
        var next = ShellSetup.Rebuild(shell, card.WithOn(new AppSettings(DesignId.Design5, Theme: AppTheme.Modern), true), Strings.Current.Language,
            card.WithPick(Shells.NullPicks, Pick), s => Shells.PreviewBind(s, store, drafts));
        KeysChecks.LayOut(next);
        Need(card.Switch(next.Settings.General).IsChecked == true && picks.Count == 0,
            "rebuilt: the switch is " + card.Switch(next.Settings.General).IsChecked + ", picks " + Picks(picks));
        // The other cards stay as saved (off): the rebuilt page binds each switch to its own field.
        foreach (var other in Cards.Where(c => c != card))
            Need(other.Switch(next.Settings.General).IsChecked == false, "rebuilt: " + other.Prefix + "'s switch is " + other.Switch(next.Settings.General).IsChecked);
    }

    // A failing pick shows SaveFailed under the card; a pick that saves hides it, so do a save that works on another row (the font: the
    // app's null clears every save-error line) and ClearSaveErrors.
    static void SaveErrorOnCard(SwitchCard card)
    {
        string? answer = Full;
        var picks = 0;
        var shell = Genel(card, false, _ =>
        {
            picks++;
            return answer;
        });
        var page = shell.Settings.General;
        var toggle = card.Switch(page);
        var error = Part(page, card.ErrorName);
        Down(error, "before any pick");
        Toggle(toggle);
        Up(error, "after a failed save");
        answer = null;
        Toggle(toggle);
        Down(error, "after a pick that saved");
        answer = Full;
        Toggle(toggle);
        Up(error, "after a second failed save");
        KeysChecks.Click(page.FontCardButtons[FontChoices.All.ToList().IndexOf(FontChoice.SpecialElite)]);
        Down(error, "after a font pick that saved");
        Toggle(toggle);
        Up(error, "after a third failed save");
        shell.Settings.ClearSaveErrors();
        Down(error, "after ClearSaveErrors");
        Need(picks == 4, picks + " picks, not 4");
    }

    // The card's SwitchPick: --preview never saves and keeps the switch in the settings; otherwise one save of exactly those settings, its
    // error passed on; every other field stays.
    static void PreviewSavesNothing(SwitchCard card)
    {
        var settings = new AppSettings(DesignId.Design6, Island: true, Language: "de-DE");
        var saved = new List<AppSettings>();
        string? Save(AppSettings x)
        {
            saved.Add(x);
            return null;
        }
        var (preview, previewError) = card.Pick(settings, true, true, Save);
        Need(saved.Count == 0 && previewError is null && preview == card.WithOn(settings, true), "--preview: " + saved.Count + " saves, " + preview);
        var (real, realError) = card.Pick(settings, true, false, x =>
        {
            Save(x);
            return Full;
        });
        Need(saved.Count == 1 && saved[0] == real && real == card.WithOn(settings, true) && realError == Full,
            "a save: " + saved.Count + " saves, error " + realError + ", " + real);
        var (off, offError) = card.Pick(real, false, false, Save);
        Need(saved.Count == 2 && saved[1] == off && off == settings && offError is null, "off: " + saved.Count + " saves, " + off);
    }

    // SwitchPick.Startup's order: a failed save, or --preview, hands nothing to the Run value; a save that worked hands it the switch once,
    // and its error passes on when the save had none.
    static void RunValueOnlyAfterSave()
    {
        var settings = new AppSettings(DesignId.Design6, Island: true, Language: "de-DE");
        var applied = new List<bool>();
        Func<bool, string?> Apply(string? error) => on =>
        {
            applied.Add(on);
            return error;
        };
        var (_, failed) = SwitchPick.Startup(settings, true, false, _ => Full, Apply(null));
        Need(applied.Count == 0 && failed == Full, "a failed save: applied " + Picks(applied) + ", error " + failed);
        var (_, preview) = SwitchPick.Startup(settings, true, true, _ => Full, Apply(null));
        Need(applied.Count == 0 && preview is null, "--preview: applied " + Picks(applied) + ", error " + preview);
        var (on, onError) = SwitchPick.Startup(settings, true, false, _ => null, Apply("Run"));
        Need(applied.SequenceEqual(new[] { true }) && onError == "Run" && on == settings with { StartWithWindows = true },
            "a saved on: applied " + Picks(applied) + ", error " + onError);
        var (off, offError) = SwitchPick.Startup(on, false, false, _ => null, Apply(null));
        Need(applied.SequenceEqual(new[] { true, false }) && offError is null && off == settings, "a saved off: applied " + Picks(applied) + ", error " + offError);
    }

    // The switch is named by the setting (the label says the same) and stays left to right, as the island's.
    static void Named(SwitchCard card)
    {
        var page = Genel(card, false, _ => null).Settings.General;
        var toggle = card.Switch(page);
        var name = AutomationProperties.GetName(toggle);
        Need(name == card.Setting() && name == card.Turkish, "the switch is named '" + name + "'");
        Need(Part(page, card.LabelName).Text == name, "the label says '" + Part(page, card.LabelName).Text + "'");
        Need(toggle.FlowDirection == FlowDirection.LeftToRight, "the switch flows " + toggle.FlowDirection);
    }

    // A save error, the label and the name re-text with the shell: in English they are the English texts.
    static void LanguageRetexts(SwitchCard card)
    {
        var shell = Genel(card, false, _ => Full);
        var page = shell.Settings.General;
        Toggle(card.Switch(page));
        var error = Part(page, card.ErrorName);
        Need(error.Text == "Kaydedilemedi: disk dolu", "the Turkish line says '" + error.Text + "'");
        UiLanguage.Use(Locales.English);
        shell.ApplyLanguage();
        Up(error, "after the switch to English");
        Need(error.Text == "Could not save: disk dolu", "the English line says '" + error.Text + "'");
        var label = Part(page, card.LabelName).Text;
        var name = AutomationProperties.GetName(card.Switch(page));
        Need(label == card.English && name == label, "in English the label says '" + label + "', the name '" + name + "'");
    }

    // --- helpers ---

    // A shell built as the app builds it (saved settings with the card's switch <on>, the card's pick <pick>, every other pick saving nothing),
    // signed in, on Ayarlar > Genel and laid out at 1184 x 720.
    static ShellView Genel(SwitchCard card, bool on, Func<bool, string?> pick) =>
        Genel(card.WithOn(new AppSettings(DesignId.Design5, Theme: AppTheme.Outlast), on), card.WithPick(Shells.NullPicks, pick));

    static ShellView Genel(AppSettings settings, ShellPicks picks)
    {
        var shell = ShellSetup.Build(settings, Strings.Current.Language, picks);
        shell.Settings.SetAccount("Kadrxy");
        shell.Settings.ShowPage(SettingsPage.General);
        shell.ShowTab(ShellTab.Settings);
        KeysChecks.LayOut(shell);
        return shell;
    }

    static TextBlock Part(GeneralPage page, string name) =>
        page.FindName(name) as TextBlock ?? throw new InvalidOperationException("the Genel page has no " + name);

    // What a mouse click does: the button's own click handling toggles the switch and raises Click.
    static void Toggle(ToggleButton toggle) =>
        typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(toggle, null);

    static void Up(TextBlock error, string when) =>
        Need(error.Visibility == Visibility.Visible && error.Text == WindowText.SaveFailed(Full), "the error line is " + error.Visibility + " '" + error.Text + "' " + when);

    static void Down(TextBlock error, string when) =>
        Need(error.Visibility == Visibility.Collapsed, "the error line shows '" + error.Text + "' " + when);

    static string Picks(List<bool> picks) => "[" + string.Join(", ", picks) + "]";

    static bool Near(double a, double b, double tolerance) => Math.Abs(a - b) <= tolerance;

    static void Need(bool ok, string message) => KeysChecks.Need(ok, message);
}
