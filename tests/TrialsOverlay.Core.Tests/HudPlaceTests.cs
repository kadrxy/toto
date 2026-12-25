using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class HudPlaceTests
{
    [Theory]
    [InlineData(0.0, HudAnchor.Start)] [InlineData(0.33, HudAnchor.Start)] [InlineData(0.34, HudAnchor.Center)]
    [InlineData(0.5, HudAnchor.Center)] [InlineData(0.67, HudAnchor.End)] [InlineData(1.0, HudAnchor.End)]
    public void Horizontal_FollowsTheThirds(double x, HudAnchor expected) => Assert.Equal(expected, new HudPlace(x, 0).Horizontal);

    [Theory]
    [InlineData(0.0, HudAnchor.Start)] [InlineData(0.5, HudAnchor.Center)] [InlineData(1.0, HudAnchor.End)]
    public void Vertical_FollowsTheThirds(double y, HudAnchor expected) => Assert.Equal(expected, new HudPlace(0, y).Vertical);

    [Theory]
    [InlineData(0.0, 0.0, true)] [InlineData(1.0, 1.0, true)] [InlineData(-0.1, 0.0, false)] [InlineData(0.0, 1.1, false)]
    [InlineData(double.NaN, 0.0, false)] [InlineData(0.0, double.PositiveInfinity, false)]
    public void IsValid_FiniteAndInUnitRange(double x, double y, bool expected) => Assert.Equal(expected, new HudPlace(x, y).IsValid);

    [Fact] public void Defaults() => Assert.Equal((new HudPlace(0.5, 0), new HudPlace(0, 1)), (HudPlace.IslandDefault, HudPlace.PanelDefault));

    // The island's default place is where it always sat (the numbers the old IslandFit.Place gave): centred, HudFit.Edge below the top.
    [Theory]
    [InlineData(0, 0, 2560, 1440, 1.5, 653.33)] [InlineData(0, 0, 1280, 720, 1.0, 440.0)] [InlineData(0, 0, 3840, 2160, 1.5, 1080.0)]
    [InlineData(2560, 0, 4480, 1080, 1.0, 3320.0)]
    public void Place_IslandDefault_IsTopCentre(double l, double t, double r, double b, double scale, double left)
    {
        var (x, y) = HudFit.Place(new ScreenRect(l, t, r, b), scale, HudPlace.IslandDefault, 400, 54);
        Assert.Equal((left, 14.0), (Math.Round(x, 2), y));
    }

    [Fact] public void Place_PanelDefault_IsBottomLeftInset() =>
        Assert.Equal((14.0, 960 - 14 - 100.0), HudFit.Place(new ScreenRect(0, 0, 2560, 1440), 1.5, HudPlace.PanelDefault, 200, 100));

    [Fact] public void Place_RightMiddle() =>
        Assert.Equal((1280 - 14 - 200.0, 360 - 50.0), HudFit.Place(new ScreenRect(0, 0, 1280, 720), 1.0, new HudPlace(1, 0.5), 200, 100));

    [Fact] public void Place_LargerThanArea_SitsAtTheInset() =>
        Assert.Equal((14.0, 14.0), HudFit.Place(new ScreenRect(0, 0, 1280, 720), 1.0, new HudPlace(1, 1), 2000, 1000));

    [Fact] public void Place_OffOriginMonitor_StaysOnIt() =>
        Assert.Equal((2560 + 14.0, 1080 - 14 - 100.0), HudFit.Place(new ScreenRect(2560, 0, 4480, 1080), 1.0, new HudPlace(0, 1), 200, 100));

    [Theory]
    [InlineData(0.0, 0.0)] [InlineData(0.0, 0.5)] [InlineData(0.0, 1.0)]
    [InlineData(0.5, 0.0)] [InlineData(0.5, 0.5)] [InlineData(0.5, 1.0)]
    [InlineData(1.0, 0.0)] [InlineData(1.0, 0.5)] [InlineData(1.0, 1.0)]
    public void PlaceOf_RoundTripsThePlaceOnTheNineAnchors(double x, double y)
    {
        var p = new HudPlace(x, y);
        var (left, top) = HudFit.Place(0, 0, 1000, 600, p, 100, 50, 0);
        Assert.Equal(p, HudFit.PlaceOf(left, top, 100, 50, 1000, 600));
    }

    [Fact] public void PlaceOf_ClampsToTheUnitSquare() =>
        Assert.Equal(new HudPlace(1, 0), HudFit.PlaceOf(1200, -40, 100, 50, 1000, 600));

    [Fact] public void Snap_CentreLineWithinThreshold_SnapsAndRaisesTheGuide() =>
        Assert.Equal((330.0, 100.0, true, false), HudSnap.Snap(325, 100, 100, 50, 760, 428, 14));

    [Fact] public void Snap_EdgeWithinThreshold_SnapsToTheInset()
    {
        var s = HudSnap.Snap(20, 100, 100, 50, 760, 428, 14);
        Assert.Equal(14.0, s.Left);
    }

    [Fact] public void Snap_FarFromEverything_Unchanged() =>
        Assert.Equal((100.0, 100.0, false, false), HudSnap.Snap(100, 100, 100, 50, 760, 428, 14));

    [Fact] public void Snap_HorizontalCentreAndBottomEdge()
    {
        var s = HudSnap.Snap(100, 428 - 14 - 50 - 3, 100, 50, 760, 428, 14);
        Assert.Equal((428 - 14 - 50.0, false), (s.Top, s.HorizontalGuide));
        var c = HudSnap.Snap(100, 214 - 25 + 4, 100, 50, 760, 428, 14);
        Assert.Equal((189.0, true), (c.Top, c.HorizontalGuide));
    }

    [Fact] public void Snap_ClampsInsideTheInsetFrame()
    {
        var s = HudSnap.Snap(-50, -50, 100, 50, 760, 428, 14);
        Assert.Equal((14.0, 14.0), (s.Left, s.Top));
    }

    // Frame narrower than element + 2 edges: the clamp puts the element at the inset's start, so no centre guide may light.
    [Fact] public void Snap_FrameTooNarrowForTheElement_RaisesNoCentreGuide()
    {
        var s = HudSnap.Snap(10, 100, 100, 50, 120, 428, 14);
        Assert.Equal((14.0, false), (s.Left, s.VerticalGuide));
        var t = HudSnap.Snap(100, 5, 100, 50, 760, 60, 14);
        Assert.Equal((14.0, false), (t.Top, t.HorizontalGuide));
    }

    // The rule: a centre exactly Threshold away still snaps, a hair beyond does not (an edge check follows, and is not met here).
    [Fact] public void Snap_ThresholdBoundary_EightSnapsAndAboveDoesNot()
    {
        var on = HudSnap.Snap(380 - 50 + HudSnap.Threshold, 100, 100, 50, 760, 428, 14);
        Assert.Equal((330.0, true), (on.Left, on.VerticalGuide));
        var off = HudSnap.Snap(380 - 50 + HudSnap.Threshold + 0.01, 100, 100, 50, 760, 428, 14);
        Assert.Equal((false, 338.01), (off.VerticalGuide, Math.Round(off.Left, 2)));
        var edgeOn = HudSnap.Snap(14 + HudSnap.Threshold, 100, 100, 50, 760, 428, 14);
        Assert.Equal(14.0, edgeOn.Left);
        var edgeOff = HudSnap.Snap(14 + HudSnap.Threshold + 0.01, 100, 100, 50, 760, 428, 14);
        Assert.Equal(22.01, Math.Round(edgeOff.Left, 2));
    }

    [Theory] [InlineData(0.0)] [InlineData(-2.0)] [InlineData(double.NaN)]
    public void Place_ScaleNotPositive_FallsBackToOne(double scale) =>
        Assert.Equal(HudFit.Place(new ScreenRect(0, 0, 1280, 720), 1.0, HudPlace.IslandDefault, 400, 54),
            HudFit.Place(new ScreenRect(0, 0, 1280, 720), scale, HudPlace.IslandDefault, 400, 54));

    // Area 0..2560 px at 1.5 = 1706.67 DIP wide, 0..1440 px = 960 DIP high; End hangs the right/bottom edge, Center the middle.
    [Fact] public void Place_EndAnchor_WithScale()
    {
        var (l, t) = HudFit.Place(new ScreenRect(0, 0, 2560, 1440), 1.5, new HudPlace(1, 1), 200, 100);
        Assert.Equal((2560 / 1.5 - 14 - 200, 960 - 14 - 100.0), (l, t));
    }

    [Fact] public void Place_CenterAnchor_WithScale()
    {
        var (l, t) = HudFit.Place(new ScreenRect(0, 0, 2560, 1440), 1.5, new HudPlace(0.5, 0.5), 200, 100);
        Assert.Equal((2560 / 1.5 / 2 - 100, 480 - 50.0), (l, t));
    }
}
