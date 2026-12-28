namespace TrialsOverlay.Core;

/// <summary>The level panel's look (Ayarlar > Tasarım): Panel, Kapsül, Halka, Bar, Kâğıt.</summary>
public enum LevelDesign { Plate, Capsule, Ring, Bar, Paper }

/// <summary>
/// What the level panel draws, from İlerleme's state: the level with its XP and bar, what the last trial gave (0 while the next one runs) and the
/// trials left to the next level (null while no XP per trial is known).
/// </summary>
public sealed record LevelView(int Prestige, int Level, int Xp, int Need, int Gain, int? Trials, bool Raised, bool Unsure)
{
    /// <summary>
    /// The panel for İlerleme's state; null until the player entered a level. The gain (and the raised level) shows while the run on screen,
    /// the running one or else the last, is the one counted last: not while the next trial runs, nor after one that gave nothing. A gain
    /// larger than the XP of the bar raised the level, also after a restart of the app; at the last level only <paramref name="levelUp"/> tells.
    /// </summary>
    public static LevelView? For(ProgressState state, TrialState trial, LastTrial? last, (DateTime Run, int Level)? levelUp)
    {
        if (!state.HasLevel) return null;
        var shown = ModifierPanelView.Source(trial, last);
        var gain = shown is null || shown.RunStart == state.LastRun ? state.LastGain : 0;
        var top = state.Level >= XpRules.MaxLevel;
        var trials = top || state.Each is not { } each ? (int?)null
            : XpRules.Trials(XpRules.Remaining(state.Level, state.Xp, state.Level + 1), each);
        var raised = gain > 0 && (top ? levelUp is { } up && up.Run == state.LastRun : gain > state.Xp);
        return new LevelView(state.Prestige, state.Level, state.Xp, top ? 0 : XpRules.Need(state.Level), gain, trials, raised, state.Unsure);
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

/// <summary>The level panel's settings: whether it shows, its look, its place and its size step in percent.</summary>
public sealed record LevelSetup(bool On, LevelDesign Design, HudPlace Place, int Size)
{
    public static LevelSetup Default { get; } = new(true, LevelDesign.Plate, HudPlace.LevelDefault, HudSize.Default);

    public static LevelSetup Of(AppSettings settings) => new(settings.LevelPanel, settings.LevelDesign, settings.LevelAt, settings.LevelSize);

    /// <summary>The size step as a scale factor.</summary>
    public double Factor => HudSize.Factor(Size);
}
