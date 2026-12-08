namespace TrialsOverlay.Core.Tests;

public class RegionNamesTests
{
    [Theory]
    [InlineData("us-east-1", "ABD Doğu")][InlineData("us-west-2", "ABD Batı")][InlineData("sa-east-1", "Güney Amerika")]
    [InlineData("eu-central-1", "Avrupa (Orta)")][InlineData("ap-northeast-2", "Asya (Kore)")][InlineData("ap-southeast-1", "Asya (Singapur)")]
    [InlineData("ap-southeast-2", "Okyanusya (Avustralya)")][InlineData("AP-SOUTHEAST-1", "Asya (Singapur)")][InlineData("me-central-1", "ME-CENTRAL-1")]
    public void Display_Maps(string id, string name) => Assert.Equal(name, RegionNames.Display(id));
}
