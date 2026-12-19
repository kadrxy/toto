namespace TrialsOverlay.Core.Tests;

// The --preview cycle holds while the player uses the window, so a half-typed code or an open REF field is not reset.
public class PreviewClockTests
{
    static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0);

    [Fact] public void Advances_WithoutAHold()
    {
        var clock = new PreviewClock(T0);
        Assert.Equal(TimeSpan.FromSeconds(42), clock.Elapsed(T0.AddSeconds(42)));
    }

    [Fact] public void Frozen_DuringAHold()
    {
        var clock = new PreviewClock(T0);
        clock.Hold(T0.AddSeconds(10));
        Assert.Equal(TimeSpan.FromSeconds(10), clock.Elapsed(T0.AddSeconds(10)));
        Assert.Equal(TimeSpan.FromSeconds(10), clock.Elapsed(T0.AddSeconds(10 + PreviewClock.HoldSeconds)));
    }

    [Fact] public void Resumes_AfterTheHold_WithoutAJump()
    {
        var clock = new PreviewClock(T0);
        clock.Hold(T0.AddSeconds(10));
        var now = T0.AddSeconds(10 + PreviewClock.HoldSeconds + 7);
        Assert.Equal(TimeSpan.FromSeconds(17), clock.Elapsed(now));
        Assert.Equal(now - T0 - TimeSpan.FromSeconds(PreviewClock.HoldSeconds), clock.Elapsed(now));
    }

    [Fact] public void SecondHold_InsideTheHold_ExtendsIt()
    {
        var clock = new PreviewClock(T0);
        clock.Hold(T0.AddSeconds(10));
        clock.Hold(T0.AddSeconds(40));
        Assert.Equal(TimeSpan.FromSeconds(10), clock.Elapsed(T0.AddSeconds(40 + PreviewClock.HoldSeconds)));
        Assert.Equal(TimeSpan.FromSeconds(15), clock.Elapsed(T0.AddSeconds(40 + PreviewClock.HoldSeconds + 5)));
    }

    [Fact] public void NowGoingBackwards_NeverLowersElapsed()
    {
        var clock = new PreviewClock(T0);
        var high = clock.Elapsed(T0.AddSeconds(30));
        Assert.True(clock.Elapsed(T0.AddSeconds(20)) >= high);
        clock.Hold(T0.AddSeconds(25));
        Assert.True(clock.Elapsed(T0.AddSeconds(26)) >= high);
    }
}
