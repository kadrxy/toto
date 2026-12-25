using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Canlı durum tab: scene text (with the last trial's strip under it), or the trial card with its code section,
/// drawn by the active design's layout, or in a view built under the Modern theme by <see cref="ModernLayout"/> whatever the
/// design (the design id is kept for Outlast). The trial card is the live trial, or the last trial when the player opened it
/// from the strip. The logic (what to show, the code key gate, the keys) lives here and in <see cref="CodeSection"/>,
/// once for every layout.
/// </summary>
public partial class LiveView : UserControl
{
    readonly CodeKeyGate gate = new();
    readonly CodeSection section;
    readonly LastTrialButtons buttons;
    readonly RefEntry refEntry;
    ILiveLayout layout;
    ILiveLayout? fullPage;     // the layout whose own page FullPageHost stands in for (UseFullPage)
    double leftRoom;           // the room left of the scaled layout in a page no wider than it (MeasureOverride), else 0
    Size room;                 // the live page's room at the last measure (a design switch reads it: Install)
    AnswerStore? store;
    LiveContent? lastScene;
    LastTrialLine? lastLine;   // the strip shown with lastScene
    LastTrial? lineTrial;      // the last trial that strip describes
    TrialCard? lastCard;
    (TrialState State, NetworkInfo Network, DateTime Time)? cardInput; // what lastCard was built from, for a language switch
    string? lastDifficulty;
    bool backShown;            // the trial view shows the last trial (its Geri bar)
    LastTrial? viewing;        // the last trial view is open on this trial
    LiveContent? sceneNow;     // the newest scene input, for Geri
    LastTrial? lastNow;
    DateTime timeNow;
    MatchSummary? matchSummary; // the newest one given (ShowSummary), shown with its own trial's strip
    Window? keyWindow;
    bool listensToKeys = true;
    // Built under the Modern theme: ModernLayout draws every design (Ruling: read once, as DesignPage does; a theme switch builds a new
    // shell, and with it a new view).
    readonly bool modern;

    /// <summary>A view in the theme installed now (<see cref="AppThemes.Active"/>): its shell's, which installs its theme before it builds.</summary>
    public LiveView() : this(AppThemes.Active) { }

    /// <summary>
    /// A view drawn in <paramref name="theme"/>'s way: the shell's own, or Outlast for the Tasarım page's design miniatures, which exist
    /// only on an Outlast shell and draw their designs whatever theme a shell built later installed.
    /// </summary>
    internal LiveView(AppTheme theme)
    {
        modern = theme == AppTheme.Modern;
        InitializeComponent();
        section = new CodeSection(this);
        section.CandidatesChanged += () =>
        {
            RefreshCard();
            CheckSnapshot();
        };
        section.InputChanged += CheckSnapshot;
        section.Saved += entry =>
        {
            CodeSaved?.Invoke(entry);
            CheckSnapshot();
        };
        buttons = new LastTrialButtons(this, OpenLastTrial, CloseLastTrial);
        refEntry = new RefEntry(this, number => { section.UseRef(number); RefreshCard(); });
        refEntry.Changed += RedrawTrial;
        layout = Install(CreateLayout(Design));
        Loaded += (_, _) => AttachKeys();
        Unloaded += (_, _) => DetachKeys();
    }

    /// <summary>The code section, so a harness can drive it.</summary>
    public CodeSection Code => section;

    /// <summary>
    /// What the code section shows for the island, read-only: the section's while a live trial is shown, null in the last trial
    /// view (its section belongs to a finished run) and in a scene.
    /// </summary>
    public CodeSnapshot? Snapshot => layout.ShowsTrial && viewing is null ? section.Snapshot : null;

    /// <summary>Raised when <see cref="Snapshot"/> differs from the one last raised; checked after a render, a key, a change of the candidates or the input and a save.</summary>
    public event Action? SnapshotChanged;

    /// <summary>Raised after every successful own save of the code section (seeded, seedless or Düzelt).</summary>
    public event Action<AnswerEntry>? CodeSaved;

    /// <summary>
    /// What a run remembers for the island's lobby chip: the seed its REF number gave and the own code it saved
    /// (<see cref="SeedlessRuns"/>); both null for a run with neither or a null key.
    /// </summary>
    public (string? RefSeed, AnswerEntry? Saved) RunFacts(string? runKey) => (section.Runs.SeedFor(runKey), section.Runs.SavedFor(runKey));

    /// <summary>The summary last given to <see cref="ShowSummary"/>, which a theme rebuild takes over.</summary>
    public MatchSummary? Summary => matchSummary;

    /// <summary>
    /// The last match's results (null: none). Modern's lobby shows them under the last trial's strip while they are that trial's; no
    /// Outlast layout draws them. Cheap to call every tick.
    /// </summary>
    public void ShowSummary(MatchSummary? summary)
    {
        matchSummary = summary;
        DrawSummary();
    }

    void DrawSummary()
    {
        if (layout is not ModernLayout page) return;
        var shown = page.ShowsScene && lineTrial?.State.TrialId is { } trial
            && string.Equals(trial, matchSummary?.TrialId, StringComparison.OrdinalIgnoreCase);
        page.ShowSummary(shown ? matchSummary : null);
    }

    CodeSnapshot? raisedSnapshot;

    /// <summary>
    /// The photo of the card the layout shows while it shows a trial, the live one or the last trial view (<see cref="TrialCard.Photo"/>,
    /// null for a trial without one); null in a scene and with nothing shown. The shell's ambient light follows it.
    /// </summary>
    public string? Photo => layout.ShowsTrial ? lastCard?.Photo : null;

    /// <summary>
    /// Raised when <see cref="Photo"/> differs from the one last raised, and at the first check (a shell that took over another's light
    /// learns this view's own); checked where <see cref="SnapshotChanged"/> is, before it.
    /// </summary>
    public event Action? PhotoChanged;

    string? raisedPhoto;
    bool photoRaised;

    void CheckSnapshot()
    {
        DrawSummary();
        var photo = Photo;
        if (!photoRaised || photo != raisedPhoto)
        {
            photoRaised = true;
            raisedPhoto = photo;
            PhotoChanged?.Invoke();
        }
        var now = Snapshot;
        if (Equals(now, raisedSnapshot)) return;
        raisedSnapshot = now;
        SnapshotChanged?.Invoke();
    }

    /// <summary>The REF number entry of the seed row, so a harness can drive it.</summary>
    public RefEntry Ref => refEntry;

    /// <summary>The scale the design's layout is drawn at: 1 when it fits the page, less under the bars (final review M3).</summary>
    public double LayoutScale => LayoutHost.LayoutTransform is ScaleTransform scale ? scale.ScaleX : 1;

    // The design's layout has a fixed size (1120 x 684, the page under the title bar). The update or consent bar above the
    // page leaves less: the layout then scales down to the room, uniformly and never up (LiveFit), and when it fits it is
    // drawn untouched (no transform), so every page without a bar keeps its pixels (final review M3, review S2d-r2 I1).
    // Scaled, only its content shrinks; scaled or in a larger live page, its page goes across the live page behind it (UseFullPage).
    protected override Size MeasureOverride(Size constraint)
    {
        room = constraint;
        var view = LayoutHost.Children.Count == 1 ? LayoutHost.Children[0] as FrameworkElement : null;
        var scale = view is null ? 1 : LiveFit.Scale(constraint.Width, constraint.Height, view.Width, view.Height);
        if (scale == 1)
        {
            if (LayoutHost.ReadLocalValue(LayoutTransformProperty) != DependencyProperty.UnsetValue) LayoutHost.ClearValue(LayoutTransformProperty);
        }
        else if (LayoutScale != scale)
        {
            LayoutHost.LayoutTransform = new ScaleTransform(scale, scale);
        }
        UseFullPage(PageGivesWay(view, scale) ? layout : null);
        // The scaled layout is centred: in a page no wider than it (the normal window) the room at each side, in its own
        // units, lets design 6's info column still reach the page's left edge. A wider (maximized) page keeps it floating.
        leftRoom = view is not null && scale < 1 && constraint.Width <= view.Width + 0.5
            ? Math.Max(0, (constraint.Width / scale - view.Width) / 2)
            : 0;
        layout.ReachLeft(leftRoom);
        return base.MeasureOverride(constraint);
    }

    // A scaled layout's own page would shrink with it and leave strips of the shell's page art at the page's edges (the
    // owner's report, 2026-12-08), and in a larger live page (maximized) its 1120 x 684 page would sit in it as a box (the live
    // feedback of 2026-12-24, ruling L21). So while <target> is the active layout and its page gives way (PageGivesWay), its own
    // page is hidden and the page is drawn behind it across the live page: its full page copy (design 7's desk), or none where
    // the shell's page art is the design's page (designs 5 and 6). Null: the live page is the layout's size (the normal window with no bar),
    // its own page shows and the host is empty.
    void UseFullPage(ILiveLayout? target)
    {
        if (ReferenceEquals(target, fullPage)) return;
        fullPage?.ShowPage(true);
        fullPage = target;
        FullPageHost.Child = target?.CreateFullPage();
        target?.ShowPage(false);
    }

    // Whether the layout <view>'s own page gives way to the full page: it is drawn scaled down under a bar, or the live page (the
    // room at the last measure) is wider or taller than it by more than half a pixel.
    bool PageGivesWay(FrameworkElement? view, double scale) =>
        view is not null && (scale < 1 || Free(room.Width, view.Width) || Free(room.Height, view.Height));

    // Whether a page <size> long leaves room beside it in a live page <length> long.
    static bool Free(double length, double size) => double.IsFinite(length) && double.IsFinite(size) && length > size + 0.5;

    /// <summary>The active design.</summary>
    public DesignId Design { get; private set; } = Designs.Default;

    /// <summary>False: the view never listens to the window's keys (the picker's miniatures). Default true.</summary>
    public bool ListensToKeys
    {
        get => listensToKeys;
        set
        {
            listensToKeys = value;
            if (!value) DetachKeys();
            else if (IsLoaded) AttachKeys();
        }
    }

    /// <summary>
    /// The store the saved codes live in and, when given, the one the drafts live in (without it the drafts stay in
    /// memory, never written: the picker's miniatures, the render harness). Set once at startup, before the first trial
    /// render.
    /// </summary>
    public void Bind(AnswerStore answers, DraftStore? drafts = null)
    {
        store = answers;
        if (drafts is not null) section.Drafts = drafts;
    }

    /// <summary>
    /// Lets the view go when its shell is replaced (<see cref="ShellView.Release"/>): the code section stops following the shared
    /// store and drafts, and the view stops listening to the window's keys. The view is not shown again.
    /// </summary>
    public void Release()
    {
        section.Release();
        ListensToKeys = false;
    }

    /// <summary>
    /// Connects the vote row under a community code (spec B): <paramref name="votesShow"/> tells whether the vote row
    /// may show now (the gate is open and the session is a contributor), <paramref name="vote"/> takes a press as (trial,
    /// seed, the shown code, the pressed vote). Without it the row never shows (the picker's miniatures). See <see cref="CodeSection.UseVotes"/>.
    /// </summary>
    public void UseVotes(Func<bool> votesShow, Action<string, string, string, CodeVote> vote) => section.UseVotes(votesShow, vote);

    /// <summary>
    /// Switches to <paramref name="design"/> at once: the new layout shows the last card or scene text, and the code
    /// section's parts move into it. Never restarts the code section, so typed input, Düzelt and an error line stay.
    /// An unknown value means the default design. Under Modern the design is only kept (Ruling: the id keeps Outlast's
    /// design): the one <see cref="ModernLayout"/> stays.
    /// </summary>
    public void SetDesign(DesignId design)
    {
        if (!Designs.All.Contains(design)) design = Designs.Default;
        if (design == Design) return;
        if (!modern) Replace(CreateLayout(design));
        Design = design;
    }

    /// <summary>
    /// Re-texts the view in the active language the way a design switch redraws it: the code section and the last trial
    /// buttons are re-texted in place, the card and the strip are built again from what they were built from, and the
    /// active design's layout is created anew and shows them. Typed input, Düzelt and an error line stay.
    /// </summary>
    public void ApplyLanguage()
    {
        buttons.ApplyLanguage();
        refEntry.ApplyLanguage();
        section.ApplyLanguage();
        if (cardInput is { } input) lastCard = CardFor(input.State, input.Network, input.Time);
        // lineTrial is set exactly while lastLine describes it; the strip was built at timeNow.
        if (lineTrial is { } line && store is { } answers) lastLine = LineOf(line, answers, timeNow);
        Replace(CreateLayout(Design));
    }

    // Puts next in place of the active layout, showing what the active one shows (the scene text read afresh).
    void Replace(ILiveLayout next)
    {
        if (layout.ShowsTrial && lastCard is { } card) next.ShowTrial(card, lastDifficulty, backShown ? buttons.Lend(buttons.Back, next.Code.Look) : null, LendRef(card, next));
        else if (layout.ShowsScene && lastScene is { } scene) next.ShowScene(scene.Text ?? "", lastLine, buttons.Lend(buttons.Open, next.Code.Look));
        else next.ShowNothing();
        layout = Install(next);
        DrawSummary();
    }

    /// <summary>
    /// Cheap to call every tick. Scene text is redrawn only when it or the last trial's strip changes; the trial card
    /// only when a value changes (in practice the elapsed time); the code section only when the code key is new.
    /// <paramref name="last"/> is the last trial that stopped (null: none yet); it shows only with a scene text.
    /// </summary>
    public void Render(LiveContent content, TrialState? state = null, NetworkInfo? network = null, DateTime? now = null,
        LastTrial? last = null)
    {
        RenderView(content, state, network, now, last);
        CheckSnapshot();
    }

    void RenderView(LiveContent content, TrialState? state, NetworkInfo? network, DateTime? now, LastTrial? last)
    {
        var time = now ?? DateTime.Now;
        EnsureKeyTarget();
        if (content.Kind == LiveKind.Trial && state is { Active: true, TrialId: { } trialId } && store is { } answers)
        {
            // A live trial always takes over, and its code key is new even when it equals the last trial's.
            if (viewing is not null)
            {
                viewing = null;
                gate.Reset();
            }
            RenderTrial(content, state, network ?? NetworkInfo.Unknown, time, trialId, answers);
            return;
        }

        // An unreadable poll changes nothing: whatever is shown (trial view or scene text) stays, typed code is kept.
        var shown = layout.ShowsTrial || layout.ShowsScene;
        if (CodeKeyGate.HoldsView(shown, content.Kind)) return;

        sceneNow = content;
        lastNow = last;
        timeNow = time;
        // Scene changes never close the last trial view (only Geri or a live trial do); it follows the store only.
        if (viewing is not null)
        {
            section.SetRun(viewing.State.Mirrored, viewing.State.Players);
            section.Sync();
            return;
        }
        RenderScene(content, last, time);
    }

    /// <summary>
    /// Opens the last trial view on the trial the strip shows: its frozen card and a fresh code section for its
    /// (trial, seed), or without a seed its run's notepad. What the strip's <c>Son imtihanı gör</c> button does.
    /// </summary>
    void OpenLastTrial()
    {
        if (viewing is not null || !layout.ShowsScene || store is not { } answers) return;
        if (lineTrial is not { State.TrialId: { } trialId } last) return;
        viewing = last;
        refEntry.Close();
        ShowCard(last.State, last.Network, timeNow, back: true);
        // The gate holds no live key while the view is open, so the next live trial starts its own entry.
        gate.Reset();
        section.SetRun(last.State.Mirrored, last.State.Players);
        section.Show(trialId, last.State.Seed, last.State.RunKey, last.State.Difficulty, answers);
        CheckSnapshot();
    }

    /// <summary>Closes the last trial view and shows the newest scene text with its strip. What <c>Geri</c> does.</summary>
    void CloseLastTrial()
    {
        if (viewing is null) return;
        viewing = null;
        refEntry.Close();
        if (sceneNow is { } content) RenderScene(content, lastNow, timeNow);
        CheckSnapshot();
    }

    void RenderScene(LiveContent content, LastTrial? last, DateTime now)
    {
        // Leaving the trial view for a scene: the next trial view starts its entry from scratch, even for the same key.
        gate.Reset();
        if (refEntry.IsOpen) refEntry.Close();
        lastCard = null;
        cardInput = null;
        backShown = false;
        var line = content.Kind == LiveKind.SceneText && last is not null && store is { } answers
            ? LineOf(last, answers, now)
            : null;
        // The button opens the newest run even when its strip reads the same (the same trial and seed again).
        lineTrial = line is null ? null : last;
        if (content == lastScene && line == lastLine && !layout.ShowsTrial) return;
        lastScene = content;
        lastLine = line;
        if (content.Kind == LiveKind.SceneText) layout.ShowScene(content.Text ?? "", line, buttons.Lend(buttons.Open, layout.Code.Look));
        else layout.ShowNothing();
    }

    void RenderTrial(LiveContent content, TrialState state, NetworkInfo network, DateTime now, string trialId, AnswerStore answers)
    {
        ShowCard(state, network, now, back: false);

        // The run's facts first (they can arrive after the key); a new key resets the entry and hides the error, the
        // same key never touches the input.
        section.SetRun(state.Mirrored, state.Players);
        if (gate.Changed(content.CodeKey))
        {
            refEntry.Close();
            section.Show(trialId, state.Seed, state.RunKey, state.Difficulty, answers);
        }
        else section.Sync();
    }

    void ShowCard(TrialState state, NetworkInfo network, DateTime time, bool back)
    {
        var card = CardFor(state, network, time);
        lastScene = null;
        lastLine = null;
        lineTrial = null;
        cardInput = (state, network, time);
        if (card == lastCard && back == backShown && layout.ShowsTrial) return;
        lastCard = card;
        lastDifficulty = state.Difficulty;
        backShown = back;
        layout.ShowTrial(card, state.Difficulty, back ? buttons.Lend(buttons.Back, layout.Code.Look) : null, LendRef(card, layout));
    }

    // The REF field opened, took a digit or closed: the layout draws the same card again (it reads the field's state to make
    // room in the seed row).
    void RedrawTrial()
    {
        if (layout.ShowsTrial && lastCard is { } card)
            layout.ShowTrial(card, lastDifficulty, backShown ? buttons.Lend(buttons.Back, layout.Code.Look) : null, LendRef(card, layout));
    }

    // The REF entry for a card that takes one (a seedless run of a code trial), in the layout's look; null otherwise, so the
    // seed row is as without this feature.
    ILiveLayout? refHostedBy;   // the layout whose host last received the REF view (a scene leaves it there)

    FrameworkElement? LendRef(TrialCard card, ILiveLayout into)
    {
        if (!card.RefEditable)
        {
            // The run turned escalation (its variator line came after the stage info) while the field was open: a hidden open
            // field would keep taking every key.
            if (refEntry.IsOpen) refEntry.Close();
            return null;
        }
        refEntry.SetSeed(card.Seed ?? "???");
        refEntry.SetLook(into.Code.Look);
        // The tick of a running card draws it again every second: the view stays where it sits (no detach and re-attach), unless
        // another layout is taking it over.
        if (ReferenceEquals(refHostedBy, into) && refEntry.IsHosted) return refEntry.View;
        refHostedBy = into;
        return refEntry.Lend();
    }

    // The strip of a last trial; a seedless run that saved a code of its own (no REF seed to find it by) shows that code's line.
    LastTrialLine LineOf(LastTrial last, AnswerStore answers, DateTime now)
    {
        var shown = WithRef(last);
        var saved = shown.State.Seed is null && section.Runs.SavedFor(last.State.RunKey) is { } remembered ? answers.Own.Find(remembered) : null;
        return LastTrialLine.For(shown, answers.Table, now, saved);
    }

    // What the strip of a last trial shows: its REF seed when the player typed one for that run (R14). The REF seed goes into
    // this copy only, never into a state that reaches the code key gate or CodeSection.Show (it would change the run key).
    LastTrial WithRef(LastTrial last) =>
        last.State.Seed is null && section.Runs.SeedFor(last.State.RunKey) is { } seed
            ? last with { State = last.State with { Seed = seed } }
            : last;

    // The trial card; a seedless run of a code trial keeps its seed row (spec 2026-12-18-seedless-codes, R1): ??? with the
    // candidates' count while several fit, the code's seed and #n when one is left, else ??? and "seed yok" (TrialCard.ForSeedless).
    // Only the candidates of this very run count: the card is built before the section shows a new run, and the section's
    // CandidatesChanged redraws it once it does. With a typed REF number the card shows its seed (a copy of the state carries it
    // here only, R14). RefEditable: the seed row holds the REF entry.
    TrialCard CardFor(TrialState state, NetworkInfo network, DateTime time)
    {
        var refSeed = state.Seed is null ? section.Runs.SeedFor(state.RunKey) : null;
        var card = refSeed is null
            ? TrialCard.From(state, network, time).ForSeedless(state.TrialId!, section.RunKey == state.RunKey ? section.Candidates : null)
            : TrialCard.From(state with { Seed = refSeed }, network, time);
        return card with { RefEditable = TrialCard.TakesRef(state) };
    }

    // The section's candidates changed between ticks (a piece entered, a codes sync): the shown trial card follows at once.
    void RefreshCard()
    {
        if (cardInput is { } input && layout.ShowsTrial) ShowCard(input.State, input.Network, input.Time, backShown);
    }

    ILiveLayout Install(ILiveLayout next)
    {
        LayoutHost.Children.Clear();
        LayoutHost.Children.Add(next.View);
        section.UseLayout(next.Code);
        // A design or language switch under a bar or in a larger live page keeps the scale (it is on LayoutHost) and may need no
        // new measure here; the new layout's page gives way in the room it is in.
        UseFullPage(PageGivesWay(next.View, LayoutScale) ? next : null);
        next.ReachLeft(LayoutScale < 1 ? leftRoom : 0);
        return next;
    }

    // The layout of <design>; under Modern the one ModernLayout, whatever the design.
    ILiveLayout CreateLayout(DesignId design) => modern ? new ModernLayout() : design switch
    {
        DesignId.Design6 => new Design6Layout(),
        DesignId.Design7 => new Design7Layout(),
        _ => new Design5Layout(),
    };

    // The window's key presses go to the code section while this tab is showing. The window is only listened to,
    // never focused or activated from here.
    void AttachKeys()
    {
        DetachKeys();
        if (!listensToKeys) return;
        keyWindow = Window.GetWindow(this);
        if (keyWindow is not null)
        {
            keyWindow.PreviewKeyDown += OnWindowKey;
            keyWindow.PreviewLostKeyboardFocus += OnWindowLostFocus;
        }
    }

    // Keyboard focus left the window's tree (the focused box collapsed, left the page or was taken out): the window keeps a key
    // target, or its PreviewKeyDown never runs again and the physical keyboard goes dead while the mouse still works.
    void OnWindowLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is not null || keyWindow is not { } window) return;
        window.Dispatcher.BeginInvoke(DispatcherPriority.Input, EnsureKeyTarget);
    }

    /// <summary>
    /// Puts the keyboard focus back on the window when the active window has no keyboard target (nothing focused). Never while
    /// the window is inactive (another app, a message box). Called from the focus loss and on every tick. True when it did.
    /// </summary>
    public bool EnsureKeyTarget()
    {
        if (!listensToKeys || keyWindow is not { IsActive: true } window || Keyboard.FocusedElement is not null) return false;
        Keyboard.Focus(window);
        return true;
    }

    void DetachKeys()
    {
        if (keyWindow is not null)
        {
            keyWindow.PreviewKeyDown -= OnWindowKey;
            keyWindow.PreviewLostKeyboardFocus -= OnWindowLostFocus;
        }
        keyWindow = null;
    }

    void OnWindowKey(object sender, KeyEventArgs e)
    {
        if (IsVisible && TakesWindowKey(e.Key, e.IsRepeat, Keyboard.FocusedElement)) e.Handled = true;
    }

    /// <summary>
    /// The window's key path for one key down (<paramref name="repeat"/>: a held key's auto-repeat) while <paramref name="focused"/> has
    /// the keyboard: true when the path takes the key, so the focused element never sees it. Enter or Space on a button outside this view
    /// is left to that button (<see cref="LeavesKey"/>); any other key goes to <see cref="HandleKey"/>. A held Enter that saves nothing
    /// (a save takes a fresh press) is still taken while the layout shows a trial, so a button in this view the mouse focused (Temizle,
    /// a pick) is not clicked once per repeat.
    /// </summary>
    public bool TakesWindowKey(Key key, bool repeat, object? focused) =>
        !LeavesKey(key, focused) && (HandleKey(key, repeat) || repeat && key == Key.Enter && layout.ShowsTrial);

    /// <summary>
    /// True when the window's key path leaves <paramref name="key"/> to the focused element: Enter or Space while
    /// <paramref name="focused"/> is a button outside this view (a rail item a keyboard user moved to opens its page and the
    /// key never reaches the code section). Any other key or focus goes the usual way.
    /// </summary>
    public bool LeavesKey(Key key, object? focused) =>
        key is Key.Enter or Key.Space && focused is ButtonBase button && !IsAncestorOf(button);

    /// <summary>
    /// A key of the window (what the window's key path calls; <paramref name="repeat"/>: the auto-repeat of a held key). False
    /// unless the layout shows a trial, and for a held Enter: a save (or a REF) takes a fresh press, so an Enter held on the
    /// rail's Canlı durum item, which hands the keyboard to the window, saves nothing. An open REF field takes every other
    /// key; else the code section handles the key (held digits and Backspace type as before).
    /// </summary>
    public bool HandleKey(Key key, bool repeat = false)
    {
        var taken = TakeKey(key, repeat);
        CheckSnapshot();
        return taken;
    }

    bool TakeKey(Key key, bool repeat)
    {
        if (!layout.ShowsTrial || repeat && key == Key.Enter) return false;
        // The window's path is the only place that reads the keyboard's modifiers; quick entry's passes none.
        var modifiers = Keyboard.Modifiers;
        if (refEntry.IsOpen) return refEntry.HandleKey(key, modifiers);
        return section.HandleKey(key, modifiers);
    }

    /// <summary>
    /// A key of quick entry (a system-wide hotkey while the game is in front): false unless the layout shows a trial. An open REF
    /// field takes it; else the code section does. No modifiers are read and the focus never moves.
    /// </summary>
    public bool HandleQuickKey(Key key)
    {
        var taken = layout.ShowsTrial && (refEntry.IsOpen ? refEntry.HandleKey(key, ModifierKeys.None) : section.HandleQuickKey(key));
        CheckSnapshot();
        return taken;
    }

    /// <summary>
    /// Opens a REF field without moving the focus: the shown run's own when its card takes one (the end screen of a seedless run),
    /// else the last trial view on a seedless last trial and its field (what Son imtihanı gör and the seed button do, from a
    /// hotkey), or just the field when that view is already open (F1 again after Esc or an accepted REF). False when there is no
    /// card or last trial that takes a REF.
    /// </summary>
    public bool OpenRef()
    {
        if (viewing is null && layout.ShowsTrial && lastCard is { RefEditable: true })
        {
            refEntry.Open(focusWindow: false);
            return refEntry.IsOpen;
        }
        var last = viewing ?? lineTrial;
        if (last is null || !TrialCard.TakesRef(last.State)) return false;
        if (viewing is null) OpenLastTrial();
        if (viewing is null || !layout.ShowsTrial) return false;
        refEntry.Open(focusWindow: false);
        return refEntry.IsOpen;
    }
}
