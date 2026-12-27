namespace TrialsOverlay.Core;

/// <summary>When the island shows its start card: a pure function of the state, no timer.</summary>
public static class IslandTimers
{
    /// <summary>
    /// The start card shows for the whole pre-start phase of a run: the run is known (active, with a trial id, e.g. after the
    /// stage info) and its clock has not started (the StageStarted phase from StageReady starts it). A run first seen with its clock
    /// running, or one that already ended, shows none; a run that leaves before the clock starts is no longer active. A run that
    /// joined in progress has no clock by design (<see cref="TrialState.NoClock"/>): it is not pre-start and shows no card.
    /// </summary>
    public static bool ShowsStart(TrialState state) => state.Active && state.TrialId is not null && state.StartedAt is null && !state.NoClock;
}
