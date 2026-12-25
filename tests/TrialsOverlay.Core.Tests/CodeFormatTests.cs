using System.Globalization;

namespace TrialsOverlay.Core.Tests;

public class CodeFormatTests
{
    [Theory]
    [InlineData("RES_MT01", PuzzleFormat.Murder)] [InlineData("res_mt01", PuzzleFormat.Murder)]
    [InlineData("TSR_MT01", PuzzleFormat.Broadcast)] [InlineData("NEW_MT01", PuzzleFormat.Soon)]
    public void Catalog_Format(string id, PuzzleFormat f) => Assert.Equal(f, PuzzleCatalog.For(id));
    [Theory] [InlineData("FPI_MT01", PuzzleFormat.Beguile)] [InlineData("fpi_mt02", PuzzleFormat.Truth)]
    [InlineData("PFC_MT01", PuzzleFormat.Beguile)] [InlineData("pfc_mt01", PuzzleFormat.Beguile)]
    [InlineData("NEW_MT01", PuzzleFormat.Soon)] [InlineData("CH_Trial", PuzzleFormat.Soon)] [InlineData("PSA_MT01", PuzzleFormat.Soon)]
    public void Catalog_NewFormats(string id, PuzzleFormat f) => Assert.Equal(f, PuzzleCatalog.For(id));
    // The owner's correction of 2026-12-08: PSA_MT01 has a code, TS_Trial and AET_MT02 have none.
    public static TheoryData<string> NoCodeIds => new() { "FPB_MT01","FPB_MT02","FPB_MT03","FPC_MT01","FPC_MT02","CHA_MT01","CHA_MT02","CHA_MT03","PSB_MT02","PSB_MT03","PSO_MT01","PSO_MT02","ORS_MT01","ORI_MT01","ORI_MT02","MHS_MT02","MHS_MT03","MHS_MT04","TFS_MT02","TFS_MT03","TFW_MT02","DTS_MT03","SM_Trial","SMC_MT01","SMC_MT02","SMC_MT03",
        "FP_Trial","CHJ_MT03","PS_Trial","PSB_MT01","OR_Trial","ORS_MT02","ORS_MT03","TF_Trial","TFS_MT01","TFW_MT01","TFW_MT03","DT_Trial","DTS_MT02","RES_MT02","TS_Trial","TSR_MT02","AET_MT01","AET_MT02","RE_Trial" };
    public static TheoryData<string> SoonIds => new() { "SR_Trial", "SRR_MT01", "SRR_MT03", "CH_Trial", "CHJ_MT01", "PSA_MT01",
        "SRR_MT02", "DTS_MT01", "PF_Trial", "RES_MT03", "BL_Trial" };
    public static TheoryData<string> DecoderIds => new() { "MHS_MT01", "CHJ_MT02", "MH_Trial" };
    [Theory] [MemberData(nameof(DecoderIds))] public void Catalog_Decoder(string id) => Assert.Equal(PuzzleFormat.Decoder, PuzzleCatalog.For(id));
    [Theory] [MemberData(nameof(SoonIds))] public void Catalog_Soon(string id) => Assert.Equal(PuzzleFormat.Soon, PuzzleCatalog.For(id));
    [Theory] [InlineData("NEW_MT01")] [InlineData("ZZ_MT01")] [InlineData("zz_trial")] [InlineData("")]
    public void For_UnknownIsSoon(string id) => Assert.Equal(PuzzleFormat.Soon, PuzzleCatalog.For(id));
    [Theory] [InlineData("bl_trial")] [InlineData("res_mt03")] [InlineData("ch_trial")]
    public void For_SoonIgnoresCase(string id) => Assert.Equal(PuzzleFormat.Soon, PuzzleCatalog.For(id));
    [Fact] public void Designed_AreEight() => Assert.Equal(8, TrialCatalog.Ids.Count(id => !PuzzleCatalog.ShowsPanel(PuzzleCatalog.For(id))));
    [Fact] public void Enum_HasNoFreeText() => Assert.DoesNotContain("FreeText", Enum.GetNames<PuzzleFormat>());
    [Theory] [InlineData("CH_Trial", "anything")] [InlineData("ZZ_MT01", "ABC")]
    public void Parses_SoonNever(string id, string code) => Assert.False(PuzzleCatalog.Parses(id, code));
    [Fact] public void Catalog_EveryTrialClassified()
    {
        var entries = (string[])typeof(TrialCatalog).GetField("Entries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        var none = NoCodeIds.Select(r => ((string)r[0]).ToUpperInvariant()).ToHashSet();
        var soon = SoonIds.Select(r => ((string)r[0]).ToUpperInvariant()).ToHashSet();
        var other = new HashSet<string> { "RES_MT01", "TSR_MT01", "FPI_MT01", "PFC_MT01", "FPI_MT02" };
        var decoder = DecoderIds.Select(r => ((string)r[0]).ToUpperInvariant()).ToHashSet();
        Assert.Equal(45, none.Count); Assert.Equal(3, decoder.Count); Assert.Equal(5, other.Count); Assert.Equal(11, soon.Count);
        Assert.Equal(64, entries.Length);
        foreach (var e in entries)
        {
            var id = e[..e.IndexOf(' ')].ToUpperInvariant();
            Assert.Equal(1, (none.Contains(id) ? 1 : 0) + (other.Contains(id) ? 1 : 0) + (decoder.Contains(id) ? 1 : 0) + (soon.Contains(id) ? 1 : 0));
        }
    }
    [Theory] [MemberData(nameof(NoCodeIds))] public void Catalog_None(string id) => Assert.Equal(PuzzleFormat.None, PuzzleCatalog.For(id));
    [Theory] [InlineData("SR_Trial")] [InlineData("srr_mt01")] [InlineData("SRR_MT03")]
    public void For_Soon(string id)
    {
        Assert.Equal(PuzzleFormat.Soon, PuzzleCatalog.For(id));
        Assert.False(PuzzleCatalog.Parses(id, "7294"));
        Assert.True(PuzzleCatalog.ShowsPanel(PuzzleFormat.Soon));
        Assert.True(PuzzleCatalog.ShowsPanel(PuzzleFormat.None));
    }
    // The owner, 2026-12-24: Exfiltrate the Prison takes four symbols like Beguile the Children, and a symbol may repeat.
    [Theory] [InlineData("PFC_MT01")] [InlineData("pfc_mt01")]
    public void Prison_TakesTheBeguileFormat(string id)
    {
        Assert.Equal(PuzzleFormat.Beguile, PuzzleCatalog.For(id));
        Assert.True(PuzzleCatalog.HasEntry(id));
        Assert.True(PuzzleCatalog.Parses(id, "crown crown moon club"));
        Assert.False(PuzzleCatalog.Parses(id, "4601"));
        Assert.Equal("crown crown moon club", PuzzleCatalog.Canonical(id, "  Crown CROWN moon  Club "));
    }
    [Fact] public void NoCode_Has45()
    {
        var entries = (string[])typeof(TrialCatalog).GetField("Entries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        Assert.Equal(45, entries.Count(e => PuzzleCatalog.For(e[..e.IndexOf(' ')]) == PuzzleFormat.None));
    }

    [Fact] public void Beguile_RoundTrip() { Assert.True(BeguileCode.TryParse("moon spades heart moon", out var s)); Assert.Equal(new[] { "moon", "spades", "heart", "moon" }, s); Assert.Equal("moon spades heart moon", BeguileCode.Format(s)); }
    [Fact] public void Beguile_Parse_IsLenientAndCanonical()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            foreach (var c in new[] { "en-US", "tr-TR" })
            {
                CultureInfo.CurrentCulture = new CultureInfo(c);
                Assert.True(BeguileCode.TryParse("  MOON  spades Heart moon ", out var s)); Assert.Equal("moon spades heart moon", BeguileCode.Format(s));
            }
        }
        finally { CultureInfo.CurrentCulture = old; }
    }
    [Theory] [InlineData("moon spades heart")] [InlineData("moon spades heart moon star")] [InlineData("moon spades kalp moon")] [InlineData("")] [InlineData(null)]
    public void Beguile_Rejects(string? t) => Assert.False(BeguileCode.TryParse(t, out _));
    [Fact] public void Beguile_TenSymbolsInOrderWithNames()
    {
        Assert.Equal(new[] { "crown", "heart", "club", "spades", "diamond", "star", "eye", "moon", "fire", "bunny" }, BeguileCode.Symbols);
        foreach (var k in BeguileCode.Symbols) Assert.False(string.IsNullOrWhiteSpace(WindowText.BeguileSymbol(k)));
    }

    internal const string Full = "4|IllusionCube.sharing.4 Library.water.7 RabbitBedroom.book.2 QueenThrone.apple.9|Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1|WallOfEyes.dumbbells.8 CarrotStorage.sleep.2 SpaceStation.washhands.7 Storm.cleaning.4";
    internal const string Partial = "4|IllusionCube.sharing.4 Library.water.7 RabbitBedroom.book.2 QueenThrone.apple.9|Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1|";
    [Fact] public void Truth_RoundTrip_Full() { Assert.True(TruthCode.TryParse(Full, out var v)); Assert.Equal(4, v.Devices); Assert.Equal(3, v.Rounds.Count); Assert.Equal(new TruthEntry("IllusionCube", "sharing", 4), v.Rounds[0][0]); Assert.Equal(Full, TruthCode.Format(v)); }
    [Fact] public void Truth_RoundTrip_Partial() { Assert.True(TruthCode.TryParse(Partial, out var v)); Assert.Empty(v.Rounds[2]); Assert.Equal(Partial, TruthCode.Format(v)); }
    [Fact] public void Truth_Parse_IsLenientAndCanonical() { Assert.True(TruthCode.TryParse("2| illusioncube.SHARING.4   library.Water.7 ||", out var v)); Assert.Equal("2|IllusionCube.sharing.4 Library.water.7||", TruthCode.Format(v)); }
    [Theory] [InlineData("3|IllusionCube.sharing.4||")] [InlineData("2|IllusionCube.sharing.4 Library.water.7 Storm.book.1||")] [InlineData("4|||")]
    [InlineData("4|Kitchen.water.4||")] [InlineData("4|Library.teddy.4||")] [InlineData("4|Library.water.0||")] [InlineData("4|Library.water.10||")]
    [InlineData("4|Library.water.4|")] [InlineData("4|Library.water.4|||")] [InlineData("Library.water.4")] [InlineData(null)]
    public void Truth_Rejects(string? t) => Assert.False(TruthCode.TryParse(t, out _));
    [Fact] public void Truth_DuplicatesAllowed() => Assert.True(TruthCode.TryParse("4|Library.water.7 Library.water.7||", out _));
    [Fact] public void Truth_RoomsAndSigns()
    {
        // 19 rooms: the Hourglass is the first Zemin kat room (the owner, 2026-12-24: "1. turun cihazları orada ve ilk tur
        // orada başlıyor"; the picker had no Hourglass, so round 1 could not be completed).
        Assert.Equal(19, TruthCode.Rooms.Count);
        Assert.Equal(9, TruthCode.Rooms.Count(r => r.Floor == TruthFloor.Ground)); Assert.Equal(6, TruthCode.Rooms.Count(r => r.Floor == TruthFloor.Upper)); Assert.Equal(4, TruthCode.Rooms.Count(r => r.Floor == TruthFloor.RabbitHole));
        Assert.Equal(new TruthRoom("Hourglass", "Hourglass", TruthFloor.Ground), TruthCode.Rooms[0]); Assert.Equal(TruthCode.Hourglass, TruthCode.Rooms[0].Key);
        Assert.Equal("SpaceStation", TruthCode.Rooms[1].Key); Assert.Equal("RabbitTorture", TruthCode.Rooms[18].Key);
        Assert.Equal("Wall of Hands", TruthCode.Room("WallOfHands")!.Name); Assert.Equal("WallOfHands", TruthCode.Rooms[4].Key);
        Assert.Equal("Illusion Cube", TruthCode.Room("illusioncube")!.Name); Assert.Null(TruthCode.Room("nope"));
        Assert.Equal(new[] { "sleep", "apple", "book", "cleaning", "dumbbells", "water", "sharing", "washhands", "brushteeth" }, TruthCode.Signs);
        foreach (var k in TruthCode.Signs) Assert.False(string.IsNullOrWhiteSpace(WindowText.TruthSign(k)));
    }
    [Theory] [InlineData(null, 4)] [InlineData(0, 4)] [InlineData(1, 2)] [InlineData(2, 2)] [InlineData(3, 4)] [InlineData(4, 4)] [InlineData(5, 4)]
    public void Truth_DevicesFor(int? players, int devices) => Assert.Equal(devices, TruthCode.DevicesFor(players));
    [Fact] public void EntryDevices_NeverBelowEditedCodeOrEntries()
    {
        Assert.True(TruthCode.TryParse(Full, out var full)); Assert.True(TruthCode.TryParse("2|Library.water.7||", out var two));
        Assert.Equal(4, TruthCode.EntryDevices(2, full)); Assert.Equal(4, TruthCode.EntryDevices(4, two)); Assert.Equal(2, TruthCode.EntryDevices(2, null));
        Assert.Equal(2, TruthCode.EntryDevices(1, two));
    }
    // A round holding more entries than its devices (a hand-built value, never parsed) still gives 2 or 4: three entries need 4.
    [Fact] public void EntryDevices_IsAlwaysTwoOrFour()
    {
        var three = new TruthEntry[] { new("Library", "water", 7), new("Storm", "book", 1), new("Church", "apple", 2) };
        var crowded = new TruthValue(2, new IReadOnlyList<TruthEntry>[] { three, Array.Empty<TruthEntry>(), Array.Empty<TruthEntry>() });
        Assert.Equal(4, TruthCode.EntryDevices(2, crowded));
        Assert.Equal(4, TruthCode.EntryDevices(null, crowded));
        var two = new TruthValue(2, new IReadOnlyList<TruthEntry>[] { three[..2], Array.Empty<TruthEntry>(), Array.Empty<TruthEntry>() });
        Assert.Equal(2, TruthCode.EntryDevices(1, two));
    }
    [Fact] public void Truth_Summary()
    {
        void Check(string code, string expected) { Assert.True(TruthCode.TryParse(code, out var v)); Assert.Equal(expected, TruthCode.Summary(v)); }
        Check(Full, "4729 \u00B7 3651 \u00B7 8274"); Check(Partial, "4729 \u00B7 3651 \u00B7 ????");
        Check("4|IllusionCube.sharing.4 Library.water.7|Showroom.brushteeth.3|", "47?? \u00B7 3??? \u00B7 ????");
        Check("2|IllusionCube.sharing.4 Library.water.7|Showroom.brushteeth.3|", "47 \u00B7 3? \u00B7 ??");
    }
    [Fact] public void Parses_ByTrialId()
    {
        Assert.True(PuzzleCatalog.Parses("RES_MT01", "266")); Assert.False(PuzzleCatalog.Parses("RES_MT01", "26"));
        Assert.True(PuzzleCatalog.Parses("FPI_MT01", "moon spades heart moon")); Assert.True(PuzzleCatalog.Parses("FPI_MT02", Full));
        Assert.True(PuzzleCatalog.Parses("TSR_MT01", "C01 I14 L25"));
        Assert.False(PuzzleCatalog.Parses("NEW_MT01", "anything")); Assert.False(PuzzleCatalog.Parses("XYZ_MT09", "anything"));
        Assert.False(PuzzleCatalog.Parses("RE_Trial", "anything")); Assert.False(PuzzleCatalog.Parses("ORS_MT01", "anything"));
        Assert.True(PuzzleCatalog.Parses("mhs_mt01", "Triangle 438 · Skull 345 · Sun 574")); Assert.False(PuzzleCatalog.Parses("MHS_MT01", "Taç 1, Kupa 5"));
    }
    [Fact] public void Summary_Decoder_IsDisplayOrderText()
    {
        // The stored text is canonical; the summary is what the screens show (CHJ_MT02: Spiral, Skull, Triangle, Sun, Star).
        Assert.Equal("Spiral 756 · Skull 598 · Triangle 745 · Sun 923 · Star 462", CodeSummary.For("CHJ_MT02", "Skull 598 · Spiral 756 · Triangle 745 · Star 462 · Sun 923").Text);
        Assert.Equal("Triangle 438 · Skull 345 · Sun 574", CodeSummary.For("MHS_MT01", "Triangle 438 · Skull 345 · Sun 574").Text);
    }
    [Fact] public void Murder_Parse() { Assert.True(MurderCode.TryParse(" 266 ", out var d)); Assert.Equal(new[] { 2, 6, 6 }, d); Assert.Equal("266", MurderCode.Format(d)); }
    [Theory] [InlineData("26")] [InlineData("2666")] [InlineData("2a6")] [InlineData(null)]
    public void Murder_Rejects(string? t) => Assert.False(MurderCode.TryParse(t, out _));
    [Fact] public void Broadcast_RoundTrip() { Assert.True(BroadcastCode.TryParse("C01 I14 L25", out var p)); Assert.Equal("C01 I14 L25", BroadcastCode.Format(p)); }
    [Fact] public void Broadcast_Parse_UnderTurkishCulture()
    {
        var old = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = new CultureInfo("tr-TR"); Assert.True(BroadcastCode.TryParse("c01  i14 l25", out var p)); Assert.Equal("C01 I14 L25", BroadcastCode.Format(p)); }
        finally { CultureInfo.CurrentCulture = old; }
    }
    [Theory] [InlineData("C11 I14 L25")] [InlineData("C01 I14")] [InlineData("P01 I14 L25")] [InlineData("C06 I14 L25")] [InlineData("C00 I14 L25")] [InlineData("C01 I14 L25 A01")]
    public void Broadcast_Rejects(string t) => Assert.False(BroadcastCode.TryParse(t, out _));
    [Fact] public void Broadcast_Rows() { Assert.Equal(0, BroadcastCode.RowOf('A')); Assert.Equal(1, BroadcastCode.RowOf('F')); Assert.Equal(2, BroadcastCode.RowOf('O')); Assert.Equal(-1, BroadcastCode.RowOf('P')); }

    [Fact] public void Summary_Beguile_IsSymbols() { var c = CodeSummary.For("FPI_MT01", "moon spades heart moon"); Assert.Null(c.Text); Assert.Equal(new[] { "moon", "spades", "heart", "moon" }, c.Symbols); }
    [Fact] public void Summary_Truth_IsRoundDigits() { var c = CodeSummary.For("FPI_MT02", Full); Assert.Equal("4729 · 3651 · 8274", c.Text); Assert.Null(c.Symbols); }
    [Fact] public void Summary_TextFormats_AreRaw()
    {
        Assert.Equal("266", CodeSummary.For("RES_MT01", "266").Text); Assert.Equal("C01 I14 L25", CodeSummary.For("TSR_MT01", "C01 I14 L25").Text);
        Assert.Equal("A-695", CodeSummary.For("TF_Trial", "A-695").Text);
    }
    [Fact] public void Summary_Unparsed_IsRaw() { var c = CodeSummary.For("FPI_MT01", "Taç 1, Kupa 5"); Assert.Equal("Taç 1, Kupa 5", c.Text); Assert.Null(c.Symbols); }
    [Fact] public void Summary_NoneTrial_IsRawText() => Assert.Equal("Taç 1, Kupa 5", CodeSummary.For("SMC_MT01", "Taç 1, Kupa 5").Text);
}
