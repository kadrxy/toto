using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class CloseActionTests
{
    [Theory]
    [InlineData(false, false, false, CloseOutcome.Exit)]
    [InlineData(false, false, true, CloseOutcome.Exit)]
    [InlineData(false, true, false, CloseOutcome.Exit)]
    [InlineData(false, true, true, CloseOutcome.Exit)]
    [InlineData(true, false, false, CloseOutcome.Hide)]
    [InlineData(true, false, true, CloseOutcome.Exit)]
    [InlineData(true, true, false, CloseOutcome.Exit)]
    [InlineData(true, true, true, CloseOutcome.Exit)]
    public void For_Table(bool background, bool sessionEnding, bool quitRequested, CloseOutcome expected) =>
        Assert.Equal(expected, CloseAction.For(background, sessionEnding, quitRequested));
}
