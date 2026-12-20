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
    /// Reads new lines; true when <see cref="State"/>, <see cref="Network"/> or <see cref="LastTrial"/> changed
    /// (reference inequality).
    /// </summary>
    public bool Poll()
    {
        var before = State;
        var networkBefore = Network;
        var lastBefore = LastTrial;
        var result = tailer.Poll();
        CaughtUp = result.CaughtUp;
        if (result.Rotated)
        {
            LastTrial = LastTrialRules.CaptureAtRotation(LastTrial, State, Network);
            State = TrialState.Inactive;
            Network = NetworkInfo.Unknown;
            Scene = GameScene.Starting;
            scoring.Clear();
        }
        foreach (var line in result.Lines)
            if (LogParser.Parse(line) is { } e)
            {
                if (e is LocalPlayerEvent { Player: var player } && player != LocalPlayer) LocalPlayer = player;
                LastTrial = LastTrialRules.Capture(LastTrial, State, e, Network);
                State = State.Apply(e);
                if (e is ScoringStartEvent started) { if (State.Active && string.Equals(State.TrialId, started.TrialId, StringComparison.OrdinalIgnoreCase)) scoring.Start(started); else scoring.Clear(); }
                else if (e is MapLoadEvent or GameExitEvent or StageInfoEvent) scoring.Clear();
                else if (scoring.Add(e)) State = State.WithResult(scoring.For(LocalPlayer?.ProfileId));
                Network = Network.Apply(e);
                Scene = Scene.Apply(e);
            }
        return !ReferenceEquals(before, State) || !ReferenceEquals(networkBefore, Network)
            || !ReferenceEquals(lastBefore, LastTrial);
    }
}
