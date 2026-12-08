using TrialsOverlay.Core;

namespace TrialsOverlay.Core.Tests;

public class CodeDraftTests
{
    // ---- Murder: three characters, each a digit or '_' ----

    [Theory, InlineData("16_"), InlineData("1_1"), InlineData("__7"), InlineData("266")]
    public void Murder_RoundTrip(string text)
    {
        Assert.True(CodeDraft.TryParseMurder(text, out var digits));
        Assert.Equal(3, digits.Length);
        Assert.Equal(text, CodeDraft.FormatMurder(digits));
    }

    [Fact]
    public void Murder_Parse_GivesDigitsAndEmpties()
    {
        Assert.True(CodeDraft.TryParseMurder("16_", out var digits));
        Assert.Equal(new int?[] { 1, 6, null }, digits);
    }

    [Fact]
    public void Murder_AllEmpty_IsNoDraft()
    {
        Assert.Null(CodeDraft.FormatMurder(new int?[] { null, null, null }));
        Assert.False(CodeDraft.TryParseMurder("___", out _));
    }

    [Theory, InlineData("1a_"), InlineData("16"), InlineData("1234"), InlineData(""), InlineData(" 16"), InlineData("16 "), InlineData(null)]
    public void Murder_Bad_Rejected(string? text) => Assert.False(CodeDraft.TryParseMurder(text, out _));

    // ---- Beguile: four tokens, a symbol key or '_', one space between ----

    [Theory, InlineData("moon _ _ moon"), InlineData("_ _ _ bunny"), InlineData("moon spades heart moon")]
    public void Beguile_RoundTrip(string text)
    {
        Assert.True(CodeDraft.TryParseBeguile(text, out var symbols));
        Assert.Equal(4, symbols.Length);
        Assert.Equal(text, CodeDraft.FormatBeguile(symbols));
    }

    [Fact]
    public void Beguile_Parse_GivesSymbolsAndEmpties()
    {
        Assert.True(CodeDraft.TryParseBeguile("moon _ _ moon", out var symbols));
        Assert.Equal(new[] { "moon", null, null, "moon" }, symbols);
    }

    [Fact]
    public void Beguile_AllEmpty_IsNoDraft()
    {
        Assert.Null(CodeDraft.FormatBeguile(new string?[] { null, null, null, null }));
        Assert.False(CodeDraft.TryParseBeguile("_ _ _ _", out _));
    }

    [Theory, InlineData("moon _ _ cat"), InlineData("moon _ _"), InlineData("moon _ _ _ _"), InlineData("moon  _ _ _"), InlineData("moon,_,_,_"), InlineData(null)]
    public void Beguile_UnknownSymbol_Rejected(string? text) => Assert.False(CodeDraft.TryParseBeguile(text, out _));

    // ---- Broadcast: one to three slots in entry order ----

    [Theory, InlineData("_14 K__"), InlineData("F14 K22 C__"), InlineData("C01"), InlineData("_25")]
    public void Broadcast_RoundTrip(string text)
    {
        Assert.True(CodeDraft.TryParseBroadcast(text, out var slots));
        Assert.Equal(text, CodeDraft.FormatBroadcast(slots));
    }

    [Fact]
    public void Broadcast_Parse_GivesSlotsInOrder()
    {
        Assert.True(CodeDraft.TryParseBroadcast("_14 K__", out var slots));
        Assert.Equal(new[] { new BroadcastSlot(null, 14), new BroadcastSlot('K', null) }, slots);
    }

    [Fact]
    public void Broadcast_NoSlots_IsNoDraft() => Assert.Null(CodeDraft.FormatBroadcast(Array.Empty<BroadcastSlot>()));

    [Theory]
    [InlineData("A14")]          // a pair of two rows
    [InlineData("_14 _14")]      // a number twice
    [InlineData("K__ K22")]      // a letter twice
    [InlineData("___")]          // a slot with nothing
    [InlineData("A01 F11 K21 B02")] // four slots
    [InlineData("P__")]          // no such letter
    [InlineData("_06")]          // no such number on the panel
    [InlineData("_30")]
    [InlineData("_1_")]          // half a number
    [InlineData("a01")]          // lower case
    [InlineData("A01  F11")]     // two spaces
    [InlineData("")]
    [InlineData(null)]
    public void Broadcast_InvalidOrRepeated_Rejected(string? text) => Assert.False(CodeDraft.TryParseBroadcast(text, out _));

    // ---- Win the Truth: devices|round 1|round 2|round 3 ----

    static TruthSlot S(string? room, string? sign, int? digit) => new(room, sign, digit);

    static IReadOnlyList<IReadOnlyList<TruthSlot?>> Rounds(params TruthSlot?[][] rounds) => rounds;

    [Fact]
    public void Truth_RoundTrip()
    {
        var rounds = Rounds(
            new TruthSlot?[] { S("KitchenStorage", "water", 3), S(null, "sleep", null), null, null },
            new TruthSlot?[] { null, null, null, null },
            new TruthSlot?[] { null, S("Library", null, null), null, S(null, null, 5) });
        var text = CodeDraft.FormatTruth(4, rounds);
        // Trailing empty devices are left out; an empty device before a filled one stays as _._._.
        Assert.Equal("4|KitchenStorage.water.3 _.sleep._||_._._ Library._._ _._._ _._.5", text);

        Assert.True(CodeDraft.TryParseTruth(text, out var draft));
        Assert.Equal(4, draft.Devices);
        Assert.Equal(new TruthSlot?[] { S("KitchenStorage", "water", 3), S(null, "sleep", null) }, draft.Rounds[0]);
        Assert.Empty(draft.Rounds[1]);
        Assert.Equal(new TruthSlot?[] { null, S("Library", null, null), null, S(null, null, 5) }, draft.Rounds[2]);
        Assert.Equal(text, CodeDraft.FormatTruth(draft.Devices, draft.Rounds));
    }

    [Fact]
    public void Truth_Parse_RoomAndSignAnyCase_WrittenInListSpelling()
    {
        Assert.True(CodeDraft.TryParseTruth("2|kitchenstorage.WATER.3 _.sleep._||", out var draft));
        Assert.Equal("2|KitchenStorage.water.3 _.sleep._||", CodeDraft.FormatTruth(draft.Devices, draft.Rounds));
    }

    [Theory]
    [InlineData("2|Library.water.1 Library.water.2 Library.water.3||")] // three devices with two
    [InlineData("2|_._._ _._._ Library._._||")]
    public void Truth_TooManyDevices_Rejected(string text) => Assert.False(CodeDraft.TryParseTruth(text, out _));

    [Theory]
    [InlineData("3|Library.water.1||")]      // devices 2 or 4 only
    [InlineData("4|Library.water.1|")]       // three parts
    [InlineData("4|Library.water.1|||")]     // five parts
    [InlineData("4|Kitchen.water.1||")]      // unknown room
    [InlineData("4|Library.moon.1||")]       // unknown sign
    [InlineData("4|Library.water.0||")]      // digit 1-9
    [InlineData("4|Library.water.12||")]
    [InlineData("4|Library.water||")]        // two parts
    [InlineData("4|Library.water.1  Storm.sleep.2||")] // two spaces
    [InlineData("4| Library.water.1||")]
    [InlineData(null)]
    public void Truth_Bad_Rejected(string? text) => Assert.False(CodeDraft.TryParseTruth(text, out _));

    [Fact]
    public void Truth_AllEmpty_IsNoDraft()
    {
        var empty = Rounds(new TruthSlot?[] { null, null }, new TruthSlot?[] { TruthSlot.Empty, null }, new TruthSlot?[] { null, null });
        Assert.Null(CodeDraft.FormatTruth(2, empty));
        Assert.False(CodeDraft.TryParseTruth("4|||", out _));
        Assert.False(CodeDraft.TryParseTruth("4|_._._||_._._ _._._", out _));
    }

    // ---- Free text: the box text as typed ----

    [Theory, InlineData("Taç 1, Ku"), InlineData(" a "), InlineData("x")]
    public void FreeText_RoundTrip(string text)
    {
        Assert.Equal(text, CodeDraft.FormatFreeText(text));
        Assert.True(CodeDraft.TryParseFreeText(text, out var value));
        Assert.Equal(text, value);
    }

    [Theory, InlineData(""), InlineData("   "), InlineData(null)]
    public void FreeText_Blank_IsNoDraft(string? text)
    {
        Assert.Null(CodeDraft.FormatFreeText(text));
        Assert.False(CodeDraft.TryParseFreeText(text, out _));
    }

    // ---- Decoder: one box per station, "<symbol|_> <3 characters>" joined by " · " ----

    [Theory]
    [InlineData("MHS_MT01", "Triangle 123 · Skull 34_ · _ ___")] [InlineData("MHS_MT01", "Triangle ___ · Skull ___ · Sun ___")]
    [InlineData("CHJ_MT02", "Skull ___ · Spiral ___ · Triangle 12_ · Star ___ · Sun ___")]
    [InlineData("MH_Trial", "Eye 615 · Skull 482 · Spiral 20_ · _ ___")] [InlineData("MH_Trial", "Eye 6__ · _ ___ · _ ___")]
    [InlineData("MH_Trial", "Eye ___ · _ 4__ · _ ___")]
    public void Decoder_RoundTrip(string id, string text)
    {
        Assert.True(CodeDraft.TryParseDecoder(id, text, out var boxes));
        Assert.All(boxes, b => Assert.Equal(3, b.Digits.Count));
        Assert.Equal(text, CodeDraft.FormatDecoder(id, boxes));
    }

    [Fact]
    public void Decoder_NothingIsNoDraft()
    {
        var blank = new int?[] { null, null, null };
        Assert.Null(CodeDraft.FormatDecoder("MHS_MT01", new[] { new DecoderBoxDraft("Triangle", blank), new DecoderBoxDraft("Skull", blank), new DecoderBoxDraft(null, blank) }));
        Assert.Null(CodeDraft.FormatDecoder("MH_Trial", new[] { new DecoderBoxDraft("Eye", blank), new DecoderBoxDraft(null, blank), new DecoderBoxDraft(null, blank) }));
        Assert.False(CodeDraft.TryParseDecoder("CHJ_MT02", "Skull ___ · Spiral ___ · Triangle ___ · Star ___ · Sun ___", out _));
    }

    [Theory]
    [InlineData("MHS_MT01", "Skull 123 · Triangle 34_ · _ ___")] [InlineData("MHS_MT01", "Triangle 123 · Skull 34_")]
    [InlineData("MHS_MT01", "Triangle 123 · Skull 34_ · Eye ___")] [InlineData("MH_Trial", "Eye 615 · Skull 482 · Skull 20_")]
    [InlineData("MH_Trial", "Eye 615 · Skull 482 · Spiral 20_ · Sun ___ · Star ___")] [InlineData("MH_Trial", "Eye 61a · _ ___ · _ ___")]
    [InlineData("CHJ_MT02", "Skull 1 · Spiral ___ · Triangle ___ · Star ___ · Sun ___")] [InlineData("RES_MT01", "Triangle 123 · Skull 34_ · _ ___")]
    public void Decoder_Draft_Rejected(string id, string text) => Assert.False(CodeDraft.TryParseDecoder(id, text, out _));
}
