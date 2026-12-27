namespace TrialsOverlay.Core;

/// <summary>Matchmaking region and the game's last QoS ping to it, as written to the log.</summary>
public sealed record NetworkInfo(string? RegionId, int? PingMs)
{
    public static NetworkInfo Unknown { get; } = new(null, null);

    /// <summary>Returns this instance when the event changes nothing.</summary>
    public NetworkInfo Apply(LogEvent e) => e switch
    {
        QosRegionEvent r => r.RegionId == RegionId ? this : new NetworkInfo(r.RegionId, null),
        QosPingEvent p when RegionId is not null && p.DatacenterId == RegionId =>
            p.PingMs == PingMs ? this : this with { PingMs = p.PingMs },
        _ => this,
    };
}
