using TrialsOverlay.Core;

namespace TrialsOverlay.Core.Tests;

public class BroadcastLightsTests
{
    // Every key of the 30-button panel in panel order: letters A-O, then numbers 01-05, 11-15, 21-25.
    static IEnumerable<(bool IsLetter, int Value)> PanelKeys()
    {
        for (var letter = 'A'; letter <= 'O'; letter++) yield return (true, letter);
        for (var row = 0; row < 3; row++)
            for (var col = 1; col <= 5; col++) yield return (false, row * 10 + col);
    }

    static string LitKeys(BroadcastLights lights) =>
        string.Join(' ', PanelKeys().Where(k => lights.IsLit(k.IsLetter, k.Value))
            .Select(k => k.IsLetter ? ((char)k.Value).ToString() : k.Value.ToString("00")));

    [Fact]
    public void Code_LightsItsThreeLettersAndThreeNumbers_Only()
    {
        var lights = BroadcastLights.Of("C01 I14 L25");
        Assert.NotNull(lights);
        Assert.Equal("C I L 01 14 25", LitKeys(lights!));
        Assert.Equal(6, PanelKeys().Count(k => lights!.IsLit(k.IsLetter, k.Value)));
    }

    [Fact]
    public void Code_ParsedAsTheEntryDoes_LowercaseAndSpaces()
    {
        var lights = BroadcastLights.Of("  e05 j15\to21 ");
        Assert.NotNull(lights);
        Assert.Equal("E J O 05 15 21", LitKeys(lights!));
    }

    [Fact]
    public void Code_InAnyRowOrder_LightsTheSameKeys()
    {
        Assert.Equal(LitKeys(BroadcastLights.Of("C01 I14 L25")!), LitKeys(BroadcastLights.Of("L25 C01 I14")!));
    }

    [Fact]
    public void NumberOfAnotherRowThanItsLetter_IsNotLit()
    {
        // 14 is lit by I14; 04 and 24 (the same column in the other rows) are not.
        var lights = BroadcastLights.Of("C01 I14 L25")!;
        Assert.True(lights.IsLit(false, 14));
        Assert.False(lights.IsLit(false, 4));
        Assert.False(lights.IsLit(false, 24));
        Assert.False(lights.IsLit(true, 'A'));
    }

    [Fact]
    public void KeysOutsideThePanel_AreNeverLit()
    {
        var lights = BroadcastLights.Of("C01 I14 L25")!;
        Assert.False(lights.IsLit(true, 'P'));
        Assert.False(lights.IsLit(true, 'c'));
        Assert.False(lights.IsLit(false, 0));
        Assert.False(lights.IsLit(false, 10));
        Assert.False(lights.IsLit(false, 26));
        Assert.False(lights.IsLit(false, -1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("C01 I14")]
    [InlineData("C01 I14 L25 A01")]
    [InlineData("C11 I14 L25")]
    [InlineData("P01 I14 L25")]
    [InlineData("C1 I14 L25")]
    [InlineData("C01I14L25")]
    [InlineData("Taç 2, Kupa 3")]
    public void CodeThatDoesNotParse_LightsNothing(string? code) => Assert.Null(BroadcastLights.Of(code));
}
