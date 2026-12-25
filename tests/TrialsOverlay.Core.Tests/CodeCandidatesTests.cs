namespace TrialsOverlay.Core.Tests;

public class CodeCandidatesTests
{
    // All codes here are invented.
    static AnswerEntry E(string trial, string seed, string code) =>
        new(trial, seed, code, null, new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    static AnswerTable T(params AnswerEntry[] entries) => entries.Aggregate(AnswerTable.Empty, (t, e) => t.Put(e));

    static string[] Codes(CandidateSet? set) => set!.Candidates.Select(e => e.Code).ToArray();

    // ---- Supports ----

    [Theory]
    [InlineData("RES_MT01", true), InlineData("TSR_MT01", true), InlineData("FPI_MT01", true), InlineData("PFC_MT01", true)]
    [InlineData("MHS_MT01", true), InlineData("CHJ_MT02", true), InlineData("MH_Trial", true)]
    [InlineData("FPI_MT02", false), InlineData("RE_TRIAL", false), InlineData("SR_TRIAL", false), InlineData("DTS_MT01", false)]
    public void Supports_PerFormat(string trial, bool expected) => Assert.Equal(expected, CodeCandidates.Supports(trial));

    [Fact]
    public void Match_UnsupportedFormat_IsNull() =>
        Assert.Null(CodeCandidates.Match("FPI_MT02", null, T(E("FPI_MT02", "1001", "x"))));

    // ---- Match: filtering and order ----

    [Fact]
    public void Match_NullDraft_GivesTheTrialsParsingEntries()
    {
        var table = T(E("RES_MT01", "1001", "123"), E("RES_MT01", "2002", "bad"), E("RES_MT01", "3003", "456"), E("TSR_MT01", "1001", "B03 H12 M24"));
        Assert.Equal(new[] { "123", "456" }, Codes(CodeCandidates.Match("RES_MT01", null, table)));
    }

    [Fact]
    public void Match_TrialIdCase_IsIgnored()
    {
        var table = T(E("RES_MT01", "1001", "123"));
        Assert.Equal(1, CodeCandidates.Match("res_mt01", null, table)!.Count);
        Assert.Equal(1, CodeCandidates.Match("RES_MT01", null, T(E("res_mt01", "1001", "123")))!.Count);
    }

    [Fact]
    public void Match_BadDraft_CountsAsNothingEntered()
    {
        var table = T(E("RES_MT01", "1001", "123"), E("RES_MT01", "2002", "456"));
        Assert.Equal(2, CodeCandidates.Match("RES_MT01", "garbage", table)!.Count);
    }

    [Fact]
    public void Match_OrdersByShortSeed_UnknownLast_ThenSeedOrdinal()
    {
        var table = T(E("RES_MT01", "5005", "111"), E("RES_MT01", "0", "222"), E("RES_MT01", "1001", "333"), E("RES_MT01", "17", "444"), E("RES_MT01", "123456", "555"));
        // 5005 -> #5, 1001 -> #1; "0" is #0; "17", "123456" are unknown, ordinal.
        Assert.Equal(new[] { "222", "333", "111", "555", "444" }, Codes(CodeCandidates.Match("RES_MT01", null, table)));
    }

    [Fact]
    public void Match_OwnOverlay_CountsOnce()
    {
        var community = T(E("RES_MT01", "1001", "123"), E("RES_MT01", "2002", "456"));
        var own = T(E("RES_MT01", "1001", "129"));
        var set = CodeCandidates.Match("RES_MT01", null, AnswerTable.Overlay(community, own))!;
        Assert.Equal(2, set.Count);
        Assert.Equal(new[] { "129", "456" }, Codes(set));
    }

    [Fact]
    public void CandidateSet_Single()
    {
        Assert.Equal("123", CodeCandidates.Match("RES_MT01", null, T(E("RES_MT01", "1001", "123")))!.Single!.Code);
        Assert.Null(CodeCandidates.Match("RES_MT01", null, T(E("RES_MT01", "1001", "123"), E("RES_MT01", "2002", "456")))!.Single);
        Assert.Null(CodeCandidates.Match("RES_MT01", null, AnswerTable.Empty)!.Single);
    }

    // ---- Murder / Beguile ----

    [Fact]
    public void Murder_IsPositional()
    {
        var table = T(E("RES_MT01", "1001", "163"), E("RES_MT01", "2002", "613"), E("RES_MT01", "3003", "168"));
        Assert.Equal(new[] { "163", "168" }, Codes(CodeCandidates.Match("RES_MT01", "16_", table)));
        Assert.Equal(new[] { "163", "613" }, Codes(CodeCandidates.Match("RES_MT01", "__3", table)));
        Assert.Empty(Codes(CodeCandidates.Match("RES_MT01", "62_", table)));
    }

    [Fact]
    public void Beguile_IsPositional()
    {
        var table = T(E("FPI_MT01", "1001", "moon star eye moon"), E("FPI_MT01", "2002", "star moon eye moon"), E("FPI_MT01", "3003", "moon heart fire bunny"));
        Assert.Equal(new[] { "moon star eye moon", "star moon eye moon" }, Codes(CodeCandidates.Match("FPI_MT01", "_ _ _ moon", table)));
        Assert.Equal(new[] { "moon star eye moon", "moon heart fire bunny" }, Codes(CodeCandidates.Match("FPI_MT01", "moon _ _ _", table)));
        Assert.Equal(new[] { "star moon eye moon" }, Codes(CodeCandidates.Match("FPI_MT01", "star _ _ moon", table)));
    }

    // ---- Broadcast ----

    static readonly AnswerTable Broadcast = T(
        E("TSR_MT01", "1001", "B03 H12 M24"), E("TSR_MT01", "2002", "B04 J11 O25"),
        E("TSR_MT01", "3003", "C04 J14 M22"), E("TSR_MT01", "4004", "A01 F13 K23"));

    [Fact]
    public void Broadcast_LetterOnly() =>
        Assert.Equal(new[] { "B04 J11 O25", "C04 J14 M22" }, Codes(CodeCandidates.Match("TSR_MT01", "J__", Broadcast)));

    [Fact]
    public void Broadcast_NumberOnly() =>
        Assert.Equal(new[] { "B04 J11 O25", "C04 J14 M22" }, Codes(CodeCandidates.Match("TSR_MT01", "_04", Broadcast)));

    [Fact]
    public void Broadcast_LetterAndNumber_AsOnePair()
    {
        Assert.Equal(new[] { "B04 J11 O25" }, Codes(CodeCandidates.Match("TSR_MT01", "O25", Broadcast)));
        // A letter and a number of the code that are not one pair do not fit one slot.
        Assert.Empty(Codes(CodeCandidates.Match("TSR_MT01", "B05", Broadcast)));
    }

    [Fact]
    public void Broadcast_SeveralSlots_NeedDifferentPairs()
    {
        Assert.Equal(new[] { "B04 J11 O25" }, Codes(CodeCandidates.Match("TSR_MT01", "_04 J__ O25", Broadcast)));
        Assert.Equal(new[] { "B04 J11 O25", "C04 J14 M22" }, Codes(CodeCandidates.Match("TSR_MT01", "_04 J__", Broadcast)));
        // Two slots may not both claim the one pair J11: a letter slot J and a number slot 11 can only share it.
        var table = T(E("TSR_MT01", "1001", "B03 J11 M24"));
        Assert.Empty(Codes(CodeCandidates.Match("TSR_MT01", "J__ _11", table)));
    }

    // ---- Decoder ----

    [Fact]
    public void Decoder_Chj_PartialDigitsPerSymbol()
    {
        var table = T(
            E("CHJ_MT02", "1001", "Skull 215 · Spiral 111 · Triangle 222 · Star 333 · Sun 444"),
            E("CHJ_MT02", "2002", "Skull 235 · Spiral 111 · Triangle 222 · Star 333 · Sun 444"),
            E("CHJ_MT02", "3003", "Skull 215 · Spiral 999 · Triangle 222 · Star 333 · Sun 444"));
        Assert.Equal(3, CodeCandidates.Match("CHJ_MT02", null, table)!.Count);
        Assert.Equal(new[] { 1001, 2002, 3003 }, CodeCandidates.Match("CHJ_MT02", "Spiral ___ · Skull 2_5 · Triangle ___ · Sun ___ · Star ___", table)!
            .Candidates.Select(e => int.Parse(e.Seeds[0])).ToArray());
        Assert.Equal(new[] { 1001, 2002 }, CodeCandidates.Match("CHJ_MT02", "Spiral 11_ · Skull 2_5 · Triangle ___ · Sun ___ · Star ___", table)!
            .Candidates.Select(e => int.Parse(e.Seeds[0])).ToArray());
    }

    [Fact]
    public void Decoder_Mhs_PickBoxWithoutSymbol()
    {
        var table = T(
            E("MHS_MT01", "1001", "Triangle 123 · Skull 456 · Spiral 789"),
            E("MHS_MT01", "2002", "Triangle 123 · Skull 456 · Sun 789"),
            E("MHS_MT01", "3003", "Triangle 123 · Skull 456 · Star 780"));
        Assert.Equal(3, CodeCandidates.Match("MHS_MT01", "Triangle 123 · Skull ___ · _ ___", table)!.Count);
        // The pick box holds digits but no symbol yet: any symbol it may pick fits.
        Assert.Equal(2, CodeCandidates.Match("MHS_MT01", "Triangle ___ · Skull ___ · _ 789", table)!.Count);
        // With the symbol picked it must be that code's part.
        Assert.Equal(new[] { "Triangle 123 · Skull 456 · Sun 789" }, Codes(CodeCandidates.Match("MHS_MT01", "Triangle ___ · Skull ___ · Sun 789", table)));
        // A code without the picked symbol does not fit.
        Assert.Equal(new[] { "Triangle 123 · Skull 456 · Star 780" }, Codes(CodeCandidates.Match("MHS_MT01", "Triangle ___ · Skull ___ · Star ___", table)));
    }

    [Fact]
    public void Decoder_Mh_FourthBoxWithDigits_NeedsAFourthPart()
    {
        var table = T(
            E("MH_Trial", "1001", "Eye 111 · Skull 222 · Sun 333"),
            E("MH_Trial", "2002", "Eye 111 · Skull 222 · Sun 333 · Spiral 444"));
        Assert.Equal(2, CodeCandidates.Match("MH_Trial", "Eye 111 · Skull 222 · Sun 333 · _ ___", table)!.Count);
        // The fourth box holds a digit: a code of three parts has no part left for it.
        Assert.Equal(new[] { "Eye 111 · Skull 222 · Sun 333 · Spiral 444" },
            Codes(CodeCandidates.Match("MH_Trial", "Eye 111 · Skull 222 · Sun 333 · _ 4__", table)));
    }

    [Fact]
    public void Decoder_PickBoxesWithoutSymbol_TakeDifferentParts()
    {
        var table = T(E("MH_Trial", "1001", "Eye 111 · Skull 222 · Sun 333"));
        Assert.Single(Codes(CodeCandidates.Match("MH_Trial", "Eye ___ · _ 222 · _ 333 · _ ___", table)));
        // Two boxes cannot both claim the one Skull 222 part.
        Assert.Empty(Codes(CodeCandidates.Match("MH_Trial", "Eye ___ · _ 222 · _ 222 · _ ___", table)));
    }

    [Fact]
    public void Beguile_UpperCaseDraft_Fits()
    {
        var table = T(E("FPI_MT01", "1001", "moon star eye moon"), E("FPI_MT01", "2002", "star moon eye moon"));
        Assert.Equal(new[] { "moon star eye moon" }, Codes(CodeCandidates.Match("FPI_MT01", "MOON _ _ _", table)));
    }

    // Exfiltrate the Prison: the same symbol in two places narrows by place, like any other.
    [Fact]
    public void Prison_RepeatedSymbolDraft_NarrowsTheArchive()
    {
        var table = T(E("PFC_MT01", "1001", "crown crown moon club"), E("PFC_MT01", "2002", "crown moon crown club"),
            E("PFC_MT01", "3003", "crown crown fire fire"), E("PFC_MT01", "4004", "4601"), E("FPI_MT01", "5005", "crown crown moon club"));
        Assert.Equal(new[] { "crown crown moon club", "crown crown fire fire" }, Codes(CodeCandidates.Match("PFC_MT01", "crown crown _ _", table)));
        Assert.Equal(new[] { "crown crown moon club" }, Codes(CodeCandidates.Match("PFC_MT01", "crown crown moon _", table)));
    }

    // ---- DecoderBoxes ----

    [Fact]
    public void DecoderBoxes_BoxOfTheSymbolAndOpenBox_GiveTheirParts()
    {
        // The Eye box holds the Eye part; the open box's 33 fits only the Sun part; no box holds the Skull part.
        Assert.Equal(new int?[] { 0, null, 1 },
            CodeCandidates.DecoderBoxes("MH_Trial", "Eye 1__ · _ 33_ · _ ___ · _ ___", "Eye 111 · Skull 222 · Sun 333"));
    }

    [Fact]
    public void DecoderBoxes_FixedSymbols_EveryPartHasItsBox()
    {
        // The draft's boxes are in station order (Spiral, Skull, Triangle, Sun, Star), the code's parts in stored order.
        Assert.Equal(new int?[] { 1, 0, 2, 4, 3 },
            CodeCandidates.DecoderBoxes("CHJ_MT02", "Spiral 48_ · Skull 736 · Triangle ___ · Sun ___ · Star ___",
                "Skull 736 · Spiral 486 · Triangle 139 · Star 861 · Sun 470"));
    }

    [Fact]
    public void DecoderBoxes_NothingEntered_NoPartHasABox()
    {
        Assert.Equal(new int?[] { null, null, null },
            CodeCandidates.DecoderBoxes("MHS_MT01", null, "Triangle 438 · Skull 345 · Sun 574"));
    }

    [Fact]
    public void DecoderBoxes_CodeThatDoesNotFit_IsNull()
    {
        Assert.Null(CodeCandidates.DecoderBoxes("MH_Trial", "Eye 9__ · _ ___ · _ ___ · _ ___", "Eye 111 · Skull 222 · Sun 333"));
        Assert.Null(CodeCandidates.DecoderBoxes("MH_Trial", null, "not a code"));
    }

    // ---- ForNotepad ----

    [Fact]
    public void ForNotepad_TrialTheArchiveHoldsNoCodeFor_IsNull()
    {
        // No card: the archive holds Murder codes only, none of the Decoder trial (and one that does not parse).
        var table = T(E("RES_MT01", "1001", "123"), E("MH_Trial", "2002", "not a code"));
        Assert.Null(CodeCandidates.ForNotepad("MH_Trial", null, table));
        Assert.Null(CodeCandidates.ForNotepad("MH_Trial", "Eye 1__ · _ ___ · _ ___ · _ ___", table));
    }

    [Fact]
    public void ForNotepad_ArchiveCodesNoneFitting_IsAnEmptySet()
    {
        var table = T(E("RES_MT01", "1001", "123"), E("RES_MT01", "2002", "456"));
        Assert.Equal(0, CodeCandidates.ForNotepad("RES_MT01", "9__", table)!.Count);
        Assert.Equal(new[] { "123", "456" }, Codes(CodeCandidates.ForNotepad("RES_MT01", null, table)));
        Assert.Equal(new[] { "456" }, Codes(CodeCandidates.ForNotepad("RES_MT01", "4__", table)));
    }

    [Fact]
    public void ForNotepad_UnsupportedFormat_IsNull() =>
        Assert.Null(CodeCandidates.ForNotepad("FPI_MT02", null, T(E("FPI_MT02", "1001", "x"))));

    // ---- Short ----

    [Fact]
    public void Short_PerFormat()
    {
        Assert.Equal("163", CodeCandidates.Short("RES_MT01", "163"));
        Assert.Equal("B04 J11 O25", CodeCandidates.Short("TSR_MT01", "B04 J11 O25"));
        Assert.Equal("moon star eye moon", CodeCandidates.Short("FPI_MT01", "moon star eye moon"));
        Assert.Equal("123 456 789", CodeCandidates.Short("MHS_MT01", "Triangle 123 · Skull 456 · Spiral 789"));
        Assert.Equal("123 456 789", CodeCandidates.Short("MHS_MT01", "Spiral 789 · Triangle 123 · Skull 456"));
        Assert.Equal("not a code", CodeCandidates.Short("MHS_MT01", "not a code"));
    }

    // ---- BroadcastHints ----

    static CandidateSet Set(string? draft, params string[] codes) =>
        CodeCandidates.Match("TSR_MT01", draft, T(codes.Select((c, i) => E("TSR_MT01", ((i + 1) * 1001).ToString(), c)).ToArray()))!;

    static KeyHint L(BroadcastHints h, char c) => h.Hint(true, c);
    static KeyHint N(BroadcastHints h, int n) => h.Hint(false, n);

    [Fact]
    public void Hints_FoundKeys_AreFound()
    {
        var draft = "_04 J__";
        var hints = BroadcastHints.Of(draft, Set(draft, "B04 J11 O25", "C04 J14 M22"));
        Assert.Equal(KeyHint.Found, N(hints, 4));
        Assert.Equal(KeyHint.Found, L(hints, 'J'));
    }

    [Fact]
    public void Hints_NoCandidates_EveryOtherKeyIsNone()
    {
        var draft = "A05";
        var hints = BroadcastHints.Of(draft, Set(draft, "B04 J11 O25"));
        Assert.Equal(0, Set(draft, "B04 J11 O25").Count);
        Assert.Equal(KeyHint.Found, L(hints, 'A'));
        Assert.Equal(KeyHint.None, L(hints, 'B'));
        Assert.Equal(KeyHint.None, N(hints, 4));
        Assert.False(hints.AnyDistinguishing);
    }

    [Fact]
    public void Hints_KeyNoCandidateHas_IsImpossible()
    {
        var draft = "_04";
        var hints = BroadcastHints.Of(draft, Set(draft, "B04 J11 O25", "C04 J14 M22"));
        Assert.Equal(KeyHint.Impossible, L(hints, 'A'));
        Assert.Equal(KeyHint.Impossible, N(hints, 1));
        Assert.Equal(KeyHint.Impossible, N(hints, 23));
    }

    [Fact]
    public void Hints_OneCandidate_FillsItsKeysOnly()
    {
        var draft = "_04";
        var set = Set(draft, "B04 J11 O25", "C03 J14 M22");
        Assert.Equal(1, set.Count);
        var hints = BroadcastHints.Of(draft, set);
        Assert.Equal(KeyHint.Found, N(hints, 4));
        Assert.Equal(KeyHint.Filled, L(hints, 'B'));
        Assert.Equal(KeyHint.Filled, L(hints, 'J'));
        Assert.Equal(KeyHint.Filled, N(hints, 25));
        Assert.Equal(KeyHint.Impossible, L(hints, 'C'));
        Assert.False(hints.AnyDistinguishing);
    }

    [Fact]
    public void Hints_FewCandidates_SomeButNotAll_Distinguish()
    {
        var draft = "_04";
        var hints = BroadcastHints.Of(draft, Set(draft, "B04 J11 O25", "C04 J14 M22"));
        Assert.Equal(KeyHint.Distinguishing, L(hints, 'B'));
        Assert.Equal(KeyHint.Distinguishing, N(hints, 25));
        Assert.Equal(KeyHint.None, L(hints, 'J'));   // both codes have J
        Assert.True(hints.AnyDistinguishing);
    }

    [Fact]
    public void Hints_AboveDistinguishMax_NoAmber()
    {
        var codes = new[] { "A01 F11 K21", "A02 F12 K22", "A03 F13 K23", "A04 F14 K24", "A05 F15 K25", "B01 G11 L21", "B02 G12 L22" };
        Assert.True(codes.Length > BroadcastHints.DistinguishMax);
        var hints = BroadcastHints.Of(null, Set(null, codes));
        Assert.Equal(KeyHint.None, L(hints, 'A'));
        Assert.Equal(KeyHint.Impossible, L(hints, 'O'));
        Assert.False(hints.AnyDistinguishing);
        var atMax = BroadcastHints.Of(null, Set(null, codes.Take(BroadcastHints.DistinguishMax).ToArray()));
        Assert.Equal(KeyHint.Distinguishing, N(atMax, 1));
        Assert.True(atMax.AnyDistinguishing);
    }

    [Fact]
    public void Hints_NullDraft_AllKeysFollowCandidates()
    {
        var hints = BroadcastHints.Of(null, Set(null, "B04 J11 O25", "C04 J14 M22"));
        Assert.Equal(KeyHint.None, N(hints, 4));
        Assert.Equal(KeyHint.Distinguishing, L(hints, 'O'));
        Assert.Equal(KeyHint.Impossible, L(hints, 'A'));
    }

    // ---- Distinct codes (spec: candidates are codes, not seeds) ----

    [Fact]
    public void Match_SameCodeUnderTwoSeeds_IsOneCandidate()
    {
        var table = T(E("RES_MT01", "371371", "625"), E("RES_MT01", "746746", "625"));
        var full = CodeCandidates.Match("RES_MT01", "625", table)!;
        Assert.Equal(1, full.Count);
        Assert.Equal("625", full.Single!.Code);
        Assert.Equal(new[] { "371371", "746746" }, full.Single.Seeds);
        Assert.Equal(1, CodeCandidates.Match("RES_MT01", null, table)!.Count);
        Assert.Equal(1, CodeCandidates.ForNotepad("RES_MT01", "625", table)!.Count);
    }

    [Fact]
    public void Match_SharedCodeAndAnother_CountsCodes()
    {
        var table = T(E("RES_MT01", "1001", "625"), E("RES_MT01", "2002", "129"), E("RES_MT01", "3003", "625"));
        var set = CodeCandidates.Match("RES_MT01", null, table)!;
        Assert.Equal(2, set.Count);
        Assert.Null(set.Single);
        Assert.Equal(new[] { "625", "129" }, Codes(set));          // ordered by first seed
        Assert.Equal(new[] { "1001", "3003" }, set.Candidates[0].Seeds);
    }

    [Fact]
    public void Match_SeedsOfACandidate_AreInSeedOrder()
    {
        var table = T(E("RES_MT01", "5005", "625"), E("RES_MT01", "99999", "625"), E("RES_MT01", "2002", "625"));
        Assert.Equal(new[] { "2002", "5005", "99999" }, CodeCandidates.Match("RES_MT01", null, table)!.Single!.Seeds);
    }

    [Fact]
    public void Match_Broadcast_PairsInAnotherOrder_GroupTogether()
    {
        var table = T(E("TSR_MT01", "1001", "B04 J11 O25"), E("TSR_MT01", "2002", "J11 O25 B04"), E("TSR_MT01", "3003", "o25 b04 j11"));
        var set = CodeCandidates.Match("TSR_MT01", null, table)!;
        Assert.Equal(1, set.Count);
        Assert.Equal(3, set.Single!.Seeds.Count);
        Assert.Equal("B04 J11 O25", set.Single.Code);
    }

    [Fact]
    public void Match_Beguile_UpperCase_GroupsTogether()
    {
        var table = T(E("FPI_MT01", "1001", "moon star eye moon"), E("FPI_MT01", "2002", "Moon STAR eye Moon"));
        var set = CodeCandidates.Match("FPI_MT01", null, table)!;
        Assert.Equal(1, set.Count);
        Assert.Equal(2, set.Single!.Seeds.Count);
    }

    [Fact]
    public void Match_Decoder_PartsInAnotherOrder_GroupTogether()
    {
        var table = T(E("MHS_MT01", "1001", "Triangle 123 · Skull 456 · Spiral 789"), E("MHS_MT01", "2002", "Spiral 789 · Triangle 123 · Skull 456"));
        var set = CodeCandidates.Match("MHS_MT01", null, table)!;
        Assert.Equal(1, set.Count);
        Assert.Equal(2, set.Single!.Seeds.Count);
    }

    [Theory]
    [InlineData(1, "#1")]
    [InlineData(2, "#1 / #2")]
    [InlineData(3, "#1 / #2 +1")]
    [InlineData(9, "#1 / #2 +7")]
    public void SeedLabel_JoinsTwoThenCountsTheRest(int seeds, string expected) =>
        Assert.Equal(expected, new CodeCandidate("625", Enumerable.Range(1, seeds).Select(n => (n * 1001).ToString()).ToArray()).SeedLabel);

    [Theory]
    [InlineData(1, "#1")]
    [InlineData(2, "#1 +1")]
    [InlineData(3, "#1 +2")]
    [InlineData(9, "#1 +8")]
    public void CompactLabel_FirstSeedThenCountOfTheRest(int seeds, string expected) =>
        Assert.Equal(expected, new CodeCandidate("625", Enumerable.Range(1, seeds).Select(n => (n * 1001).ToString()).ToArray()).CompactLabel);

    [Fact]
    public void SeedLabel_UnknownSeed_IsItsText() =>
        Assert.Equal("abc", new CodeCandidate("625", new[] { "abc" }).SeedLabel);

    [Fact]
    public void Hints_SharedCode_IsOneDistinctCode()
    {
        var table = T(E("TSR_MT01", "1001", "B04 J11 O25"), E("TSR_MT01", "2002", "B04 J11 O25"));
        var set = CodeCandidates.Match("TSR_MT01", "_04", table)!;
        var hints = BroadcastHints.Of("_04", set);
        Assert.Equal(KeyHint.Filled, L(hints, 'B'));
        Assert.Equal(KeyHint.Filled, N(hints, 25));
        Assert.False(hints.AnyDistinguishing);
    }

    [Fact]
    public void Hints_Distinguishing_IsOverDistinctCodes()
    {
        // B04 J11 O25 under three seeds, C04 J14 M22 under one: J is held by both codes (not 3 of 4 entries' worth).
        var table = T(E("TSR_MT01", "1001", "B04 J11 O25"), E("TSR_MT01", "2002", "B04 J11 O25"), E("TSR_MT01", "3003", "B04 J11 O25"),
            E("TSR_MT01", "4004", "C04 J14 M22"));
        var hints = BroadcastHints.Of("_04", CodeCandidates.Match("TSR_MT01", "_04", table)!);
        Assert.Equal(KeyHint.None, L(hints, 'J'));
        Assert.Equal(KeyHint.Distinguishing, L(hints, 'B'));
        Assert.Equal(KeyHint.Distinguishing, L(hints, 'C'));
    }

    [Fact]
    public void Match_UnparsableCode_IsNeverACandidate()
    {
        // Held() drops codes that do not parse in the trial's format, so a broken stored code never joins or forms a candidate.
        var table = T(E("RES_MT01", "1001", "625"), E("RES_MT01", "2002", "6 2 5x"), E("RES_MT01", "3003", "625"));
        var set = CodeCandidates.Match("RES_MT01", null, table)!;
        Assert.Equal(1, set.Count);
        Assert.Equal(new[] { "1001", "3003" }, set.Single!.Seeds);
    }
}
