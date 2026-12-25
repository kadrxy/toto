namespace TrialsOverlay.Core;

/// <summary>Feeds new log lines from a tailer into the trial state.</summary>
public sealed class TrialMonitor
{
    readonly LogTailer tailer;
    readonly ScoringTally scoring = new();

    public TrialMonitor(LogTailer tailer) => this.tailer = tailer;

    public TrialState State { get; private set; } = TrialState.Inactive;

    public NetworkInfo Network { get; private set; } = NetworkInfo.Unknown;

    public GameScene Scene { get; private set; } = GameScene.Starting;

    /// <summary>
    /// The players of the present map (<see cref="MatchRoster"/>). Emptied by a map load, the game exiting and a log rotation, so
    /// other players' names do not outlive their match. Never written anywhere.
    /// </summary>
    public MatchRoster Roster { get; private set; } = MatchRoster.Empty;

    /// <summary>
    /// Everyone's result of the last scoring block of a running trial, null until one had a player. Kept through map loads and a
    /// log rotation, so it is <see cref="LastTrial"/>'s: the next such block replaces it, and a run that ends without one clears it.
    /// Never written anywhere.
    /// </summary>
    public MatchSummary? Summary { get; private set; }

    // The active run had its block; false again once that run is LastTrial.
    bool summarized;

    public bool LogFound => tailer.FileFound;

    /// <summary>False until a poll has reached the end of the log (the tailer reads in capped steps).</summary>
    public bool CaughtUp { get; private set; }

    /// <summary>
    /// The last trial that stopped being the running one (see <see cref="LastTrialRules.Capture"/>), null until one
    /// has. Kept across a log rotation: it is replaced only by the next trial that stops. A run still active at a
    /// rotation (the game crashed) stops there (see <see cref="LastTrialRules.CaptureAtRotation"/>).
    /// </summary>
    public LastTrial? LastTrial { get; private set; }

    /// <summary>
    /// The player on this PC as the last <c>[local] Player Init Replicated</c> line named them (spec D), null until one
    /// has. Kept across a log rotation; a line with the same id and name keeps the same instance. Never written anywhere.
    /// </summary>
    public LocalPlayer? LocalPlayer { get; private set; }

    /// <summary>
    /// Reads new lines; true when <see cref="State"/>, <see cref="Network"/>, <see cref="LastTrial"/>, <see cref="Roster"/> or
    /// <see cref="Summary"/> changed (reference inequality).
    /// </summary>
    public bool Poll()
    {
        var before = State;
        var networkBefore = Network;
        var lastBefore = LastTrial;
        var rosterBefore = Roster;
        var summaryBefore = Summary;
        // The block got a player or a line: the summary is built once, before the tally is cleared or at the end of the poll.
        var scored = false;
        void Summarize()
        {
            if (scored && scoring.Summary(LocalPlayer?.ProfileId) is { } summary)
            {
                Summary = summary;
                summarized = true;
            }
            scored = false;
        }
        void Ended(LastTrial? last)
        {
            if (ReferenceEquals(last, LastTrial)) return;
            Summarize();
            if (!summarized) Summary = null;
            summarized = false;
            LastTrial = last;
        }
        var result = tailer.Poll();
        CaughtUp = result.CaughtUp;
        if (result.Rotated)
        {
            Ended(LastTrialRules.CaptureAtRotation(LastTrial, State, Network));
            State = TrialState.Inactive;
            Network = NetworkInfo.Unknown;
            Scene = GameScene.Starting;
            scoring.Clear();
            Roster = MatchRoster.Empty;
        }
        foreach (var line in result.Lines)
            if (LogParser.Parse(line) is { } e)
            {
                if (e is LocalPlayerEvent { Player: var player } && player != LocalPlayer) LocalPlayer = player;
                Ended(LastTrialRules.Capture(LastTrial, State, e, Network));
                State = State.Apply(e);
                if (e is ScoringStartEvent or MapLoadEvent or GameExitEvent or StageInfoEvent) Summarize();
                if (e is ScoringStartEvent started) { if (State.Active && string.Equals(State.TrialId, started.TrialId, StringComparison.OrdinalIgnoreCase)) scoring.Start(started); else scoring.Clear(); }
                else if (e is MapLoadEvent or GameExitEvent or StageInfoEvent) scoring.Clear();
                else if (scoring.Add(e)) { scored = true; State = State.WithResult(scoring.For(LocalPlayer?.ProfileId)); }
                Network = Network.Apply(e);
                Scene = Scene.Apply(e);
                Roster = Roster.Apply(e);
            }
        Summarize();
        return !ReferenceEquals(before, State) || !ReferenceEquals(networkBefore, Network)
            || !ReferenceEquals(lastBefore, LastTrial) || !ReferenceEquals(rosterBefore, Roster)
            || !ReferenceEquals(summaryBefore, Summary);
    }
}
