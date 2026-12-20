using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The code part of the trial view: the saved code for one (trial, seed) with a stamp, or the input to enter it.
/// Without a seed in the log it is a notepad for the run: the input and Temizle, and Kaydet once the code is complete: a
/// seedless code is saved as an entry with no seed (<see cref="AnswerEntry.IsSeedless"/>) and the run then shows it as its
/// Known view (stamp and Düzelt; no source line, no vote row), remembered per run by <see cref="Runs"/>. It owns the state machine and the visual parts (<see cref="CodeParts"/>); the active
/// design's <see cref="ICodeLayout"/> only places the parts. <see cref="Show"/> always starts afresh from the store and the
/// run's draft (<see cref="Drafts"/>); the host calls it only when the code key changes. A design switch
/// (<see cref="UseLayout"/>) only moves the parts, and a language switch (<see cref="ApplyLanguage"/>) only re-texts them,
/// so a half-typed code, an open Düzelt and the error line survive both.
/// <para>
/// Drafts (spec "Drafts"): an entry opened empty, and always a notepad, keeps what it holds as the run key's draft on
/// every change and opens from it; Known (a saved code) removes the key's draft; a Düzelt edit never reads or writes one.
/// </para>
/// </summary>
public sealed class CodeSection
{
    /// <summary>The adding player's avatar on the source line (the chip hangs half below it).</summary>
    public const double BadgeSize = 32;
    const double BadgeGap = 10;
    // The small chip (PlayerBadge below BigSize) hangs half its 20 px tag below the avatar: the badge keeps that room inside
    // the line, so the chip never reaches into the row under it. Its few px past the avatar's sides fall in the padding
    // every placement has left of the line.
    const double ChipHang = 10;

    readonly FrameworkElement resources;
    readonly PartLook[] stage1; // every Arrange puts back these stage 1 values first (the lists: PartLook)
    readonly StackPanel headerLetters = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock stampText = new() { FontSize = 13.5, Foreground = SpacedText.Hex("#0D0E12") };
    ICodeLayout? layout;
    AnswerStore? store;
    // The vote row's ends (spec B): whether the online gate is open now, and where a press goes. Until UseVotes the gate
    // reads as closed, so the row never shows.
    Func<bool> gateOpen = () => false;
    Action<string, string, string, CodeVote>? vote;
    CodeSource? source;   // what the source line and the vote row show for `known` (null: not drawn yet)
    string trialId = "";
    string? seed;     // null: no seed in the log and no REF, the section is a notepad for the run; else the log's seed or the REF's
    bool logSeedless; // the log gave no seed (the seed above is then the run's REF seed, if it has one)
    string? logDifficulty;
    AnswerTable? seenTable;
    ICodeInput? input;
    bool entryMode;
    bool editing;     // the entry was opened with Duzelt (it never reads or writes a draft)
    bool userChanged; // the user changed the input since it was opened or cleared
    AnswerEntry? known;   // the saved code the Known view (and its own-entry line) shows
    string? errorReason;  // the reason of the last failed save, re-texted on a language switch
    readonly SeedlessRuns runs = new();
    CandidateSet? candidates; // the archive codes that fit the notepad's pieces (null: no card)
    string? candidatesRun;    // the RunKey the candidates were last worked out for

    /// <param name="resources">Where the parts' styles come from (Theme and ArtButton): the live view.</param>
    public CodeSection(FrameworkElement resources)
    {
        this.resources = resources;
        var ownLine = new TextBlock();
        var badge = new PlayerBadge { VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        var votes = new VoteRow(resources);
        Parts = new CodeParts(BuildHeader(headerLetters), new TextBlock(), BuildStamp(stampText), BuildSource(badge, ownLine), ownLine,
            badge, votes, new Button(), new Button(), new Button(), new TextBlock(), new NoCodePanel(), new CandidateCard());
        votes.Pressed += OnVote;

        // The stage 1 (design 5) look of every part. It is captured below and put back before every Arrange.
        var subtitle = Parts.Subtitle;
        subtitle.Style = (Style)resources.FindResource("MutedText");
        subtitle.FontSize = 14;
        subtitle.TextAlignment = TextAlignment.Center;
        subtitle.TextWrapping = TextWrapping.Wrap;
        subtitle.HorizontalAlignment = HorizontalAlignment.Center;

        var own = Parts.OwnLine;
        own.Style = (Style)resources.FindResource("DimText");
        own.FontSize = 14;
        own.VerticalAlignment = VerticalAlignment.Center;
        // A text cut by its width or line cap ends in an ellipsis; an adder's name is whole in the tooltip (review R4).
        own.TextTrimming = TextTrimming.CharacterEllipsis;
        Parts.Source.VerticalAlignment = VerticalAlignment.Center;
        Parts.Votes.Margin = new Thickness(16, 0, 0, 0);
        Parts.Votes.VerticalAlignment = VerticalAlignment.Center;

        StyleButton(Parts.EditButton, "#D9FFFFFF", ArtNames.BlackveilMedium);
        Parts.EditButton.Height = 34;
        Parts.EditButton.Padding = new Thickness(18, 0, 18, 0);
        Parts.EditButton.Margin = new Thickness(16, 0, 0, 0);
        StyleButton(Parts.SaveButton, "#16171B", ArtNames.BaseButton);
        StyleButton(Parts.ClearButton, "#D9FFFFFF", ArtNames.BlackveilMedium);
        Parts.ClearButton.Margin = new Thickness(0, 8, 0, 0);

        var error = Parts.ErrorLine;
        error.Style = (Style)resources.FindResource("BodyText");
        error.Foreground = (Brush)resources.FindResource("Red");
        error.FontSize = 13;
        error.TextWrapping = TextWrapping.Wrap;
        error.Margin = new Thickness(0, 10, 0, 0);

        stage1 = new[]
        {
            new PartLook(Parts.Header, PartLook.Placement, PartLook.Limits),
            new PartLook(Parts.Stamp, PartLook.Placement, PartLook.Limits),
            new PartLook(Parts.Subtitle, PartLook.Placement, PartLook.Limits, PartLook.TextLook),
            new PartLook(Parts.Source, PartLook.Placement, PartLook.Limits),
            new PartLook(Parts.OwnLine, PartLook.Placement, PartLook.Limits, PartLook.TextLook),
            new PartLook(Parts.Votes, PartLook.Placement, PartLook.Limits),
            new PartLook(Parts.ErrorLine, PartLook.Placement, PartLook.Limits, PartLook.TextLook),
            new PartLook(Parts.EditButton, PartLook.Placement, PartLook.Limits, PartLook.ButtonLook),
            new PartLook(Parts.SaveButton, PartLook.Placement, PartLook.Limits, PartLook.ButtonLook),
            new PartLook(Parts.ClearButton, PartLook.Placement, PartLook.Limits, PartLook.ButtonLook),
            new PartLook(Parts.Candidates, PartLook.Placement, PartLook.Limits),
        };

        ApplyLanguage();

        Parts.EditButton.Click += OnEdit;
        Parts.SaveButton.Click += OnSave;
        Parts.ClearButton.Click += OnClear;
        foreach (var part in new UIElement[] { Parts.Stamp, Parts.Source, Parts.Votes, Parts.EditButton, Parts.SaveButton, Parts.ClearButton, Parts.ErrorLine, Parts.Candidates })
            part.Visibility = Visibility.Collapsed;
        Parts.NoCode.Visibility = Visibility.Collapsed;
    }

    /// <summary>The parts the active code layout arranges.</summary>
    public CodeParts Parts { get; }

    /// <summary>The look of the active code layout (dark until a layout is set).</summary>
    public CodeLook Look => layout?.Look ?? CodeLook.Dark;

    /// <summary>The arrangement of the active code layout (wide until a layout is set).</summary>
    public CodeShape Shape => layout?.Shape ?? CodeShape.Wide;

    /// <summary>The entry input while the section is in entry mode, else null.</summary>
    public ICodeInput? Input => entryMode ? input : null;

    /// <summary>The own code each seedless run saved: how a run finds its Known view again (see <see cref="Show"/>).</summary>
    public SeedlessRuns Runs => runs;

    /// <summary>The shown run's key (<see cref="TrialState.RunKey"/>), as last given to <see cref="Show"/>.</summary>
    public string? RunKey { get; private set; }

    /// <summary>
    /// The archive codes that fit the pieces in the notepad (no seed in the log) of a trial the archive narrows
    /// (<see cref="CodeCandidates.ForNotepad"/> over the store's table, spec 2026-12-18-piece-candidates); null outside such a
    /// notepad (a seed, Known, the no-code panel, Win the Truth, free text) and for a trial the archive holds no code for
    /// (no card, the notepad as without this feature). Follows every input change and every store change.
    /// </summary>
    public CandidateSet? Candidates => candidates;

    /// <summary>Raised when <see cref="Candidates"/> changes what the trial card's seed row shows: the run they belong to
    /// (<see cref="RunKey"/>), null or not, the count, the one code's seed.</summary>
    public event Action? CandidatesChanged;

    /// <summary>
    /// What the section shows for the island, read-only: the run, its seed (a REF seed included), whether it is in entry mode,
    /// the input's draft, the code shown as known and the candidates. Null without a code trial (nothing shown yet, or the
    /// no-code panel).
    /// </summary>
    public CodeSnapshot? Snapshot =>
        store is null || trialId.Length == 0 || IsNone
            ? null
            : new CodeSnapshot(RunKey, trialId, seed, entryMode, entryMode ? input?.Draft : null, entryMode ? null : known?.Code, candidates)
            {
                ActiveBox = entryMode && input is DecoderInput decoder ? decoder.ActiveBox : null,
            };

    /// <summary>Raised after every successful own save (seeded, seedless or Düzelt) with the entry saved.</summary>
    public event Action<AnswerEntry>? Saved;

    /// <summary>Raised when the input changed or an edit opened: by a key, a click on the input or a button. The island reads <see cref="Snapshot"/> again.</summary>
    public event Action? InputChanged;

    /// <summary>
    /// Where the drafts live, keyed by <see cref="RunKey"/>. In memory (never written) until the host hands it the
    /// window's store; set before the first <see cref="Show"/>.
    /// </summary>
    public DraftStore Drafts { get; set; } = new(DraftTable.Empty, _ => null);

    /// <summary>The shown run is mirrored (the <c>MirrorWorld</c> variator), as last told by <see cref="SetRun"/>.</summary>
    public bool Mirrored { get; private set; }

    /// <summary>The shown run's player count (null: not logged yet), as last told by <see cref="SetRun"/>.</summary>
    public int? Players { get; private set; }

    /// <summary>
    /// Tells the section the facts of the shown run, on every tick: the stage ready and the CHAIN variators arrive after
    /// the code key, so they can change under an open view. Never resets anything: an open Win the Truth entry only
    /// grows to the devices the player count asks for (it never drops what is typed).
    /// </summary>
    public void SetRun(bool mirrored, int? players)
    {
        Mirrored = mirrored;
        Players = players;
        if (entryMode && input is TruthInput truth) truth.EnsureDevices(TruthCode.DevicesFor(players));
        if (entryMode && input is DecoderInput decoder) decoder.EnsureBoxes(DecoderCode.BoxesFor(players));
    }

    /// <summary>
    /// Moves the parts into <paramref name="codeLayout"/> and gives the input or display its look and shape. Changes no state:
    /// the typed code, Düzelt and the error line stay as they are.
    /// </summary>
    public void UseLayout(ICodeLayout codeLayout)
    {
        layout = codeLayout;
        Parts.NoCode.SetLook(Look);
        Parts.Votes.SetLook(Look);
        Parts.Candidates.SetLook(Look);
        (Parts.Display as ILookable)?.SetLook(Look);
        (Parts.Display as IShapeable)?.SetShape(Shape);
        (Parts.Input as ILookable)?.SetLook(Look);
        (Parts.Input as IShapeable)?.SetShape(Shape);
        Arrange();
    }

    /// <summary>
    /// Re-texts every part in the active language: the header, the stamp, the buttons, the subtitle, the own-entry
    /// line, the input's and the display's own texts (<see cref="ILanguageAware"/>: the free-text hint, the symbol
    /// names) and the error line (<c>SaveFailed(reason)</c> again, with the reason kept). Changes no state: the typed
    /// code, an open Düzelt and whether the error line shows all stay.
    /// </summary>
    public void ApplyLanguage()
    {
        SpacedText.Fill(headerLetters, WindowText.CodeHeader, 22, Brushes.White, "TitleFont", FontWeights.Normal, 7);
        stampText.Text = WindowText.Stamp;
        SetButtonText(Parts.EditButton, WindowText.Edit);
        SetButtonText(Parts.SaveButton, WindowText.Save);
        SetButtonText(Parts.ClearButton, WindowText.Clear);
        Parts.NoCode.ApplyLanguage();
        Parts.Votes.ApplyLanguage();
        Parts.Candidates.ApplyLanguage();
        (Parts.Input as ILanguageAware)?.ApplyLanguage();
        (Parts.Display as ILanguageAware)?.ApplyLanguage();
        if (store is not null && !IsNone) Parts.Subtitle.Text = SubtitleText();
        if (known is { } saved && source is { } shown) SetSourceLine(shown, saved);
        if (errorReason is { } reason) Parts.ErrorLine.Text = WindowText.SaveFailed(reason);
    }

    /// <summary>
    /// Starts the section for a new run: saved code shown when there is one (its draft is removed, unless only a REF led there,
    /// see <c>ShowKnown</c>), else the entry; with
    /// <paramref name="seed"/> null (no seed in the log) the notepad. The entry and the notepad open from the run's
    /// draft (empty when there is none). An error line from the previous run is dropped here. <paramref name="runKey"/>
    /// is the run's <see cref="TrialState.RunKey"/>; a null key never has a draft.
    /// </summary>
    public void Show(string trialId, string? seed, string? runKey, string? logDifficulty, AnswerStore store)
    {
        this.trialId = trialId;
        logSeedless = seed is null;
        // No seed in the log: the run's typed REF number (Runs.SeedFor, memory only) is its seed. The REF never reaches the
        // run key, which stays the log's (R14).
        this.seed = seed ?? Runs.SeedFor(runKey);
        RunKey = runKey;
        this.logDifficulty = logDifficulty;
        if (!ReferenceEquals(this.store, store))
        {
            // The saved code, the source line and the vote row follow the store at once, not only on the next tick: the
            // community data (a vote, a codes sync) and the own codes (a save, an import, a delete: MetaFor and
            // ShowsCommunity change with them too, review M5). Sync is what the tick runs.
            if (this.store is { } old)
            {
                old.Changed -= Sync;
                old.CommunityChanged -= Sync;
            }
            store.Changed += Sync;
            store.CommunityChanged += Sync;
        }
        this.store = store;
        seenTable = store.Table;
        known = null;
        source = null;
        errorReason = null;
        Parts.ErrorLine.Visibility = Visibility.Collapsed;
        // A trial without a code always shows the panel, whatever is stored for it (the stored code stays in the file),
        // with or without a seed.
        if (IsNone) { ShowNone(); return; }
        if (this.seed is { } shownSeed && store.Table.Find(trialId, shownSeed) is { } saved) ShowKnown(saved);
        else if (this.seed is null && Runs.SavedFor(runKey) is { } mine && store.Own.Find(mine) is { } stored) ShowKnown(stored);
        else ShowEntry(null, edit: false);
    }

    bool IsNone => PuzzleCatalog.ShowsPanel(PuzzleCatalog.For(trialId));

    // No input, no display, no buttons: only the panel. Keys do nothing (entryMode is false) and Sync leaves it alone.
    void ShowNone()
    {
        entryMode = false;
        editing = false;
        userChanged = false;
        source = null;
        input = null;
        SetInput(null);
        SetDisplay(null);
        foreach (var part in Parts.Fixed) part.Visibility = Visibility.Collapsed;
        Parts.NoCode.Show(PuzzleCatalog.For(trialId) == PuzzleFormat.Soon);
        Parts.NoCode.Visibility = Visibility.Visible;
        RefreshCandidates();
        Arrange();
    }

    /// <summary>
    /// Called on every tick with an unchanged key. Only reacts to the store changing under a Known view
    /// (the player deleted or imported codes in the Veriler tab); an entry in progress and a notepad are never touched.
    /// An unchanged Known view checks its source line and vote row (the online gate may have opened or closed).
    /// </summary>
    public void Sync()
    {
        if (store is null || IsNone) return;
        if (seed is null)
        {
            if (!entryMode && known is { IsSeedless: true } shown)
            {
                // A seedless Known view follows its own entry: deleted elsewhere (Veriler), the run is a notepad again.
                if (ReferenceEquals(store.Table, seenTable)) return;
                seenTable = store.Table;
                if (store.Own.Find(shown) is null)
                {
                    Runs.SetSaved(RunKey, null);
                    ShowEntry(null, edit: false);
                }
                return;
            }
            // The notepad keeps its input; only the candidates follow the store (a codes sync, an own save or delete). The
            // trial's first archive code brings the card in (its last one deleted takes it out): the parts are placed again.
            if (ReferenceEquals(store.Table, seenTable)) return;
            seenTable = store.Table;
            if (RefreshCandidates()) Arrange();
            return;
        }
        if (ReferenceEquals(store.Table, seenTable))
        {
            RefreshSource();
            return;
        }
        seenTable = store.Table;
        var found = store.Table.Find(trialId, seed);
        if (entryMode)
        {
            // An entry the user has not touched and that is still empty follows the table (import, Veriler); one that
            // holds something, a restored draft included, is an entry in progress.
            if (found is { } imported && !editing && !userChanged && IsBlank(input)) ShowKnown(imported);
            return;
        }
        if (found is { } saved) ShowKnown(saved);
        else ShowEntry(null, edit: false);
    }

    /// <summary>
    /// Forwards a key press from the window. Enter saves a complete code (seedless too), Esc clears, everything else
    /// goes to the input.
    /// Ctrl or Alt combinations are never input, and Shift with a digit is not a digit. The modifiers come from the caller
    /// (<see cref="LiveView"/> reads them once for the window's path).
    /// </summary>
    public bool HandleKey(Key key, ModifierKeys modifiers)
    {
        if (!entryMode || input is null) return false;
        if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0) return false;
        if (key == Key.Enter || key == Key.Return) { TrySave(); return true; }
        if (key == Key.Escape) { EscapePressed(); return true; }
        if (input is FreeTextInput) return false;
        var isDigit = (key >= Key.D0 && key <= Key.D9) || (key >= Key.NumPad0 && key <= Key.NumPad9);
        if ((modifiers & ModifierKeys.Shift) != 0 && isDigit) return false;
        return input.HandleKey(key);
    }

    /// <summary>
    /// Moves focus into the free-text box when a typing key arrives and the box is not focused. Enter, Esc and
    /// Ctrl/Alt combinations never do. Never called from log-driven code, only from the user's key press.
    /// </summary>
    public void FocusTypingBox(Key key, ModifierKeys modifiers)
    {
        if (!entryMode || input is not FreeTextInput box || box.HasFocus) return;
        if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0) return;
        var typing = (key >= Key.A && key <= Key.Z) || (key >= Key.D0 && key <= Key.D9)
            || (key >= Key.NumPad0 && key <= Key.Divide) || (key >= Key.Oem1 && key <= Key.OemBackslash)
            || key is Key.Space or Key.Back or Key.Delete or Key.ImeProcessed;
        if (typing) FocusTo(box);
    }

    /// <summary>
    /// Where the free-text box gets the keyboard focus: every focus call of this section goes through here (a seam: quick entry
    /// never reaches it, and an offscreen harness holds no keyboard focus).
    /// </summary>
    public Action<FreeTextInput> FocusTo { get; set; } = box => box.FocusBox();

    /// <summary>
    /// A key from quick entry (a system-wide hotkey while the game is in front): no modifiers, no focus. Free text types the key
    /// into its box (Enter saves); every other format takes it as the window's key path does. Esc never arrives here.
    /// </summary>
    public bool HandleQuickKey(Key key)
    {
        if (!entryMode || input is null) return false;
        // Tab is quick entry's own key: a Decoder moves to its next box (the window's Tab, focus between controls, never comes here).
        if (key == Key.Tab)
        {
            if (input is not DecoderInput decoder) return false;
            decoder.NextBox();
            InputChanged?.Invoke();
            return true;
        }
        if (input is not FreeTextInput box) return HandleKey(key, ModifierKeys.None);
        if (key is Key.Enter or Key.Return) TrySave();
        else box.TypeKey(key);
        return true;
    }

    /// <summary>
    /// Saves the entry when it is complete. On failure the input stays filled and the reason shows in red. Without a seed
    /// the code is saved as the run's seedless entry (a second save in the same run, Düzelt, replaces the first).
    /// </summary>
    public void TrySave()
    {
        if (!entryMode || store is null || input?.Code is not { } code) return;
        if (seed is null) { TrySaveSeedless(code); return; }
        var entry = new AnswerEntry(trialId, seed, code, logDifficulty, DateTimeOffset.Now);
        var error = store.Put(entry);
        if (error is not null) { ShowSaveError(error); return; }
        seenTable = store.Table;
        if (store.Table.Find(trialId, seed) is { } saved)
        {
            // A seeded save in a run whose seed came from a REF is the run's own entry too: a later REF change moves it (R13).
            if (logSeedless) Runs.SetSaved(RunKey, saved);
            ShowKnown(saved);
            Saved?.Invoke(entry);
        }
    }

    /// <summary>
    /// The player typed the run's REF number: the run's seed is now <see cref="RefNumber.Seed"/> of it (spec
    /// 2026-12-18-seedless-codes, R12, R13). The run's own entry (its seedless code, or the seeded one an earlier REF or save
    /// made), still in the own codes, moves under the new seed (<see cref="SeedlessRuns.MoveTarget"/>: dropped when that seed
    /// already shows the same code; it stays put when it already sits under that seed or the seed holds the player's own different
    /// code, <see cref="SeedlessRuns.StaysPut"/>); a failed save shows the error line and changes nothing. Then the section starts over
    /// for the new seed. Does nothing for a log that has a seed, a run without a key, the no-code panel or the same seed again.
    /// </summary>
    public void UseRef(int refNumber)
    {
        if (!logSeedless || RunKey is null || store is null || IsNone) return;
        var next = RefNumber.Seed(refNumber);
        if (next == seed) return;
        var old = Runs.SavedFor(RunKey) is { } remembered ? store.Own.Find(remembered) : null;
        AnswerEntry? target = null;
        if (old is not null && SeedlessRuns.StaysPut(old, next, store))
        {
            // The entry stays (already under this seed, or the seed holds the player's own different code): only the REF changes.
            Runs.SetRef(RunKey, refNumber);
            Show(trialId, null, RunKey, logDifficulty, store);
            return;
        }
        if (old is not null)
        {
            target = SeedlessRuns.MoveTarget(old, next, store.Table, DateTimeOffset.Now);
            var error = store.Replace(old, target);
            if (error is not null)
            {
                ShowSaveError(error);
                Arrange();
                return;
            }
        }
        Runs.SetRef(RunKey, refNumber);
        if (old is not null) Runs.SetSaved(RunKey, target);
        Show(trialId, null, RunKey, logDifficulty, store);
    }

    void TrySaveSeedless(string code)
    {
        var next = new AnswerEntry(trialId, "", code, logDifficulty, DateTimeOffset.Now);
        // The code this save replaces: what Düzelt started from (also in a run with no key), else the run's remembered entry,
        // each as the own table holds it now (a deleted one is gone: nothing to replace).
        var old = editing ? OwnShown() : Runs.SavedFor(RunKey) is { } remembered ? store!.Own.Find(remembered) : null;
        var error = old is not null ? store!.Replace(old, next) : store!.Put(next);
        if (error is not null) { ShowSaveError(error); return; }
        seenTable = store.Table;
        // What the table stores, not what was typed: a code that spells an own one differently keeps the stored spelling.
        var stored = store.Own.Find(next)!;
        Runs.SetSaved(RunKey, stored);
        ShowKnown(stored);
        Saved?.Invoke(stored);
    }

    // A failed save: the reason in red under the input (re-texted on a language switch).
    void ShowSaveError(string error)
    {
        errorReason = error;
        Parts.ErrorLine.Text = WindowText.SaveFailed(error);
        Parts.ErrorLine.Visibility = Visibility.Visible;
    }

    // A saved code removes the run's draft: when the section opens, after a save, after an import (Sync), after Esc. A REF only
    // picks the seed of a run the log gave none (the draft is keyed by the run, which a REF never changes): a known code reached
    // through a REF keeps the draft until the run saves a code of its own, so a REF typo onto a seed with a code loses nothing
    // and a REF onto a seed without one shows the entry with that draft again.
    void ShowKnown(AnswerEntry saved)
    {
        if (!logSeedless || Runs.SavedFor(RunKey) is not null) Drafts.Remove(RunKey);
        entryMode = false;
        known = saved;
        source = null;
        input = null;
        SetInput(null);
        SetDisplay(BuildDisplay(saved.Code));
        Parts.Subtitle.Text = SubtitleText();
        ShowParts(known: true);
        RefreshSource();
        RefreshCandidates();
        Arrange();
    }

    // edit: opened with Düzelt (preload is the saved code, or null when it does not parse in the trial's format). Any
    // other entry, and every notepad, opens from the run's draft and keeps it on every change; a Düzelt edit never
    // touches drafts. The draft is loaded before Changed is wired, so a restored draft is not a user change.
    void ShowEntry(string? preload, bool edit)
    {
        entryMode = true;
        editing = edit;
        userChanged = false;
        source = null;
        SetDisplay(null);
        Parts.ErrorLine.Visibility = Visibility.Collapsed;
        var control = PuzzleCatalog.For(trialId) switch
        {
            PuzzleFormat.Murder => (UIElement)new MurderInput(),
            PuzzleFormat.Broadcast => new BroadcastInput(),
            PuzzleFormat.Beguile => new BeguileInput(),
            PuzzleFormat.Truth => new TruthInput(TruthCode.EntryDevices(Players, TruthCode.TryParse(preload, out var edited) ? edited : null)),
            PuzzleFormat.Decoder => new DecoderInput(DecoderCode.For(trialId)!,
                DecoderCode.EntryBoxes(DecoderCode.For(trialId)!, Players, DecoderCode.TryParse(trialId, preload, out var editedCode) ? editedCode : null)),
            _ => new FreeTextInput(),
        };
        (control as ILookable)?.SetLook(Look);
        (control as IShapeable)?.SetShape(Shape);
        input = (ICodeInput)control;
        SetInput(control);
        Parts.Subtitle.Text = SubtitleText();
        ShowParts(known: false);
        // Before Arrange: a Broadcast notepad's panel takes its hints (its slots give way to the card) before it is measured.
        RefreshCandidates();
        Arrange();
        var entry = input;
        var draftKey = edit ? null : RunKey; // null: this entry keeps no draft (a null key never has one either)
        if (preload is not null) entry.Load(preload);
        else if (draftKey is not null) entry.LoadDraft(Drafts.Find(draftKey));
        entry.Changed += (_, _) =>
        {
            userChanged = true;
            Drafts.Put(draftKey, entry.Draft, DateTimeOffset.Now);
            Parts.SaveButton.IsEnabled = input?.Code is not null;
            Parts.ErrorLine.Visibility = Visibility.Collapsed;
            if (!ReferenceEquals(input, entry)) return;
            // A seedless entry shows Kaydet once its code is complete: that and a card that came or went place the parts
            // again once. The free-text box is taken out of the page by that and gets its focus back (the player keeps typing).
            var focused = entry is FreeTextInput { HasFocus: true };
            var flipped = ShowSeedlessSave();
            var moved = RefreshCandidates();
            if (flipped || moved)
            {
                Arrange();
                if (focused && entry is FreeTextInput refocus) FocusTo(refocus);
            }
            InputChanged?.Invoke();
        };
        Parts.SaveButton.IsEnabled = entry.Code is not null;
        // A restored draft or a Düzelt preload can already be complete.
        var shownSave = ShowSeedlessSave();
        var cardMoved = RefreshCandidates();
        if (shownSave || cardMoved) Arrange();
    }

    // A seedless entry shows Kaydet only while its code is complete (a seeded one always does). True when that changed.
    bool ShowSeedlessSave()
    {
        if (seed is not null || !entryMode) return false;
        var want = input?.Code is not null ? Visibility.Visible : Visibility.Collapsed;
        if (Parts.SaveButton.Visibility == want) return false;
        Parts.SaveButton.Visibility = want;
        return true;
    }

    UIElement BuildDisplay(string code)
    {
        var format = PuzzleCatalog.For(trialId);
        UIElement display;
        if (!PuzzleCatalog.Parses(trialId, code))
        {
            // A code saved before the trial had a format (or in another one): the raw text in the code font.
            display = new FreeTextDisplay(code);
        }
        else
        {
            switch (format)
            {
                case PuzzleFormat.Murder:
                    var murder = new MurderDisplay();
                    murder.Show(code);
                    display = murder;
                    break;
                case PuzzleFormat.Broadcast:
                    var broadcast = new BroadcastDisplay();
                    broadcast.Show(code);
                    display = broadcast;
                    break;
                case PuzzleFormat.Beguile:
                    var beguile = new BeguileDisplay();
                    beguile.Show(code);
                    display = beguile;
                    break;
                case PuzzleFormat.Truth:
                    var truth = new TruthDisplay();
                    truth.Show(code);
                    display = truth;
                    break;
                case PuzzleFormat.Decoder:
                    var decoder = new DecoderDisplay();
                    decoder.Show(trialId, code);
                    display = decoder;
                    break;
                default:
                    // FreeText: the text as typed (a None trial's code never parses, so it took the branch above).
                    display = new FreeTextDisplay(code);
                    break;
            }
        }
        (display as ILookable)?.SetLook(Look);
        (display as IShapeable)?.SetShape(Shape);
        return display;
    }

    void OnEdit(object sender, RoutedEventArgs e)
    {
        if (store is null || OwnShown() is not { } saved) return;
        // A stored code that does not parse in the trial's format offers the input empty (still a Düzelt: no draft).
        ShowEntry(PuzzleCatalog.Parses(trialId, saved.Code) ? saved.Code : null, edit: true);
        if (input is FreeTextInput edited) FocusTo(edited);
        InputChanged?.Invoke();
    }

    // Esc on an entry opened with Duzelt that the user has not changed goes back to the saved code.
    void EscapePressed()
    {
        if (editing && !userChanged && OwnShown() is { } saved)
        {
            ShowKnown(saved);
            return;
        }
        ClearEntry();
    }

    // The saved code the Düzelt edit started from: a seeded run's table entry, a seedless run's own entry (what Known showed).
    AnswerEntry? OwnShown() =>
        seed is not null ? store?.Table.Find(trialId, seed)
        : known is { IsSeedless: true } shown ? store?.Own.Find(shown) : null;

    void OnSave(object sender, RoutedEventArgs e) => TrySave();

    void OnClear(object sender, RoutedEventArgs e)
    {
        ClearEntry();
        if (input is FreeTextInput cleared) FocusTo(cleared);
    }

    // Temizle counts as a fresh start for the Esc rule (an unchanged Düzelt goes back to the saved code), but only when it
    // leaves the input fully empty: Win the Truth clears the shown round only, and Esc after such a Temizle in a Düzelt
    // must not drop the edits in the other rounds. Sync asks IsBlank too, not userChanged alone.
    void ClearEntry()
    {
        input?.Clear();
        if (IsBlank(input)) userChanged = false;
        Parts.ErrorLine.Visibility = Visibility.Collapsed;
    }

    // Nothing in the input at all (no draft): an entry can hold parts (16_, a Win the Truth device's room) while its Code
    // is still null, and a restored draft is not blank either.
    static bool IsBlank(ICodeInput? input) => input?.Draft is null;

    // ---- parts ----

    // Known shows the stamp, the source line and Duzelt (and the vote row when RefreshSource says so); Entry shows
    // Kaydet and Temizle (the error line only after a failed save); a notepad (no seed) shows Temizle, and Kaydet once its code is complete. The layout
    // decides where they go, never whether they show.
    void ShowParts(bool known)
    {
        var inKnown = known ? Visibility.Visible : Visibility.Collapsed;
        var inEntry = known ? Visibility.Collapsed : Visibility.Visible;
        Parts.NoCode.Visibility = Visibility.Collapsed;
        Parts.Header.Visibility = Visibility.Visible;
        Parts.Subtitle.Visibility = Visibility.Visible;
        Parts.Stamp.Visibility = inKnown;
        // A seedless Known view has no source line and no vote row (spec 2026-12-18-seedless-codes, R2).
        Parts.Source.Visibility = seed is null ? Visibility.Collapsed : inKnown;
        Parts.Votes.Visibility = Visibility.Collapsed;
        Parts.EditButton.Visibility = inKnown;
        // A seedless entry shows Kaydet once its code is complete (ShowSeedlessSave, after the input is loaded).
        Parts.SaveButton.Visibility = seed is null ? Visibility.Collapsed : inEntry;
        Parts.ClearButton.Visibility = inEntry;
        // The candidates card: RefreshCandidates shows it, before every Arrange.
        if (known) Parts.ErrorLine.Visibility = Visibility.Collapsed;
    }

    bool IsCandidateNotepad => seed is null && CodeCandidates.Supports(trialId);

    // The candidates for the notepad's pieces over the store's table (spec 2026-12-18-piece-candidates): the card, and on the
    // Broadcast panel the key hints. The card shows for the notepad of a trial the archive holds codes for, whatever fits
    // (none fitting is said too); elsewhere, and for a trial the archive holds no code for, there are none and the card is
    // left out. Raises CandidatesChanged when the seed row would change, a new run included (the trial card is built before
    // the section shows the run, so it leaves the candidates out until this event). True when the card came or went: the
    // layout has to place the parts again.
    bool RefreshCandidates()
    {
        var before = (candidatesRun, candidates is null, candidates?.Count, candidates?.Single?.SeedLabel);
        candidatesRun = RunKey;
        candidates = entryMode && IsCandidateNotepad && store is not null && input is not null
            ? CodeCandidates.ForNotepad(trialId, input.Draft, store.Table)
            : null;
        var shown = candidates is not null ? Visibility.Visible : Visibility.Collapsed;
        var moved = Parts.Candidates.Visibility != shown;
        Parts.Candidates.Visibility = shown;
        var hints = candidates is not null && input is BroadcastInput ? BroadcastHints.Of(input.Draft, candidates) : null;
        if (input is BroadcastInput broadcast) broadcast.SetHints(hints);
        if (candidates is not null) Parts.Candidates.Show(trialId, input!.Draft, candidates, hints?.AnyDistinguishing ?? false);
        if (before != (candidatesRun, candidates is null, candidates?.Count, candidates?.Single?.SeedLabel)) CandidatesChanged?.Invoke();
        return moved;
    }

    /// <summary>
    /// Connects the vote row (spec B): <paramref name="isGateOpen"/> is read whenever the source line is checked (every
    /// tick, every community change); <paramref name="press"/> gets a press as (trial, seed, the shown code, the pressed
    /// vote) and applies it (<see cref="OnlineAccess.Vote"/>; the preview applies it to the store only). Until this is
    /// called the gate reads as closed and the row never shows.
    /// </summary>
    public void UseVotes(Func<bool> isGateOpen, Action<string, string, string, CodeVote> press)
    {
        gateOpen = isGateOpen;
        vote = press;
        RefreshSource();
    }

    // The source line and the vote row of the Known view (spec B), from the store as it is now; redrawn only when they
    // change. An entry, a notepad and the no-code panel have none.
    void RefreshSource()
    {
        if (entryMode || known is not { } saved || store is null || seed is null) return;
        var next = CodeSource.For(store, trialId, seed, gateOpen());
        if (next == source) return;
        source = next;
        SetSourceLine(next, saved);
        if (next.By is { } by)
        {
            Parts.Badge.Show(by, BadgeSize);
            Parts.Badge.Margin = PlayerChip.For(by) is null ? new Thickness(0, 0, BadgeGap, 0) : new Thickness(0, 0, BadgeGap, ChipHang);
        }
        Parts.Badge.Visibility = next.By is null ? Visibility.Collapsed : Visibility.Visible;
        if (next.Votes is { } votes) Parts.Votes.Show(votes);
        Parts.Votes.Visibility = next.Votes is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // The source line's text; an adder's name may be cut with an ellipsis (a layout caps the line), so the whole line is
    // also its tooltip (review R4). The own record and the archive have fixed short texts and no tooltip.
    void SetSourceLine(CodeSource shown, AnswerEntry saved)
    {
        var line = shown.Line(saved);
        Parts.OwnLine.Text = line;
        Parts.OwnLine.ToolTip = shown.By is null ? null : line;
    }

    // A vote button: only on a shown vote row, for the code the Known view shows.
    void OnVote(CodeVote pressed)
    {
        if (entryMode || known is not { } saved || seed is null || source?.Votes is null) return;
        vote?.Invoke(trialId, seed, saved.Code, pressed);
    }

    // The subtitle for the shown state: the notepad's without a seed, else Known's or Entry's with the seed label.
    string SubtitleText() =>
        seed is null ? WindowText.PosterNotes
        : entryMode ? WindowText.PosterEntry(SeedNumber.Label(seed))
        : WindowText.PosterKnown(SeedNumber.Label(seed));

    void SetDisplay(UIElement? display)
    {
        if (Parts.Display is BroadcastDisplay old) old.SetSide(null);
        CodeParts.Detach(Parts.Display);
        Parts.Display = display;
    }

    void SetInput(UIElement? control)
    {
        if (Parts.Input is BroadcastInput old) old.SetBelowSlots(null);
        if (Parts.Input is TruthInput oldTruth) oldTruth.SetBesideSwitcher(null);
        CodeParts.Detach(Parts.Input);
        Parts.Input = control;
    }

    // Frees every part, puts back the stage 1 look, and lets the layout place them for the current state.
    void Arrange()
    {
        if (layout is null) return;
        foreach (var part in Parts.Fixed) CodeParts.Detach(part);
        CodeParts.Detach(Parts.NoCode);
        if (Parts.Input is BroadcastInput broadcast) broadcast.SetBelowSlots(null);
        if (Parts.Input is TruthInput truth) truth.SetBesideSwitcher(null);
        if (Parts.Display is BroadcastDisplay shown) shown.SetSide(null);
        CodeParts.Detach(Parts.Display);
        CodeParts.Detach(Parts.Input);
        foreach (var look in stage1) look.Restore();
        Parts.Candidates.Shape = CandidateShape.Column;
        foreach (var button in new[] { Parts.EditButton, Parts.SaveButton, Parts.ClearButton })
            button.SetResourceReference(Control.FontFamilyProperty, "UiFont");
        ClearPlacement(Parts.Display);
        ClearPlacement(Parts.Input);
        layout.Arrange(Parts, !entryMode, PuzzleCatalog.For(trialId));
    }

    static void ClearPlacement(UIElement? element)
    {
        if (element is null) return;
        foreach (var property in PartLook.Placement)
            if (element.ReadLocalValue(property) != DependencyProperty.UnsetValue) element.ClearValue(property);
    }

    // The label inherits the colour and the fonts from its button, so a layout restyles the button only.
    void StyleButton(Button button, string ink, string art)
    {
        button.Style = (Style)resources.FindResource("ArtButton");
        var label = new TextBlock();
        label.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey); // language text; the label is centred, so it does not move
        button.Content = label;
        button.FontSize = 14;
        button.FontWeight = FontWeights.ExtraBold;
        button.Foreground = SpacedText.Hex(ink);
        button.SetResourceReference(Control.FontFamilyProperty, "UiFont");
        button.Background = ArtBrush.Fill(art);
    }

    // The label is drawn upper case; the button's accessible name is the text as the language writes it.
    static void SetButtonText(Button button, string text)
    {
        ((TextBlock)button.Content).Text = text.ToUpper(Strings.Current.Culture);
        System.Windows.Automation.AutomationProperties.SetName(button, text);
    }

    // The source line: the badge docked left, the text in the rest (it wraps or ends in an ellipsis when the layout gives
    // it less room). The line stays left to right; the text itself flows as the language does (its style's TextFlow).
    static FrameworkElement BuildSource(PlayerBadge badge, TextBlock text)
    {
        var line = new DockPanel { LastChildFill = true, FlowDirection = FlowDirection.LeftToRight };
        DockPanel.SetDock(badge, Dock.Left);
        line.Children.Add(badge);
        line.Children.Add(text);
        return line;
    }

    // The letters are filled by ApplyLanguage.
    static FrameworkElement BuildHeader(StackPanel letters)
    {
        var header = new Grid { Width = 250, Height = 56, HorizontalAlignment = HorizontalAlignment.Center };
        header.Children.Add(new Image { Source = Art.Image(ArtNames.BlackveilMedium), Stretch = Stretch.Fill });
        header.Children.Add(letters);
        return header;
    }

    // The KAYITLI rubber stamp; in design 5 tilted over the right edge of the header row. Its text is set by ApplyLanguage.
    FrameworkElement BuildStamp(TextBlock text)
    {
        var ok = (Brush)resources.FindResource("Ok");
        var ink = new Rectangle { Fill = ok };
        if (ArtBrush.Fill(ArtNames.LevekupStamp) is ImageBrush stampBrush)
        {
            var mask = new ImageBrush(stampBrush.ImageSource) { Stretch = Stretch.Uniform };
            mask.Freeze();
            ink.OpacityMask = mask;
        }
        else
        {
            // No stamp art: a solid green square would be worse than no ink at all.
            ink.Visibility = Visibility.Collapsed;
        }
        text.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
        text.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        var label = new Border
        {
            Background = ok, CornerRadius = new CornerRadius(2), Padding = new Thickness(7, 3, 7, 1),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = text,
        };
        var tilt = new RotateTransform(-14);
        tilt.Freeze();
        var stamp = new Grid
        {
            Width = 116, Height = 116, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(706, -40, 0, 0), Opacity = 0.92, IsHitTestVisible = false,
            RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tilt,
        };
        stamp.Children.Add(ink);
        stamp.Children.Add(label);
        return stamp;
    }
}
