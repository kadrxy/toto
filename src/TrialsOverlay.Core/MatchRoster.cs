using System.Collections.Immutable;

namespace TrialsOverlay.Core;

public enum HuntRole { Reagent, Imposter }

/// <summary>One player of the present map as their <c>Player Init Replicated</c> line named them. In memory only: another player's name and id go nowhere.</summary>
public sealed record MatchPlayer(string ProfileId, string Name, int Slot, bool IsLocal);

/// <summary>What the rival panel shows: the other team's names in slot order, the Hunt round (null when unknown) and the rivals' role in it.</summary>
public sealed record RivalPanelModel(IReadOnlyList<string> Names, int? Round, HuntRole? Role)
{
    // Value equality on the names: an unchanged panel must compare equal, or it redraws every tick.
    public bool Equals(RivalPanelModel? other) =>
        other is not null && Round == other.Round && Role == other.Role && Names.SequenceEqual(other.Names);

    public override int GetHashCode()
    {
        var hash = HashCode.Combine(Round, Role);
        foreach (var name in Names) hash = HashCode.Combine(hash, name);
        return hash;
    }
}

/// <summary>
/// The players of the present map and what the Hunt panel needs beside them (pure). A map load empties it. <see cref="Joined"/> is the
/// server's "already StageStarted" note before the stage info: this client joined in progress, so <see cref="Round"/> stays unknown.
/// <see cref="Over"/> is set by the scoring block.
/// </summary>
public sealed record MatchRoster(ImmutableList<MatchPlayer> Players, string? ProgramId = null, int? Round = null, bool Joined = false, bool Over = false)
{
    const string Hunt = "programHunt";
    const int Slots = 8, TeamSize = 4;

    public static MatchRoster Empty { get; } = new(ImmutableList<MatchPlayer>.Empty);

    /// <summary>The roster after this event; the same instance when nothing changed.</summary>
    public MatchRoster Apply(LogEvent e)
    {
        switch (e)
        {
            case MapLoadEvent or GameExitEvent:
                return Empty;
            case MatchPlayerEvent p:
                return With(new MatchPlayer(p.ProfileId, p.Name, p.Slot, false));
            case LocalPlayerEvent { Slot: { } slot } local:
                return With(new MatchPlayer(local.Player.ProfileId, local.Player.Name, slot, true));
            case ServerPhaseNoteEvent { Phase: "StageStarted" } when ProgramId is null && !Joined:
                return this with { Joined = true };
            case StageInfoEvent i:
                int? first = Joined ? null : 1;
                return i.ProgramId == ProgramId && first == Round && !Over ? this : this with { ProgramId = i.ProgramId, Round = first, Over = false };
            case PhaseChangedEvent { Phase: "RoundCompleting" } when Round is not null:
                return this with { Round = Round == 1 ? 2 : null };
            case ScoringStartEvent when !Over:
                return this with { Over = true };
            default:
                return this;
        }
    }

    // A repeated line replaces that profile's row, and a taken slot drops whoever held it.
    MatchRoster With(MatchPlayer player) =>
        Players.Contains(player) ? this : this with { Players = Players.RemoveAll(p => p.ProfileId == player.ProfileId || p.Slot == player.Slot).Add(player) };

    /// <summary>
    /// The other half of the slots (0-3 and 4-7) as seen from the local player. Null outside a running Hunt, without a local player or
    /// anyone across, and with a slot above 7 (a lobby's numbering, which says nothing about teams).
    /// </summary>
    public RivalPanelModel? Rivals()
    {
        if (ProgramId != Hunt || Over) return null;
        if (Players.Find(p => p.IsLocal) is not { } me || Players.Exists(p => p.Slot is < 0 or >= Slots)) return null;
        var half = me.Slot / TeamSize == 0 ? 1 : 0;
        var names = Players.Where(p => p.Slot / TeamSize == half).OrderBy(p => p.Slot).Select(p => p.Name).ToArray();
        if (names.Length == 0) return null;
        // Team 1 (slots 0-3) is Reagent in round 1 and Imposter in round 2; team 2 the other way round.
        HuntRole? role = Round is null ? null : (half == 1) == (Round == 1) ? HuntRole.Imposter : HuntRole.Reagent;
        return new RivalPanelModel(names, Round, role);
    }
}
