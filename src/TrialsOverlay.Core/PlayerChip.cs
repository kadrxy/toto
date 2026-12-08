namespace TrialsOverlay.Core;

/// <summary>
/// The chip under a player's avatar, as outlasttrialsstats.com draws it (spec D, E): the prestige tag with its number,
/// then the level. <see cref="Prestige"/> is null for prestige 0 or none (the level alone), <see cref="Level"/> null when
/// the server sent none.
/// </summary>
public sealed record PlayerChip(int? Prestige, int? Level)
{
    /// <summary>The chip of <paramref name="card"/>, or null when there is nothing to show (no card, no level and no prestige above 0).</summary>
    public static PlayerChip? For(PlayerCard? card)
    {
        if (card is null) return null;
        int? prestige = card.Prestige is > 0 ? card.Prestige : null;
        return prestige is null && card.Level is null ? null : new PlayerChip(prestige, card.Level);
    }
}
