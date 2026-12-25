using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.App;
using TrialsOverlay.Core;
using Path = System.IO.Path;
using static VisualReading;

// The --pages lines read on every page (the full run has them too).
//   scroll-<page>: a page that scrolls has no more to scroll under Modern than under Outlast, in ten languages, with and without a bar.
//   focus-<page>: every part of the page, the gate or a bar that Tab reaches draws the white focus mark with the keyboard focus and only
//   then. The focus is WPF's own and stays inside the harness: no window is shown, activated or asked for the system's focus.
//   textures-after-switch: a page of a shell switched from Outlast to Modern asks for no page art and shows no wide bitmap.
// SWITCH-GATE switch-theme-modern-<page>: the page on a shell switched from Outlast against the page on a shell built in Modern;
// switch-lang-modern-<page>-ar: the page built in Turkish, its error lines up, switched to Arabic against the page built in Arabic
// (<name>.png against <name>-ref.png; a DIFF fails the run: GateDiffs).

static partial class ModernPageChecks
{
    const string Full = "disk dolu";

    // The nine pages and the scene each is read in.
    static readonly (string Page, string Scene)[] EveryPage =
    {
        ("design", "settings-design"), ("layout", "settings-layout"), ("general", "settings-general-account"), ("keys", "settings-keys"),
        ("data", "settings-list-many"), ("updates", "notes-updates"), ("roadmap", "notes-roadmap"), ("murkoff", "notes-murkoff"),
        ("stats", "stats-full"),
    };

    static void SwitchPages(string outDir)
    {
        // Düzen and Kısayollar have no scroll bar.
        foreach (var (page, scene) in EveryPage.Where(p => p.Page is not ("layout" or "keys"))) Line("scroll-" + page, () => ScrollsNoMore(scene));
        foreach (var (page, scene) in EveryPage.Concat(new[] { ("access", "access-login"), ("update", "update-ready"), ("consent", "consent-bar") }))
            Line("focus-" + page, () => FocusMarks(page, scene));
        Line("textures-after-switch", TexturesAfterSwitch);
        foreach (var (page, scene) in EveryPage.Where(p => p.Page is "general" or "stats"))
            Gate(outDir, "switch-theme-modern-" + page, () => Switched(scene), () => Direct(scene));
        Gate(outDir, "switch-theme-modern-notes", () => Switched("notes-updates"), () => Direct("notes-updates"));

        LanguageGate(outDir, "general", GeneralErrors, shell => KeysChecks.Click(LanguageCard(shell, "ar-SA")));
        LanguageGate(outDir, "general-end", GeneralErrors, shell => KeysChecks.Click(LanguageCard(shell, "ar-SA")), ToEnd);
        LanguageGate(outDir, "keys", all["settings-keys"], InArabic);
        LanguageGate(outDir, "stats", all["stats-contributors-10"], InArabic);
        LanguageGate(outDir, "notes", all["notes-updates"], InArabic);
    }

    // --- The scroll bars ---

    static void ScrollsNoMore(string scene)
    {
        var problems = new List<string>();
        foreach (var language in Locales.All)
            foreach (var bar in new[] { false, true })
            {
                double Read(AppTheme theme)
                {
                    var shell = Build(scene, theme, language);
                    if (bar)
                    {
                        shell.Consent.ShowBar();
                        LayOut(shell);
                        Need(shell.Consent.Visibility == Visibility.Visible, "the consent bar is not shown");
                    }
                    var by = ScrollArea(PageOf(shell, scene)).ScrollableHeight;
                    Shells.LetGo();
                    return by;
                }
                var (outlast, modern) = (Read(AppTheme.Outlast), Read(AppTheme.Modern));
                if (modern > outlast + 0.5)
                    problems.Add(FormattableString.Invariant($"{language}{(bar ? " under a bar" : "")}: {modern:0.#} to scroll, Outlast {outlast:0.#}"));
            }
        Need(problems.Count == 0, string.Join("; ", problems.Take(6)));
    }

    // The page's own scroll viewer (a text field has one inside it).
    static ScrollViewer ScrollArea(FrameworkElement view) =>
        PageParts(view).OfType<ScrollViewer>().FirstOrDefault(s => s.TemplatedParent is not TextBoxBase) ?? throw new InvalidOperationException("no scroll viewer");

    // --- The keyboard focus ---

    static void FocusMarks(string page, string scene)
    {
        var shell = Build(scene, AppTheme.Modern, Locales.Turkish);
        // The gate's button takes the focus once the consent is ticked.
        if (page == "access") ((CheckBox)shell.Access.FindName("ConsentCheck")).IsChecked = true;
        LayOut(shell);
        var view = PageOf(shell, scene);
        var problems = new List<string>();
        var stops = PageParts(view).Where(e => e.Focusable && e.IsEnabled && KeyboardNavigation.GetIsTabStop(e)).ToList();
        // İstatistik only shows: it may have nothing to press.
        Need(stops.Count > 0 || page == "stats", "no part takes the keyboard focus");
        var device = InputManager.Current.MostRecentInputDevice;
        try
        {
            foreach (var stop in stops)
            {
                var name = stop.GetType().Name + " '" + stop.Name + "' " + Text(Bounds(stop, view));
                if (FocusMark(stop)) problems.Add(name + " draws the mark without the focus");
                GiveFocus(stop);
                LayOut(shell);
                if (!stop.IsKeyboardFocused) problems.Add(name + " did not take the focus");
                else if (!FocusMark(stop)) problems.Add(name + " draws no mark with the focus");
            }
        }
        finally
        {
            GiveFocus(null);
            FromDevice(device);
        }
        LayOut(shell);
        foreach (var stop in stops.Where(FocusMark)) problems.Add(stop.GetType().Name + " '" + stop.Name + "' keeps the mark");
        Need(problems.Count == 0, problems.Count + " of " + stops.Count + " parts: " + string.Join("; ", problems.Take(6)));
    }

    // The app's focus mark: a shown white line in the part (a frame round it, or its own outline), or the lit edge of the field it is in.
    static bool FocusMark(FrameworkElement part)
    {
        for (DependencyObject? at = part; at is not null; at = VisualTreeHelper.GetParent(at))
            if (at is Border field && ReferenceEquals(field.Style, Application.Current.FindResource("FieldBox")))
                return ColourOf(field.BorderBrush) == Hex(Over("#40000000", "#80FFFFFF"));
        return PageParts(part).Any(e => e switch
        {
            Border border => border.BorderThickness.Left > 0 && ColourOf(border.BorderBrush) == Colors.White,
            Rectangle frame => frame.StrokeThickness > 0 && ColourOf(frame.Stroke) == Colors.White,
            _ => false,
        });
    }

    // WPF's keyboard focus on <part> without a window: Keyboard.Focus asks for one, so the device's own step is called, as if a key had
    // moved the focus (the marks show for the keyboard only). A missing member throws, and the line is BAD.
    static void GiveFocus(FrameworkElement? part)
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var move = typeof(KeyboardDevice).GetMethod("ChangeFocus", Hidden, new[] { typeof(DependencyObject), typeof(int) })
            ?? throw new InvalidOperationException("KeyboardDevice has no ChangeFocus");
        FromDevice(Keyboard.PrimaryDevice);
        move.Invoke(Keyboard.PrimaryDevice, new object?[] { part, Environment.TickCount });
    }

    // The device WPF takes the last input to have come from.
    static void FromDevice(InputDevice? device) =>
        (typeof(InputManager).GetProperty(nameof(InputManager.MostRecentInputDevice))?.GetSetMethod(true)
            ?? throw new InvalidOperationException("InputManager's most recent device cannot be set")).Invoke(InputManager.Current, new object?[] { device });

    // --- After a switch ---

    static AppSettings Saved(AppTheme theme) => new(DesignId.Design5, Theme: theme);

    // An Outlast shell showing the scene, switched to Modern as a theme pick does it, and the scene shown again on the new shell.
    static ShellView Switched(string scene)
    {
        UiLanguage.Use(Locales.Turkish);
        var old = ShellSetup.Build(Saved(AppTheme.Outlast), Locales.Turkish, Shells.NullPicks);
        all[scene](old);
        LayOut(old);
        // What the old shell still has queued runs before the switch empties the image cache.
        Shells.LetGo();
        var next = ShellSetup.Rebuild(old, Saved(AppTheme.Modern), Locales.Turkish, Shells.NullPicks, _ => { });
        all[scene](next);
        LayOut(next);
        return next;
    }

    static ShellView Direct(string scene)
    {
        UiLanguage.Use(Locales.Turkish);
        var shell = ShellSetup.Build(Saved(AppTheme.Modern), Locales.Turkish, Shells.NullPicks);
        all[scene](shell);
        LayOut(shell);
        return shell;
    }

    static void TexturesAfterSwitch()
    {
        var problems = new List<string>();
        foreach (var (page, scene) in EveryPage)
        {
            var shell = Switched(scene);
            Asked(problems, page);
            Wide(problems, shell, page);
            Shells.LetGo();
        }
        Need(problems.Count == 0, string.Join("; ", problems.Take(6)));
    }

    // --- SWITCH-GATE ---

    // A gate that throws is one BAD line, as a check is.
    static void Gate(string outDir, string name, Func<ShellView> switched, Func<ShellView> direct)
    {
        string? problem = null;
        try
        {
            KeysChecks.Save(switched(), outDir, name);
            Shells.LetGo();
            KeysChecks.Save(direct(), outDir, name + "-ref");
            Shells.LetGo();
            GateDiffs.Report(File.ReadAllBytes(Path.Combine(outDir, name + ".png")).AsSpan()
                .SequenceEqual(File.ReadAllBytes(Path.Combine(outDir, name + "-ref.png"))), name);
        }
        catch (Exception e)
        {
            problem = e.GetType().Name + ": " + e.Message;
        }
        finally
        {
            UiLanguage.Use(Locales.Turkish);
        }
        if (problem is not null) Line("gate-" + name, () => throw new InvalidOperationException(problem));
    }

    // <last> runs on both shells just before they are drawn.
    static void LanguageGate(string outDir, string page, Action<ShellView> build, Action<ShellView> change, Action<ShellView>? last = null)
    {
        ShellView In(string language)
        {
            UiLanguage.Use(language);
            var shell = Shells.New(AppTheme.Modern);
            build(shell);
            LayOut(shell);
            return shell;
        }
        ShellView Ready(ShellView shell)
        {
            last?.Invoke(shell);
            LayOut(shell);
            return shell;
        }
        Gate(outDir, "switch-lang-modern-" + page + "-ar", () =>
        {
            var shell = In(Locales.Turkish);
            change(shell);
            LayOut(shell);
            Need(Strings.Current.Language == "ar-SA", "the switch left " + Strings.Current.Language);
            return Ready(shell);
        }, () => Ready(In("ar-SA")));
    }

    // The shown Ayarlar page scrolled to its end.
    static void ToEnd(ShellView shell)
    {
        ScrollArea(shell.Settings).ScrollToEnd();
        LayOut(shell);
    }

    static void InArabic(ShellView shell)
    {
        UiLanguage.Use("ar-SA");
        shell.ApplyLanguage();
    }

    // Genel with the account row and the save errors of the cursor, the island and the last two cards up; its language cards switch the
    // shell as the app's do.
    static void GeneralErrors(ShellView shell)
    {
        all["settings-general-account"](shell);
        var page = shell.Settings.General;
        shell.Settings.BindGeneral(Strings.Current.Language, CursorChoice.Game, false, id =>
        {
            UiLanguage.Use(id);
            shell.ApplyLanguage();
            return null;
        }, _ => Full, _ => Full);
        page.BindBackground(false, _ => Full);
        page.BindStartup(false, _ => Full);
        KeysChecks.Click(((Panel)page.FindName("CursorGrid")).Children.OfType<Button>().Last());
        foreach (var toggle in new ToggleButton[] { page.IslandSwitch, page.BackgroundSwitch, page.StartupSwitch }) toggle.IsChecked = toggle.IsChecked != true;
        foreach (var name in new[] { "CursorError", "IslandError", "BackgroundError", "StartupError" })
        {
            var line = (TextBlock)page.FindName(name);
            Need(line.Visibility == Visibility.Visible && line.Text == WindowText.SaveFailed(Full), name + " shows '" + line.Text + "'");
        }
    }

    // Genel's language cards are in Locales.All's order.
    static Button LanguageCard(ShellView shell, string language) =>
        ((Panel)shell.Settings.General.FindName("LanguageGrid")).Children.OfType<Button>().ElementAt(Locales.All.ToList().IndexOf(language));
}
