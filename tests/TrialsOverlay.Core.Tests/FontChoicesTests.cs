using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

/// <summary>The five UI fonts: their order, names, fallbacks and the width-match factor.</summary>
public class FontChoicesTests
{
    [Theory]
    [InlineData(FontChoice.Inter)] [InlineData(FontChoice.SegoeUi)] [InlineData(FontChoice.Oswald)]
    public void Scale_InterSegoeAndOswaldAreOne(FontChoice choice) => Assert.Equal(1.0, FontChoices.Scale(choice));

    [Theory]
    [InlineData(FontChoice.CourierPrime)] [InlineData(FontChoice.SpecialElite)]
    public void Scale_WideFacesAreBetweenSevenTenthsAndOne(FontChoice choice) =>
        Assert.InRange(FontChoices.Scale(choice), 0.70, 0.9999);

    [Fact]
    public void Family_Names() =>
        Assert.Equal(new[] { "Inter", "Segoe UI", "Oswald", "Courier Prime", "Special Elite" }, FontChoices.All.Select(FontChoices.Family));

    [Fact]
    public void Fallback_EndsWithTodaysChain()
    {
        foreach (var choice in Enum.GetValues<FontChoice>())
            Assert.EndsWith("Segoe UI, Microsoft YaHei UI", FontChoices.Family(choice) + ", " + FontChoices.Fallback(choice));
        Assert.Equal("Consolas, Segoe UI, Microsoft YaHei UI", FontChoices.Fallback(FontChoice.CourierPrime));
        Assert.Equal("Microsoft YaHei UI", FontChoices.Fallback(FontChoice.SegoeUi));
    }

    [Fact]
    public void All_IsTheRowOrder() =>
        Assert.Equal(new[] { FontChoice.Inter, FontChoice.SegoeUi, FontChoice.Oswald, FontChoice.CourierPrime, FontChoice.SpecialElite }, FontChoices.All);

    [Fact]
    public void Bundled_AllButSegoeUi()
    {
        foreach (var choice in Enum.GetValues<FontChoice>())
            Assert.Equal(choice != FontChoice.SegoeUi, FontChoices.Bundled(choice));
    }
}
