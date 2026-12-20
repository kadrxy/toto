namespace TrialsOverlay.Core;

/// <summary>
/// The island's short-lived card, as plain <see cref="DateTime"/> arithmetic on the tick clock: the saved card
/// (<see cref="SavedFor"/> after a save). The trial start card is no timer: <see cref="ShowsStart"/> is a pure function of the state.
/// </summary>
public sealed class IslandTimers
{
    public static readonly TimeSpan SavedFor = TimeSpan.FromSeconds(2);

    /// <summary>How long a Found or Candidates card stays expanded before the island folds to the Compact pill.</summary>
    public static readonly TimeSpan ExpandFor = TimeSpan.FromSeconds(8);

    string? expandRun;
    string? expandKey;
    DateTime expandUntil = DateTime.MinValue;

    /// <summary>
    /// True while the expanded card of <paramref name="contentKey"/> (<see cref="IslandModel.ExpandKey"/>: the found code, or the
    /// candidate codes) may show in <paramref name="runKey"/>: from when the content first shows, for <see cref="ExpandFor"/>. The same
    /// content never expands again (the card folds for good); other content or a new run expands anew.
    /// </summary>
    public bool Expanded(string? runKey, string contentKey, DateTime now)
    {
        if (runKey != expandRun)
        {
            expandRun = runKey;
            expandKey = null;
        }
        if (contentKey != expandKey)
        {
            expandKey = contentKey;
            expandUntil = now + ExpandFor;
        }
        return now < expandUntil;
    }

    AnswerEntry? saved;
    DateTime savedUntil = DateTime.MinValue;

    /// <summary>
    /// The start card shows for the whole pre-start phase of a run: the run is known (active, with a trial id, e.g. after the
    /// stage info) and its clock has not started (the StageStarted phase from StageReady starts it). A run first seen with its clock
    /// running, or one that already ended, shows none; a run that leaves before the clock starts is no longer active. A run that
    /// joined in progress has no clock by design (<see cref="TrialState.NoClock"/>): it is not pre-start and shows no card.
    /// </summary>
    public static bool ShowsStart(TrialState state) => state.Active && state.TrialId is not null && state.StartedAt is null && !state.NoClock;

    public void NoteSaved(AnswerEntry entry, DateTime now)
    {
        saved = entry;
        savedUntil = now + SavedFor;
    }

    public AnswerEntry? SavedShown(DateTime now) => now < savedUntil ? saved : null;
}
