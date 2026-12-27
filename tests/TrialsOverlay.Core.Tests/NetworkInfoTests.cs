namespace TrialsOverlay.Core.Tests;

public class NetworkInfoTests
{
    static NetworkInfo Sg62() => NetworkInfo.Unknown.Apply(new QosRegionEvent(null, "ap-southeast-1")).Apply(new QosPingEvent(null, "ap-southeast-1", 62));

    [Fact] public void RegionThenPing() => Assert.Equal(new NetworkInfo("ap-southeast-1", 62), Sg62());
    [Fact] public void SameRegionAgain_KeepsInstance() { var n = Sg62(); Assert.Same(n, n.Apply(new QosRegionEvent(null, "ap-southeast-1"))); }
    [Fact] public void SamePing_KeepsInstance() { var n = Sg62(); Assert.Same(n, n.Apply(new QosPingEvent(null, "ap-southeast-1", 62))); }
    [Fact] public void RegionChange_ClearsPing() => Assert.Equal(new NetworkInfo("eu-central-1", null), Sg62().Apply(new QosRegionEvent(null, "eu-central-1")));
    [Fact] public void FailedMeasurement_ClearsPing() => Assert.Equal(new NetworkInfo("ap-southeast-1", null), Sg62().Apply(new QosPingEvent(null, "ap-southeast-1", null)));
    [Fact] public void OtherDatacenter_Ignored() { var n = Sg62(); Assert.Same(n, n.Apply(new QosPingEvent(null, "eu-central-1", 175))); }
    [Fact] public void PingBeforeRegion_Ignored() => Assert.Same(NetworkInfo.Unknown, NetworkInfo.Unknown.Apply(new QosPingEvent(null, "ap-southeast-1", 62)));
    [Fact] public void TrialEvents_DoNotReset() { var n = Sg62(); Assert.Same(n, n.Apply(new MapLoadEvent(null, MapKind.Lobby))); Assert.Same(n, n.Apply(new GameExitEvent(null))); }
}
