namespace TrialsOverlay.Core.Tests;

// How a note is read beside its field: the line the list shows, the way it flows, and when the characters are counted.
public sealed class NoteTextTests
{
    [Fact] public void LineEnds_AreOneCharacter() => Assert.Equal("a\nb\nc\n\nd\n", NoteText.LineEnds("a\r\nb\rc\n\r\nd\r"));

    [Theory]
    [InlineData("", "")]
    [InlineData("One line", "One line")]
    [InlineData("First\nSecond", "First")]
    [InlineData("\n \n\t Third  \nFourth", "Third")]
    [InlineData("a\tb", "a b")]
    public void FirstLine_IsTheFirstWithText(string text, string line) => Assert.Equal(line, NoteText.FirstLine(text));

    // A note of one unbroken word: the list gets as much as a row could ever show.
    [Fact] public void FirstLine_IsCut_NeverInsideACharacter()
    {
        Assert.Equal(200, NoteText.FirstLine(new string('x', 4000)).Length);
        Assert.Equal(new string('x', 199), NoteText.FirstLine(new string('x', 199) + "\U0001F600y"));
    }

    [Theory]
    [InlineData("Two exits", false)]
    [InlineData("مخرجان", true)]
    [InlineData("  12. - مخرجان on the left", true)]
    [InlineData("12: exits مخرجان", false)]
    [InlineData("\U0001F600 שלום", true)]
    [InlineData("Две двери", false)]
    [InlineData("两个出口", false)]
    public void RightToLeft_FollowsTheFirstLetter(string text, bool rightToLeft) => Assert.Equal(rightToLeft, NoteText.RightToLeft(text));

    [Theory, InlineData(""), InlineData("12 - 3"), InlineData("\U0001F600"), InlineData("\ud83d")]
    public void RightToLeft_WithoutALetter_IsUnknown(string text) => Assert.Null(NoteText.RightToLeft(text));

    [Fact] public void TheCountShowsFrom3600Characters()
    {
        Assert.False(NoteText.ShowsCount(0));
        Assert.False(NoteText.ShowsCount(3599));
        Assert.True(NoteText.ShowsCount(3600));
        Assert.True(NoteText.ShowsCount(NoteBook.MaxLength));
    }
}
