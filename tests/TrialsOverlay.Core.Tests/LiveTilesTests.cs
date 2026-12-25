namespace TrialsOverlay.Core.Tests;

public sealed class LiveTilesTests
{
    [Theory]
    [InlineData("Easy", 1)] [InlineData("Normal", 2)] [InlineData("Hard", 3)] [InlineData("Insane", 4)]
    [InlineData("Undefined", 0)] [InlineData("easy", 0)] [InlineData(null, 0)]
    public void Level(string? difficulty, int expected) => Assert.Equal(expected, LiveTiles.Level(difficulty));

    [Theory]
    [InlineData(0, 4)] [InlineData(38, 4)] [InlineData(59, 4)] [InlineData(60, 3)] [InlineData(99, 3)]
    [InlineData(100, 2)] [InlineData(149, 2)] [InlineData(150, 1)] [InlineData(999, 1)] [InlineData(-1, 0)]
    public void Bars(int ping, int expected) => Assert.Equal(expected, LiveTiles.Bars(ping));

    [Fact] public void Bars_NoPingIsNone() => Assert.Equal(0, LiveTiles.Bars(null));
}
