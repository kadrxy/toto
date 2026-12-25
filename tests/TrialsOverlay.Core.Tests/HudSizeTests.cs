using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class HudSizeTests
{
    [Theory]
    [InlineData(50, 0.5)]
    [InlineData(75, 0.75)]
    [InlineData(100, 1)]
    [InlineData(125, 1.25)]
    [InlineData(150, 1.5)]
    [InlineData(0, 1)]
    [InlineData(60, 1)]
    [InlineData(200, 1)]
    [InlineData(-50, 1)]
    public void Factor_StepsOnly(int percent, double expected) => Assert.Equal(expected, HudSize.Factor(percent));

    [Fact]
    public void Text_Turkish_PercentFirst() => Assert.Equal("%50", HudSize.Text(50, Locales.Culture("tr-TR")));

    [Fact]
    public void Text_English_PercentLast() => Assert.Equal("150%", HudSize.Text(150, Locales.Culture("en-US")));

    [Fact]
    public void Text_EveryLocale_DigitsAndNoFormatCharacters()
    {
        foreach (var id in Locales.All)
            foreach (var step in AppSettings.Sizes)
            {
                var text = HudSize.Text(step, Locales.Culture(id));
                Assert.Contains(step.ToString(System.Globalization.CultureInfo.InvariantCulture), text);
                Assert.Equal(Locales.WithoutFormatCharacters(text), text);
            }
    }

    [Fact]
    public void PanelShape_Default() => Assert.Equal(new PanelShape(100, 4, PanelFlow.Rows), PanelShape.Default);

    [Fact]
    public void PanelShape_Of_ReadsTheSettings() =>
        Assert.Equal(new PanelShape(125, 2, PanelFlow.Columns),
            PanelShape.Of(AppSettings.Default with { PanelSize = 125, PanelPerRow = 2, PanelFlow = PanelFlow.Columns }));

    [Theory]
    [InlineData(1706.6666666666667, 1.5, 568.8888888888889)]
    [InlineData(2560, 0.5, 1920)]
    [InlineData(1280, 1, 640)]
    public void Cap_DividesTheMaxWidthBySize(double area, double size, double expected) =>
        Assert.Equal(expected, IslandFit.Cap(area, size), 1e-9);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Cap_BadSize_IsTheMaxWidth(double size) => Assert.Equal(640, IslandFit.Cap(1280, size));
}
