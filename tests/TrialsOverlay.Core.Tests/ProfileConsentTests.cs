using System.Text;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class ProfileConsentTests
{
    const string Tok = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ";
    const string Dev = "0f8fad5b-d9cb-469f-a165-70867728950e";

    static readonly SessionData Sample = new(Tok, Dev, new OnlineUser("123", "Kadir"),
        new DateTime(2026, 12, 7, 10, 30, 0, DateTimeKind.Utc));

    static byte[] Json(string consentPart) => Encoding.UTF8.GetBytes(
        "{\"format\":\"trials-overlay-session\",\"version\":1,\"token\":\"" + Tok + "\",\"device\":\"" + Dev +
        "\",\"user\":{\"id\":\"1\",\"name\":\"a\"},\"lastOk\":\"2026-12-07T10:30:00Z\"" + consentPart + "}");

    [Fact] public void Parse_NoConsentField_IsLegacy()
    {
        var s = SessionFile.Parse(Json(""));
        Assert.NotNull(s);
        Assert.Equal(SessionData.LegacyConsent, s!.Consent);
        Assert.Equal(1, s.Consent);
        Assert.False(s.SharesProfile);
    }

    [Fact] public void NewSession_DefaultsToProfileConsent()
    {
        Assert.Equal(2, Sample.Consent);
        Assert.True(Sample.SharesProfile);
    }

    [Fact] public void RoundTrip_KeepsConsent()
    {
        Assert.Equal(2, SessionFile.Parse(SessionFile.Serialize(Sample))!.Consent);
        var legacy = Sample.WithConsent(SessionData.LegacyConsent);
        Assert.Equal(1, SessionFile.Parse(SessionFile.Serialize(legacy))!.Consent);
    }

    [Theory]
    [InlineData(",\"consent\":0")]
    [InlineData(",\"consent\":-1")]
    [InlineData(",\"consent\":1.5")]
    [InlineData(",\"consent\":\"2\"")]
    [InlineData(",\"consent\":1001")]
    [InlineData(",\"consent\":null")]
    public void Parse_BadConsent_IsNull(string part) => Assert.Null(SessionFile.Parse(Json(part)));

    [Theory]
    [InlineData(",\"consent\":1", 1)]
    [InlineData(",\"consent\":2", 2)]
    [InlineData(",\"consent\":1000", 1000)]
    public void Parse_GoodConsent(string part, int expected) => Assert.Equal(expected, SessionFile.Parse(Json(part))!.Consent);

    [Fact] public void WithConsent_And_WithLastOk_KeepTheOtherFields()
    {
        var a = Sample.WithConsent(1);
        Assert.Equal(1, a.Consent);
        Assert.Equal(Sample with { Consent = 1 }, a);
        var t = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var b = a.WithLastOk(t);
        Assert.Equal(1, b.Consent);
        Assert.Equal(t, b.LastOkUtc);
        Assert.Equal(Sample.Token, b.Token);
        Assert.Equal(Sample.User, b.User);
    }

    [Fact] public void Consent3_SharesProfile() => Assert.True(Sample.WithConsent(3).SharesProfile);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-7, 1)]
    [InlineData(5000, 1000)]
    public void WithConsent_Clamps_AndRoundTrips(int given, int expected)
    {
        var s = Sample.WithConsent(given);
        Assert.Equal(expected, s.Consent);
        Assert.Equal(expected, SessionFile.Parse(SessionFile.Serialize(s))!.Consent);
    }

    [Fact] public void ProfileFor_OnlyWhenConsented()
    {
        Assert.Equal("p1", OnlineFlow.ProfileFor(Sample, "p1"));
        Assert.Null(OnlineFlow.ProfileFor(Sample, null));
        Assert.Null(OnlineFlow.ProfileFor(Sample.WithConsent(SessionData.LegacyConsent), "p1"));
    }
}

public class DisplayNameTests
{
    static string Clean(string s, int max) => DisplayName.Clean(s, max);

    [Fact] public void RemovesBidiOverride() => Assert.Equal("abc", Clean("a\u202Ebc", 10));
    [Fact] public void RemovesZeroWidth() => Assert.Equal("ab", Clean("a\u200Bb\u200D\u2060\uFEFF", 10));
    [Fact] public void RemovesControl() => Assert.Equal("ab", Clean("a\u0000\tb", 10));

    [Fact] public void CutAfterSpace_LeavesNoTrailingSpace() => Assert.Equal("abc", Clean("abc def", 4));

    [Theory]
    [InlineData("abc def", 4)]
    [InlineData("  a\u202E b\u200B  ", 3)]
    [InlineData("x\U0001F600y", 2)]
    [InlineData("ab \U0001F600", 4)]
    public void Idempotent(string s, int max)
    {
        var once = Clean(s, max);
        Assert.Equal(once, Clean(once, max));
    }

    [Fact] public void SurrogatePairAtCut_StaysWhole()
    {
        Assert.Equal("x", Clean("x\U0001F600y", 2));
        Assert.Equal("x\U0001F600", Clean("x\U0001F600y", 3));
    }

    [Fact] public void RemovesTagCharacters() =>
        Assert.Equal("ab", Clean("a" + char.ConvertFromUtf32(0xE0001) + char.ConvertFromUtf32(0xE0041) + "b", 10));

    [Fact] public void MaxOne_SurrogatePairAtFront_NeverHalf()
    {
        var r = Clean("😀y", 1);
        Assert.True(r == "" || r == "😀");
    }

    [Fact] public void OnlineUserCreate_RemovesFormatCharacters() =>
        Assert.Equal("Moth", OnlineUser.Create("1", "\u202EMo\u200Bth")!.Name);
}
