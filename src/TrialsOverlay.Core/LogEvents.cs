namespace TrialsOverlay.Core;

public enum MapKind { MainMenu, Lobby, Trial }

public abstract record LogEvent(DateTime? Time);
public sealed record StageInfoEvent(DateTime? Time, string ProgramId, string TrialId, string Difficulty, string? Seed, int? Players = null) : LogEvent(Time);
public sealed record StageReadyEvent(DateTime? Time, string TrialId, string? Seed, int? Players = null) : LogEvent(Time);
public sealed record PhaseChangedEvent(DateTime? Time, string Phase) : LogEvent(Time);
public sealed record VariatorEvent(DateTime? Time, string Name) : LogEvent(Time);
public sealed record MapLoadEvent(DateTime? Time, MapKind Kind) : LogEvent(Time);
public sealed record GameExitEvent(DateTime? Time) : LogEvent(Time);
public sealed record QosRegionEvent(DateTime? Time, string RegionId) : LogEvent(Time);
public sealed record QosPingEvent(DateTime? Time, string DatacenterId, int? PingMs) : LogEvent(Time);
public sealed record LocalPlayerEvent(DateTime? Time, LocalPlayer Player) : LogEvent(Time);
