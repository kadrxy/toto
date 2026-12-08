namespace TrialsOverlay.Core.Tests;

public sealed class TextScriptTests
{
    [Theory][InlineData("İMTİHAN DOSYASI")][InlineData("SEED No. 978")]
    public void NeedsWholeRun_Latin_False(string text) => Assert.False(TextScript.NeedsWholeRun(text));

    [Fact] public void NeedsWholeRun_Cyrillic_False() => Assert.False(TextScript.NeedsWholeRun("ДОСЬЕ"));

    [Fact] public void NeedsWholeRun_Arabic_True() => Assert.True(TextScript.NeedsWholeRun("ملف"));

    [Fact] public void NeedsWholeRun_Chinese_True() => Assert.True(TextScript.NeedsWholeRun("档案"));

    // Typographic apostrophes, dashes and the ellipsis (General Punctuation) stay one block per character.
    [Theory][InlineData("L’ÉPREUVE")][InlineData("SEED — 978")][InlineData("…")]
    public void NeedsWholeRun_TypographicPunctuation_False(string text) => Assert.False(TextScript.NeedsWholeRun(text));

    // Above 0xFFFF the text is a surrogate pair (0x20000: CJK Extension B).
    [Theory]
    [InlineData(0x058F, false)][InlineData(0x0590, true)][InlineData(0x08FF, true)][InlineData(0x0900, false)]
    [InlineData(0xFB50, true)][InlineData(0xFE70, true)][InlineData(0x2E80, true)][InlineData(0x2E7F, false)]
    [InlineData(0x20000, true)]
    public void NeedsWholeRun_RangeEdges(int code, bool expected) =>
        Assert.Equal(expected, TextScript.NeedsWholeRun(char.ConvertFromUtf32(code)));
}
