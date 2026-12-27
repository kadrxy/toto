using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// What belongs to the trial on the Canlı durum tab: the player's note for it. The rest of the view is in LiveView.xaml.cs.
/// </summary>
public partial class LiveView
{
    readonly NotePanel note = new();
    NoteBook? notes;
    bool noteShown; // a trial's view is open

    /// <summary>The note field, which moves from design to design as it is.</summary>
    public NotePanel Note => note;

    /// <summary>The notes of the trials. Set once at startup, before the first trial render.</summary>
    public void Bind(NoteBook book)
    {
        notes = book;
        note.Bind(book);
    }

    /// <summary>
    /// Lets the view go when its shell is replaced (<see cref="ShellView.Release"/>): the note is saved, the field stops following the
    /// notes and the view stops listening to the window's keys. The view is not shown again.
    /// </summary>
    public void Release()
    {
        note.Release();
        ListensToKeys = false;
    }

    /// <summary>Saves the note as it stands now (another page, the end of the app); nothing when it is saved already.</summary>
    public void KeepNote() => note.Save();

    // Whether there are notes to show; before Bind the view shows no trial.
    bool Bound => notes is not null;

    /// <summary>The trial being played now, or null (the last trial's view is none).</summary>
    public string? Playing { get; private set; }

    /// <summary>Raised when <see cref="Playing"/> changed.</summary>
    public event Action? PlayingChanged;

    // Leaving the trial view for a scene: the note is saved at once. A scene is drawn on every tick, the first one leaves the trial.
    void LeaveTrial()
    {
        Play(null);
        if (!noteShown) return;
        noteShown = false;
        note.Save();
    }

    // The live trial's note. The same trial again (its card changed, or a new run) leaves the field as it is.
    void ShowRun(TrialState state, string? runKey)
    {
        ShowNote(state);
        Play(state.TrialId);
    }

    // The last trial view: that trial's note.
    void ShowLast(TrialState state) => ShowNote(state);

    void ShowNote(TrialState state)
    {
        noteShown = true;
        note.Show(state.TrialId!);
    }

    void Play(string? trialId)
    {
        if (Playing == trialId) return;
        Playing = trialId;
        PlayingChanged?.Invoke();
    }

    void DrawTrial(ILiveLayout into, TrialCard card) =>
        into.ShowTrial(card, lastDifficulty, backShown ? buttons.Lend(buttons.Back, into.Look) : null);

    static LastTrialLine? LineOf(LastTrial last, DateTime now) => LastTrialLine.For(last, now);

    static TrialCard CardFor(TrialState state, NetworkInfo network, DateTime time) => TrialCard.From(state, network, time);
}
