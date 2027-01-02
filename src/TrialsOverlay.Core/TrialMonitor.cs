namespace TrialsOverlay.Core;

/// <summary>Feeds new log lines from a tailer into the trial state.</summary>
public sealed class TrialMonitor
{
    readonly LogTailer tailer;
    readonly ScoringTally scoring = new();

    /// <param name="tailer">The log.</param>
    public TrialMonitor(LogTailer tailer) => this.tailer = tailer;

    public TrialState State { get; private set; } = TrialState.Inactive;

    public NetworkInfo Network { get; private set; } = NetworkInfo.Unknown;

    public GameScene Scene { get; private set; } = GameScene.Starting;

    /// <summary>
    /// Everyone's result of the last scoring block of a running trial, null until one had a player. Kept through map loads and a
    /// log rotation, so it is <see cref="LastTrial"/>'s: the next such block replaces it, and a run that ends without one clears it.
    /// Never written anywhere.
    /// </summary>
    public MatchSummary? Summary { get; private set; }

    // The active run had its block; false again once that run is LastTrial.
    bool summarized;

    // The stage of each trial in an Escalation run, as a status in the log told it last, and when. The statuses are the friends' and the
    // group's (the player's own is not among them), so one counts for the running trial only near its start (Near): a later one is another run's.
    readonly Dictionary<string, (int Stage, DateTime? At)> stages = new(StringComparer.OrdinalIgnoreCase);
    // The stage after the one just won; the lobby ends the run. For a player without friends around, whose stage no status tells.
    int? nextStage;

    // The group's status comes 14 seconds before the run's first line at the earliest and 16 after it (41 runs of the owner's logs, 2026-12-30).
    static bool Near(DateTime? at, DateTime? start) => at is null || start is null || (at.Value - start.Value).Duration() <= TimeSpan.FromMinutes(1);

    // The running trial's stage at its first line, and the next one once it is won.
    void SetStage(LogEvent e)
    {
        if (e is MapLoadEvent { Kind: MapKind.Lobby } or GameExitEvent) nextStage = null;
        if (e is StageInfoEvent)
        {
            if (State is { Active: true, TrialId: { } trial } && XpRules.IsEscalation(program))
                State = State with { EscalationStage = stages.TryGetValue(trial, out var told) && Near(told.At, State.RunStart) ? told.Stage : nextStage };
            nextStage = null;
        }
        if (State is { Active: true, Outcome: TrialOutcome.Success, EscalationStage: { } won }) nextStage = won + 1;
    }

    // A status: the running trial takes it near its start.
    void Told(EscalationStageEvent e)
    {
        stages[e.TrialId] = (e.Stage, e.Time);
        if (State.Active && XpRules.IsEscalation(program) && State.EscalationStage != e.Stage && Near(e.Time, State.RunStart)
            && string.Equals(State.TrialId, e.TrialId, StringComparison.OrdinalIgnoreCase)) State = State with { EscalationStage = e.Stage };
    }

    readonly List<ProgressMatch> matches = [];
    string program = "";
    // The scoring block read last still has to become a match (its end is the next other line).
    bool blockOpen;
    DateTime? blockTime;
    // The game's prestige page was the menu page opened last: its reward right after it is the next prestige, any other page says it was left.
    bool prestigePage;
    // The running trial's block told no XP: it becomes a match once the run is over, should no better block come.
    ProgressMatch? unknown;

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

    /// <summary>The matches (completed trials, Rebirths, prestiges, unknown ones) read since the last call, oldest first. A run may come twice (the game may write its block again).</summary>
    public IReadOnlyList<ProgressMatch> TakeMatches()
    {
        if (matches.Count == 0) return Array.Empty<ProgressMatch>();
        var taken = matches.ToArray();
        matches.Clear();
        return taken;
    }

    /// <summary>Nothing more comes (a log read to its end that nobody writes): a block at the very end counts too.</summary>
    public void EndOfLog()
    {
        Settle();
        SettleUnknown();
    }

    void Opened(MenuPageEvent opened)
    {
        if (prestigePage && opened is { Page: "RewardMenu", Time: { } at })
        {
            Settle();
            matches.Add(ProgressMatch.NextPrestige(at));
        }
        prestigePage = opened.Page == "PrestigeMenu";
        // The trial's block is written before its result page opens: it counts now, not with the next thing the log tells.
        if (opened.Page == "ExperimentResultScreen") Settle();
    }

    // The block is whole: the local player's completed trial.
    void Settle()
    {
        if (!blockOpen) return;
        blockOpen = false;
        if (State is not { Active: true, RunStart: { } run, TrialId: { } trial }) return;
        var xp = State.Result?.Xp;
        var rebirth = XpRules.IsRebirthTrial(trial) && scoring.Completed(LocalPlayer?.ProfileId);
        var match = new ProgressMatch(run, blockTime ?? run, TrialCatalog.CanonicalId(trial) ?? trial, State.Difficulty ?? "", XpRules.IsEscalation(program), xp,
            MinutesTo(blockTime), xp is null && !rebirth);
        unknown = match.Unknown ? match : null;
        if (!match.Unknown) matches.Add(match);
    }

    void SettleUnknown()
    {
        if (unknown is { } match) matches.Add(match);
        unknown = null;
    }

    double? MinutesTo(DateTime? end) => State.StartedAt is { } start && end is { } at && at > start ? (at - start).TotalMinutes : null;

    /// <summary>The trial the player entered last, of those the XP rules can count; null until the log told one.</summary>
    public TrialKind? Playing { get; private set; }

    void SetPlaying()
    {
        if (State is { Active: true, TrialId: { } trial, Difficulty: { } difficulty } && XpRules.Pays(program) && !XpRules.IsRebirthTrial(trial)
            && XpRules.Completion(trial, difficulty) is not null)
            Playing = new TrialKind(TrialCatalog.CanonicalId(trial) ?? trial, difficulty, XpRules.IsEscalation(program));
    }

    /// <summary>
    /// Reads new lines; true when <see cref="State"/>, <see cref="Network"/>, <see cref="LastTrial"/> or
    /// <see cref="Summary"/> changed (reference inequality).
    /// </summary>
    public bool Poll()
    {
        var before = State;
        var networkBefore = Network;
        var lastBefore = LastTrial;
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
            // The next run of this trial tells its own stage.
            if (State.TrialId is { } over) stages.Remove(over);
        }
        var result = tailer.Poll();
        CaughtUp = result.CaughtUp;
        if (result.Rotated)
        {
            EndOfLog();
            stages.Clear();
            nextStage = null;
            program = "";
            prestigePage = false;
            Ended(LastTrialRules.CaptureAtRotation(LastTrial, State, Network));
            State = TrialState.Inactive;
            Network = NetworkInfo.Unknown;
            Scene = GameScene.Starting;
            scoring.Clear();
        }
        foreach (var line in result.Lines)
        {
            if (LogParser.Parse(line) is { } e)
            {
                if (e is EscalationStageEvent stage)
                {
                    Told(stage);
                    continue;
                }
                if (e is MenuPageEvent page)
                {
                    Opened(page);
                    continue;
                }
                if (e is LocalPlayerEvent { Player: var player } && player != LocalPlayer) LocalPlayer = player;
                if (e is not (ScoringPlayerEvent or ScoringItemEvent or ScoringRoundEvent or LocalPlayerEvent)) Settle();
                if (e is StageInfoEvent info) program = info.ProgramId;
                if (e is RebirthEvent { Time: { } reborn } && program == XpRules.RebirthProgram && State is { Active: true, RunStart: { } start, TrialId: { } done })
                    matches.Add(new ProgressMatch(start, reborn, done, State.Difficulty ?? "", false, null, MinutesTo(reborn)));
                Ended(LastTrialRules.Capture(LastTrial, State, e, Network));
                State = State.Apply(e);
                if (e is StageInfoEvent) SetPlaying();
                SetStage(e);
                if (unknown is { } open && !(State.Active && State.RunStart == open.Run)) SettleUnknown();
                if (e is ScoringStartEvent or MapLoadEvent or GameExitEvent or StageInfoEvent) Summarize();
                if (e is ScoringStartEvent started) { if (State.Active && string.Equals(State.TrialId, started.TrialId, StringComparison.OrdinalIgnoreCase)) scoring.Start(started); else scoring.Clear(); }
                else if (e is MapLoadEvent or GameExitEvent or StageInfoEvent) scoring.Clear();
                else if (scoring.Add(e))
                {
                    scored = blockOpen = true;
                    blockTime = e.Time ?? blockTime;
                    State = State.WithResult(scoring.For(LocalPlayer?.ProfileId, State.Difficulty, State.EscalationStage));
                }
                Network = Network.Apply(e);
                Scene = Scene.Apply(e);
            }
        }
        Summarize();
        return !ReferenceEquals(before, State) || !ReferenceEquals(networkBefore, Network)
            || !ReferenceEquals(lastBefore, LastTrial)
            || !ReferenceEquals(summaryBefore, Summary);
    }
}
