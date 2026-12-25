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

    // Final fix wave, Minor 3: a modifier label flows right to left only when it holds an Arabic letter (an English fallback such as
    // "HALLUCINATIONS?" in Arabic keeps its "?" on the right).
    [Theory][InlineData("ملف")][InlineData("HALLUCINATIONS? ملف")]
    public void HasArabicLetter_ArabicWord_True(string text) => Assert.True(TextScript.HasArabicLetter(text));

    [Theory][InlineData("HALLUCINATIONS?")][InlineData("SEED No. 978")][InlineData("档案")][InlineData("ДОСЬЕ")][InlineData("")]
    public void HasArabicLetter_NoArabicLetter_False(string text) => Assert.False(TextScript.HasArabicLetter(text));

    // Letters of the Arabic blocks (presentation forms included) count; Arabic digits and punctuation do not, nor does Hebrew.
    [Theory]
    [InlineData(0x0627, true)]   // alef
    [InlineData(0x0750, true)]   // Arabic Supplement
    [InlineData(0x08A0, true)]   // Arabic Extended-A
    [InlineData(0xFB51, true)]   // presentation forms A
    [InlineData(0xFEFB, true)]   // presentation forms B
    [InlineData(0x0660, false)]  // Arabic-Indic digit zero
    [InlineData(0x061F, false)]  // Arabic question mark
    [InlineData(0x060C, false)]  // Arabic comma
    [InlineData(0x05D0, false)]  // Hebrew alef
    [InlineData(0xFEFF, false)]  // zero width no-break space
    public void HasArabicLetter_RangeEdges(int code, bool expected) =>
        Assert.Equal(expected, TextScript.HasArabicLetter(char.ConvertFromUtf32(code)));
}
