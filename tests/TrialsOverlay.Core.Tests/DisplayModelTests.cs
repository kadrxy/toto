namespace TrialsOverlay.Core.Tests;

public sealed class DisplayModelTests
{
    [Theory]
    [InlineData("978978", 978)] [InlineData("35035", 35)] [InlineData("0", 0)]
    public void Seed_Short(string seed, int n) => Assert.Equal(n, SeedNumber.Short(seed));

    [Theory]
    [InlineData("1001000")] [InlineData("123456")] [InlineData("-1001")] [InlineData("abc")] [InlineData(null)]
    public void Seed_NoShort(string? seed) => Assert.Null(SeedNumber.Short(seed));

    [Fact] public void Seed_Label() { Assert.Equal("#978", SeedNumber.Label("978978")); Assert.Equal("123456", SeedNumber.Label("123456")); }

    [Fact] public void Badge_Easy() => Assert.Equal(new DifficultyBadge("GİRİŞ", "Giriş", "#D4E157"), DifficultyBadge.For("Easy"));
    [Fact] public void Badge_Insane() => Assert.Equal(new DifficultyBadge("PSİKOCERRAHİ", "Psikocerrahi", "#D50000"), DifficultyBadge.For("Insane"));
    [Fact] public void Badge_Unknown() => Assert.Null(DifficultyBadge.For("Nightmare"));
    [Fact] public void Badge_Undefined_IsNull()
    {
        Assert.Null(DifficultyBadge.For("Undefined")); // a game term in every locale file, but no badge (P15)
        Assert.Null(DifficultyBadge.For(null));
    }

    [Theory]
    [InlineData("RES_MT01", "RESORT")] [InlineData("TSR_MT01", "TELEVISION STUDIO")] [InlineData("AET_MT01", "ESCAPE")]
    [InlineData("mhs_mt01", "DOCKS")] [InlineData("SM_Trial", "SHOPPING MALL")]
    public void Map_Names(string id, string map) => Assert.Equal(map, MapNames.For(id));

    [Fact] public void Map_Unknown() => Assert.Null(MapNames.For("ZZ_MT01"));

    [Theory]
    [InlineData("RES_MT01", "photo_RES_MT01")] [InlineData("RE_Trial", "photo_RE_Trial")] [InlineData("DTS_MT01", "photo_DRS_MT01")]
    public void Art_Photo(string id, string name) => Assert.Equal(name, ArtNames.Photo(id));

    [Fact] public void Art_Photo_LowerCaseId() => Assert.Equal("photo_RE_Trial", ArtNames.Photo("re_trial"));

    [Fact]
    public void ArtNames_SymbolHelpers()
    {
        Assert.Equal(ArtNames.CluesmallMoon, ArtNames.BeguileSymbol("moon"));
        Assert.Equal(ArtNames.WttSymbolWashhands, ArtNames.TruthSign("washhands"));
        Assert.Equal("variator_mirrorworld", ArtNames.VariatorMirrorWorld);
    }

    [Fact] public void Art_NoPhoto() { Assert.Null(ArtNames.Photo("AET_MT02")); Assert.Null(ArtNames.Photo("XYZ_MT01")); }

    [Fact] public void Card_SolveTheMurder()
    {
        var s = TrialState.Inactive.Apply(new StageInfoEvent(null, "p", "RES_MT01", "Easy", "978978"))
            .Apply(new PhaseChangedEvent(new DateTime(2026, 12, 6, 14, 0, 0), "StageStarted"));
        var card = TrialCard.From(s, new NetworkInfo("ap-southeast-1", 60), new DateTime(2026, 12, 6, 14, 3, 12));
        Assert.Equal(new TrialCard("Solve The Murder", "RESORT", "photo_RES_MT01", DifficultyBadge.For("Easy"),
            "978978", "#978", "Asya (Singapur)", "60 ms", "3:12"), card);
    }

    [Fact] public void Seedless_Card_HasNoSeed()
    {
        var s = TrialState.Inactive.Apply(LogParser.Parse(LogParserTests.SeedlessInfoLine)!)
            .Apply(new PhaseChangedEvent(new DateTime(2026, 12, 7, 9, 41, 0), "StageStarted"));
        var card = TrialCard.From(s, new NetworkInfo("ap-southeast-1", 60), new DateTime(2026, 12, 7, 9, 44, 12));
        Assert.Equal(new TrialCard("Solve The Murder", "RESORT", "photo_RES_MT01", DifficultyBadge.For("Easy"),
            null, null, "Asya (Singapur)", "60 ms", "3:12"), card);
    }

    [Fact] public void Card_UnknownRegion() => Assert.Equal("—",
        TrialCard.From(TrialState.Inactive.Apply(new StageInfoEvent(null, "p", "RES_MT01", "Easy", "978978")), NetworkInfo.Unknown, DateTime.Now).Region);
}
