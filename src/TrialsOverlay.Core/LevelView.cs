namespace TrialsOverlay.Core;

/// <summary>The level panel's look (Ayarlar > Tasarım): Panel, Kapsül, Halka, Bar, Kâğıt.</summary>
public enum LevelDesign { Plate, Capsule, Ring, Bar, Paper }

/// <summary>
/// The panel's goal counter: the calculator's goal and what is left to it the quicker way, trials with or without Rebirths (null while no XP per
/// trial is known). <see cref="EventTokens"/> of them to spend when they alone are enough. <see cref="Reached"/>: the level is there.
/// </summary>
public sealed record LevelGoal(int Level, int? Trials, int Rebirths, int EventTokens, bool Reached)
{
    public static LevelGoal For(ProgressState state)
    {
        if (state.Level >= state.Goal) return new LevelGoal(state.Goal, 0, 0, 0, true);
        if (ProgressPlan.For(state) is not { } plan) return new LevelGoal(state.Goal, null, 0, 0, false);
        var (trials, rebirths) = plan.RebirthIsFaster ? (plan.RebirthTrials, plan.Rebirths) : (plan.Trials, 0);
        return new LevelGoal(state.Goal, trials, rebirths, trials + rebirths == 0 ? state.EventXp / XpRules.EventPackXp * XpRules.EventPack : 0, false);
    }
}

/// <summary>
/// What the level panel draws, from İlerleme's state: the level with its XP and bar, what the last trial gave (0 while the next one runs), the
/// trials left to the next level (null while no XP per trial is known) and the goal counter (null: switched off, or the last level is reached).
/// </summary>
public sealed record LevelView(int Prestige, int Level, int Xp, int Need, int Gain, int? Trials, bool Raised, bool Unsure, LevelGoal? Goal = null)
{
    /// <summary>
    /// The panel for İlerleme's state; null until the player entered a level. The gain (and the raised level) shows while the run on screen,
    /// the running one or else the last, is the one counted last: not while the next trial runs, nor after one that gave nothing. A gain
    /// larger than the XP of the bar raised the level, also after a restart of the app; at the last level only <paramref name="levelUp"/> tells.
    /// </summary>
    public static LevelView? For(ProgressState state, TrialState trial, LastTrial? last, (DateTime Run, int Level)? levelUp, bool counter = false)
    {
        if (!state.HasLevel) return null;
        var shown = ModifierPanelView.Source(trial, last);
        var gain = shown is null || shown.RunStart == state.LastRun ? state.LastGain : 0;
        var top = state.Level >= XpRules.MaxLevel;
        var trials = top || state.Each is not { } each ? (int?)null
            : XpRules.Trials(XpRules.Remaining(state.Level, state.Xp, state.Level + 1), each);
        var raised = gain > 0 && (top ? levelUp is { } up && up.Run == state.LastRun : gain > state.Xp);
        return new LevelView(state.Prestige, state.Level, state.Xp, top ? 0 : XpRules.Need(state.Level), gain, trials, raised, state.Unsure,
            counter && !top ? LevelGoal.For(state) : null);
    }

    /// <summary>At the last level: there is no bar left, only the next prestige.</summary>
    public bool Top => Need == 0;

    /// <summary>The bar's part filled before the last trial, from 0 to 1.</summary>
    public double Earlier => Top ? 1 : (double)(Xp - Fresh) / Need;

    /// <summary>The bar's part the last trial filled.</summary>
    public double Latest => Top ? 0 : (double)Fresh / Need;

    // A trial that raised the level filled the bars before this one too.
    int Fresh => Math.Clamp(Gain, 0, Xp);
}

