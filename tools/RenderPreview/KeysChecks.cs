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
using static PageScenes;

// KEYS-CHECK: Ayarlar > Kısayollar (KeysPage). Keys reach the capture through the page's own key path (TakeKey, HeldChanged) with the
// modifiers given, never the real keyboard; the probe and the island's keys are FakeHotkeys, so no real hotkey is ever registered.
//   fits-<lang>: the three rows on the rebound keys (Hızlı kod girişi's keycap draws the widest chord a user can bind) with the name and
//   the keycap inside the card, clear of each other, the name whole, their three error lines and Varsayılana dön inside the page in
//   order, the five tabs' labels whole inside their tabs (settings-keys-<lang>.png; Turkish also settings-keys-capture-tr.png, Gizle /
//   göster capturing with Ctrl and Shift held).
//   capture-keeps-the-row-<lang>: a capture never moves a row (every name and keycap keeps its box from the request to the widest chord).
//   capture-*, idle-*, leave-*, cancel-call, release-cancels, switch-row, keycap-click-captures: the capture's rules (what a key, a
//   modifier, a repeat, Esc, a page or tab change, a mouse press and the shell's release do; the probe; the pauses).
//   reset-*, save-error-on-row, preview-saves-nothing, bound-normalized, named, real-key, language-retexts: the rest of the page.
//   SWITCH-GATE switch-keys-ar: the page built in Turkish with rebound keys and an error, switched to Arabic as the language pick does,
//   equals the page built in Arabic with the same state.
//   BACKGROUND-CHECK and STARTUP-CHECK (GeneralSwitchChecks, run last): Genel's background card and the startup card under it, with their
//   twenty pictures; then ISLAND-SETTING toggle-clears-stale-errors (the Yüzen ada card's save errors).
// Writes only into the <outDir> it is given (the eleven pictures, the gate's two and GeneralSwitchChecks' twenty).

/// <summary>The Kısayollar tab's scene and its checks.</summary>
static class KeysChecks
{
    const string GateName = "switch-keys-ar";
    const uint F1 = 0x70, F2 = 0x71, F6 = 0x75, F7 = 0x76, F8 = 0x77, H = 0x48, K = 0x4B, PgDn = 0x22;

    static readonly KeyAction[] Actions = { KeyAction.Hide, KeyAction.Info, KeyAction.Quick };

    static KeyChord? longChord;
    static KeyBindings? rebound;

    // The widest chord a user can bind, as the keycap draws it at the default font (Inter 14 SemiBold): one chord in every face, so FONT-FIT
    // compares the same texts (the page itself holds the widest chord in whichever face is picked).
    static KeyChord LongChord => longChord ??= KeysPage.WidestChord(new TextBlock { FontFamily = Art.ChoiceFont(FontChoice.Inter), FontSize = 14, FontWeight = FontWeights.SemiBold });

    // The rebound keys: Ctrl+Alt+K, F7 and the widest chord.
    static KeyBindings Rebound => rebound ??= new(new KeyChord(K, KeyMods.Ctrl | KeyMods.Alt), new KeyChord(F7, KeyMods.None), LongChord);

    /// <summary>
    /// Ayarlar on Kısayollar at 1184 x 720 with <paramref name="current"/> bound: every pick is recorded in <paramref name="picks"/> and
    /// saved, every pause in <paramref name="pauses"/>, and the probe is <paramref name="probe"/>.
    /// </summary>
    public static void Scene(ShellView shell, KeyBindings current, FakeHotkeys probe, List<KeyBindings> picks, List<bool> pauses) =>
        Show(shell, current, k =>
        {
            picks.Add(k);
            return null;
        }, () => probe, pauses.Add);

    /// <summary>
    /// The scene with the three error lines up, each from a real capture on the rebound keys (Hızlı kod girişi's keycap draws the widest
    /// chord a user can bind): Gizle / göster asked for that chord (Hızlı kod girişi's: KeyInUse), Bilgi satırı for Shift+K (KeyNeedsTwo),
    /// Hızlı kod girişi for F6, which the probe says another app holds (KeyTaken).
    /// </summary>
    public static void ErrorsScene(ShellView shell)
    {
        var probe = new FakeHotkeys();
        probe.Taken.Add(F6);
        Scene(shell, Rebound, probe, new List<KeyBindings>(), new List<bool>());
        var page = shell.Settings.Keys;
        Capture(page, KeyAction.Hide, KeyOf(LongChord), HeldOf(LongChord));
        Capture(page, KeyAction.Info, Key.K, ModifierKeys.Shift);
        Capture(page, KeyAction.Quick, Key.F6);
    }

    // The page bound with the given picks, shown.
    static void Show(ShellView shell, KeyBindings current, Func<KeyBindings, string?> pick, Func<IHotkeys> probe, Action<bool> pause)
    {
        shell.Settings.BindKeys(current, pick, probe, pause);
        shell.Settings.ShowPage(SettingsPage.Keys);
        shell.ShowTab(ShellTab.Settings);
        LayOut(shell);
    }

    // The language gate's scene: the rebound keys and a KeyInUse error on Bilgi satırı (it asked for Gizle / göster's Ctrl+Alt+K).
    static void GateScene(ShellView shell)
    {
        Scene(shell, Rebound, new FakeHotkeys(), new List<KeyBindings>(), new List<bool>());
        Capture(shell.Settings.Keys, KeyAction.Info, Key.K, ModifierKeys.Control | ModifierKeys.Alt);
        LayOut(shell);
    }

    /// <summary>
    /// Runs every check (one KEYS-CHECK line each), the language gate, BACKGROUND-CHECK, STARTUP-CHECK and ISLAND-SETTING
    /// toggle-clears-stale-errors; returns the number of BAD lines.
    /// </summary>
    public static int Run(string outDir, string localesFolder)
    {
        var checks = new List<(string Name, string Language, Action<ShellView> Check)>();
        foreach (var language in Locales.All) checks.Add(("fits-" + language[..2], language, s => Fits(s, outDir)));
        foreach (var language in Locales.All) checks.Add(("fits-m-" + language[..2], language, _ => Fits(Shells.New(AppTheme.Modern), outDir, true)));
        foreach (var language in Locales.All) checks.Add(("capture-keeps-the-row-" + language[..2], language, CaptureKeepsTheRow));
        checks.Add(("capture-pick-saves-once", Locales.Turkish, CapturePickSavesOnce));
        checks.Add(("capture-releases-and-retakes", Locales.Turkish, CaptureReleasesAndRetakes));
        checks.Add(("capture-esc-cancels", Locales.Turkish, CaptureEscCancels));
        checks.Add(("capture-needs-two", Locales.Turkish, CaptureNeedsTwo));
        checks.Add(("capture-reserved", Locales.Turkish, CaptureReserved));
        checks.Add(("capture-in-use", Locales.Turkish, CaptureInUse));
        checks.Add(("capture-taken", Locales.Turkish, CaptureTaken));
        checks.Add(("capture-free-probe-released", Locales.Turkish, CaptureFreeProbeReleased));
        checks.Add(("capture-same-chord", Locales.Turkish, CaptureSameChord));
        checks.Add(("capture-repeat-ignored", Locales.Turkish, CaptureRepeatIgnored));
        checks.Add(("capture-modifier-only", Locales.Turkish, CaptureModifierOnly));
        checks.Add(("capture-keyup-follows", Locales.Turkish, CaptureKeyUpFollows));
        checks.Add(("idle-takes-nothing", Locales.Turkish, IdleTakesNothing));
        checks.Add(("keycap-click-captures", Locales.Turkish, KeycapClickCaptures));
        checks.Add(("leave-page-cancels", Locales.Turkish, s => CancelledBy(s, () => s.Settings.ShowPage(SettingsPage.General))));
        checks.Add(("leave-tab-cancels", Locales.Turkish, s => CancelledBy(s, () => s.ShowTab(ShellTab.Live))));
        checks.Add(("cancel-call", Locales.Turkish, s => CancelledBy(s, () => s.Settings.Keys.Cancel())));
        checks.Add(("release-cancels", Locales.Turkish, s => CancelledBy(s, () => s.Settings.Release())));
        checks.Add(("switch-row", Locales.Turkish, SwitchRow));
        checks.Add(("reset-puts-defaults", Locales.Turkish, ResetPutsDefaults));
        checks.Add(("reset-at-defaults-saves-nothing", Locales.Turkish, ResetAtDefaultsSavesNothing));
        checks.Add(("save-error-on-row", Locales.Turkish, SaveErrorOnRow));
        checks.Add(("preview-saves-nothing", Locales.Turkish, PreviewSavesNothing));
        checks.Add(("bound-normalized", Locales.Turkish, BoundNormalized));
        checks.Add(("named", Locales.Turkish, Named));
        checks.Add(("real-key", Locales.Turkish, RealKey));
        checks.Add(("language-retexts", Locales.Turkish, LanguageRetexts));

        var bad = 0;
        var previous = Art.LocalesFolder;
        try
        {
            foreach (var (name, language, check) in checks)
            {
                Art.LocalesFolder = localesFolder;
                UiLanguage.Use(language);
                var shell = Shells.New();
                try
                {
                    check(shell);
                    Console.WriteLine("KEYS-CHECK ok " + name);
                }
                catch (Exception e)
                {
                    bad++;
                    Console.WriteLine("KEYS-CHECK BAD " + name + " " + e.Message);
                }
            }
            Art.LocalesFolder = localesFolder;
            Gate(outDir);
            bad += GeneralSwitchChecks.Run(outDir, localesFolder);
        }
        finally
        {
            Art.LocalesFolder = previous;
            UiLanguage.Use(Locales.Turkish);
        }
        return bad;
    }

    // --- capture ---

    // Hızlı kod girişi: the capture pauses the keys and the keycap asks for a key; Ctrl, then Shift show as held; PgDn ends it with one
    // pick of the new bindings, then the keys come back (the pause ends after the pick).
    static void CapturePickSavesOnce(ShellView s)
    {
        var (page, picks, pauses, _) = Bound(s);
        page.StartCapture(KeyAction.Quick);
        Need(page.Capturing == KeyAction.Quick && pauses.SequenceEqual(new[] { true }), "the capture is " + page.Capturing + ", pauses " + Pauses(pauses));
        Need(Keycap(page, KeyAction.Quick) == WindowText.KeyPress, "the keycap reads '" + Keycap(page, KeyAction.Quick) + "'");
        Need(page.TakeKey(Key.LeftCtrl, ModifierKeys.Control, false) && Keycap(page, KeyAction.Quick) == "Ctrl+…", "Ctrl held: '" + Keycap(page, KeyAction.Quick) + "'");
        Need(page.TakeKey(Key.LeftShift, ModifierKeys.Control | ModifierKeys.Shift, false) && Keycap(page, KeyAction.Quick) == "Ctrl+Shift+…",
            "Ctrl and Shift held: '" + Keycap(page, KeyAction.Quick) + "'");
        Need(page.TakeKey(Key.PageDown, ModifierKeys.Control | ModifierKeys.Shift, false), "PgDn was not taken");
        var want = KeyBindings.Default with { Quick = new KeyChord(PgDn, KeyMods.Ctrl | KeyMods.Shift) };
        Need(picks.Count == 1 && picks[0] == want, "the picks are " + Picks(picks));
        Need(pauses.SequenceEqual(new[] { true, false }), "the pauses are " + Pauses(pauses));
        Need(Keycap(page, KeyAction.Quick) == "Ctrl+Shift+PgDn" && page.Current == want, "the keycap reads '" + Keycap(page, KeyAction.Quick) + "', current " + page.Current);
        NoError(page, KeyAction.Quick);
        Need(page.Capturing is null, "still capturing " + page.Capturing);
    }

    // A capture never moves a row: every name and keycap keeps its box from before the capture while the keycap asks for a key, while
    // Ctrl, Ctrl+Shift and Ctrl+Shift+Alt are held, after the capture ends on the widest chord a user can bind (in the page's font) and
    // after a second capture is cancelled with Esc.
    static void CaptureKeepsTheRow(ShellView s)
    {
        var (page, picks, _, _) = Bound(s);
        var widest = page.WidestChord();
        var before = RowBoxes(s, page);
        void Same(string when)
        {
            LayOut(s);
            var now = RowBoxes(s, page);
            for (var i = 0; i < before.Count; i++)
                Need(Near(now[i].Box.Left, before[i].Box.Left, 0.01) && Near(now[i].Box.Right, before[i].Box.Right, 0.01) && Near(now[i].Box.Top, before[i].Box.Top, 0.01),
                    when + " (the keycap reads '" + Keycap(page, KeyAction.Hide) + "'): " + before[i].What + " moved from " + before[i].Box + " to " + now[i].Box);
        }
        page.StartCapture(KeyAction.Hide);
        Same("asking for a key");
        page.TakeKey(Key.LeftCtrl, ModifierKeys.Control, false);
        Same("Ctrl held");
        page.TakeKey(Key.LeftShift, ModifierKeys.Control | ModifierKeys.Shift, false);
        Same("Ctrl and Shift held");
        page.TakeKey(Key.LeftAlt, ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt, false);
        Same("Ctrl, Shift and Alt held");
        Need(page.TakeKey(KeyOf(widest), HeldOf(widest), false) && picks.Count == 1 && Keycap(page, KeyAction.Hide) == widest.Text,
            "the widest chord " + widest.Text + " was not kept: picks " + Picks(picks) + ", the keycap reads '" + Keycap(page, KeyAction.Hide) + "'");
        Same("bound to " + widest.Text);
        page.StartCapture(KeyAction.Hide);
        page.TakeKey(Key.LeftCtrl, ModifierKeys.Control, false);
        page.TakeKey(Key.Escape, ModifierKeys.Control, false);
        Need(page.Capturing is null && Keycap(page, KeyAction.Hide) == widest.Text, "Esc left the capture " + page.Capturing + ", the keycap '" + Keycap(page, KeyAction.Hide) + "'");
        Same("after Esc");
    }

    // Every row's name and keycap, on the shell.
    static List<(string What, Rect Box)> RowBoxes(ShellView s, KeysPage page)
    {
        var boxes = new List<(string, Rect)>();
        foreach (var action in Actions)
        {
            boxes.Add((action + "'s name", Box((TextBlock)page.FindName(action + "Name"), s)));
            boxes.Add((action + "'s keycap", Box(page.KeyButton(action), s)));
        }
        return boxes;
    }

    // Wired as the app wires it, on one FakeHotkeys for the island (and the probe): the capture releases every island key; a pick of F6 for
    // Hızlı kod girişi is held at once with the other two chords when the pause ends, and the old F1 is never registered after the pause.
    static void CaptureReleasesAndRetakes(ShellView s)
    {
        var run = PreviewData.Cycle(Clock.Started)[10] with { Seed = null, RunStart = Clock.Started };
        ShowTrial(s, run, new AnswerStore(AnswerTable.Empty, _ => null));
        var island = new FakeHotkeys();
        var presence = new IslandPresence(island, new QuickEntry(island, s.Live), false);
        void Present() => presence.Update(OverlayVisibility.GameWindowClass, GameScene.Lobby, run, null, Clock.Now);
        Present();
        Need(island.Held.ContainsKey(IslandKeys.HideId) && island.Held.ContainsKey(IslandKeys.OpenId) && island.Held.ContainsKey(IslandKeys.InfoId),
            "before the capture held [" + Held(island) + "]");
        Show(s, KeyBindings.Default, k =>
        {
            presence.SetKeys(k);
            return null;
        }, () => island, p =>
        {
            presence.Paused = p;
            if (!p) Present();
        });
        var page = s.Settings.Keys;
        page.StartCapture(KeyAction.Quick);
        Need(!new[] { IslandKeys.HideId, IslandKeys.OpenId, IslandKeys.InfoId }.Any(island.Held.ContainsKey), "the capture left held [" + Held(island) + "]");
        var mark = island.Calls.Count;
        Need(page.TakeKey(Key.F6, ModifierKeys.None, false), "F6 was not taken");
        HeldAs(island, IslandKeys.HideId, KeyBindings.Default.Hide);
        HeldAs(island, IslandKeys.InfoId, KeyBindings.Default.Info);
        HeldAs(island, IslandKeys.OpenId, new KeyChord(F6, KeyMods.None));
        var after = island.Calls.Skip(mark).ToList();
        Need(!after.Any(c => c.Key == F1), "a call after the pause registered the old F1: " + string.Join("; ", after));
        presence.ReleaseAll();
    }

    // Esc (with Ctrl held) ends the capture: no pick, no error, the keycap shows its chord, the pause ends.
    static void CaptureEscCancels(ShellView s)
    {
        var (page, picks, pauses, _) = Bound(s);
        page.StartCapture(KeyAction.Hide);
        Need(page.TakeKey(Key.Escape, ModifierKeys.Control, false), "Esc was not taken");
        Need(picks.Count == 0, "Esc picked " + Picks(picks));
        NoError(page, KeyAction.Hide);
        Need(Keycap(page, KeyAction.Hide) == "Ctrl+Shift+H", "the keycap reads '" + Keycap(page, KeyAction.Hide) + "'");
        Need(pauses.SequenceEqual(new[] { true, false }) && page.Capturing is null, "the pauses are " + Pauses(pauses) + ", capturing " + page.Capturing);
    }

    // Shift+K on Bilgi satırı: a letter needs two modifiers; the row says so and keeps F2.
    static void CaptureNeedsTwo(ShellView s)
    {
        var (page, picks, pauses, _) = Bound(s);
        page.StartCapture(KeyAction.Info);
        Need(page.TakeKey(Key.K, ModifierKeys.Shift, false), "Shift+K was not taken");
        Refused(page, picks, KeyAction.Info, WindowText.KeyNeedsTwo, "F2");
        Need(pauses.SequenceEqual(new[] { true, false }), "the pauses are " + Pauses(pauses));
    }

    // One capture each: F12, Tab, Space, Enter, Delete, Left, the comma, Alt+F4 and Windows+F5 are refused as reserved.
    static void CaptureReserved(ShellView s)
    {
        var (page, picks, _, probe) = Bound(s);
        var cases = new (Key Key, ModifierKeys Held)[]
        {
            (Key.F12, ModifierKeys.None), (Key.Tab, ModifierKeys.None), (Key.Space, ModifierKeys.None), (Key.Enter, ModifierKeys.None),
            (Key.Delete, ModifierKeys.None), (Key.Left, ModifierKeys.None), (Key.OemComma, ModifierKeys.None), (Key.F4, ModifierKeys.Alt),
            (Key.F5, ModifierKeys.Windows),
        };
        foreach (var (key, held) in cases)
        {
            page.StartCapture(KeyAction.Info);
            Need(page.TakeKey(key, held, false), key + " with " + held + " was not taken");
            Refused(page, picks, KeyAction.Info, WindowText.KeyReserved, "F2", key + " with " + held);
        }
        Need(probe.Calls.Count == 0, "a reserved key was probed: " + string.Join("; ", probe.Calls));
    }

    // F1 for Gizle / göster: Hızlı kod girişi has it.
    static void CaptureInUse(ShellView s)
    {
        var (page, picks, _, probe) = Bound(s);
        page.StartCapture(KeyAction.Hide);
        Need(page.TakeKey(Key.F1, ModifierKeys.None, false), "F1 was not taken");
        Refused(page, picks, KeyAction.Hide, WindowText.KeyInUse(WindowText.KeyQuick), "Ctrl+Shift+H");
        Need(probe.Calls.Count == 0, "a chord in use was probed: " + string.Join("; ", probe.Calls));
    }

    // F6 for Bilgi satırı while another app holds it: the probe is asked once (and refuses), nothing stays held, the row says so.
    static void CaptureTaken(ShellView s)
    {
        var (page, picks, _, probe) = Bound(s);
        probe.Taken.Add(F6);
        page.StartCapture(KeyAction.Info);
        Need(page.TakeKey(Key.F6, ModifierKeys.None, false), "F6 was not taken");
        Refused(page, picks, KeyAction.Info, WindowText.KeyTaken, "F2");
        Need(probe.Calls.SequenceEqual(new[] { (IslandKeys.ProbeId, IslandKeys.ModNoRepeat, F6, false) }), "the probe saw " + string.Join("; ", probe.Calls));
        Need(probe.Held.Count == 0, "the probe holds [" + Held(probe) + "]");
    }

    // A free F6 for Bilgi satırı: the probe registers it once and lets it go before the pick.
    static void CaptureFreeProbeReleased(ShellView s)
    {
        var probe = new FakeHotkeys();
        var picks = new List<KeyBindings>();
        var heldAtPick = -1;
        Show(s, KeyBindings.Default, k =>
        {
            heldAtPick = probe.Held.Count;
            picks.Add(k);
            return null;
        }, () => probe, _ => { });
        var page = s.Settings.Keys;
        page.StartCapture(KeyAction.Info);
        Need(page.TakeKey(Key.F6, ModifierKeys.None, false), "F6 was not taken");
        Need(probe.Calls.SequenceEqual(new[] { (IslandKeys.ProbeId, IslandKeys.ModNoRepeat, F6, true) }), "the probe saw " + string.Join("; ", probe.Calls));
        Need(probe.Held.Count == 0 && heldAtPick == 0, "the probe holds [" + Held(probe) + "], " + heldAtPick + " at the pick");
        Need(picks.Count == 1 && picks[0] == KeyBindings.Default with { Info = new KeyChord(F6, KeyMods.None) }, "the picks are " + Picks(picks));
    }

    // F1 for Hızlı kod girişi, its own chord: nothing to save, no error, the capture is over.
    static void CaptureSameChord(ShellView s)
    {
        var (page, picks, pauses, probe) = Bound(s);
        page.StartCapture(KeyAction.Quick);
        Need(page.TakeKey(Key.F1, ModifierKeys.None, false), "F1 was not taken");
        Need(picks.Count == 0 && probe.Calls.Count == 0, "the same chord picked " + Picks(picks) + ", probed " + probe.Calls.Count);
        NoError(page, KeyAction.Quick);
        Need(page.Capturing is null && Keycap(page, KeyAction.Quick) == "F1", "capturing " + page.Capturing + ", keycap '" + Keycap(page, KeyAction.Quick) + "'");
        Need(pauses.SequenceEqual(new[] { true, false }), "the pauses are " + Pauses(pauses));
    }

    // A held key's repeat is taken and does nothing: the capture goes on.
    static void CaptureRepeatIgnored(ShellView s)
    {
        var (page, picks, pauses, _) = Bound(s);
        page.StartCapture(KeyAction.Info);
        Need(page.TakeKey(Key.F5, ModifierKeys.None, true), "the repeat was not taken");
        Need(page.Capturing == KeyAction.Info && picks.Count == 0 && pauses.SequenceEqual(new[] { true }),
            "after the repeat: capturing " + page.Capturing + ", picks " + Picks(picks) + ", pauses " + Pauses(pauses));
        Need(Keycap(page, KeyAction.Info) == WindowText.KeyPress, "the keycap reads '" + Keycap(page, KeyAction.Info) + "'");
    }

    // Alt alone: the capture goes on and the keycap shows it held.
    static void CaptureModifierOnly(ShellView s)
    {
        var (page, picks, _, _) = Bound(s);
        page.StartCapture(KeyAction.Hide);
        Need(page.TakeKey(Key.LeftAlt, ModifierKeys.Alt, false), "Alt was not taken");
        Need(page.Capturing == KeyAction.Hide && picks.Count == 0, "capturing " + page.Capturing + ", picks " + Picks(picks));
        Need(Keycap(page, KeyAction.Hide) == "Alt+…", "the keycap reads '" + Keycap(page, KeyAction.Hide) + "'");
    }

    // A key going up while capturing: the keycap follows what is still held.
    static void CaptureKeyUpFollows(ShellView s)
    {
        var (page, _, _, _) = Bound(s);
        page.StartCapture(KeyAction.Hide);
        page.TakeKey(Key.LeftCtrl, ModifierKeys.Control, false);
        page.TakeKey(Key.LeftShift, ModifierKeys.Control | ModifierKeys.Shift, false);
        page.HeldChanged(ModifierKeys.Control);
        Need(Keycap(page, KeyAction.Hide) == "Ctrl+…", "Shift up: '" + Keycap(page, KeyAction.Hide) + "'");
        page.HeldChanged(ModifierKeys.None);
        Need(Keycap(page, KeyAction.Hide) == WindowText.KeyPress && page.Capturing == KeyAction.Hide, "all up: '" + Keycap(page, KeyAction.Hide) + "', capturing " + page.Capturing);
    }

    // No capture: a key is not the page's, a key up changes nothing, and before Bind no capture starts.
    static void IdleTakesNothing(ShellView s)
    {
        var unbound = s.Settings.Keys;
        unbound.StartCapture(KeyAction.Hide);
        Need(unbound.Capturing is null && unbound.Current == KeyBindings.Default, "an unbound page captures " + unbound.Capturing + ", current " + unbound.Current);
        var (page, picks, pauses, _) = Bound(s);
        Need(!page.TakeKey(Key.F5, ModifierKeys.None, false), "an idle page took F5");
        page.HeldChanged(ModifierKeys.Control);
        page.Cancel();
        Need(picks.Count == 0 && pauses.Count == 0, "idle: picks " + Picks(picks) + ", pauses " + Pauses(pauses));
        foreach (var action in Actions) Need(Keycap(page, action) == KeyBindings.Default[action].Text, action + "'s keycap reads '" + Keycap(page, action) + "'");
    }

    // A click on a keycap starts its capture (Enter and Space click a focused button the same way).
    static void KeycapClickCaptures(ShellView s)
    {
        var (page, _, pauses, _) = Bound(s);
        Click(page.KeyButton(KeyAction.Info));
        Need(page.Capturing == KeyAction.Info && pauses.SequenceEqual(new[] { true }), "the click captures " + page.Capturing + ", pauses " + Pauses(pauses));
        Need(Keycap(page, KeyAction.Info) == WindowText.KeyPress, "the keycap reads '" + Keycap(page, KeyAction.Info) + "'");
    }

    // <leave> while Gizle / göster captures ends the capture: the keycap shows its chord, no pick, the pauses end with false.
    static void CancelledBy(ShellView s, Action leave)
    {
        var (page, picks, pauses, _) = Bound(s);
        page.StartCapture(KeyAction.Hide);
        leave();
        Need(page.Capturing is null, "still capturing " + page.Capturing);
        Need(pauses.SequenceEqual(new[] { true, false }), "the pauses are " + Pauses(pauses));
        Need(picks.Count == 0 && Keycap(page, KeyAction.Hide) == "Ctrl+Shift+H", "picks " + Picks(picks) + ", keycap '" + Keycap(page, KeyAction.Hide) + "'");
        NoError(page, KeyAction.Hide);
    }

    // Capturing Gizle / göster, a click on Bilgi satırı moves the capture there: Gizle / göster shows its chord again and the keys stay
    // paused (no second pause, no resume).
    static void SwitchRow(ShellView s)
    {
        var (page, _, pauses, _) = Bound(s);
        page.StartCapture(KeyAction.Hide);
        page.TakeKey(Key.LeftCtrl, ModifierKeys.Control, false);
        page.StartCapture(KeyAction.Info);
        Need(page.Capturing == KeyAction.Info, "capturing " + page.Capturing);
        Need(Keycap(page, KeyAction.Hide) == "Ctrl+Shift+H", "Gizle / göster reads '" + Keycap(page, KeyAction.Hide) + "'");
        Need(Keycap(page, KeyAction.Info) == WindowText.KeyPress, "Bilgi satırı reads '" + Keycap(page, KeyAction.Info) + "'");
        Need(pauses.SequenceEqual(new[] { true }), "the pauses are " + Pauses(pauses));
    }

    // --- the rest of the page ---

    // Bound to (Ctrl+Alt+K, F7, F8) with an error showing: Varsayılana dön hands the defaults over once, shows them and clears the error.
    static void ResetPutsDefaults(ShellView s)
    {
        var bound = new KeyBindings(new KeyChord(K, KeyMods.Ctrl | KeyMods.Alt), new KeyChord(F7, KeyMods.None), new KeyChord(F8, KeyMods.None));
        var (page, picks, _, _) = Bound(s, bound);
        Capture(page, KeyAction.Info, Key.K, ModifierKeys.Shift);
        Need(page.ErrorLine(KeyAction.Info).Visibility == Visibility.Visible, "no error before the reset");
        Click(page.ResetButton);
        Need(picks.Count == 1 && picks[0] == KeyBindings.Default, "the reset picked " + Picks(picks));
        Need(page.Current == KeyBindings.Default, "current " + page.Current);
        foreach (var action in Actions)
        {
            Need(Keycap(page, action) == KeyBindings.Default[action].Text, action + "'s keycap reads '" + Keycap(page, action) + "'");
            NoError(page, action);
        }
    }

    // At the defaults Varsayılana dön saves nothing.
    static void ResetAtDefaultsSavesNothing(ShellView s)
    {
        var (page, picks, pauses, _) = Bound(s);
        Click(page.ResetButton);
        Need(picks.Count == 0 && pauses.Count == 0, "the reset picked " + Picks(picks) + ", paused " + Pauses(pauses));
    }

    // Built as the app builds it (ShellSetup.Build), the pick answering "disk dolu": the row shows the save error and the new chord. A
    // pick that works on another row hides it (the app's null clears every save-error line), so does ClearSaveErrors; a KeyNeedsTwo line
    // on a third row stays through both.
    static void SaveErrorOnRow(ShellView unused)
    {
        const string Full = "disk dolu";
        string? answer = Full;
        var picks = new List<KeyBindings>();
        var shell = ShellSetup.Build(new AppSettings(DesignId.Design5, Theme: AppTheme.Outlast), Locales.Turkish, Shells.NullPicks with
        {
            Keys = k =>
            {
                picks.Add(k);
                return answer;
            },
        });
        shell.Settings.ShowPage(SettingsPage.Keys);
        shell.ShowTab(ShellTab.Settings);
        LayOut(shell);
        var page = shell.Settings.Keys;
        Capture(page, KeyAction.Hide, Key.K, ModifierKeys.Control | ModifierKeys.Alt);
        Error(page, KeyAction.Hide, WindowText.SaveFailed(Full));
        Need(Keycap(page, KeyAction.Hide) == "Ctrl+Alt+K", "the keycap reads '" + Keycap(page, KeyAction.Hide) + "'");
        Capture(page, KeyAction.Info, Key.K, ModifierKeys.Shift);
        Error(page, KeyAction.Info, WindowText.KeyNeedsTwo);
        answer = null;
        Capture(page, KeyAction.Quick, Key.F6);
        NoError(page, KeyAction.Hide, "after a working pick on another row");
        NoError(page, KeyAction.Quick);
        Error(page, KeyAction.Info, WindowText.KeyNeedsTwo);
        answer = Full;
        Capture(page, KeyAction.Hide, Key.J, ModifierKeys.Control | ModifierKeys.Alt);
        Error(page, KeyAction.Hide, WindowText.SaveFailed(Full));
        shell.Settings.ClearSaveErrors();
        NoError(page, KeyAction.Hide, "after ClearSaveErrors");
        Error(page, KeyAction.Info, WindowText.KeyNeedsTwo);
        Need(picks.Count == 3, picks.Count + " picks");
    }

    // KeysPick: --preview never saves and keeps the bindings in the settings; otherwise one save of exactly those settings.
    static void PreviewSavesNothing(ShellView unused)
    {
        var settings = new AppSettings(DesignId.Design6, Island: true);
        var saved = new List<AppSettings>();
        string? Save(AppSettings x)
        {
            saved.Add(x);
            return null;
        }
        var (preview, previewError) = KeysPick.Apply(settings, Rebound, true, Save);
        Need(saved.Count == 0 && previewError is null && preview == settings with { Keys = Rebound }, "--preview: " + saved.Count + " saves, " + preview);
        var (real, realError) = KeysPick.Apply(settings, Rebound, false, x =>
        {
            Save(x);
            return "disk dolu";
        });
        Need(saved.Count == 1 && saved[0] == real && real == settings with { Keys = Rebound } && realError == "disk dolu",
            "a save: " + saved.Count + " saves, error " + realError);
    }

    // Bound with a bare A and F7 twice: the page normalizes them to the three defaults, with no pick.
    static void BoundNormalized(ShellView s)
    {
        var broken = new KeyBindings(new KeyChord(0x41, KeyMods.None), new KeyChord(F7, KeyMods.None), new KeyChord(F7, KeyMods.None));
        var (page, picks, pauses, _) = Bound(s, broken);
        Need(page.Current == KeyBindings.Default, "current " + page.Current);
        foreach (var action in Actions) Need(Keycap(page, action) == KeyBindings.Default[action].Text, action + "'s keycap reads '" + Keycap(page, action) + "'");
        Need(picks.Count == 0 && pauses.Count == 0, "the bind picked " + Picks(picks) + ", paused " + Pauses(pauses));
    }

    // Each keycap is named by its action and helps with its chord's text (also after a pick); the tab says Kısayollar.
    static void Named(ShellView s)
    {
        var (page, _, _, _) = Bound(s, Rebound);
        var names = new[] { WindowText.KeyHide, WindowText.KeyInfo, WindowText.KeyQuick };
        for (var i = 0; i < Actions.Length; i++)
        {
            var button = page.KeyButton(Actions[i]);
            Need(AutomationProperties.GetName(button) == names[i], Actions[i] + " is named '" + AutomationProperties.GetName(button) + "'");
            Need(AutomationProperties.GetHelpText(button) == Rebound[Actions[i]].Text, Actions[i] + " helps with '" + AutomationProperties.GetHelpText(button) + "'");
        }
        Capture(page, KeyAction.Info, Key.F6);
        Need(AutomationProperties.GetHelpText(page.KeyButton(KeyAction.Info)) == "F6", "after the pick Bilgi satırı helps with '"
            + AutomationProperties.GetHelpText(page.KeyButton(KeyAction.Info)) + "'");
        var tab = (RadioButton)s.Settings.FindName("SegKeys");
        Need(Equals(tab.Content, WindowText.SettingsKeys), "the tab says '" + tab.Content + "'");
        Need(tab.Tag is DrawingImage { IsFrozen: true }, "the tab's icon is " + tab.Tag?.GetType().Name);
    }

    // The key a key event stands for: Alt's system key, the IME's and a dead key's processed key, else the key itself.
    static void RealKey(ShellView unused)
    {
        Need(KeysPage.RealKey(Key.System, Key.F4, Key.None, Key.None) == Key.F4, "System");
        Need(KeysPage.RealKey(Key.ImeProcessed, Key.None, Key.A, Key.None) == Key.A, "ImeProcessed");
        Need(KeysPage.RealKey(Key.DeadCharProcessed, Key.None, Key.None, Key.Oem3) == Key.Oem3, "DeadCharProcessed");
        Need(KeysPage.RealKey(Key.F5, Key.None, Key.None, Key.None) == Key.F5, "a plain key");
    }

    // A KeyInUse error re-texts with the shell: in English it names the English action.
    static void LanguageRetexts(ShellView s)
    {
        var (page, _, _, _) = Bound(s);
        Capture(page, KeyAction.Hide, Key.F1);
        Error(page, KeyAction.Hide, WindowText.KeyInUse(WindowText.KeyQuick));
        UiLanguage.Use(Locales.English);
        s.ApplyLanguage();
        Error(page, KeyAction.Hide, "This key is already set for Quick code entry");
        Need(page.ErrorLine(KeyAction.Hide).Text == WindowText.KeyInUse(WindowText.KeyQuick), "the line is not the active language's");
    }

    // --- fits ---

    // In one language, the three error lines up: each row's name whole inside its card, its keycap's text whole inside the keycap, the
    // keycap inside the card and clear of the name, the cards, the error lines and Varsayılana dön in that order down the page and inside
    // it, Varsayılana dön at the trailing edge; the five tabs' labels whole inside their tabs and the fill under Kısayollar. fits-m-<lang>
    // reads the same on a Modern shell, where the page is not mirrored in Arabic (only its text flows right to left); no picture there.
    static void Fits(ShellView s, string outDir, bool modern = false)
    {
        var mirrored = Strings.Current.RightToLeft && !modern;
        ErrorsScene(s);
        LayOut(s);
        var settings = s.Settings;
        var page = settings.Keys;
        var host = (FrameworkElement)settings.FindName("SegHost");
        foreach (var name in new[] { "SegDesign", "SegLayout", "SegGeneral", "SegKeys", "SegData" })
        {
            var tab = (RadioButton)settings.FindName(name);
            var text = Descendants(tab).OfType<TextBlock>().SingleOrDefault() ?? throw new InvalidOperationException(name + " has no label");
            Need(text.Text.Length > 0 && !VisualReading.Trimmed(text), name + "'s label '" + text.Text + "' is empty or trimmed");
            Inside(text, tab, name + " label '" + text.Text + "'");
        }
        var keysTab = (RadioButton)settings.FindName("SegKeys");
        var fill = Box((FrameworkElement)settings.FindName("SegIndicator"), host);
        var tabBox = Box(keysTab, host);
        Need(keysTab.IsChecked == true && Near(fill.Left, tabBox.Left, 0.5) && Near(fill.Width, tabBox.Width, 0.5), "the fill is at " + fill + ", the Kısayollar tab at " + tabBox);

        var expected = new[] { WindowText.KeyInUse(WindowText.KeyQuick), WindowText.KeyNeedsTwo, WindowText.KeyTaken };
        var order = new List<(string What, Rect Box)>();
        for (var i = 0; i < Actions.Length; i++)
        {
            var action = Actions[i];
            var card = page.RowCard(action);
            var name = (TextBlock)page.FindName(action + "Name");
            var button = page.KeyButton(action);
            var keycap = (TextBlock)button.Content;
            Need(name.Text.Length > 0 && !VisualReading.Trimmed(name), action + "'s name '" + name.Text + "' is empty or trimmed");
            Inside(name, card, action + "'s name '" + name.Text + "'");
            Need(!VisualReading.Trimmed(keycap), action + "'s keycap '" + keycap.Text + "' is trimmed");
            Inside(keycap, button, action + "'s keycap '" + keycap.Text + "'");
            Inside(button, card, action + "'s keycap");
            var nameBox = Box(name, card);
            var buttonBox = Box(button, card);
            Need(nameBox.Right <= buttonBox.Left + 0.5 || buttonBox.Right <= nameBox.Left + 0.5, action + "'s keycap " + buttonBox + " covers its name " + nameBox);
            // Mirrored on screen (the shell's coordinates: inside the page's flow the card's own are not mirrored).
            var nameOnScreen = Box(name, s);
            var buttonOnScreen = Box(button, s);
            Need(mirrored == buttonOnScreen.Right <= nameOnScreen.Left + 0.5,
                action + "'s row is " + (mirrored ? "not " : "") + "mirrored: keycap " + buttonOnScreen + ", name " + nameOnScreen);
            Error(page, action, expected[i]);
            order.Add((action + "'s card", Box(card, s)));
            order.Add((action + "'s error", Box(page.ErrorLine(action), s)));
        }
        var resetBox = Box(page.ResetButton, s);
        order.Add(("Varsayılana dön", resetBox));
        for (var i = 1; i < order.Count; i++)
            Need(order[i - 1].Box.Bottom <= order[i].Box.Top + 0.5, order[i - 1].What + " " + order[i - 1].Box + " overlaps " + order[i].What + " " + order[i].Box);
        foreach (var text in Descendants(page.ResetButton).OfType<TextBlock>()) Inside(text, page.ResetButton, "Varsayılana dön '" + text.Text + "'");
        var column = Box(page.RowCard(KeyAction.Hide), s);
        Need(mirrored ? Near(resetBox.Left, column.Left, 0.5) : Near(resetBox.Right, column.Right, 0.5),
            "Varsayılana dön " + resetBox + " is not at the trailing edge of the rows " + column);
        // The room the pages have: the page area right of the rail, the shell's height less the Ayarlar frame's own bottom margin.
        var frameBottom = ((FrameworkElement)settings.Content).Margin.Bottom;
        var visible = new Rect(ShellFrame.RailWidth, 0, ShellFrame.PageWidth, ShellFrame.DesignHeight - frameBottom);
        foreach (var (what, box) in order)
            Need(box.Left >= visible.Left - 0.5 && box.Top >= visible.Top - 0.5 && box.Right <= visible.Right + 0.5 && box.Bottom <= visible.Bottom + 0.5,
                what + " at " + box + " leaves the page (" + visible + ")");
        if (modern) return;
        Save(s, outDir, "settings-keys-" + Strings.Current.Language[..2]);

        if (Strings.Current.Language != Locales.Turkish) return;
        var capturing = Shells.New();
        var (capture, _, _, _) = Bound(capturing);
        capture.StartCapture(KeyAction.Hide);
        capture.TakeKey(Key.LeftCtrl, ModifierKeys.Control, false);
        capture.TakeKey(Key.LeftShift, ModifierKeys.Control | ModifierKeys.Shift, false);
        Need(Keycap(capture, KeyAction.Hide) == "Ctrl+Shift+…", "the capture picture's keycap reads '" + Keycap(capture, KeyAction.Hide) + "'");
        Save(capturing, outDir, "settings-keys-capture-tr");
    }

    // --- the language gate ---

    static void Gate(string outDir)
    {
        bool same;
        try
        {
            UiLanguage.Use(Locales.Turkish);
            var switched = Shells.New();
            GateScene(switched);
            UiLanguage.Use("ar-SA");
            switched.ApplyLanguage();
            var bytesA = Png(switched);
            File.WriteAllBytes(Path.Combine(outDir, GateName + ".png"), bytesA);
            var direct = Shells.New();
            GateScene(direct);
            var bytesB = Png(direct);
            File.WriteAllBytes(Path.Combine(outDir, GateName + "-ref.png"), bytesB);
            same = bytesA.AsSpan().SequenceEqual(bytesB);
        }
        catch (Exception e)
        {
            Console.WriteLine(GateName + ": " + e.GetType().Name + ": " + e.Message);
            same = false;
        }
        GateDiffs.Report(same, GateName);
    }

    // --- helpers ---

    // A recording scene on <current> (default: the defaults) with a fresh probe.
    static (KeysPage Page, List<KeyBindings> Picks, List<bool> Pauses, FakeHotkeys Probe) Bound(ShellView s, KeyBindings? current = null)
    {
        var picks = new List<KeyBindings>();
        var pauses = new List<bool>();
        var probe = new FakeHotkeys();
        Scene(s, current ?? KeyBindings.Default, probe, picks, pauses);
        return (s.Settings.Keys, picks, pauses, probe);
    }

    // One capture of <action> ended by <key> with <held>.
    static void Capture(KeysPage page, KeyAction action, Key key, ModifierKeys held = ModifierKeys.None)
    {
        page.StartCapture(action);
        if (!page.TakeKey(key, held, false)) throw new InvalidOperationException("the capture of " + action + " did not take " + key);
    }

    static string Keycap(KeysPage page, KeyAction action) => ((TextBlock)page.KeyButton(action).Content).Text;

    // The key and the held modifiers that end a capture on <chord>.
    static Key KeyOf(KeyChord chord) => KeyInterop.KeyFromVirtualKey((int)chord.Key);

    static ModifierKeys HeldOf(KeyChord chord) =>
        (chord.Mods.HasFlag(KeyMods.Ctrl) ? ModifierKeys.Control : 0) | (chord.Mods.HasFlag(KeyMods.Shift) ? ModifierKeys.Shift : 0)
        | (chord.Mods.HasFlag(KeyMods.Alt) ? ModifierKeys.Alt : 0);

    static void Error(KeysPage page, KeyAction action, string text)
    {
        var line = page.ErrorLine(action);
        Need(line.Visibility == Visibility.Visible && line.Text == text, action + "'s error line is " + line.Visibility + " '" + line.Text + "', not '" + text + "'");
    }

    static void NoError(KeysPage page, KeyAction action, string when = "")
    {
        var line = page.ErrorLine(action);
        Need(line.Visibility == Visibility.Collapsed, action + "'s error line shows '" + line.Text + "'" + (when.Length > 0 ? " " + when : ""));
    }

    // A refused chord: no pick, the row's error line says why, the keycap keeps <chord>, the capture is over.
    static void Refused(KeysPage page, List<KeyBindings> picks, KeyAction action, string error, string chord, string what = "")
    {
        var at = what.Length > 0 ? what + ": " : "";
        Need(picks.Count == 0, at + "a refused chord picked " + Picks(picks));
        Need(page.ErrorLine(action).Visibility == Visibility.Visible && page.ErrorLine(action).Text == error, at + "the error line says '" + page.ErrorLine(action).Text + "'");
        Need(Keycap(page, action) == chord && page.Capturing is null, at + "the keycap reads '" + Keycap(page, action) + "', capturing " + page.Capturing);
    }

    // <id> is held with <chord>: its key, and the modifiers of its last registration.
    static void HeldAs(FakeHotkeys fake, int id, KeyChord chord)
    {
        Need(fake.Held.TryGetValue(id, out var key) && key == chord.Key, id + " is not held as " + chord.Text + ": held [" + Held(fake) + "]");
        var last = fake.Calls.Last(c => c.Id == id && c.Ok);
        Need(last.Modifiers == chord.Modifiers, id + " was registered with 0x" + last.Modifiers.ToString("X") + ", not 0x" + chord.Modifiers.ToString("X"));
    }

    static string Held(FakeHotkeys fake) => string.Join(", ", fake.Held.OrderBy(p => p.Key).Select(p => p.Key + "=0x" + p.Value.ToString("X")));

    static string Picks(List<KeyBindings> picks) => "[" + string.Join("; ", picks.Select(k => k.Hide.Text + ", " + k.Info.Text + ", " + k.Quick.Text)) + "]";

    static string Pauses(List<bool> pauses) => "[" + string.Join(", ", pauses) + "]";

    internal static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    internal static void Inside(FrameworkElement part, FrameworkElement container, string what)
    {
        var box = Box(part, container);
        Need(box.Left >= -0.5 && box.Top >= -0.5 && box.Right <= container.ActualWidth + 0.5 && box.Bottom <= container.ActualHeight + 0.5,
            what + " at " + box + " is cut off in " + container.ActualWidth + " x " + container.ActualHeight);
    }

    static Rect Box(FrameworkElement part, Visual ancestor) =>
        part.TransformToAncestor(ancestor).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));

    static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }

    internal static void LayOut(ShellView shell)
    {
        var size = new Size(ShellFrame.DesignWidth, ShellFrame.DesignHeight);
        shell.Measure(size);
        shell.Arrange(new Rect(size));
        shell.UpdateLayout();
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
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

    internal static void Save(ShellView shell, string outDir, string name)
    {
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), Png(shell));
        Console.WriteLine(name + ".png");
    }

    static bool Near(double a, double b, double tolerance) => Math.Abs(a - b) <= tolerance;

    internal static void Need(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
