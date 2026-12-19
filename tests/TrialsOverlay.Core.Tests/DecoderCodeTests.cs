using System.Globalization;
using System.Text.Json;

namespace TrialsOverlay.Core.Tests;

public class DecoderCodeTests
{
    [Fact] public void Symbols_FamilyOrder() =>
        Assert.Equal(new[] { "Eye", "Triangle", "Skull", "Spiral", "Sun", "Star" }, DecoderCode.Symbols);

    [Fact] public void Symbol_IgnoresCase_PentagramIsStar()
    {
        Assert.Equal("Star", DecoderCode.Symbol("pentagram"));
        Assert.Equal("Skull", DecoderCode.Symbol("SKULL"));
        Assert.Null(DecoderCode.Symbol("Kafatası"));
        Assert.Null(DecoderCode.Symbol(null));
    }

    [Fact] public void For_KnowsTheThreeTrials()
    {
        var mhs = DecoderCode.For("mhs_mt01")!;
        Assert.Equal("ShippingYard", mhs.Stations[0].Place);
        Assert.Equal(new[] { "Spiral", "Sun", "Star" }, mhs.Stations[2].Choices);
        var chj = DecoderCode.For("CHJ_MT02")!;
        Assert.Equal(2, chj.StartBox);
        Assert.Equal(DecoderPad.Row, chj.Pad);
        Assert.True(DecoderCode.For("MH_Trial")!.PicksInRow);
        Assert.Null(DecoderCode.For("RES_MT01"));
    }

    [Theory]
    [InlineData("MHS_MT01", "Triangle 438 · Skull 345 · Sun 574")]
    [InlineData("CHJ_MT02", "Skull 598 · Spiral 756 · Triangle 745 · Star 462 · Sun 923")]
    [InlineData("MH_Trial", "Eye 615 · Skull 482 · Spiral 207 · Sun 931")]
    [InlineData("MH_Trial", "Eye 615 · Triangle 015 · Star 098")]
    public void RoundTrip_Pinned(string id, string text)
    {
        Assert.True(DecoderCode.TryParse(id, text, out var v));
        Assert.Equal(text, DecoderCode.Format(DecoderCode.For(id)!, v.Parts));
    }

    [Theory]
    [InlineData("MHS_MT01", "  sun 574·triangle 438 ·  SKULL   345 ", "Triangle 438 · Skull 345 · Sun 574")]
    [InlineData("MHS_MT01", "Triangle 438 · Skull 345 · Pentagram 574", "Triangle 438 · Skull 345 · Star 574")]
    [InlineData("MH_Trial", "Sun 931 · Eye 615 · Spiral 207 · Skull 482", "Eye 615 · Skull 482 · Spiral 207 · Sun 931")]
    public void Parse_IsTolerant(string id, string typed, string canonical)
    {
        Assert.True(DecoderCode.TryParse(id, typed, out var v));
        Assert.Equal(canonical, DecoderCode.Format(DecoderCode.For(id)!, v.Parts));
    }

    [Fact] public void Parse_IsTolerant_UnderTurkishCulture()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.True(DecoderCode.TryParse("MHS_MT01", "TRIANGLE 438 · skull 345 · SUN 574", out _));
        }
        finally { CultureInfo.CurrentCulture = old; }
    }

    [Theory]
    [InlineData("MHS_MT01", "Triangle 438 · Skull 345")] [InlineData("MHS_MT01", "Triangle 438 · Skull 345 · Sun 574 · Star 111")]
    [InlineData("MHS_MT01", "Triangle 438 · Skull 345 · Eye 574")] [InlineData("MHS_MT01", "Triangle 438 · Triangle 345 · Sun 574")]
    [InlineData("MHS_MT01", "Triangle 43 · Skull 345 · Sun 574")] [InlineData("MHS_MT01", "Triangle 4380 · Skull 345 · Sun 574")]
    [InlineData("MHS_MT01", "Triangle ٤٣٨ · Skull 345 · Sun 574")] [InlineData("MHS_MT01", "Triangle438 · Skull 345 · Sun 574")]
    [InlineData("MHS_MT01", "Triangle 438, Skull 345, Sun 574")] [InlineData("MHS_MT01", "Triangle 438 ·· Skull 345 · Sun 574")]
    [InlineData("MHS_MT01", "Üçgen 438 · Kafatası 345 · Güneş 574")] [InlineData("MHS_MT01", "")] [InlineData("MHS_MT01", null)]
    [InlineData("CHJ_MT02", "Skull 598 · Spiral 756 · Triangle 745 · Star 462")] [InlineData("CHJ_MT02", "Skull 598 · Spiral 756 · Triangle 745 · Star 462 · Star 923")]
    [InlineData("MH_Trial", "Skull 482 · Spiral 207 · Sun 931")] [InlineData("MH_Trial", "Eye 615 · Skull 482")]
    [InlineData("MH_Trial", "Eye 615 · Skull 482 · Skull 207")] [InlineData("MH_Trial", "Eye 615 · Eye 482 · Spiral 207")]
    [InlineData("RES_MT01", "Triangle 438 · Skull 345 · Sun 574")]
    public void Rejects(string id, string? text) => Assert.False(DecoderCode.TryParse(id, text, out _));

    [Theory] [InlineData(null, 4)] [InlineData(0, 4)] [InlineData(1, 3)] [InlineData(2, 3)] [InlineData(3, 4)] [InlineData(4, 4)] [InlineData(5, 4)]
    public void BoxesFor(int? players, int boxes) => Assert.Equal(boxes, DecoderCode.BoxesFor(players));

    [Theory]
    [InlineData("MHS_MT01", "Triangle", false), InlineData("MHS_MT01", "Skull", false), InlineData("MHS_MT01", "Spiral", true)]
    [InlineData("MHS_MT01", "Star", true), InlineData("MH_Trial", "Eye", false), InlineData("MH_Trial", "Skull", true)]
    [InlineData("MH_Trial", "Sun", true), InlineData("CHJ_MT02", "Skull", false), InlineData("CHJ_MT02", "Sun", false)]
    public void IsPick_SymbolNoStationFixes(string id, string symbol, bool expected) =>
        Assert.Equal(expected, DecoderCode.IsPick(DecoderCode.For(id)!, symbol));

    [Fact] public void EntryBoxes_NeverBelowEdited()
    {
        var mh = DecoderCode.For("MH_Trial")!;
        DecoderValue Value(params string[] symbols) => new(symbols.Select(s => new DecoderPart(s, "123")).ToArray());
        Assert.Equal(4, DecoderCode.EntryBoxes(mh, 2, Value("Eye", "Triangle", "Skull", "Sun")));
        Assert.Equal(3, DecoderCode.EntryBoxes(mh, 2, null));
        Assert.Equal(4, DecoderCode.EntryBoxes(mh, 4, Value("Eye", "Triangle", "Skull")));
        Assert.Equal(3, DecoderCode.EntryBoxes(DecoderCode.For("MHS_MT01")!, 4, null));
        Assert.Equal(5, DecoderCode.EntryBoxes(DecoderCode.For("CHJ_MT02")!, 2, null));
    }

    [Fact] public void Archive_RowsRoundTripByteIdentical()
    {
        var archive = Path.Combine(SafetyGuardTests.RepoRoot(), "server", "data", "community.json");
        // The archive is private data: the public source snapshot has no server/data, so there is nothing to check there.
        if (!File.Exists(archive)) return;
        using var doc = JsonDocument.Parse(File.ReadAllText(archive));
        int chj = 0, mhs = 0;
        foreach (var e in doc.RootElement.GetProperty("entries").EnumerateArray())
        {
            var trial = e.GetProperty("trial").GetString()!;
            if (trial != "CHJ_MT02" && trial != "MHS_MT01") continue;
            var code = e.GetProperty("code").GetString()!;
            Assert.True(DecoderCode.TryParse(trial, code, out var v), trial + ": " + code);
            Assert.Equal(code, DecoderCode.Format(DecoderCode.For(trial)!, v.Parts));
            if (trial == "CHJ_MT02") chj++; else mhs++;
        }
        Assert.True(chj >= 882, "CHJ_MT02 rows: " + chj);
        Assert.True(mhs >= 11, "MHS_MT01 rows: " + mhs);
    }
}
