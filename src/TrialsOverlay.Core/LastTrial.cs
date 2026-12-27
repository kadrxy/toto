namespace TrialsOverlay.Core;

/// <summary>
/// The last trial that stopped being the running one, frozen at that moment: <see cref="State"/> has its
/// <see cref="TrialState.EndedAt"/> set (so its time no longer runs), <see cref="Network"/> is the region and ping
/// known then. Lives in memory only.
/// </summary>
public sealed record LastTrial(TrialState State, NetworkInfo Network);

public static class LastTrialRules
{
    /// <summary>
    /// Called with the state <paramref name="before"/> <paramref name="e"/> is applied. Returns a new last trial when
    /// an active run stops being the running one, on exactly the paths where <see cref="TrialState.Apply"/> leaves it
    /// or starts a new run: a map load, the game exiting, a new stage info (always a new run),
    /// or a stage ready for another trial. Otherwise returns <paramref name="last"/> unchanged.
    /// </summary>
    public static LastTrial? Capture(LastTrial? last, TrialState before, LogEvent e, NetworkInfo network)
    {
        if (!before.Active) return last;
        var ends = e switch
        {
            MapLoadEvent or GameExitEvent or StageInfoEvent => true,
            StageReadyEvent r => r.TrialId != before.TrialId,
            _ => false,
        };
        if (!ends) return last;
        // The trial's own end phase when it has one, else the moment the log left it, else its start.
        return new LastTrial(before with { EndedAt = before.EndedAt ?? e.Time ?? before.StartedAt, Ending = false }, network);
    }

    /// <summary>
    /// Called with the state <paramref name="before"/> a log rotation resets it. A run still active then was cut off
    /// without an exit line (the game crashed), so it ends like a game exit whose time is unknown: at its end phase
    /// when it has one, else at its start. Otherwise returns <paramref name="last"/> unchanged.
    /// </summary>
    public static LastTrial? CaptureAtRotation(LastTrial? last, TrialState before, NetworkInfo network) =>
        Capture(last, before, new GameExitEvent(null), network);
}

/// <summary>The strip under the scene text: the trial's title.</summary>
public sealed record LastTrialLine(string Summary)
{
    public static LastTrialLine For(LastTrial last, DateTime now) => new(TrialCard.From(last.State, last.Network, now).Title);
}
