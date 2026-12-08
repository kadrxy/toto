namespace TrialsOverlay.Core.Tests;

// The Veriler list's keyboard rules: which row a move key goes to, which row tabbing in focuses, and which row takes focus
// after a row was removed (task K).
public class ListFocusTests
{
    [Theory]
    [InlineData(5, ListMove.Down, 6)]
    [InlineData(5, ListMove.Up, 4)]
    [InlineData(5, ListMove.PageDown, 15)]
    [InlineData(15, ListMove.PageUp, 5)]
    [InlineData(5, ListMove.Home, 0)]
    [InlineData(5, ListMove.End, 199)]
    public void Move_GoesByOneRowAPageOrToAnEnd(int current, ListMove move, int expected) =>
        Assert.Equal(expected, ListFocus.Move(current, 200, move, 10));

    [Theory]
    [InlineData(0, ListMove.Up, 0)]
    [InlineData(199, ListMove.Down, 199)]
    [InlineData(3, ListMove.PageUp, 0)]
    [InlineData(195, ListMove.PageDown, 199)]
    public void Move_StopsAtTheEnds(int current, ListMove move, int expected) =>
        Assert.Equal(expected, ListFocus.Move(current, 200, move, 10));

    // No row has focus yet (or the remembered one is gone): End goes to the last row, every other key to the first.
    [Theory]
    [InlineData(-1, ListMove.Down, 0)]
    [InlineData(-1, ListMove.Up, 0)]
    [InlineData(-1, ListMove.PageDown, 0)]
    [InlineData(-1, ListMove.Home, 0)]
    [InlineData(-1, ListMove.End, 199)]
    [InlineData(500, ListMove.Up, 0)]
    public void Move_WithNoCurrentRow_StartsAtAnEnd(int current, ListMove move, int expected) =>
        Assert.Equal(expected, ListFocus.Move(current, 200, move, 10));

    // A page is at least one row (a list too short to show one whole row still moves).
    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Move_PageOfNoRows_MovesOneRow(int page) => Assert.Equal(6, ListFocus.Move(5, 200, ListMove.PageDown, page));

    [Fact]
    public void Move_EmptyList_IsNull() => Assert.Null(ListFocus.Move(0, 0, ListMove.Down, 10));

    [Theory]
    [InlineData(0, 4, 0)]
    [InlineData(2, 4, 2)]
    [InlineData(4, 4, 3)]
    [InlineData(199, 199, 198)]
    [InlineData(0, 1, 0)]
    public void AfterRemove_TheRowNowAtTheSameIndex_OrThePreviousWhenTheLastWent(int removed, int countAfter, int expected) =>
        Assert.Equal(expected, ListFocus.AfterRemove(removed, countAfter));

    [Fact]
    public void AfterRemove_NoRowLeft_IsNull() => Assert.Null(ListFocus.AfterRemove(0, 0));

    // A delete that did not remove a row (a failed save) leaves the count: the same row keeps focus.
    [Fact]
    public void AfterRemove_NothingRemoved_KeepsTheRow() => Assert.Equal(2, ListFocus.AfterRemove(2, 5));

    [Fact]
    public void AfterRemove_UnknownIndex_IsTheFirstRow() => Assert.Equal(0, ListFocus.AfterRemove(-1, 5));

    [Theory]
    [InlineData(7, 20, 7)]
    [InlineData(-1, 20, 0)]
    [InlineData(20, 20, 0)]
    public void Entry_TheRememberedRowWhileItExists_ElseTheFirst(int remembered, int count, int expected) =>
        Assert.Equal(expected, ListFocus.Entry(remembered, count));

    [Fact]
    public void Entry_EmptyList_IsNull() => Assert.Null(ListFocus.Entry(0, 0));
}
