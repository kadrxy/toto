namespace TrialsOverlay.Core;

public enum MapKind { MainMenu, Lobby, Trial }

public abstract record LogEvent(DateTime? Time);
public sealed record StageInfoEvent(DateTime? Time, string ProgramId, string TrialId, string Difficulty, int? Players = null) : LogEvent(Time);
public sealed record StageReadyEvent(DateTime? Time, string TrialId, int? Players = null) : LogEvent(Time);
public sealed record PhaseChangedEvent(DateTime? Time, string Phase, string? From = null) : LogEvent(Time);
/// <summary>The server's note <c>Server GamePhase changed to X but forcing populating state.</c>: never a phase change of this client; <c>X = StageStarted</c> before the stage info marks a run joined in progress.</summary>
public sealed record ServerPhaseNoteEvent(DateTime? Time, string Phase) : LogEvent(Time);
public sealed record VariatorEvent(DateTime? Time, string Name) : LogEvent(Time);
public sealed record MapLoadEvent(DateTime? Time, MapKind Kind) : LogEvent(Time);
public sealed record GameExitEvent(DateTime? Time) : LogEvent(Time);
public sealed record QosRegionEvent(DateTime? Time, string RegionId) : LogEvent(Time);
public sealed record QosPingEvent(DateTime? Time, string DatacenterId, int? PingMs) : LogEvent(Time);
public sealed record LocalPlayerEvent(DateTime? Time, LocalPlayer Player) : LogEvent(Time);

/// <summary>The first line of the game's end-of-trial scoring block (<c>Scoring: End of trial programCoreCH CHJ_MT02, mode Standard</c>).</summary>
public sealed record ScoringStartEvent(DateTime? Time, string TrialId, string Mode, string ProgramId = "") : LogEvent(Time);

/// <summary>
/// One player's line of the scoring block: the lower-case profile id, the grade id (<c>AMinus</c>) and its value, the cleaned name
/// (empty when nothing of it can be shown) and the team number.
/// </summary>
public sealed record ScoringPlayerEvent(DateTime? Time, string ProfileId, string GradeId, double GradeValue, string Name = "", int Team = 1) : LogEvent(Time);

/// <summary>A Hunt round's line under a player: <c>Round 1, Reagent, grade APlus (1.000)</c>.</summary>
public sealed record ScoringRoundEvent(DateTime? Time, int Round, HuntRole Role, string GradeId) : LogEvent(Time);

/// <summary>One scored item of the last <see cref="ScoringPlayerEvent"/> before it; <see cref="Score"/> may be negative, <see cref="Xp"/> is what it gave.</summary>
public sealed record ScoringItemEvent(DateTime? Time, string Key, int Score, int Count = 1, int Xp = 0) : LogEvent(Time);

/// <summary>The stage of the Escalation run a trial is played in, from the group's status (<c>"trialChain":17.0</c>).</summary>
public sealed record EscalationStageEvent(DateTime? Time, string TrialId, int Stage) : LogEvent(Time);

/// <summary>The film the game plays when a Rebirth is done.</summary>
public sealed record RebirthEvent(DateTime? Time) : LogEvent(Time);

/// <summary>The game opened a page of its menus (<c>PrestigeMenu</c>, <c>RewardMenu</c>...): its class without the <c>_C_</c> number.</summary>
public sealed record MenuPageEvent(DateTime? Time, string Page) : LogEvent(Time);
