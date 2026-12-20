namespace TrialsOverlay.Core.Tests;

// The owner's ruling (2026-12-19): every screen shows CHJ_MT02 as Spiral, Skull, Triangle, Sun, Star. The stored code (the
// archive, the server, the votes) keeps its canonical order Skull, Spiral, Triangle, Star, Sun.
public class DecoderDisplayOrderTests
{
    const string Archive = "Skull 981 · Spiral 143 · Triangle 628 · Star 581 · Sun 457";
    const string Shown = "Spiral 143 · Skull 981 · Triangle 628 · Sun 457 · Star 581";

    [Fact] public void Chj_StationsAreInDisplayOrder_CanonicalOrderIsKept()
    {
        var chj = DecoderCode.For("CHJ_MT02")!;
        Assert.Equal(new[] { "Spiral", "Skull", "Triangle", "Sun", "Star" }, chj.Stations.Select(s => s.Symbol));
        Assert.Equal(new[] { "Skull", "Spiral", "Triangle", "Star", "Sun" }, chj.Order);
        Assert.Equal(2, chj.StartBox);
    }

    [Fact] public void Chj_EntryStartsOnTriangleAndMovesSunStarSpiralSkull()
    {
        var entry = new DecoderEntry(DecoderCode.For("CHJ_MT02")!, 5);
        var seen = new List<string?>();
        for (var i = 0; i < 5; i++)
        {
            seen.Add(entry.SymbolOf(entry.ActiveBox));
            entry.PutDigit(1); entry.PutDigit(2); entry.PutDigit(3);
        }
        Assert.Equal(new[] { "Triangle", "Sun", "Star", "Spiral", "Skull" }, seen);
    }

    [Fact] public void Chj_EntryCodeIsStoredCanonically()
    {
        var entry = new DecoderEntry(DecoderCode.For("CHJ_MT02")!, 5);
        Assert.True(DecoderCode.TryParse("CHJ_MT02", Archive, out _));
        entry.Load(Archive);
        Assert.Equal(Archive, entry.Code);
        Assert.Equal("Spiral", entry.SymbolOf(0));
        Assert.Equal("Skull", entry.SymbolOf(1));
        Assert.Equal("Star", entry.SymbolOf(4));
    }

    [Fact] public void DisplayParts_ChjArchiveCode_ShowsStationOrder()
    {
        var trial = DecoderCode.For("CHJ_MT02")!;
        Assert.True(DecoderCode.TryParse("CHJ_MT02", Archive, out var v));
        Assert.Equal(new[] { "Spiral", "Skull", "Triangle", "Sun", "Star" }, DecoderCode.DisplayParts(trial, v.Parts).Select(p => p.Symbol));
        Assert.Equal(Shown, DecoderCode.DisplayText("CHJ_MT02", Archive));
        Assert.Equal(Archive, DecoderCode.Format(trial, v.Parts));
    }

    [Theory]
    [InlineData("MHS_MT01", "Triangle 438 · Skull 345 · Sun 574")]
    [InlineData("MH_Trial", "Eye 615 · Skull 482 · Spiral 207 · Sun 931")]
    [InlineData("MH_Trial", "Eye 615 · Triangle 015 · Star 098")]
    public void DisplayParts_OtherTrials_LookAsBefore(string id, string text)
    {
        Assert.True(DecoderCode.TryParse(id, text, out var v));
        Assert.Equal(text, DecoderCode.DisplayText(id, text));
        Assert.Equal(v.Parts, DecoderCode.DisplayParts(DecoderCode.For(id)!, v.Parts.Reverse()));
    }

    [Fact] public void DisplayText_UnparsedCode_IsGivenBack() => Assert.Equal("Skull 1", DecoderCode.DisplayText("CHJ_MT02", "Skull 1"));

    [Fact] public void ShortLine_AndIslandTiles_AndSummary_ShowStationOrder()
    {
        Assert.Equal("143 981 628 457 581", CodeCandidates.Short("CHJ_MT02", Archive));
        Assert.Equal("143 981 628 457 581", IslandTiles.Line("CHJ_MT02", Archive).Text);
        Assert.Equal(new[] { "143", "981", "628", "457", "581" }, IslandTiles.For("CHJ_MT02", Archive).Tiles!.Select(t => t.Text));
        Assert.Equal(Shown, CodeSummary.For("CHJ_MT02", Archive).Text);
    }

    [Fact] public void Canonical_StaysStored() => Assert.Equal(Archive, PuzzleCatalog.Canonical("CHJ_MT02", Shown));

    [Fact] public void Draft_IsInStationOrder()
    {
        var entry = new DecoderEntry(DecoderCode.For("CHJ_MT02")!, 5);
        entry.Load(Archive);
        Assert.Equal("Spiral 143 · Skull 981 · Triangle 628 · Sun 457 · Star 581", entry.Draft);
    }
}
