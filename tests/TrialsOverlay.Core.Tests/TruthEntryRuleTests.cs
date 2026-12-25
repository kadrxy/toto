namespace TrialsOverlay.Core.Tests;

// The Win the Truth entry's rules (the owner, 2026-12-24): round 1's devices are in the Hourglass, so they start with that room
// filled in, and a save never drops a device the player partly filled ("ben 1. tur girmiştim ama sen alan kısmına hourglass
// yazmamışsın sonra kaydet diyince 1. tur verisi silindi").
public class TruthEntryRuleTests
{
    static TruthSlot S(string? room, string? sign, int? digit) => new(room, sign, digit);

    static IReadOnlyList<IReadOnlyList<TruthSlot?>> Rounds(params TruthSlot?[][] rounds) => rounds;

    static readonly TruthSlot Hourglass = S("Hourglass", null, null);

    const string Round2 = "Showroom.brushteeth.3 KitchenStorage.water.6 UpsideChurch.sharing.5 ChildDorm.book.1";
    const string Round3 = "WallOfEyes.dumbbells.8 CarrotStorage.sleep.2 SpaceStation.washhands.7 Storm.cleaning.4";

    // A code's rounds as the entry holds them: each round's devices by position, padded with empty devices.
    static IReadOnlyList<IReadOnlyList<TruthSlot?>> SlotsOf(string code)
    {
        Assert.True(TruthCode.TryParse(code, out var value));
        return value.Rounds.Select(round => (IReadOnlyList<TruthSlot?>)round.Select(e => (TruthSlot?)S(e.Room, e.Sign, e.Digit))
            .Concat(Enumerable.Repeat<TruthSlot?>(null, value.Devices - round.Count)).ToList()).ToList();
    }

    [Fact] public void Start_RoundOneIsTheHourglass_TheOthersNothing()
    {
        Assert.Equal(Hourglass, TruthCode.Start(0));
        Assert.Null(TruthCode.Start(1));
        Assert.Null(TruthCode.Start(2));
    }

    [Fact] public void Hourglass_IsAKnownRoom_InCodesAndDrafts()
    {
        Assert.True(TruthCode.TryParse("4|hourglass.SLEEP.3 Hourglass.apple.5||", out var value));
        Assert.Equal("4|Hourglass.sleep.3 Hourglass.apple.5||", TruthCode.Format(value));
        Assert.True(CodeDraft.TryParseTruth("2|HOURGLASS.sleep._||", out var draft));
        Assert.Equal(S("Hourglass", "sleep", null), draft.Rounds[0][0]);
    }

    [Fact] public void IsBlank_ThePrefilledHourglassAloneIsNothingEntered()
    {
        Assert.True(TruthCode.IsBlank(0, null));
        Assert.True(TruthCode.IsBlank(0, TruthSlot.Empty));
        Assert.True(TruthCode.IsBlank(0, Hourglass));
        Assert.True(TruthCode.IsBlank(2, null));
        // The Hourglass picked in round 2 or 3 is entered there; another room in round 1 is entered too.
        Assert.False(TruthCode.IsBlank(1, Hourglass));
        Assert.False(TruthCode.IsBlank(0, S("Library", null, null)));
        Assert.False(TruthCode.IsBlank(0, S("Hourglass", "sleep", null)));
    }

    [Theory]
    [InlineData(0, "Hourglass", "sleep", null, true)]   // round 1: the pre-fill and a sign, no digit
    [InlineData(0, null, "sleep", 3, true)]             // a sign and a digit without a room
    [InlineData(1, null, "sleep", null, true)]          // round 2: a sign and no room
    [InlineData(0, "Library", null, null, true)]        // round 1: the room changed, nothing else
    [InlineData(1, "Hourglass", null, null, true)]      // round 2: only a room
    [InlineData(0, "Hourglass", "sleep", 3, false)]     // complete
    [InlineData(2, "Library", "water", 7, false)]       // complete
    [InlineData(0, "Hourglass", null, null, false)]     // blank: the pre-fill alone
    [InlineData(1, null, null, null, false)]            // blank
    public void IsPartial_EnteredButLackingAPart(int round, string? room, string? sign, int? digit, bool partial) =>
        Assert.Equal(partial, TruthCode.IsPartial(round, S(room, sign, digit)));

    [Fact] public void IsPartial_NullIsBlank() => Assert.False(TruthCode.IsPartial(0, null));

    [Fact] public void Draft_PrefillsAloneAreNoDraft()
    {
        var prefilled = Rounds(new TruthSlot?[] { Hourglass, Hourglass, null, Hourglass }, new TruthSlot?[] { null, null, null, null },
            new TruthSlot?[] { null, null, null, null });
        Assert.Null(CodeDraft.FormatTruth(4, prefilled));
        Assert.False(CodeDraft.TryParseTruth("4|Hourglass._._ Hourglass._._||", out _));
    }

    [Fact] public void Draft_APrefillIsWrittenBlank_WhatWasEnteredIsKept()
    {
        var rounds = Rounds(new TruthSlot?[] { Hourglass, S("Hourglass", "sleep", null) }, new TruthSlot?[] { null, null },
            new TruthSlot?[] { S(null, "water", null), Hourglass });
        var text = CodeDraft.FormatTruth(2, rounds);
        Assert.Equal("2|_._._ Hourglass.sleep._||_.water._ Hourglass._._", text);
        Assert.True(CodeDraft.TryParseTruth(text, out var draft));
        Assert.Equal(new TruthSlot?[] { null, S("Hourglass", "sleep", null) }, draft.Rounds[0]);
        Assert.Equal(new TruthSlot?[] { S(null, "water", null), Hourglass }, draft.Rounds[2]);
    }

    [Fact] public void EntryCode_ABlankEntryHasNoCode()
    {
        var blank = Rounds(new TruthSlot?[] { Hourglass, null, Hourglass, Hourglass }, new TruthSlot?[] { null, null, null, null },
            new TruthSlot?[] { TruthSlot.Empty, null, null, null });
        Assert.Null(TruthCode.EntryCode(4, blank));
    }

    [Fact] public void EntryCode_RoundOneFromThePrefill_IsSaved()
    {
        // Signs and digits typed on round 1's pre-filled devices: complete, so round 1 is in the code (it used to be dropped).
        var rounds = Rounds(new TruthSlot?[] { S("Hourglass", "sleep", 3), S("Hourglass", "apple", 5), Hourglass, Hourglass },
            new TruthSlot?[] { null, null, null, null }, new TruthSlot?[] { null, null, null, null });
        Assert.Equal("4|Hourglass.sleep.3 Hourglass.apple.5||", TruthCode.EntryCode(4, rounds));
    }

    [Fact] public void EntryCode_APartlyFilledDeviceBlocksTheSave_UntilItIsComplete()
    {
        var round1 = new TruthSlot?[] { S("Hourglass", "sleep", 3), Hourglass };
        Assert.Null(TruthCode.EntryCode(2, Rounds(round1, new TruthSlot?[] { S(null, "water", null), null }, new TruthSlot?[] { null, null })));
        // The owner's case before the fix: round 1's devices with signs and digits but no room never vanish from a save.
        Assert.Null(TruthCode.EntryCode(2, Rounds(new TruthSlot?[] { S(null, "sleep", 3), S(null, "apple", 5) },
            new TruthSlot?[] { S("Library", "water", 7), null }, new TruthSlot?[] { null, null })));
        Assert.Equal("2|Hourglass.sleep.3|Storm.water.4|",
            TruthCode.EntryCode(2, Rounds(round1, new TruthSlot?[] { S("Storm", "water", 4), null }, new TruthSlot?[] { null, null })));
    }

    [Fact] public void EntryCode_AValidEntryIsTheSameCodeAsBefore()
    {
        foreach (var code in new[] { CodeFormatTests.Full, CodeFormatTests.Partial, "2|IllusionCube.sharing.4||Storm.cleaning.4", "4||" + Round2 + "|" + Round3 })
        {
            Assert.True(TruthCode.TryParse(code, out var value));
            Assert.Equal(code, TruthCode.EntryCode(value.Devices, SlotsOf(code)));
        }
    }

    // The owner's record: round 1 empty, rounds 2 and 3 complete. Opened again, round 1 starts from the Hourglass; a sign and a
    // digit there add round 1 and leave rounds 2 and 3 byte-identical.
    [Fact] public void EntryCode_TheOwnersRecord_GetsRoundOne_RoundsTwoAndThreeUnchanged()
    {
        var saved = "4||" + Round2 + "|" + Round3;
        var slots = SlotsOf(saved).Select(round => round.ToArray()).ToArray();
        Assert.All(slots[0], slot => Assert.True(TruthCode.IsBlank(0, slot)));
        slots[0][0] = (TruthCode.Start(0) ?? TruthSlot.Empty) with { Sign = "book", Digit = 6 };
        Assert.Equal("4|Hourglass.book.6|" + Round2 + "|" + Round3, TruthCode.EntryCode(4, slots));
    }

    [Fact] public void EntryCode_NeedsThreeRounds() =>
        Assert.Throws<ArgumentException>(() => TruthCode.EntryCode(2, Rounds(new TruthSlot?[] { null, null })));
}
