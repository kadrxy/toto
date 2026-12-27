namespace TrialsOverlay.Core;

/// <summary>What a player used, in the order the summary shows it: a Reagent's rigs, then an Imposter's tools.</summary>
public enum RigId { Stun, Blind, Barricade, Jammer, Heal, XRay, Stim, SteelTrap, MotionSensor, Disguise, Lure }

/// <summary>Which rig or Imposter tool a scored item's key belongs to; the game has no other line for a player's gear.</summary>
public static class Rigs
{
    static readonly (string Prefix, RigId Rig)[] Prefixes =
    [
        ("Skill_Amp_", RigId.Stun), ("Skill_Chem_", RigId.Blind), ("Skill_DoorBlocker_", RigId.Barricade),
        ("Skill_HackingRig_", RigId.Jammer), ("Skill_Pharma_", RigId.Heal), ("Skill_Spec_", RigId.XRay),
        ("Imposter_Stim_", RigId.Stim), ("Imposter_BearTrap_", RigId.SteelTrap), ("Imposter_MotionDetector_", RigId.MotionSensor),
        ("Imposter_Mimic_", RigId.Disguise), ("Imposter_ExPopAttractor_", RigId.Lure),
    ];

    /// <summary>True for an Imposter's tool, false for a Reagent's rig.</summary>
    public static bool IsTool(RigId rig) => rig >= RigId.Stim;

    /// <summary>Null for an item that is neither's, an unknown <c>Skill_</c> prefix and the Imposter's other deeds included.</summary>
    public static RigId? Of(string itemKey)
    {
        foreach (var (prefix, rig) in Prefixes)
            if (itemKey.StartsWith(prefix, StringComparison.Ordinal)) return rig;
        return null;
    }
}

public enum HuntRole { Reagent, Imposter }

/// <summary>One Hunt round of a player; <see cref="Grade"/> as shown (<c>A-</c>).</summary>
public sealed record SummaryRound(int Round, HuntRole Role, string Grade);

/// <summary>One player of a finished trial. It has no profile id: none leaves the scoring tally.</summary>
public sealed record SummaryPlayer(string Name, int Team, string Grade, int Score, IReadOnlyList<SummaryRound> Rounds, IReadOnlyList<RigId> Rigs, bool IsLocal)
{
    /// <summary>The score as <paramref name="culture"/> groups it, without invisible format characters (Arabic's minus carries one).</summary>
    public string ScoreText(System.Globalization.CultureInfo culture) => Locales.WithoutFormatCharacters(Score.ToString("N0", culture));
}

/// <summary>Everyone's result of a finished trial from one scoring block. In memory only.</summary>
public sealed record MatchSummary(string TrialId, string Mode, IReadOnlyList<SummaryPlayer> Players)
{
    /// <summary>The local player's team first (without one, by team number), each by score, highest first, then by name.</summary>
    public IReadOnlyList<IReadOnlyList<SummaryPlayer>> Teams =>
        Players.GroupBy(p => p.Team)
            .OrderByDescending(t => t.Any(p => p.IsLocal))
            .ThenBy(t => t.Key)
            .Select(t => (IReadOnlyList<SummaryPlayer>)t.OrderByDescending(p => p.Score).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToArray())
            .ToArray();
}
