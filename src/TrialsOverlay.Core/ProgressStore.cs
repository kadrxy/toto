namespace TrialsOverlay.Core;

/// <summary>
/// İlerleme's data for the app: every change is shown first (<see cref="Changed"/>), then saved; a save error leaves it in memory for the
/// session. A call that changes nothing neither raises nor saves. UI thread only.
/// </summary>
public sealed class ProgressStore
{
    readonly Func<ProgressState, string?> save;
    bool unsaved;
    // What the running log told while the older ones are read for the last trials: a run counted before the update is only here.
    List<ProgressMatch>? waiting = new();

    public ProgressStore(ProgressState initial, Func<ProgressState, string?> save)
    {
        State = initial;
        this.save = save;
    }

    public ProgressState State { get; private set; }

    /// <summary>The level and prestige of the player's stats page, only to fill in the first form; null until the server told them.</summary>
    public (int Prestige, int Level)? Suggested { get; private set; }

    /// <summary>The level went up with the match counted last: the new level, until the next match or an entered level; null otherwise.</summary>
    public (DateTime Run, int Level)? LevelUp { get; private set; }

    /// <summary>Raised after every change. No event: the compiler gives one a lock from System.Threading, which Core does not reference.</summary>
    public Action? Changed { get; set; }

    public void Suggest(int prestige, int level)
    {
        if (level is < 1 or > XpRules.MaxLevel || prestige is < 0 or > 999 || Suggested == (prestige, level)) return;
        Suggested = (prestige, level);
        if (!State.HasLevel) Changed?.Invoke();
    }

    /// <summary>Counts what the log told, oldest first; what was counted before changes nothing.</summary>
    public void Take(IReadOnlyList<ProgressMatch> matches)
    {
        if (!State.RecentRead) waiting?.AddRange(matches);
        var next = State;
        foreach (var match in matches)
        {
            var before = next;
            next = next.With(match);
            if (!ReferenceEquals(before, next)) LevelUp = before.HasLevel && next.Level > before.Level ? (match.Run, next.Level) : null;
        }
        Commit(next);
    }

    /// <summary>The older logs' matches, before anything of the running log.</summary>
    public void TakeHistory(IReadOnlyList<ProgressMatch> matches)
    {
        Take(matches);
        if (!State.HistoryRead) Commit(State with { HistoryRead = true });
    }

    /// <summary>The older logs' matches once more, for the last ones of each kind, with those of the running log: nothing is counted.</summary>
    public void TakeRecent(IReadOnlyList<ProgressMatch> matches, bool whole)
    {
        Commit(State.WithRecent(matches.Concat(waiting ?? new()), whole));
        waiting = null;
    }

    /// <summary>The trial the player entered.</summary>
    public void Play(TrialKind kind)
    {
        if (kind != State.Playing) Commit(State with { Playing = kind });
    }

    public void Enter(int prestige, int level, int xp, int tokens, DateTime now, int eventTokens = 0)
    {
        // The level is the player's own from here on, not what a trial raised.
        LevelUp = null;
        Commit(State.Entered(prestige, level, xp, tokens, now, eventTokens));
    }

    public void Add(int xp, int eventPacks = 0)
    {
        var next = State.Added(xp, eventPacks);
        if (!ReferenceEquals(next, State)) Commit(next);
    }

    /// <summary>Without <paramref name="keep"/> (a button that is held) it is saved with the next change or <see cref="Keep"/>.</summary>
    public void SetGoal(int goal, bool keep = true)
    {
        var next = Math.Clamp(goal, Math.Min(State.Level + 1, XpRules.MaxLevel), XpRules.MaxLevel);
        if (next != State.Goal) Commit(State with { Goal = next }, keep);
    }

    /// <summary>Saves what was changed without saving.</summary>
    public void Keep()
    {
        if (!unsaved) return;
        unsaved = false;
        _ = save(State);
    }

    public void Pick(string trialId, string difficulty, bool escalation) =>
        Commit(State with { Follow = false, PickTrial = trialId, PickDifficulty = difficulty, PickEscalation = escalation });

    /// <summary>The calculator goes with the trial the player enters again.</summary>
    public void Follow()
    {
        if (!State.Follow) Commit(State with { Follow = true });
    }

    public void UseEvents(bool on)
    {
        if (on != State.UseEvents) Commit(State with { UseEvents = on });
    }

    public void UseManual(bool on)
    {
        if (on != State.Manual) Commit(State with { Manual = on });
    }

    public void SetManualXp(int xp)
    {
        var next = Math.Clamp(xp, 0, 99999);
        if (next != State.ManualXp) Commit(State with { ManualXp = next });
    }

    void Commit(ProgressState next, bool keep = true)
    {
        if (ReferenceEquals(next, State)) return;
        State = next;
        unsaved = true;
        Changed?.Invoke();
        if (keep) Keep();
    }
}
