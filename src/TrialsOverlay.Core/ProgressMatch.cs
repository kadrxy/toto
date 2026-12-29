namespace TrialsOverlay.Core;

/// <summary>
/// Something the log tells that raised the player's level: a completed trial, a Rebirth (<see cref="Xp"/> null, whatever its
/// block says), a match whose XP the rules do not know (<see cref="Unknown"/>), or the next prestige, which starts at level 1 again (<see cref="Prestige"/>). <see cref="Run"/> is when its run started (a run is counted once), <see cref="At"/> when it
/// ended, <see cref="Minutes"/> its time in the trial when known.
/// </summary>
public sealed record ProgressMatch(DateTime Run, DateTime At, string TrialId, string Difficulty, bool Escalation, MatchXp? Xp, double? Minutes,
    bool Unknown = false, bool Prestige = false)
{
    public bool IsRebirth => Xp is null && !Unknown && !Prestige;

    public int Gain => IsRebirth ? XpRules.RebirthXp : Xp?.Total ?? 0;

    /// <summary>The player took the next prestige at <paramref name="at"/>, between two trials.</summary>
    public static ProgressMatch NextPrestige(DateTime at) => new(at, at, "", "", false, null, null, Prestige: true);
}
