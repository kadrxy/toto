using System.Collections.Immutable;

namespace TrialsOverlay.Core;

/// <summary>The player's own completed trials of one kind, as sums (no single trial is kept).</summary>
public sealed record TrialRuns(string TrialId, string Difficulty, bool Escalation, int Count, long Completion, long Grade, long Performance,
    long Bonus, int Timed, double Minutes)
{
    /// <summary>The average XP of one of them.</summary>
    public int Average => Count == 0 ? 0 : (int)Math.Round((Completion + Grade + Performance + Bonus) / (double)Count);

    /// <summary>One of them from lobby to lobby: the average time in the trial and what lies between two trials.</summary>
    public double MinutesEach => XpRules.LobbyMinutes + (Timed == 0 ? 10 : Minutes / Timed);

    public bool Is(string trialId, string difficulty, bool escalation) =>
        Escalation == escalation && Difficulty == difficulty && string.Equals(TrialId, trialId, StringComparison.OrdinalIgnoreCase);

    public TrialRuns With(MatchXp xp, double? minutes) => this with
    {
        Count = Count + 1, Completion = Completion + xp.Completion, Grade = Grade + xp.Grade, Performance = Performance + xp.Performance,
        Bonus = Bonus + xp.Secondary + xp.Stage, Timed = Timed + (minutes is null ? 0 : 1), Minutes = Minutes + (minutes ?? 0),
    };

    /// <summary>All of <paramref name="parts"/> as one kind; null without any.</summary>
    public static TrialRuns? Sum(IEnumerable<TrialRuns> parts, string trialId, string difficulty, bool escalation)
    {
        var sum = parts.Aggregate(new TrialRuns(trialId, difficulty, escalation, 0, 0, 0, 0, 0, 0, 0), (all, r) => all with
        {
            Count = all.Count + r.Count, Completion = all.Completion + r.Completion, Grade = all.Grade + r.Grade, Performance = all.Performance + r.Performance,
            Bonus = all.Bonus + r.Bonus, Timed = all.Timed + r.Timed, Minutes = all.Minutes + r.Minutes,
        });
        return sum.Count == 0 ? null : sum;
    }
}

/// <summary>A trial as it was entered.</summary>
public sealed record TrialKind(string TrialId, string Difficulty, bool Escalation);

/// <summary>What one of the player's last trials gave.</summary>
public sealed record RecentTrial(DateTime Run, string TrialId, string Difficulty, bool Escalation, int Completion, int Grade, int Performance, int Bonus, double? Minutes)
{
    public static RecentTrial? Of(ProgressMatch match) => match.Xp is not { } xp ? null
        : new(match.Run, match.TrialId, match.Difficulty, match.Escalation, xp.Completion, xp.Grade, xp.Performance, xp.Secondary + xp.Stage, match.Minutes);

    /// <summary>The same kind: Escalation is one, whichever trial a stage brings.</summary>
    public bool Like(string trialId, string difficulty, bool escalation) => Escalation == escalation
        && (escalation || Difficulty == difficulty && string.Equals(TrialId, trialId, StringComparison.OrdinalIgnoreCase));

    public TrialRuns Alone => new(TrialId, Difficulty, Escalation, 1, Completion, Grade, Performance, Bonus, Minutes is null ? 0 : 1, Minutes ?? 0);
}

/// <summary>
/// What İlerleme knows: the level (0 until the player entered it), its XP, the tokens, the goal, the picked trial and the player's own
/// averages. <see cref="LevelAt"/> is when the level was entered (only what ended after it raises it), <see cref="LastRun"/> the run
/// counted last (the log is read again at every start). A prestige taken in the game starts the next one at level 1, whatever level was
/// thought to be reached.
/// </summary>
public sealed partial record ProgressState
{
    public const int MaxPrestige = 999;
    public const int MaxAdded = 99999;

    public static ProgressState Empty { get; } = new();

    public int Level { get; init; }
    public int Xp { get; init; }
    public int Prestige { get; init; }
    public int Tokens { get; init; }

    /// <summary>The event tokens as they were typed or shown by the game's pages: the log never names them, so no trial changes them.</summary>
    public int EventTokens { get; init; }

    /// <summary>The plan counts what the event tokens give; off leaves them out, the tokens stay.</summary>
    public bool UseEvents { get; init; } = true;
    public int Goal { get; init; } = XpRules.MaxLevel;
    public DateTime? LevelAt { get; init; }
    public DateTime? LastRun { get; init; }

    /// <summary>What the last counted trial or Rebirth gave, 0 when none came since the level was entered.</summary>
    public int LastGain { get; init; }

    /// <summary>A match whose XP the rules do not know came since the level was entered: the level may be behind the game's.</summary>
    public bool Unsure { get; init; }

    /// <summary>
    /// The calculator counts with the trial the player entered last (the owner's wish, 2026-12-31); off once one is picked by hand, until the
    /// list's Otomatik is picked again.
    /// </summary>
    public bool Follow { get; init; } = true;

    /// <summary>The trial the player entered last, of those the rules can count; null until the log told one.</summary>
    public TrialKind? Playing { get; init; }

    /// <summary>The trial picked by hand, used while <see cref="Follow"/> is off.</summary>
    public string? PickTrial { get; init; }
    public string PickDifficulty { get; init; } = "Insane";
    public bool PickEscalation { get; init; }

    /// <summary>The XP per trial typed by hand; used while <see cref="Manual"/> is on.</summary>
    public int ManualXp { get; init; }
    public bool Manual { get; init; }

    public int Rebirths { get; init; }
    public double RebirthMinutes { get; init; }

    /// <summary>The older logs were read (once, on the first start).</summary>
    public bool HistoryRead { get; init; }
    public ImmutableList<TrialRuns> Runs { get; init; } = ImmutableList<TrialRuns>.Empty;

    /// <summary>The calculator's averages are over this many of the player's last trials of a kind (the owner's wish, 2026-12-31).</summary>
    public const int Newest = 3;

    /// <summary>The last <see cref="Newest"/> trials of each kind, oldest first.</summary>
    public ImmutableList<RecentTrial> Recent { get; init; } = ImmutableList<RecentTrial>.Empty;

    /// <summary>The older logs were read for <see cref="Recent"/> (once: a file from before it was kept has only the sums).</summary>
    public bool RecentRead { get; init; }

    public bool HasLevel => Level > 0;

    /// <summary>The XP the event tokens would give on the way to the goal, counted or not.</summary>
    public int EventWorth => XpRules.EventXp(EventTokens, XpRules.Remaining(Level, Xp, Goal));

    /// <summary>The XP of the event tokens the plan counts: none while they are left out.</summary>
    public int EventXp => UseEvents ? EventWorth : 0;

    /// <summary>One Rebirth from lobby to lobby.</summary>
    public double RebirthEach => Rebirths == 0 ? XpRules.RebirthMinutes : RebirthMinutes / Rebirths + XpRules.LobbyMinutes;

    public TrialRuns? Find(string trialId, string difficulty, bool escalation) => Runs.Find(r => r.Is(trialId, difficulty, escalation));

    /// <summary>
    /// The player's kinds of trial: every trial and difficulty, and Escalation as one kind (the owner, 2026-12-31: each stage brings another
    /// trial), under the trial it brought last.
    /// </summary>
    public IReadOnlyList<TrialRuns> Kinds
    {
        get
        {
            var chain = Runs.Where(r => r.Escalation).ToArray();
            if (chain.Length == 0) return Runs;
            var (trial, difficulty) = Recent.LastOrDefault(r => r.Escalation) is { } last ? (last.TrialId, last.Difficulty) : (chain[^1].TrialId, chain[^1].Difficulty);
            return Runs.Where(r => !r.Escalation).Append(TrialRuns.Sum(chain, trial, difficulty, true)!).ToArray();
        }
    }

    /// <summary>The kind of trial the calculator counts with: the picked one, else the one entered last, the most played one, Solve the Murder.</summary>
    public (string TrialId, string Difficulty, bool Escalation) Picked
    {
        get
        {
            if (!Follow && PickTrial is { } picked) return (picked, PickDifficulty, PickEscalation);
            if (Playing is { } now) return (now.TrialId, now.Difficulty, now.Escalation);
            var most = Kinds.OrderByDescending(r => r.Count).FirstOrDefault();
            return most is null ? ("RES_MT01", PickDifficulty, false) : (most.TrialId, most.Difficulty, most.Escalation);
        }
    }

    /// <summary>The player's own trials of the picked kind, null when there are none yet.</summary>
    public TrialRuns? PickedRuns => Picked is { Escalation: false } p ? Find(p.TrialId, p.Difficulty, false) : Kinds.FirstOrDefault(r => r.Escalation);

    /// <summary>
    /// What the calculator's average is made of: the last trials of the picked kind, or an estimate (<see cref="Guessed"/>) from the player's
    /// other ones while there is none; null without any.
    /// </summary>
    public TrialRuns? Basis => PickedRuns is { } runs ? Latest(runs) : Picked is var p ? Guess(p.TrialId, p.Difficulty, p.Escalation) : null;

    public bool Guessed => PickedRuns is null && Basis is not null;

    /// <summary>The XP per trial the calculator counts with: the typed one, else the average; null when neither is there.</summary>
    public int? Each => Manual ? (ManualXp > 0 ? ManualXp : null) : Basis?.Average;

    IEnumerable<RecentTrial> Last(string trialId, string difficulty, bool escalation) => Recent.Where(r => r.Like(trialId, difficulty, escalation)).TakeLast(Newest);

    /// <summary>The last ones of a kind; all of them while the last ones are not known (their logs are gone), and their time while no last one has one.</summary>
    public TrialRuns Latest(TrialRuns runs)
    {
        var last = TrialRuns.Sum(Last(runs.TrialId, runs.Difficulty, runs.Escalation).Select(r => r.Alone), runs.TrialId, runs.Difficulty, runs.Escalation);
        return last is null ? runs : last.Timed > 0 ? last : last with { Timed = runs.Timed, Minutes = runs.Minutes };
    }

    /// <summary>The tokens one trial of a kind gives; Escalation brings large and small ones.</summary>
    public int TokensEach(string trialId, bool escalation)
    {
        var last = escalation ? Last(trialId, "", true).ToArray() : Array.Empty<RecentTrial>();
        return last.Length == 0 ? XpRules.Tokens(trialId) : (int)Math.Round(last.Average(r => XpRules.Tokens(r.TrialId)));
    }

    // A kind never played: what completing it gives is a rule, the rest comes from the last trials most like it (from all of them while the last
    // ones are not known). Neither a secondary objective nor a stage is counted on.
    TrialRuns? Guess(string trialId, string difficulty, bool escalation)
    {
        if (XpRules.Completion(trialId, difficulty) is not { } completion) return null;
        var main = XpRules.IsMain(trialId);
        var known = Recent.Count > 0 ? Recent.Select(r => r.Alone).ToArray() : Runs.ToArray();
        var like = known.Where(r => r.Escalation == escalation && XpRules.IsMain(r.TrialId) == main).ToArray();
        if (like.Length == 0) like = known.Where(r => XpRules.IsMain(r.TrialId) == main).ToArray();
        if (like.Length == 0) like = known;
        return TrialRuns.Sum((Recent.Count > 0 ? like.TakeLast(Newest) : like).Select(r => r with { Completion = (long)completion * r.Count, Bonus = 0 }), trialId, difficulty, escalation);
    }

    // Recent with one more, the newest of all.
    ImmutableList<RecentTrial> Grown(RecentTrial trial)
    {
        if (Recent.Exists(r => r.Run == trial.Run)) return Recent;
        var list = Recent.Add(trial);
        var alike = list.FindAll(r => r.Like(trial.TrialId, trial.Difficulty, trial.Escalation));
        return alike.Count > Newest ? list.Remove(alike[0]) : list;
    }

    /// <summary>
    /// The state with the last trials of each kind among <paramref name="matches"/>, which were counted before or never will be, a run once.
    /// <paramref name="whole"/>: every older log could be read, so they need not be read for this again.
    /// </summary>
    public ProgressState WithRecent(IEnumerable<ProgressMatch> matches, bool whole = true)
    {
        var recent = Recent.Concat(matches.Select(RecentTrial.Of).OfType<RecentTrial>()).DistinctBy(r => r.Run)
            .GroupBy(r => r.Escalation ? ("", "", true) : (r.TrialId.ToUpperInvariant(), r.Difficulty, false)).SelectMany(kind => kind.OrderByDescending(r => r.Run).Take(Newest))
            .OrderBy(r => r.Run).ToImmutableList();
        // A file from before has no trial entered last: the last one played.
        return this with
        {
            RecentRead = whole, Recent = recent, Playing = Playing ?? (recent.IsEmpty ? null : new TrialKind(recent[^1].TrialId, recent[^1].Difficulty, recent[^1].Escalation)),
        };
    }

    /// <summary>The state after a trial, a Rebirth or the next prestige; the same one when it was counted before.</summary>
    public ProgressState With(ProgressMatch match)
    {
        if (LastRun is { } last && match.Run <= last) return this;
        var next = this with { LastRun = match.Run };
        if (match.Prestige)
            return !HasLevel || match.At <= LevelAt ? next
                : next with { Prestige = Math.Min(Prestige + 1, MaxPrestige), Level = 1, Xp = 0, LastGain = 0, Unsure = false };
        if (match.Unknown)
            return Level is 0 or XpRules.MaxLevel || match.At <= LevelAt ? next : next with { Unsure = true, LastGain = 0 };
        if (match.Xp is { } xp)
        {
            var known = Find(match.TrialId, match.Difficulty, match.Escalation);
            var runs = (known ?? new TrialRuns(match.TrialId, match.Difficulty, match.Escalation, 0, 0, 0, 0, 0, 0, 0)).With(xp, match.Minutes);
            next = next with
            {
                Runs = known is null ? Runs.Add(runs) : Runs.Replace(known, runs), Recent = Grown(RecentTrial.Of(match)!),
                Playing = new TrialKind(runs.TrialId, runs.Difficulty, runs.Escalation),
            };
        }
        else if (match.Minutes is { } minutes) next = next with { Rebirths = Rebirths + 1, RebirthMinutes = RebirthMinutes + minutes };
        if (!HasLevel || LevelAt is not { } since || match.At <= since) return next;
        var (level, left) = XpRules.Advance(Level, Xp, match.Gain);
        var tokens = match.IsRebirth ? Tokens - XpRules.RebirthTokens : Tokens + XpRules.Tokens(match.TrialId);
        return next with { Level = level, Xp = left, LastGain = match.Gain, Tokens = Math.Clamp(tokens, 0, XpRules.MaxTokens) };
    }

    /// <summary>
    /// The state after XP the log does not tell, added by hand: a task's reward, or packs of event tokens spent (no more than there are).
    /// </summary>
    public ProgressState Added(int xp, int eventPacks = 0)
    {
        eventPacks = Math.Clamp(eventPacks, 0, EventTokens / XpRules.EventPack);
        var gain = Math.Clamp(xp, 0, MaxAdded) + eventPacks * XpRules.EventPackXp;
        if (!HasLevel || Level >= XpRules.MaxLevel || gain == 0) return this;
        var (level, left) = XpRules.Advance(Level, Xp, gain);
        return this with { Level = level, Xp = left, LastGain = gain, EventTokens = EventTokens - eventPacks * XpRules.EventPack };
    }

    /// <summary>The state with the level the player entered, in the bounds the game has.</summary>
    public ProgressState Entered(int prestige, int level, int xp, int tokens, DateTime now, int eventTokens = 0)
    {
        level = Math.Clamp(level, 1, XpRules.MaxLevel);
        return this with
        {
            Prestige = Math.Clamp(prestige, 0, MaxPrestige), Level = level, LevelAt = now, LastGain = 0, Unsure = false,
            Xp = level == XpRules.MaxLevel ? 0 : Math.Clamp(xp, 0, XpRules.Need(level) - 1),
            Tokens = Math.Clamp(tokens, 0, XpRules.MaxTokens),
            EventTokens = Math.Clamp(eventTokens, 0, XpRules.MaxEventTokens),
            Goal = Goal <= level ? XpRules.MaxLevel : Goal,
        };
    }
}

/// <summary>
/// The two ways to the goal (<see cref="Minutes"/> and <see cref="RebirthMinutes"/> from lobby to lobby), null without a level or an XP per
/// trial. Both count what the event tokens give (<see cref="ProgressState.EventXp"/>) first. <see cref="ReadyRebirths"/> of the Rebirths have
/// their tokens already.
/// </summary>
public sealed record ProgressPlan(int Remaining, int Each, int Trials, double Minutes, int RebirthTrials, int Rebirths, double RebirthMinutes, int ReadyRebirths)
{
    /// <summary>The way with Rebirths takes less time.</summary>
    public bool RebirthIsFaster => Rebirths > 0 && RebirthMinutes < Minutes;

    public static ProgressPlan? For(ProgressState state)
    {
        if (!state.HasLevel || state.Each is not { } each) return null;
        var picked = state.Picked;
        var minutes = state.Basis?.MinutesEach ?? new TrialRuns(picked.TrialId, picked.Difficulty, picked.Escalation, 0, 0, 0, 0, 0, 0, 0).MinutesEach;
        return For(state, each, minutes, state.TokensEach(picked.TrialId, picked.Escalation));
    }

    /// <summary>The way to the goal with one kind of the player's own trials, as the last ones of it went.</summary>
    public static ProgressPlan? For(ProgressState state, TrialRuns runs) =>
        state.HasLevel && state.Latest(runs) is { Average: > 0 } last ? For(state, last.Average, last.MinutesEach, state.TokensEach(last.TrialId, last.Escalation)) : null;

    static ProgressPlan For(ProgressState state, int each, double minutes, int tokensEach)
    {
        var remaining = XpRules.Remaining(state.Level, state.Xp, state.Goal);
        var left = remaining - state.EventXp;
        var only = XpRules.Trials(left, each);
        var (trials, rebirths) = XpRules.WithRebirths(left, each, state.Tokens, tokensEach);
        return new ProgressPlan(remaining, each, only, only * minutes, trials, rebirths, trials * minutes + rebirths * state.RebirthEach,
            Math.Min(rebirths, state.Tokens / XpRules.RebirthTokens));
    }

    /// <summary>How many trials each level up to the goal takes, from now: at most <paramref name="bars"/> of them, evenly picked, the goal last.</summary>
    public static IReadOnlyList<(int Level, int Trials)> Steps(ProgressState state, int bars)
    {
        if (!state.HasLevel || state.Each is not { } each || state.Goal <= state.Level) return Array.Empty<(int, int)>();
        var levels = state.Goal - state.Level;
        var count = Math.Clamp(bars, 1, levels);
        var list = new List<(int, int)>(count);
        for (var i = 1; i <= count; i++)
        {
            var level = state.Level + (int)Math.Round(levels * (double)i / count, MidpointRounding.AwayFromZero);
            var remaining = XpRules.Remaining(state.Level, state.Xp, level);
            list.Add((level, XpRules.Trials(remaining - (state.UseEvents ? XpRules.EventXp(state.EventTokens, remaining) : 0), each)));
        }
        return list;
    }
}
