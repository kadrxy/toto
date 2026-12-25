namespace TrialsOverlay.Core;

public enum MapKind { MainMenu, Lobby, Trial }

public abstract record LogEvent(DateTime? Time);
public sealed record StageInfoEvent(DateTime? Time, string ProgramId, string TrialId, string Difficulty, string? Seed, int? Players = null) : LogEvent(Time);
public sealed record StageReadyEvent(DateTime? Time, string TrialId, string? Seed, int? Players = null) : LogEvent(Time);
public sealed record PhaseChangedEvent(DateTime? Time, string Phase, string? From = null) : LogEvent(Time);
/// <summary>The server's note <c>Server GamePhase changed to X but forcing populating state.</c>: never a phase change of this client; <c>X = StageStarted</c> before the stage info marks a run joined in progress.</summary>
public sealed record ServerPhaseNoteEvent(DateTime? Time, string Phase) : LogEvent(Time);
public sealed record VariatorEvent(DateTime? Time, string Name) : LogEvent(Time);
public sealed record MapLoadEvent(DateTime? Time, MapKind Kind) : LogEvent(Time);
public sealed record GameExitEvent(DateTime? Time) : LogEvent(Time);
public sealed record QosRegionEvent(DateTime? Time, string RegionId) : LogEvent(Time);
public sealed record QosPingEvent(DateTime? Time, string DatacenterId, int? PingMs) : LogEvent(Time);
/// <summary>The local player's own <c>Player Init Replicated</c> line; <see cref="Slot"/> is the slot it names.</summary>
public sealed record LocalPlayerEvent(DateTime? Time, LocalPlayer Player, int? Slot = null) : LogEvent(Time);

/// <summary>Another player's <c>Player Init Replicated</c> line (it ends <c>IsLocallyControlled = No</c>): never the local player.</summary>
public sealed record MatchPlayerEvent(DateTime? Time, string ProfileId, string Name, int Slot) : LogEvent(Time);

/// <summary>The first line of the game's end-of-trial scoring block (<c>Scoring: End of trial programCoreCH CHJ_MT02, mode Standard</c>).</summary>
public sealed record ScoringStartEvent(DateTime? Time, string TrialId, string Mode) : LogEvent(Time);

/// <summary>
/// One player's line of the scoring block: the lower-case profile id, the grade id (<c>AMinus</c>) and its value, the cleaned name
/// (empty when nothing of it can be shown) and the team number.
/// </summary>
public sealed record ScoringPlayerEvent(DateTime? Time, string ProfileId, string GradeId, double GradeValue, string Name = "", int Team = 1) : LogEvent(Time);

/// <summary>A Hunt round's line under a player: <c>Round 1, Reagent, grade APlus (1.000)</c>.</summary>
public sealed record ScoringRoundEvent(DateTime? Time, int Round, HuntRole Role, string GradeId) : LogEvent(Time);

/// <summary>One scored item of the last <see cref="ScoringPlayerEvent"/> before it; <see cref="Score"/> may be negative.</summary>
public sealed record ScoringItemEvent(DateTime? Time, string Key, int Score, int Count = 1) : LogEvent(Time);
