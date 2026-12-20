using TrialsOverlay.Core;

namespace TrialsOverlay.Core.Tests;

public class DecoderEntryTests
{
    static DecoderTrial T(string id) => DecoderCode.For(id)!;
    static DecoderEntry Mhs() => new(T("MHS_MT01"), 3);
    static DecoderEntry Chj() => new(T("CHJ_MT02"), 5);
    static DecoderEntry Mh(int boxes = 4) => new(T("MH_Trial"), boxes);

    static void Digits(DecoderEntry e, params int[] digits) { foreach (var d in digits) e.PutDigit(d); }

    [Fact]
    public void Mhs_StartsAtShippingYard()
    {
        var e = Mhs();
        Assert.Equal(0, e.ActiveBox);
        Assert.Equal(0, e.ActiveSlot);
        Assert.Equal("Triangle", e.SymbolOf(0));
        Assert.Equal("Skull", e.SymbolOf(1));
        Assert.Null(e.SymbolOf(2));
        Assert.Null(e.Code);
        Assert.Null(e.Draft);
    }

    [Fact]
    public void Chj_StartsAtTriangle()
    {
        var e = Chj();
        Assert.Equal(2, e.ActiveBox);
        Assert.Equal(0, e.ActiveSlot);
    }

    [Fact]
    public void Digits_FillAndMoveToNextIncompleteBox()
    {
        var e = Mhs();
        Digits(e, 1, 2, 3);
        Assert.Equal(1, e.ActiveBox);
        Assert.Equal("Triangle 123 · Skull ___ · _ ___", e.Draft);
    }

    [Fact]
    public void Digits_WrapToFirstIncomplete()
    {
        var e = Chj();
        Digits(e, 1, 3, 9, 4, 8, 1, 2, 2, 2);
        Assert.Equal(0, e.ActiveBox);
        Assert.Equal(0, e.ActiveSlot);
    }

    [Fact]
    public void Digits_StayWhenFull()
    {
        var e = Chj();
        Digits(e, 1, 2, 3, 4, 5, 6, 7, 8, 9, 1, 2, 3, 4, 5, 6);
        Assert.StartsWith("Skull ", e.Code);
        Assert.Contains(" · Spiral ", e.Code);
        Assert.Contains(" · Triangle ", e.Code);
        Assert.Contains(" · Star ", e.Code);
        Assert.Contains(" · Sun ", e.Code);
        Assert.Equal(1, e.ActiveBox);
        Assert.Equal(2, e.ActiveSlot);
    }

    [Fact]
    public void Backspace_CrossesIntoPreviousBox()
    {
        var e = Mhs();
        Digits(e, 1, 2, 3);
        Assert.True(e.Backspace());
        Assert.Equal(0, e.ActiveBox);
        Assert.Equal(2, e.ActiveSlot);
        Assert.Equal("Triangle 12_ · Skull ___ · _ ___", e.Draft);
    }

    [Fact]
    public void Chj_Backspace_AfterWrap_ClearsSunLastDigit()
    {
        var e = Chj();
        Digits(e, 1, 3, 9, 4, 8, 1, 2, 2, 2);
        Assert.Equal(0, e.ActiveBox);
        Assert.True(e.Backspace());
        Assert.Equal(new int?[] { 2, 2, null }, e.DigitsOf(4));
        Assert.Equal(4, e.ActiveBox);
        Assert.Equal(2, e.ActiveSlot);
    }

    [Fact]
    public void Chj_Backspace_FromSpiral_ReachesTriangle()
    {
        var e = Chj();
        Digits(e, 1, 2, 3, 4, 5, 6, 7, 8, 9, 1, 2, 3, 4, 5, 6);
        var order = new[] { 1, 0, 4, 3, 2 };
        foreach (var box in order)
            for (var slot = 2; slot >= 0; slot--)
            {
                Assert.True(e.Backspace());
                Assert.Null(e.DigitsOf(box)[slot]);
                Assert.Equal(box, e.ActiveBox);
                Assert.Equal(slot, e.ActiveSlot);
            }
        Assert.False(e.Backspace());
        Assert.Equal(2, e.ActiveBox);
        Assert.Equal(0, e.ActiveSlot);
    }

    [Fact]
    public void Backspace_ClearsActiveWhenSet()
    {
        var e = Mhs();
        Digits(e, 1, 2, 3);
        e.SelectSlot(0, 1);
        Assert.True(e.Backspace());
        Assert.Equal("Triangle 1_3 · Skull ___ · _ ___", e.Draft);
        Assert.Equal(0, e.ActiveBox);
        Assert.Equal(1, e.ActiveSlot);
    }

    [Fact]
    public void SelectBox_FirstEmptySlotElseFirst()
    {
        var e = Mhs();
        Digits(e, 1, 2);
        e.SelectBox(1);
        e.SelectBox(0);
        Assert.Equal(2, e.ActiveSlot);
        e.PutDigit(3);
        e.SelectBox(0);
        Assert.Equal(0, e.ActiveSlot);
    }

    [Fact]
    public void Mhs_TrainDepotPick_SelectsStation()
    {
        var e = Mhs();
        Assert.True(e.PickSymbol("Sun"));
        Assert.Equal("Sun", e.SymbolOf(2));
        Assert.Equal(2, e.ActiveBox);
        Assert.False(e.PickSymbol("Eye"));
        Assert.False(e.PickSymbol("Skull"));
    }

    [Fact]
    public void Mhs_Code_NeedsTrainDepotSymbol()
    {
        var e = Mhs();
        Digits(e, 1, 2, 3, 4, 5, 6, 7, 8, 9);
        Assert.Null(e.Code);
        e.PickSymbol("Sun");
        Assert.Equal("Triangle 123 · Skull 456 · Sun 789", e.Code);
    }

    [Fact]
    public void Mhs_TrainDepotPick_OnFullEntry_KeepsDigits()
    {
        var e = Mhs();
        Digits(e, 1, 2, 3, 4, 5, 6, 7, 8, 9);
        e.PickSymbol("Sun");
        e.SelectBox(0);
        Assert.True(e.PickSymbol("Star"));
        Assert.Equal("Triangle 123 · Skull 456 · Star 789", e.Code);
        Assert.Equal(2, e.ActiveBox);
    }

    [Fact]
    public void Mhs_DimsActiveBoxDigits()
    {
        var e = Mhs();
        Digits(e, 1, 2, 3, 3, 4);
        Assert.Equal(1, e.ActiveBox);
        Assert.Equal(new HashSet<int> { 3, 4 }, e.DimmedDigits);
    }

    [Fact]
    public void Mh_NoDimming()
    {
        var e = Mh();
        Digits(e, 6, 1);
        Assert.Empty(e.DimmedDigits);
    }

    [Fact]
    public void Mh_PickWhileEyeActive_GoesToFirstBoxWithoutSymbol()
    {
        var e = Mh();
        Assert.True(e.PickSymbol("Skull"));
        Assert.Equal("Skull", e.SymbolOf(1));
        Assert.Equal(1, e.ActiveBox);
    }

    [Fact]
    public void Mh_PickMovesFromHolder()
    {
        var e = Mh();
        e.PickSymbol("Skull");
        Digits(e, 4, 8, 2);
        e.SelectBox(2);
        Assert.True(e.PickSymbol("Skull"));
        Assert.Equal("Skull", e.SymbolOf(2));
        Assert.Null(e.SymbolOf(1));
        Assert.Equal(2, e.HolderOf("Skull"));
        Assert.Equal(new int?[] { 4, 8, 2 }, e.DigitsOf(1));
    }

    [Fact]
    public void Mh_PickWhileEyeActive_NoFreeBox_Ignored()
    {
        var e = Mh();
        e.PickSymbol("Skull");
        e.SelectBox(2);
        e.PickSymbol("Spiral");
        e.SelectBox(3);
        e.PickSymbol("Sun");
        e.SelectBox(0);
        var draft = e.Draft;
        Assert.False(e.PickSymbol("Star"));
        Assert.Equal(draft, e.Draft);
        Assert.Equal(0, e.ActiveBox);
    }

    [Fact]
    public void Mh_PickSameSymbol_NoChange()
    {
        var e = Mh();
        e.PickSymbol("Skull");
        Assert.False(e.PickSymbol("Skull"));
    }

    [Fact]
    public void Mh_Code_Rules()
    {
        var e = Mh();
        Digits(e, 6, 1, 5);
        e.SelectBox(1); e.PickSymbol("Skull"); Digits(e, 4, 8, 2);
        e.SelectBox(2); e.PickSymbol("Spiral"); Digits(e, 2, 0, 7);
        Assert.Equal("Eye 615 · Skull 482 · Spiral 207", e.Code);

        e.SelectBox(3); e.PickSymbol("Sun");
        Assert.Null(e.Code);

        var f = Mh();
        Digits(f, 6, 1, 5);
        f.SelectBox(1); f.PickSymbol("Skull"); Digits(f, 4, 8, 2);
        f.SelectBox(2); f.PickSymbol("Spiral"); Digits(f, 2, 0, 7);
        f.SelectBox(3); Digits(f, 9, 3, 1);
        Assert.Null(f.Code);

        var g = Mh(3);
        Digits(g, 6, 1);
        Assert.Null(g.Code);

        var h = Mh(3);
        Digits(h, 6, 1, 5);
        h.SelectBox(1); h.PickSymbol("Skull"); Digits(h, 4, 8, 2);
        Assert.Null(h.Code);

        var order = Mh();
        Digits(order, 6, 1, 5);
        order.SelectBox(1); order.PickSymbol("Sun"); Digits(order, 9, 3, 1);
        order.SelectBox(2); order.PickSymbol("Skull"); Digits(order, 4, 8, 2);
        order.SelectBox(3); order.PickSymbol("Spiral"); Digits(order, 2, 0, 7);
        Assert.Equal("Eye 615 · Skull 482 · Spiral 207 · Sun 931", order.Code);
    }

    [Fact]
    public void Mh_LoadDraft_GrowsAndNeverDrops()
    {
        var e = Mh(3);
        var draft = "Eye 615 · Skull 482 · Spiral 20_ · _ ___";
        Assert.True(e.LoadDraft(draft));
        Assert.Equal(4, e.Boxes);
        Assert.Equal(draft, e.Draft);
        Assert.Equal(2, e.ActiveBox);
        Assert.Equal(2, e.ActiveSlot);
        Assert.False(e.EnsureBoxes(3));
        Assert.Equal(4, e.Boxes);
    }

    [Fact]
    public void Mh_EditFourBoxCode_InTwoPlayerRun()
    {
        var e = Mh(3);
        var code = "Eye 615 · Skull 482 · Spiral 207 · Sun 931";
        Assert.True(e.Load(code));
        Assert.Equal(4, e.Boxes);
        Assert.Equal(code, e.Code);
    }

    [Fact]
    public void EnsureBoxes_GrowsKeepingDigitsAndCursor()
    {
        var e = Mh(3);
        Digits(e, 6, 1);
        Assert.True(e.EnsureBoxes(4));
        Assert.Equal(new int?[] { 6, 1, null }, e.DigitsOf(0));
        Assert.Equal(0, e.ActiveBox);
        Assert.Equal(2, e.ActiveSlot);
    }

    [Fact]
    public void Load_StartsAtFirstIncompleteFromStartBox()
    {
        var e = Chj();
        e.LoadDraft("Spiral 48_ · Skull 736 · Triangle 139 · Sun ___ · Star ___");
        Assert.Equal(3, e.ActiveBox);
        Assert.Equal(0, e.ActiveSlot);
    }

    [Fact]
    public void Load_UnparsedCode_Empties()
    {
        var e = Mhs();
        Digits(e, 1, 2);
        Assert.True(e.Load("Taç 1"));
        Assert.Null(e.Draft);
        Assert.Null(e.Code);
    }

    [Fact]
    public void Clear_KeepsBoxCount_EmptiesAll()
    {
        var e = Mh();
        Digits(e, 6, 1, 5);
        e.SelectBox(1); e.PickSymbol("Skull"); Digits(e, 4, 8, 2);
        Assert.True(e.Clear());
        Assert.Equal(4, e.Boxes);
        Assert.Null(e.Draft);
        Assert.Equal(0, e.ActiveBox);
    }

    [Theory]
    [InlineData("MHS_MT01", "Triangle 123 · Skull 45_ · Sun ___")]
    [InlineData("MHS_MT01", "Triangle 123 · Skull ___ · _ 7__")]
    [InlineData("CHJ_MT02", "Spiral 48_ · Skull 736 · Triangle 139 · Sun ___ · Star ___")]
    [InlineData("MH_Trial", "Eye 615 · Skull 482 · _ 20_ · Sun ___")]
    [InlineData("MH_Trial", "Eye 61_ · _ ___ · Spiral ___")]
    public void Draft_RoundTripsThroughLoadDraft(string id, string draft)
    {
        var e = new DecoderEntry(T(id), T(id).MinParts);
        Assert.True(e.LoadDraft(draft));
        var again = new DecoderEntry(T(id), T(id).MinParts);
        Assert.True(again.LoadDraft(e.Draft));
        Assert.Equal(e.Draft, again.Draft);
    }

    // Tab in quick entry: the next box in box order, wrapping from the last to the first (the entry's own cursor move).
    [Fact]
    public void NextBox_MovesToTheNextBoxAndWraps()
    {
        var e = Chj();
        var seen = new List<int> { e.ActiveBox };
        for (var i = 0; i < e.Boxes; i++)
        {
            Assert.True(e.NextBox());
            seen.Add(e.ActiveBox);
        }
        Assert.Equal(new[] { 2, 3, 4, 0, 1, 2 }, seen);
    }

    [Fact]
    public void NextBox_LandsOnTheFirstEmptySlotOfTheBox()
    {
        var e = Chj();
        e.SelectSlot(3, 0);
        Digits(e, 7);
        e.SelectSlot(2, 0);
        Assert.True(e.NextBox());
        Assert.Equal((3, 1), (e.ActiveBox, e.ActiveSlot));
    }

    [Fact]
    public void NextBox_ChangesNoDigit()
    {
        var e = Chj();
        Digits(e, 4, 5);
        var draft = e.Draft;
        e.NextBox();
        Assert.Equal(draft, e.Draft);
    }
}
