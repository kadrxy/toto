using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Canlı durum tab: scene text (with the last trial's strip under it), or the trial card with its code section,
/// drawn by the active design's layout. The trial card is the live trial, or the last trial when the player opened it
/// from the strip. The logic (what to show, the code key gate, the keys) lives here and in <see cref="CodeSection"/>,
/// once for every design.
/// </summary>
public partial class LiveView : UserControl
{
    readonly CodeKeyGate gate = new();
    readonly CodeSection section;
    readonly LastTrialButtons buttons;
    ILiveLayout layout;
    ILiveLayout? fullPage;     // the layout drawn scaled under a bar, whose page FullPageHost stands in for (UseFullPage)
    double leftRoom;           // the room left of the scaled layout in a page no wider than it (MeasureOverride), else 0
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
    Window? keyWindow;
    bool listensToKeys = true;

    public LiveView()
    {
        InitializeComponent();
        section = new CodeSection(this);
        buttons = new LastTrialButtons(this, OpenLastTrial, CloseLastTrial);
        layout = Install(CreateLayout(Design));
        Loaded += (_, _) => AttachKeys();
        Unloaded += (_, _) => DetachKeys();
    }

    /// <summary>The code section, so a harness can drive it.</summary>
    public CodeSection Code => section;

    /// <summary>The scale the design's layout is drawn at: 1 when it fits the page, less under the bars (final review M3).</summary>
    public double LayoutScale => LayoutHost.LayoutTransform is ScaleTransform scale ? scale.ScaleX : 1;

    // The design's layout has a fixed size (1120 x 684, the page under the title bar). The update or consent bar above the
    // page leaves less: the layout then scales down to the room, uniformly and never up (LiveFit), and when it fits it is
    // drawn untouched (no transform), so every page without a bar keeps its pixels (final review M3, review S2d-r2 I1).
    // Scaled, only its content shrinks: its page goes full size behind it (UseFullPage).
    protected override Size MeasureOverride(Size constraint)
    {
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
        UseFullPage(scale < 1 ? layout : null);
        // The scaled layout is centred: in a page no wider than it (the normal window) the room at each side, in its own
        // units, lets design 6's info column still reach the page's left edge. A wider (maximized) page keeps it floating.
        leftRoom = view is not null && scale < 1 && constraint.Width <= view.Width + 0.5
            ? Math.Max(0, (constraint.Width / scale - view.Width) / 2)
            : 0;
        layout.ReachLeft(leftRoom);
        return base.MeasureOverride(constraint);
    }

    // A scaled layout's own page would shrink with it and leave strips of the shell's page art at the page's edges (the
    // owner's report, 2026-12-08). So while <scaled> is the active layout drawn scaled, its own page is hidden and the
    // page is drawn behind it over the whole live page: its full page copy (design 7's desk), or none where the shell's
    // page art is the design's page (designs 5 and 6). Null: the layout fits, its own page shows and the host is empty.
    void UseFullPage(ILiveLayout? scaled)
    {
        if (ReferenceEquals(scaled, fullPage)) return;
        fullPage?.ShowPage(true);
        fullPage = scaled;
        FullPageHost.Child = scaled?.CreateFullPage();
        scaled?.ShowPage(false);
    }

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
    /// Connects the vote row under a community code (spec B): <paramref name="gateOpen"/> tells whether the online gate
    /// is open now, <paramref name="vote"/> takes a press as (trial, seed, the shown code, the pressed vote). Without it
    /// the row never shows (the picker's miniatures). See <see cref="CodeSection.UseVotes"/>.
    /// </summary>
    public void UseVotes(Func<bool> gateOpen, Action<string, string, string, CodeVote> vote) => section.UseVotes(gateOpen, vote);

    /// <summary>
    /// Switches to <paramref name="design"/> at once: the new layout shows the last card or scene text, and the code
    /// section's parts move into it. Never restarts the code section, so typed input, Düzelt and an error line stay.
    /// An unknown value means the default design.
    /// </summary>
    public void SetDesign(DesignId design)
    {
        if (!Designs.All.Contains(design)) design = Designs.Default;
        if (design == Design) return;
        Replace(CreateLayout(design));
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
        section.ApplyLanguage();
        if (cardInput is { } input) lastCard = TrialCard.From(input.State, input.Network, input.Time);
        // lineTrial is set exactly while lastLine describes it; the strip was built at timeNow.
        if (lineTrial is { } line && store is { } answers) lastLine = LastTrialLine.For(line, answers.Table, timeNow);
        Replace(CreateLayout(Design));
    }

    // Puts next in place of the active layout, showing what the active one shows (the scene text read afresh).
    void Replace(ILiveLayout next)
    {
        if (layout.ShowsTrial && lastCard is { } card) next.ShowTrial(card, lastDifficulty, backShown ? buttons.Lend(buttons.Back) : null);
        else if (layout.ShowsScene && lastScene is { } scene) next.ShowScene(scene.Text ?? "", lastLine, buttons.Lend(buttons.Open));
        else next.ShowNothing();
        layout = Install(next);
    }

    /// <summary>
    /// Cheap to call every tick. Scene text is redrawn only when it or the last trial's strip changes; the trial card
    /// only when a value changes (in practice the elapsed time); the code section only when the code key is new.
    /// <paramref name="last"/> is the last trial that stopped (null: none yet); it shows only with a scene text.
    /// </summary>
    public void Render(LiveContent content, TrialState? state = null, NetworkInfo? network = null, DateTime? now = null,
        LastTrial? last = null)
    {
        var time = now ?? DateTime.Now;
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
        ShowCard(last.State, last.Network, timeNow, back: true);
        // The gate holds no live key while the view is open, so the next live trial starts its own entry.
        gate.Reset();
        section.SetRun(last.State.Mirrored, last.State.Players);
        section.Show(trialId, last.State.Seed, last.State.RunKey, last.State.Difficulty, answers);
    }

    /// <summary>Closes the last trial view and shows the newest scene text with its strip. What <c>Geri</c> does.</summary>
    void CloseLastTrial()
    {
        if (viewing is null) return;
        viewing = null;
        if (sceneNow is { } content) RenderScene(content, lastNow, timeNow);
    }

    void RenderScene(LiveContent content, LastTrial? last, DateTime now)
    {
        // Leaving the trial view for a scene: the next trial view starts its entry from scratch, even for the same key.
        gate.Reset();
        lastCard = null;
        cardInput = null;
        backShown = false;
        var line = content.Kind == LiveKind.SceneText && last is not null && store is { } answers
            ? LastTrialLine.For(last, answers.Table, now)
            : null;
        // The button opens the newest run even when its strip reads the same (the same trial and seed again).
        lineTrial = line is null ? null : last;
        if (content == lastScene && line == lastLine && !layout.ShowsTrial) return;
        lastScene = content;
        lastLine = line;
        if (content.Kind == LiveKind.SceneText) layout.ShowScene(content.Text ?? "", line, buttons.Lend(buttons.Open));
        else layout.ShowNothing();
    }

    void RenderTrial(LiveContent content, TrialState state, NetworkInfo network, DateTime now, string trialId, AnswerStore answers)
    {
        ShowCard(state, network, now, back: false);

        // The run's facts first (they can arrive after the key); a new key resets the entry and hides the error, the
        // same key never touches the input.
        section.SetRun(state.Mirrored, state.Players);
        if (gate.Changed(content.CodeKey)) section.Show(trialId, state.Seed, state.RunKey, state.Difficulty, answers);
        else section.Sync();
    }

    void ShowCard(TrialState state, NetworkInfo network, DateTime time, bool back)
    {
        var card = TrialCard.From(state, network, time);
        lastScene = null;
        lastLine = null;
        lineTrial = null;
        cardInput = (state, network, time);
        if (card == lastCard && back == backShown && layout.ShowsTrial) return;
        lastCard = card;
        lastDifficulty = state.Difficulty;
        backShown = back;
        layout.ShowTrial(card, state.Difficulty, back ? buttons.Lend(buttons.Back) : null);
    }

    ILiveLayout Install(ILiveLayout next)
    {
        LayoutHost.Children.Clear();
        LayoutHost.Children.Add(next.View);
        section.UseLayout(next.Code);
        // A design or language switch under a bar keeps the scale (it is on LayoutHost) and may need no new measure here.
        UseFullPage(LayoutScale < 1 ? next : null);
        next.ReachLeft(LayoutScale < 1 ? leftRoom : 0);
        return next;
    }

    static ILiveLayout CreateLayout(DesignId design) => design switch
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
        if (keyWindow is not null) keyWindow.PreviewKeyDown += OnWindowKey;
    }

    void DetachKeys()
    {
        if (keyWindow is not null) keyWindow.PreviewKeyDown -= OnWindowKey;
        keyWindow = null;
    }

    void OnWindowKey(object sender, KeyEventArgs e)
    {
        if (!IsVisible || !layout.ShowsTrial) return;
        // Typing without a click: the first key of a free-text entry moves focus into the box. The event stays
        // unhandled, so the text input that follows goes to the box.
        section.FocusTypingBox(e.Key);
        if (section.HandleKey(e.Key)) e.Handled = true;
    }
}
