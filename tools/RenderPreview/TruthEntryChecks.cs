using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// The owner's live test, 2026-12-24 (Win the Truth): "1. turun cihazları orada ve ilk tur orada başlıyor ben 1. tur girmiştim ama sen
// alan kısmına hourglass yazmamışsın sonra kaydet diyince 1. tur verisi silindi". On the real TruthInput in the real code section:
// TRUTH-ENTRY ok|BAD <name>: a new entry shows the Hourglass on every round-1 device (four and two devices) and nowhere else, it is blank
// (no draft stored, no Kaydet), and Temizle brings the Hourglass back; round 1 typed on the pre-filled devices is saved with round 1; a
// partly filled round-2 device holds Kaydet back; it is not marked while it is the device being typed (ruling L29), and once left (another
// device, another round) its missing room and its round's count are red until it is complete; an Enter refused for it marks it while it is
// being edited too, until its next edit; then Kaydet saves everything; a seedless notepad offers Kaydet only while nothing is partly
// filled; a seeded code with round 1 empty and rounds 2 and 3 complete (seeded-empty-round1-edit) opened with Düzelt shows the Hourglass
// on round 1, and a sign and a digit there save round 1 with rounds 2 and 3 byte-identical; the owner's real record, seedless with round 1
// empty (seedless-empty-round1-edit, ruling L27), saved in a seedless run shows with Düzelt in that session, and round 1 filled there
// replaces it (one own entry of the trial, İstatistik counts 1); after a restart (seedless-record-after-restart) the same run shows the
// notepad, no Düzelt: a seedless entry is tied to its run in memory only (SeedlessRuns).
// TRUTH-FIT ok|BAD <design>-<language>: the entry (Zemin kat has nine rooms with the Hourglass) and a saved code naming the Hourglass lie
// inside the live page in designs 5, 6 and 7 and on a Modern shell (m), in every language; design 5's and the Modern entry are drawn at their
// own size (no scale).
// With an <outDir>: the owner's pictures truth-new-hourglass and truth-partial-mark (design 5), and truth-partial-mark-d6 / -d7.

/// <summary>The Win the Truth entry's checks (live feedback 2026-12-24).</summary>
static class TruthEntryChecks
{
    const string Trial = "FPI_MT02";
    const string Round2 = "Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1";
    const string Round3 = "WallOfEyes.dumbbells.8 CarrotStorage.sleep.2 SpaceStation.washhands.7 Storm.cleaning.4";
    static readonly DateTimeOffset At = new(2026, 12, 24, 4, 0, 0, TimeSpan.Zero);
    static readonly Color Red = Color.FromRgb(0xEF, 0x44, 0x44);
    static readonly string[] Signs = { "sleep", "apple", "book", "cleaning" };

    /// <summary>Runs every TRUTH-ENTRY and TRUTH-FIT check (and the pictures when <paramref name="outDir"/> is given); returns the BAD lines.</summary>
    public static int Run(string? outDir, string localesFolder)
    {
        var previousLocales = Art.LocalesFolder;
        var bad = 0;
        try
        {
            Art.LocalesFolder = localesFolder;
            var checks = new List<(string Name, Action Check)>
            {
                ("new-entry-hourglass-4", () => NewEntry(4)),
                ("new-entry-hourglass-2", () => NewEntry(2)),
                ("clear-brings-hourglass-back", ClearBringsHourglassBack),
                ("round-one-saved", RoundOneSaved),
                ("partial-blocks-save", PartialBlocksSave),
                ("seedless-notepad", SeedlessNotepad),
                ("seeded-empty-round1-edit", SeededEmptyRoundOneEdit),
                ("seedless-empty-round1-edit", SeedlessEmptyRoundOneEdit),
                ("seedless-record-after-restart", SeedlessRecordAfterRestart),
            };
            foreach (var (name, check) in checks) bad += Report("TRUTH-ENTRY", name, check);
            foreach (var (name, design, theme) in new[]
            {
                ("d5", DesignId.Design5, AppTheme.Outlast), ("d6", DesignId.Design6, AppTheme.Outlast), ("d7", DesignId.Design7, AppTheme.Outlast),
                ("m", DesignId.Design5, AppTheme.Modern),
            })
                foreach (var language in Locales.All)
                    bad += Report("TRUTH-FIT", name + "-" + language, () => Fits(design, theme, language));
            if (outDir is { } pictures) bad += Report("TRUTH-ENTRY", "owner-pictures", () => Pictures(pictures));
        }
        finally
        {
            Art.LocalesFolder = previousLocales;
            UiLanguage.Use(Locales.Turkish);
            Shells.Start();
        }
        return bad;
    }

    static int Report(string tag, string name, Action check)
    {
        string? problem = null;
        UiLanguage.Use(Locales.Turkish);
        try { check(); }
        catch (Exception e) { problem = e is InvalidOperationException ? e.Message : e.GetType().Name + ": " + e.Message; }
        Console.WriteLine(tag + " " + (problem is null ? "ok " : "BAD ") + name + (problem is null ? "" : " " + problem));
        Shells.LetGo();
        return problem is null ? 0 : 1;
    }

    static string Short(DesignId design) => design switch { DesignId.Design6 => "d6", DesignId.Design7 => "d7", _ => "d5" };

    static TrialState TruthRun(string? seed, int players) => PreviewData.Trial(Trial, "Easy", seed, Clock.Started) with { Players = players };

    // Canlı durum showing <run> over <store> with <drafts> (the code section's own entry: the real TruthInput).
    static TruthInput Open(ShellView shell, TrialState run, AnswerStore store, DraftStore drafts, string name)
    {
        shell.Live.Bind(store, drafts);
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
        return Entry(shell, name);
    }

    static TruthInput Entry(ShellView shell, string name) =>
        shell.Live.Code.Input as TruthInput ?? throw new InvalidOperationException(name + ": the entry is not the Win the Truth input.");

    static AnswerStore Store(AnswerTable? own = null) => new(own ?? AnswerTable.Empty, _ => null);

    static void Need(bool ok, string message) => KeysChecks.Need(ok, message);

    static string Show(string? text) => text is null ? "null" : "\"" + text + "\"";

    static bool IsRed(Brush brush) => brush is SolidColorBrush { Color: var color } && color == Red;

    // Every device of the shown round 1 shows the Hourglass (the card's room text and the entry's state), and the editor marks it for
    // the active device; with <laterRoundsEmpty>, no device of rounds 2 and 3 shows anything (a new entry: the pre-fill is round 1's only).
    static void ExpectHourglassOnRoundOne(TruthInput input, string name, bool laterRoundsEmpty = true)
    {
        input.SelectRound(0);
        for (var i = 0; i < input.Devices; i++)
        {
            Need(input.Shown(0, i)?.Room == TruthCode.Hourglass, name + ": round 1 device " + (i + 1) + " shows " + Show(input.Shown(0, i)?.Room));
            Need(input.CardMark(i).Room == "Hourglass", name + ": round 1 card " + (i + 1) + " draws " + Show(input.CardMark(i).Room) + " where the room goes");
        }
        Need(input.MarkedRoom == TruthCode.Hourglass, name + ": the editor marks " + Show(input.MarkedRoom) + ", not the Hourglass");
        if (!laterRoundsEmpty) return;
        for (var r = 1; r < TruthCode.RoundCount; r++)
            for (var i = 0; i < input.Devices; i++)
                Need(input.Shown(r, i) is null, name + ": round " + (r + 1) + " device " + (i + 1) + " shows " + input.Shown(r, i));
    }

    // Blank: nothing to draft and nothing to save, Kaydet disabled (a seeded run) and the run's draft not stored.
    static void ExpectBlank(ShellView shell, TruthInput input, DraftStore drafts, TrialState run, string name)
    {
        Need(input.Draft is null && input.Code is null, name + ": the untouched entry holds the draft " + Show(input.Draft) + " and the code " + Show(input.Code));
        Need(!shell.Live.Code.Parts.SaveButton.IsEnabled, name + ": Kaydet is enabled for the pre-filled rooms alone");
        Need(drafts.Find(run.RunKey) is null, name + ": a draft is stored: " + Show(drafts.Find(run.RunKey)));
    }

    static void NewEntry(int players)
    {
        var name = "new-entry-hourglass-" + players;
        var shell = Shells.New();
        var drafts = PreviewData.CreateDrafts();
        var run = TruthRun("810810", players);
        var input = Open(shell, run, Store(), drafts, name);
        Need(input.Devices == players, name + ": the entry has " + input.Devices + " devices");
        ExpectHourglassOnRoundOne(input, name);
        ExpectBlank(shell, input, drafts, run, name);
        // Picking the Hourglass again on a blank device enters nothing either.
        input.PickRoom(TruthCode.Hourglass);
        ExpectBlank(shell, input, drafts, run, name + " (Hourglass picked)");
        // It stays changeable like any room: another room on device 1 is entered (a draft), and the other devices keep the Hourglass.
        input.SelectSlot(0);
        input.PickRoom("Library");
        Need(input.Shown(0, 0)?.Room == "Library" && input.Shown(0, 1)?.Room == TruthCode.Hourglass,
            name + ": after another room the devices show " + input.Shown(0, 0)?.Room + " and " + input.Shown(0, 1)?.Room);
        Need(drafts.Find(run.RunKey) == players + "|Library._._||", name + ": the draft is " + Show(drafts.Find(run.RunKey)));
    }

    static void ClearBringsHourglassBack()
    {
        const string name = "clear-brings-hourglass-back";
        var shell = Shells.New();
        var drafts = PreviewData.CreateDrafts();
        var run = TruthRun("810810", 4);
        var input = Open(shell, run, Store(), drafts, name);
        input.PickSign("sleep");
        input.SelectSlot(1);
        input.PickRoom("Church");
        Need(input.Draft is not null, name + ": the typed parts made no draft");
        shell.Live.Code.Parts.ClearButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        ExpectHourglassOnRoundOne(input, name);
        ExpectBlank(shell, input, drafts, run, name);
    }

    // Round 1 typed on the pre-filled devices (signs and digits, no room picked) and saved: the saved code has round 1.
    static void RoundOneSaved()
    {
        const string name = "round-one-saved";
        var shell = Shells.New();
        var store = Store();
        var input = Open(shell, TruthRun("810810", 4), store, PreviewData.CreateDrafts(), name);
        for (var i = 0; i < 4; i++)
        {
            input.PickSign(Signs[i]);
            input.PickDigit(i + 1);
        }
        const string expected = "4|Hourglass.sleep.1 Hourglass.apple.2 Hourglass.book.3 Hourglass.cleaning.4||";
        Need(input.Code == expected, name + ": the entry's code is " + Show(input.Code) + ", not " + expected);
        Need(shell.Live.Code.Parts.SaveButton.IsEnabled, name + ": Kaydet is not enabled");
        shell.Live.Code.TrySave();
        var saved = store.Table.Find(Trial, "810810")?.Code;
        Need(saved == expected, name + ": Kaydet saved " + Show(saved) + ", not " + expected);
    }

    // Whether card <slot> of the shown round is drawn unmarked: no red part and the room's place not a red ?.
    static bool Unmarked(TruthInput input, int slot) => !input.CardMark(slot).MarksMissing && input.CardMark(slot).Room != WindowText.MurderUnknown;

    // A round-2 device with a sign and no room: Kaydet is not available. While it is the device being typed nothing is red (ruling L29:
    // round 1's sign alone is not marked either); left for another device or another round, the card shows the room as a red ? and the
    // round's count is red. Back under the cursor it is unmarked again; an Enter refused for it marks it until its next edit and saves
    // nothing. With the room and the digit, Kaydet saves everything (round 1 too).
    static void PartialBlocksSave()
    {
        const string name = "partial-blocks-save";
        var shell = Shells.New();
        var store = Store();
        var input = Open(shell, TruthRun("810810", 4), store, PreviewData.CreateDrafts(), name);
        input.PickSign("sleep");
        Need(input.IsPartial(0, 0) && Unmarked(input, 0) && !IsRed(input.RoundCountInk(0)),
            name + ": round 1's device being typed is marked (" + Show(input.CardMark(0).Room) + ", count " + input.RoundCountInk(0) + ")");
        input.PickDigit(3);
        input.SelectRound(1);
        input.PickSign("water");
        var code = shell.Live.Code;
        Need(input.Code is null && !code.Parts.SaveButton.IsEnabled, name + ": Kaydet is available with a partly filled device (code " + Show(input.Code) + ")");
        Need(input.IsPartial(1, 0), name + ": round 2 device 1 is not partly filled");
        Need(Unmarked(input, 0) && !IsRed(input.RoundCountInk(1)),
            name + ": the device being typed is marked (" + Show(input.CardMark(0).Room) + ", count " + input.RoundCountInk(1) + ")");
        input.SelectRound(0);
        Need(IsRed(input.RoundCountInk(1)) && !IsRed(input.RoundCountInk(0)), name + ": with round 1 shown, round 2's count is " + input.RoundCountInk(1));
        input.SelectRound(1);
        Need(input.Slot == 0 && Unmarked(input, 0) && !IsRed(input.RoundCountInk(1)), name + ": back on round 2 its device 1 (active " + (input.Slot + 1) + ") is marked");
        input.SelectSlot(1);
        var mark = input.CardMark(0);
        Need(mark.Room == WindowText.MurderUnknown && mark.MarksMissing && !mark.SignMissing,
            name + ": the partly filled card draws " + Show(mark.Room) + " where the room goes (marked " + mark.MarksMissing + ", sign marked " + mark.SignMissing + ")");
        Need(!input.CardMark(1).MarksMissing, name + ": the blank card 2 is marked");
        Need(IsRed(input.RoundCountInk(1)) && !IsRed(input.RoundCountInk(0)) && !IsRed(input.RoundCountInk(2)),
            name + ": the round counts' inks are " + input.RoundCountInk(0) + ", " + input.RoundCountInk(1) + ", " + input.RoundCountInk(2));
        input.SelectSlot(0);
        Need(Unmarked(input, 0) && !IsRed(input.RoundCountInk(1)), name + ": the device back under the cursor is marked");
        var table = store.Table;
        Need(code.HandleKey(Key.Enter, ModifierKeys.None), name + ": Enter was not taken");
        Need(ReferenceEquals(table, store.Table) && code.Input is TruthInput, name + ": Enter saved with a partly filled device");
        Need(input.CardMark(0).MarksMissing && input.CardMark(0).Room == WindowText.MurderUnknown && IsRed(input.RoundCountInk(1)),
            name + ": the refused Enter left the device being edited unmarked (" + Show(input.CardMark(0).Room) + ", count " + input.RoundCountInk(1) + ")");
        input.SelectSlot(1);
        input.SelectSlot(0);
        Need(input.CardMark(0).MarksMissing, name + ": the refused Enter's mark went with a click, before the device's next edit");
        input.PickRoom("Library");
        Need(input.IsPartial(1, 0) && Unmarked(input, 0) && !IsRed(input.RoundCountInk(1)), name + ": the refused Enter's mark outlived the device's next edit");
        input.PickDigit(7);
        Need(!input.IsPartial(1, 0) && !input.CardMark(0).MarksMissing && !IsRed(input.RoundCountInk(1)), name + ": the completed device is still marked");
        const string expected = "4|Hourglass.sleep.3|Library.water.7|";
        Need(input.Code == expected && code.Parts.SaveButton.IsEnabled, name + ": after completing the code is " + Show(input.Code) + " (Kaydet " + code.Parts.SaveButton.IsEnabled + ")");
        code.TrySave();
        var saved = store.Table.Find(Trial, "810810")?.Code;
        Need(saved == expected, name + ": Kaydet saved " + Show(saved) + ", not " + expected);
    }

    // No seed in the log: the notepad shows Kaydet only while its code is complete and nothing is partly filled.
    static void SeedlessNotepad()
    {
        const string name = "seedless-notepad";
        var shell = Shells.New();
        var store = Store();
        var input = Open(shell, TruthRun(null, 2), store, PreviewData.CreateDrafts(), name);
        var save = shell.Live.Code.Parts.SaveButton;
        ExpectHourglassOnRoundOne(input, name);
        Need(save.Visibility != Visibility.Visible, name + ": Kaydet shows for the pre-filled rooms alone");
        input.PickSign("book");
        input.PickDigit(6);
        Need(save.Visibility == Visibility.Visible, name + ": Kaydet does not show for a complete round-1 device");
        input.PickSign("water");
        Need(save.Visibility != Visibility.Visible, name + ": Kaydet shows with a partly filled device");
        input.PickDigit(2);
        shell.Live.Code.TrySave();
        var saved = store.Own.Entries.SingleOrDefault(e => e.Trial == Trial && e.IsSeedless)?.Code;
        Need(saved == "2|Hourglass.book.6 Hourglass.water.2||", name + ": the seedless save is " + Show(saved));
    }

    // A seeded code saved with round 1 empty (the owner's record has no seed: seedless-empty-round1-edit). Düzelt shows the Hourglass on
    // round 1; a sign and a digit there are saved as round 1, rounds 2 and 3 stay byte-identical.
    static void SeededEmptyRoundOneEdit()
    {
        const string name = "seeded-empty-round1-edit";
        var record = "4||" + Round2 + "|" + Round3;
        var store = Store(AnswerTable.Empty.Put(new AnswerEntry(Trial, "812812", record, "Easy", At)));
        var shell = Shells.New();
        shell.Live.Bind(store, PreviewData.CreateDrafts());
        var run = TruthRun("812812", 4);
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
        Need(shell.Live.Code.Input is null, name + ": the saved record does not show as saved");
        shell.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var input = Entry(shell, name);
        Need(input.Code == record && input.Round == 0, name + ": Düzelt opened " + Show(input.Code) + " on round " + (input.Round + 1));
        ExpectHourglassOnRoundOne(input, name, laterRoundsEmpty: false);
        input.PickSign("book");
        input.PickDigit(6);
        var expected = "4|Hourglass.book.6|" + Round2 + "|" + Round3;
        Need(input.Code == expected, name + ": the code is " + Show(input.Code) + ", not " + expected);
        shell.Live.Code.TrySave();
        var saved = store.Table.Find(Trial, "812812")?.Code;
        Need(saved == expected, name + ": Kaydet saved " + Show(saved) + ", not " + expected);
        Need(saved!.Split('|')[2] == Round2 && saved.Split('|')[3] == Round3, name + ": rounds 2 and 3 changed");
    }

    // The owner's record as it was made: a seedless run (no seed in the log), rounds 2 and 3 typed in the notepad, round 1 left at its start,
    // Kaydet. Returns the shell (the run's code section showing what it saved), the store and the saved own entry.
    static (ShellView Shell, AnswerStore Store, AnswerEntry Saved) SavedSeedlessRecord(string name)
    {
        var shell = Shells.New();
        var store = Store();
        var input = Open(shell, TruthRun(null, 4), store, PreviewData.CreateDrafts(), name);
        foreach (var (round, text) in new[] { (1, Round2), (2, Round3) })
        {
            input.SelectRound(round);
            var devices = text.Split(' ');
            for (var i = 0; i < devices.Length; i++)
            {
                var parts = devices[i].Split('.');
                input.SelectSlot(i);
                input.PickRoom(parts[0]);
                input.PickSign(parts[1]);
                input.PickDigit(int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        var record = "4||" + Round2 + "|" + Round3;
        Need(input.Code == record, name + ": the notepad's code is " + Show(input.Code) + ", not " + record);
        shell.Live.Code.TrySave();
        var own = store.Own.Entries.Where(e => e.Trial == Trial).ToList();
        Need(own.Count == 1 && own[0].IsSeedless && own[0].Code == record,
            name + ": the seedless save left " + own.Count + " own entries of the trial (" + string.Join(", ", own.Select(e => Show(e.Seed) + " " + Show(e.Code))) + ")");
        return (shell, store, own[0]);
    }

    // Whether the run's section shows a saved code with Düzelt (Known), not an entry.
    static bool ShowsKnownWithEdit(ShellView shell) =>
        shell.Live.Code.Input is null && shell.Live.Code.Parts.Display is TruthDisplay && shell.Live.Code.Parts.EditButton.Visibility == Visibility.Visible;

    // Ruling L27: the owner's real record is seedless (4||<round 2>|<round 3>). Saved in a seedless run, the run shows it with Düzelt in the
    // same session (SeedlessRuns remembers it); Düzelt shows the Hourglass on round 1, round 1 filled there and saved replaces the entry: the
    // store's own entries of the trial are exactly the new code, and İstatistik counts one code for the trial.
    static void SeedlessEmptyRoundOneEdit()
    {
        const string name = "seedless-empty-round1-edit";
        var (shell, store, _) = SavedSeedlessRecord(name);
        Need(ShowsKnownWithEdit(shell), name + ": after the save the run does not show the saved code with Düzelt");
        shell.Live.Code.Parts.EditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var input = Entry(shell, name);
        var record = "4||" + Round2 + "|" + Round3;
        Need(input.Code == record && input.Round == 0, name + ": Düzelt opened " + Show(input.Code) + " on round " + (input.Round + 1));
        ExpectHourglassOnRoundOne(input, name, laterRoundsEmpty: false);
        for (var i = 0; i < input.Devices; i++)
        {
            input.SelectSlot(i);
            input.PickSign(Signs[i]);
            input.PickDigit(i + 1);
        }
        var expected = "4|Hourglass.sleep.1 Hourglass.apple.2 Hourglass.book.3 Hourglass.cleaning.4|" + Round2 + "|" + Round3;
        Need(input.Code == expected, name + ": the code is " + Show(input.Code) + ", not " + expected);
        shell.Live.Code.TrySave();
        var own = store.Own.Entries.Where(e => e.Trial == Trial).ToList();
        Need(own.Count == 1 && own[0].IsSeedless && own[0].Code == expected,
            name + ": the store's own entries of the trial are " + string.Join(", ", own.Select(e => Show(e.Seed) + " " + Show(e.Code))) + ", not the one new code");
        Need(ShowsKnownWithEdit(shell), name + ": after the edit's save the run does not show the saved code with Düzelt");
        // İstatistik as the page shows it, over the same store.
        shell.Stats.Bind(store);
        var count = StatsFollowChecks.Shown(shell.Stats).Rows.TryGetValue(TrialCatalog.TrialName(Trial), out var text) ? text : null;
        Need(count == CodeStats.CountText(1), name + ": İstatistik shows " + Show(count) + " for the trial, not " + CodeStats.CountText(1));
    }

    // Ruling L27, today's behaviour pinned on purpose: a seedless entry is tied to its run in memory only (SeedlessRuns, never written), so
    // after a restart (the same answers in a new store, a fresh shell and code section with a new SeedlessRuns) the same run shows the
    // notepad and no Düzelt; the record stays in Veriler. Not a defect to fix here: change it only with a ruling on seedless Düzelt.
    static void SeedlessRecordAfterRestart()
    {
        const string name = "seedless-record-after-restart";
        var (_, saved, entry) = SavedSeedlessRecord(name);
        var store = Store(saved.Own);
        var shell = Shells.New();
        var input = Open(shell, TruthRun(null, 4), store, PreviewData.CreateDrafts(), name);
        Need(shell.Live.Code.Parts.EditButton.Visibility != Visibility.Visible, name + ": the restarted run offers Düzelt");
        Need(input.Code is null && input.Draft is null, name + ": the restarted run's notepad holds " + Show(input.Draft));
        Need(store.Own.Entries.Single(e => e.Trial == Trial) == entry, name + ": the saved record is not in the restarted store");
    }

    // The entry (round 1 on the Hourglass, a partly filled device) and a saved code naming the Hourglass lie inside the live page.
    static void Fits(DesignId design, AppTheme theme, string language)
    {
        UiLanguage.Use(language);
        var shell = Shells.New(theme);
        shell.Live.SetDesign(design);
        var input = Open(shell, TruthRun("810810", 4), Store(), PreviewData.CreateDrafts(), "fit");
        input.SelectSlot(1);
        input.PickSign("water");
        KeysChecks.LayOut(shell);
        var page = Box(shell.Live, shell);
        Inside(Box(input, shell), page, "the entry");
        if (design == DesignId.Design5)
        {
            var scale = input.TransformToAncestor(shell.Live).TransformBounds(new Rect(0, 0, 100, 100)).Width / 100;
            Need(Math.Abs(scale - 1) < 0.001, "the design 5 entry is drawn at " + scale.ToString("0.###") + " of its size");
        }

        var saved = "4|Hourglass.sleep.3 Hourglass.apple.5 Hourglass.book.1 Hourglass.water.2|" + Round2 + "|" + Round3;
        var known = Shells.New(theme);
        known.Live.SetDesign(design);
        known.Live.Bind(Store(AnswerTable.Empty.Put(new AnswerEntry(Trial, "812812", saved, "Easy", At))), PreviewData.CreateDrafts());
        var run = TruthRun("812812", 4);
        known.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, run), run, PreviewData.Network, Clock.Now);
        var display = known.Live.Code.Parts.Display as TruthDisplay ?? throw new InvalidOperationException("the saved code naming the Hourglass is not drawn as rounds");
        KeysChecks.LayOut(known);
        Inside(Box(display, known), Box(known.Live, known), "the saved code");
    }

    static Rect Box(FrameworkElement element, Visual root) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));

    static void Inside(Rect box, Rect page, string what) =>
        Need(box.Width > 0 && box.Left >= page.Left - 0.5 && box.Top >= page.Top - 0.5 && box.Right <= page.Right + 0.5 && box.Bottom <= page.Bottom + 0.5,
            what + " at " + box + " leaves the live page " + page);

    // The owner's pictures: a new entry (the Hourglass on round 1) and round 2 with a partly filled device (the red marks, Kaydet off).
    static void Pictures(string outDir)
    {
        var fresh = Shells.New();
        Open(fresh, TruthRun("810810", 4), Store(), PreviewData.CreateDrafts(), "truth-new-hourglass");
        KeysChecks.Save(fresh, outDir, "truth-new-hourglass");
        foreach (var design in new[] { DesignId.Design5, DesignId.Design6, DesignId.Design7 })
        {
            var shell = Shells.New();
            shell.Live.SetDesign(design);
            var input = Open(shell, TruthRun("810810", 4), Store(), PreviewData.CreateDrafts(), "truth-partial-mark");
            for (var i = 0; i < 4; i++)
            {
                input.PickSign(Signs[i]);
                input.PickDigit(i + 1);
            }
            input.SelectRound(1);
            input.PickSign("water");
            input.SelectSlot(1);
            input.PickRoom("Library");
            Need(!shell.Live.Code.Parts.SaveButton.IsEnabled, "truth-partial-mark: Kaydet is enabled");
            KeysChecks.Save(shell, outDir, "truth-partial-mark" + (design == DesignId.Design5 ? "" : "-" + Short(design)));
        }
    }
}
