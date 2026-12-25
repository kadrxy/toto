namespace TrialsOverlay.Core.Tests;

// Final fix wave M2: the theme switch hands the new shell to the window, the online part and the island through Steps.RunEach.
public sealed class StepsTests
{
    [Fact]
    public void RunEach_AThrowSkipsNoLaterStep_AndTheFirstReasonIsGiven()
    {
        var ran = new List<int>();
        var failed = Steps.RunEach(
            () => ran.Add(1),
            () => { ran.Add(2); throw new InvalidOperationException("pencere"); },
            () => ran.Add(3),
            () => { ran.Add(4); throw new InvalidOperationException("ada"); });
        Assert.Equal(new[] { 1, 2, 3, 4 }, ran);
        Assert.Equal("pencere", failed);
    }

    [Fact]
    public void RunEach_EveryStepRan_GivesNull()
    {
        var ran = 0;
        Assert.Null(Steps.RunEach(() => ran++, () => ran++, () => ran++));
        Assert.Equal(3, ran);
    }

    [Fact] public void Reason_IsTheMessage() => Assert.Equal("disk dolu", Steps.Reason(new IOException("disk dolu")));

    [Fact] public void Reason_BlankMessage_IsTheTypeName() => Assert.Equal(nameof(InvalidOperationException), Steps.Reason(new InvalidOperationException(" ")));
}
