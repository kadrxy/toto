using System.Text;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class ServerConfigTests
{
    [Theory]
    [InlineData("https://trials.example.app", "https://trials.example.app/")]
    [InlineData("https://trials.example.app/", "https://trials.example.app/")]
    [InlineData("  https://trials.example.app/ \r\n", "https://trials.example.app/")]
    [InlineData("\uFEFFhttps://trials.example.app", "https://trials.example.app/")]
    [InlineData("HTTPS://Trials.Example.App", "https://trials.example.app/")]
    [InlineData("https://trials.example.app:443/", "https://trials.example.app/")]
    public void Parse_AcceptsHttpsHostOnly(string text, string expected) =>
        Assert.Equal(expected, ServerConfig.Parse(text)?.AbsoluteUri);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://trials.example.app")]
    [InlineData("ftp://trials.example.app")]
    [InlineData("trials.example.app")]
    [InlineData("https://user:pw@trials.example.app")]
    [InlineData("https://user@trials.example.app")]
    [InlineData("https://trials.example.app/api")]
    [InlineData("https://trials.example.app/?x=1")]
    [InlineData("https://trials.example.app/#f")]
    [InlineData("https://trials.example.app:8443")]
    [InlineData("https://trials.example.app\nhttps://other.example")]
    [InlineData("https://trials.example.app other")]
    [InlineData("https:\\\\trials.example.app")]
    [InlineData("https:trials.example.app")]
    [InlineData("https://")]
    [InlineData("https://127.0.0.1")]
    [InlineData("file:///C:/x")]
    public void Parse_RejectsEverythingElse(string? text) => Assert.Null(ServerConfig.Parse(text));

    [Fact] public void Parse_RejectsVeryLongText() =>
        Assert.Null(ServerConfig.Parse("https://" + new string('a', 5000) + ".app"));

    static readonly Uri Base = new("https://trials.example.app/");

    [Theory]
    [InlineData("https://trials.example.app/api/login/go?id=abc")]
    [InlineData("https://TRIALS.example.app/api/dl/t1")]
    [InlineData("https://trials.example.app:443/x")]
    public void MayOpen_ServerHostOverHttps(string url) => Assert.True(ServerConfig.MayOpen(new Uri(url), Base));

    [Theory]
    [InlineData("http://trials.example.app/api/login/go")]
    [InlineData("https://evil.example/api/login/go")]
    [InlineData("https://trials.example.app.evil.example/x")]
    [InlineData("https://trials.example.app:8443/x")]
    [InlineData("https://user@trials.example.app/x")]
    [InlineData("file:///C:/Windows/notepad.exe")]
    [InlineData("https://127.0.0.1/x")]
    public void MayOpen_RejectsEverythingElse(string url) => Assert.False(ServerConfig.MayOpen(new Uri(url), Base));

    [Fact] public void MayOpen_RejectsRelativeNullAndNonHttpsBase()
    {
        Assert.False(ServerConfig.MayOpen(new Uri("api/x", UriKind.Relative), Base));
        Assert.False(ServerConfig.MayOpen(null, Base));
        Assert.False(ServerConfig.MayOpen(new Uri("https://trials.example.app/x"), null));
        Assert.False(ServerConfig.MayOpen(new Uri("https://trials.example.app/x"), new Uri("http://trials.example.app/")));
    }
}

public class AppVersionTests
{
    [Theory]
    [InlineData("1.2.3", 1, 2, 3)]
    [InlineData("v1.2.3", 1, 2, 3)]
    [InlineData("V10.0.12", 10, 0, 12)]
    [InlineData(" 1.1.0 ", 1, 1, 0)]
    public void TryParse_Accepts(string text, int major, int minor, int patch)
    {
        Assert.True(AppVersion.TryParse(text, out var v));
        Assert.Equal(new AppVersion(major, minor, patch), v);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("1.2")] [InlineData("1.2.3.4")] [InlineData("1.2.x")] [InlineData("-1.2.3")]
    [InlineData("1..3")] [InlineData("vv1.2.3")] [InlineData("1.2.3-beta")] [InlineData("99999999999.0.0")] [InlineData("+1.2.3")]
    public void TryParse_Rejects(string? text) => Assert.False(AppVersion.TryParse(text, out _));

    [Fact] public void ToString_IsPlainTriple() => Assert.Equal("1.2.3", new AppVersion(1, 2, 3).ToString());

    [Theory]
    [InlineData("1.2.3", "1.2.4", -1)] [InlineData("1.10.0", "1.9.9", 1)] [InlineData("2.0.0", "1.99.99", 1)] [InlineData("1.2.3", "v1.2.3", 0)]
    public void Compare(string a, string b, int sign)
    {
        Assert.True(AppVersion.TryParse(a, out var va));
        Assert.True(AppVersion.TryParse(b, out var vb));
        Assert.Equal(sign, Math.Sign(va.CompareTo(vb)));
        Assert.Equal(sign > 0, va > vb);
        Assert.Equal(sign < 0, va < vb);
    }

    [Fact] public void From_AssemblyVersion()
    {
        Assert.Equal(new AppVersion(1, 2, 3), AppVersion.From(new Version(1, 2, 3, 0)));
        Assert.Equal(new AppVersion(1, 2, 0), AppVersion.From(new Version(1, 2)));
        Assert.Equal(new AppVersion(0, 0, 0), AppVersion.From(null));
    }
}

public class OnlineJsonTests
{
    static byte[] U(string s) => Encoding.UTF8.GetBytes(s);
    static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    const string Token = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ";

    [Fact] public void LoginStart_Ok()
    {
        var r = OnlineJson.LoginStart(200, U("{\"id\":\"abc-123_X\",\"url\":\"https://trials.example.app/api/login/go?id=abc-123_X\"}"));
        Assert.NotNull(r);
        Assert.Equal("abc-123_X", r!.Id);
        Assert.Equal("https://trials.example.app/api/login/go?id=abc-123_X", r.Url.AbsoluteUri);
    }

    [Theory]
    [InlineData(500, "{\"id\":\"abc\",\"url\":\"https://trials.example.app/x\"}")]
    [InlineData(200, "{\"id\":\"\",\"url\":\"https://trials.example.app/x\"}")]
    [InlineData(200, "{\"id\":\"a b\",\"url\":\"https://trials.example.app/x\"}")]
    [InlineData(200, "{\"id\":\"abc\",\"url\":\"http://trials.example.app/x\"}")]
    [InlineData(200, "{\"id\":\"abc\",\"url\":\"not a url\"}")]
    [InlineData(200, "{\"id\":\"abc\"}")]
    [InlineData(200, "[]")]
    [InlineData(200, "not json")]
    [InlineData(200, "")]
    public void LoginStart_Failures(int status, string body) => Assert.Null(OnlineJson.LoginStart(status, U(body)));

    [Fact] public void Poll_Pending() => Assert.Equal(PollStatus.Pending, OnlineJson.LoginPoll(200, U("{\"status\":\"pending\"}"))!.Status);

    [Fact] public void Poll_Expired() => Assert.Equal(PollStatus.Expired, OnlineJson.LoginPoll(200, U("{\"status\":\"expired\"}"))!.Status);

    [Fact] public void Poll_Ok()
    {
        var r = OnlineJson.LoginPoll(200, U("{\"status\":\"ok\",\"token\":\"" + Token + "\",\"user\":{\"id\":\"123456789012345678\",\"name\":\"Deniz\"}}"))!;
        Assert.Equal(PollStatus.Ok, r.Status);
        Assert.Equal(Token, r.Token);
        Assert.Equal(new OnlineUser("123456789012345678", "Deniz"), r.User);
    }

    [Theory]
    [InlineData("cancelled", LoginDenial.Cancelled)]
    [InlineData("error", LoginDenial.Error)]
    [InlineData("something-new", LoginDenial.Error)]
    public void Poll_Denied(string reason, LoginDenial expected)
    {
        var r = OnlineJson.LoginPoll(200, U("{\"status\":\"denied\",\"reason\":\"" + reason + "\"}"))!;
        Assert.Equal(PollStatus.Denied, r.Status);
        Assert.Equal(expected, r.Denial);
    }

    // Open access (2026-12-22): the server never denies a sign-in for its access list any more; the old reasons are just
    // unknown ones now, so a sign-in that ends with one shows the offline line.
    [Theory]
    [InlineData("no-role")]
    [InlineData("not-member")]
    public void LoginPoll_UnknownDenialIsError(string reason)
    {
        var r = OnlineJson.LoginPoll(200, U("{\"status\":\"denied\",\"reason\":\"" + reason + "\"}"))!;
        Assert.Equal(LoginDenial.Error, r.Denial);
        Assert.Equal(LoginStep.Offline, OnlineFlow.Step(r, TimeSpan.FromSeconds(1)));
    }

    [Theory]
    [InlineData(500, "{\"status\":\"pending\"}")]
    [InlineData(200, "{\"status\":\"ok\",\"user\":{\"id\":\"1\",\"name\":\"a\"}}")]
    [InlineData(200, "{\"status\":\"ok\",\"token\":\"short\",\"user\":{\"id\":\"1\",\"name\":\"a\"}}")]
    [InlineData(200, "{\"status\":\"ok\",\"token\":\"abcdefghijklmnopqrstuvwxyz\\r\\nX-Evil: 1\",\"user\":{\"id\":\"1\",\"name\":\"a\"}}")]
    [InlineData(200, "{\"status\":\"ok\",\"token\":\"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ\"}")]
    [InlineData(200, "{\"status\":\"ok\",\"token\":\"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ\",\"user\":{\"id\":\"\",\"name\":\"a\"}}")]
    [InlineData(200, "{\"status\":\"weird\"}")]
    [InlineData(200, "{}")]
    [InlineData(200, "garbage")]
    public void Poll_Failures(int status, string body) => Assert.Null(OnlineJson.LoginPoll(status, U(body)));

    [Fact] public void User_NameControlCharactersAreRemovedAndLongNamesCut()
    {
        Assert.Equal("ab", OnlineJson.LoginPoll(200, U("{\"status\":\"ok\",\"token\":\"" + Token + "\",\"user\":{\"id\":\"1\",\"name\":\"a\\u0007b\"}}"))!.User!.Name);
        var r = OnlineJson.LoginPoll(200, U("{\"status\":\"ok\",\"token\":\"" + Token + "\",\"user\":{\"id\":\"1\",\"name\":\"" + new string('n', 300) + "\"}}"))!;
        Assert.Equal(OnlineUser.MaxName, r.User!.Name.Length);
    }

    [Fact] public void Session_Ok_WithLatest()
    {
        var r = OnlineJson.Session(200, U("{\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"Deniz\"},\"latest\":{\"version\":\"1.1.0\",\"notes\":\"Yeni\"}}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.Equal(new OnlineUser("1", "Deniz"), r.User);
        Assert.Equal(new AppVersion(1, 1, 0), r.Latest!.Version);
        Assert.Equal("Yeni", r.Latest.Notes);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"version\":\"bad\",\"notes\":\"x\"}")]
    [InlineData("{\"notes\":\"x\"}")]
    public void Session_Ok_BadOrMissingLatestIsNull(string latest)
    {
        var r = OnlineJson.Session(200, U("{\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"K\"},\"latest\":" + latest + "}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.Null(r.Latest);
    }

    [Fact] public void Session_Ok_LatestWithoutNotes()
    {
        var r = OnlineJson.Session(200, U("{\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"K\"},\"latest\":{\"version\":\"v2.0.0\"}}"));
        Assert.Equal("", r.Latest!.Notes);
    }

    [Fact] public void Session_SignedOut() =>
        Assert.Equal(SessionStatus.SignedOut, OnlineJson.Session(401, U("{\"ok\":false,\"reason\":\"signed-out\"}")).Status);

    [Fact] public void Session_403IsOffline() =>
        Assert.Equal(SessionStatus.Offline, OnlineJson.Session(403, U("{\"ok\":false,\"reason\":\"no-role\"}")).Status);

    const string SessionUser = "\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"Deniz\"}";

    [Fact] public void Session_OkReadsTheProfile()
    {
        var r = OnlineJson.Session(200, U("{" + SessionUser + ",\"profile\":\"https://outlasttrialsstats.com/@Kadrxy\",\"latest\":null}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.Equal("https://outlasttrialsstats.com/@Kadrxy", r.Profile);
    }

    [Theory]
    [InlineData("\"https://outlasttrialsstats.com/profile/0F8FAD5B-D9CB-469F-A165-70867728950E\"", "https://outlasttrialsstats.com/profile/0f8fad5b-d9cb-469f-a165-70867728950e")]
    [InlineData("\"https://outlasttrialsstats.com/@a/\"", "https://outlasttrialsstats.com/@a")]
    [InlineData("\"https://evil.test/@a\"", null)]
    [InlineData("\"http://outlasttrialsstats.com/@a\"", null)]
    [InlineData("\"\"", null)]
    [InlineData("null", null)]
    [InlineData("5", null)]
    public void Session_ProfileMustBeAValidLink(string profile, string? expected)
    {
        var r = OnlineJson.Session(200, U("{" + SessionUser + ",\"profile\":" + profile + "}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.Equal(expected, r.Profile);
    }

    // A profile that is not well-formed text (a lone surrogate escape) drops only the profile: the rest of the answer stands.
    [Theory]
    [InlineData("\"\\ud800\"")]
    [InlineData("\"\\udc00\"")]
    [InlineData("\"https://outlasttrialsstats.com/@a\\ud800\"")]
    public void Session_ALoneSurrogateProfileDropsOnlyTheProfile(string profile)
    {
        var r = OnlineJson.Session(200, U("{" + SessionUser + ",\"profile\":" + profile + ",\"latest\":null}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.Equal("Deniz", r.User!.Name);
        Assert.Null(r.Profile);
    }

    [Fact] public void Session_TheLevelOfTheStatsPage() =>
        Assert.Equal(new StatsLevel(17, 89), OnlineJson.Session(200, U("{" + SessionUser + ",\"level\":{\"prestige\":17,\"level\":89}}")).Level);

    [Theory]
    [InlineData("null")]
    [InlineData("89")]
    [InlineData("[17,89]")]
    [InlineData("{}")]
    [InlineData("{\"prestige\":17}")]
    [InlineData("{\"level\":89}")]
    [InlineData("{\"prestige\":null,\"level\":89}")]
    [InlineData("{\"prestige\":17,\"level\":0}")]
    [InlineData("{\"prestige\":17,\"level\":100}")]
    [InlineData("{\"prestige\":-1,\"level\":5}")]
    [InlineData("{\"prestige\":17.5,\"level\":89}")]
    [InlineData("{\"prestige\":\"17\",\"level\":89}")]
    public void Session_ALevelThatIsNotOneIsNull_AndTheAnswerStaysOk(string level)
    {
        var r = OnlineJson.Session(200, U("{" + SessionUser + ",\"level\":" + level + "}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.Null(r.Level);
    }

    [Theory]
    [InlineData("{\"game\":10414,\"app\":7}", 10414, 7)]
    [InlineData("{\"app\":1,\"game\":null}", null, 1)]
    [InlineData("{\"game\":10000000}", 10000000, null)]
    [InlineData("{\"game\":10414,\"app\":0}", 10414, null)]
    [InlineData("{\"game\":10414,\"app\":\"7\"}", 10414, null)]
    public void Session_OnlineKeepsTheKnownCounts(string online, int? game, int? app) =>
        Assert.Equal(new OnlineCounts(game, app), OnlineJson.Session(200, U("{" + SessionUser + ",\"online\":" + online + "}")).Online);

    [Theory]
    [InlineData("null")]
    [InlineData("7")]
    [InlineData("[7,7]")]
    [InlineData("{}")]
    [InlineData("{\"game\":null,\"app\":null}")]
    [InlineData("{\"game\":-1,\"app\":1.5}")]
    [InlineData("{\"game\":10000001,\"app\":99999999999}")]
    public void Session_OnlineWithoutACountIsNull_AndTheAnswerStaysOk(string online)
    {
        var r = OnlineJson.Session(200, U("{" + SessionUser + ",\"online\":" + online + "}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.Null(r.Online);
    }

    [Theory]
    [InlineData("tr-TR", "10.414")]
    [InlineData("en-US", "10,414")]
    public void OnlineCounts_TextIsGrouped(string culture, string expected)
    {
        Assert.Equal(expected, OnlineCounts.Text(10414, System.Globalization.CultureInfo.GetCultureInfo(culture)));
        Assert.Equal("7", OnlineCounts.Text(7, System.Globalization.CultureInfo.GetCultureInfo(culture)));
    }

    [Fact] public void Session_WithoutTheNewFields_Defaults()
    {
        var r = OnlineJson.Session(200, U("{" + SessionUser + "}"));
        Assert.Null(r.Profile);
        Assert.Null(SessionResult.Offline.Profile);
        Assert.Null(r.Online);
        Assert.Null(SessionResult.Offline.Online);
        Assert.Null(r.Announcement);
        Assert.Null(SessionResult.Offline.Announcement);
    }

    static Announcement? Told(string notice)
    {
        var r = OnlineJson.Session(200, U("{" + SessionUser + ",\"notice\":" + notice + "}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        return r.Announcement;
    }

    [Fact] public void Session_Announcement()
    {
        Assert.Equal(new Announcement(1767090000, "Merhaba", "Hello"), Told("{\"id\":1767090000,\"tr\":\" Merhaba \",\"en\":\"Hello\"}"));
        Assert.Equal(new Announcement(4294967296, null, "Hello"), Told("{\"id\":4294967296,\"tr\":null,\"en\":\"Hello\"}"));
        // A text that breaks a rule is as good as missing.
        Assert.Equal(new Announcement(7, "Merhaba", null), Told("{\"id\":7,\"tr\":\"Merhaba\",\"en\":\"a\\nb\"}"));
        Assert.Equal(300, Told("{\"id\":7,\"tr\":\"" + new string('x', 300) + "\"}")!.Turkish!.Length);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"Merhaba\"")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"id\":7}")]
    [InlineData("{\"tr\":\"Merhaba\"}")]
    [InlineData("{\"id\":0,\"tr\":\"Merhaba\"}")]
    [InlineData("{\"id\":\"7\",\"tr\":\"Merhaba\"}")]
    [InlineData("{\"id\":7,\"tr\":\" \",\"en\":5}")]
    [InlineData("{\"id\":7,\"tr\":\"a\\u202eb\"}")]
    public void Session_AnAnnouncementThatDoesNotReadIsNone(string notice) => Assert.Null(Told(notice));

    [Fact] public void Session_AnAnnouncementTooLongIsNone() => Assert.Null(Told("{\"id\":7,\"tr\":\"" + new string('x', 301) + "\"}"));

    [Fact] public void Announcement_TurkishUnderATurkishInterface_ElseEnglish_ElseTheOneThereIs()
    {
        Assert.Equal("Merhaba", new Announcement(1, "Merhaba", "Hello").In(true));
        Assert.Equal("Hello", new Announcement(1, "Merhaba", "Hello").In(false));
        Assert.Equal("Hello", new Announcement(1, null, "Hello").In(true));
        Assert.Equal("Merhaba", new Announcement(1, "Merhaba", null).In(false));
    }

    // A 401/403 that is not the server's own answer (a proxy page, a protected deployment) never signs the person out.
    [Theory]
    [InlineData(401, "<html>Authentication Required</html>")]
    [InlineData(403, "")]
    [InlineData(401, "{\"ok\":false,\"reason\":\"no-role\"}")]
    [InlineData(403, "{\"ok\":false,\"reason\":\"signed-out\"}")]
    [InlineData(500, "{\"ok\":false,\"reason\":\"signed-out\"}")]
    [InlineData(200, "{\"ok\":false}")]
    [InlineData(200, "{\"ok\":true}")]
    [InlineData(200, "{\"ok\":true,\"user\":{\"name\":\"K\"}}")]
    [InlineData(200, "{\"ok\":true,\"user\":{\"id\":\"a b\",\"name\":null}}")]
    [InlineData(200, "garbage")]
    [InlineData(0, "")]
    public void Session_EverythingElseIsOffline(int status, string body) =>
        Assert.Equal(SessionStatus.Offline, OnlineJson.Session(status, U(body)).Status);

    [Fact] public void Session_OfflineValue() => Assert.Equal(SessionStatus.Offline, SessionResult.Offline.Status);

    [Fact] public void Download_Ok() =>
        Assert.Equal("https://trials.example.app/api/dl/t1", OnlineJson.Download(200, U("{\"url\":\"https://trials.example.app/api/dl/t1\"}"))?.AbsoluteUri);

    [Theory]
    [InlineData(404, "{\"error\":\"no-release\"}")]
    [InlineData(200, "{\"url\":\"http://trials.example.app/api/dl/t1\"}")]
    [InlineData(200, "{\"url\":\"\"}")]
    [InlineData(200, "{}")]
    [InlineData(200, "x")]
    public void Download_Failures(int status, string body) => Assert.Null(OnlineJson.Download(status, U(body)));

    [Fact] public void Requests_AreCamelCaseJson()
    {
        Assert.Equal("{\"device\":\"dev-1234\"}", Encoding.UTF8.GetString(OnlineJson.LoginStartBody("dev-1234")));
    }
}

public class SessionFileTests
{
    static readonly SessionData Sample = new("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ", "0f8fad5b-d9cb-469f-a165-70867728950e",
        new OnlineUser("123", "Deniz"), new DateTime(2026, 12, 7, 10, 30, 0, DateTimeKind.Utc));

    [Fact] public void RoundTrip()
    {
        var back = SessionFile.Parse(SessionFile.Serialize(Sample));
        Assert.Equal(Sample, back);
        Assert.Equal(DateTimeKind.Utc, back!.LastOkUtc.Kind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("{}")]
    [InlineData("{\"format\":\"trials-overlay-session\",\"version\":2}")]
    [InlineData("{\"format\":\"x\",\"version\":1,\"token\":\"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ\",\"device\":\"0f8fad5b-d9cb\",\"user\":{\"id\":\"1\",\"name\":\"a\"},\"lastOk\":\"2026-12-07T10:30:00Z\"}")]
    [InlineData("{\"format\":\"trials-overlay-session\",\"version\":1,\"token\":\"bad token\",\"device\":\"0f8fad5b-d9cb\",\"user\":{\"id\":\"1\",\"name\":\"a\"},\"lastOk\":\"2026-12-07T10:30:00Z\"}")]
    [InlineData("{\"format\":\"trials-overlay-session\",\"version\":1,\"token\":\"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ\",\"device\":\"short\",\"user\":{\"id\":\"1\",\"name\":\"a\"},\"lastOk\":\"2026-12-07T10:30:00Z\"}")]
    [InlineData("{\"format\":\"trials-overlay-session\",\"version\":1,\"token\":\"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ\",\"device\":\"0f8fad5b-d9cb\",\"lastOk\":\"2026-12-07T10:30:00Z\"}")]
    [InlineData("{\"format\":\"trials-overlay-session\",\"version\":1,\"token\":\"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ\",\"device\":\"0f8fad5b-d9cb\",\"user\":{\"id\":\"1\",\"name\":\"a\"},\"lastOk\":\"yesterday\"}")]
    public void Parse_FailuresAreNull(string text) => Assert.Null(SessionFile.Parse(Encoding.UTF8.GetBytes(text)));

    [Fact] public void Parse_RejectsHugeInput() => Assert.Null(SessionFile.Parse(new byte[SessionFile.MaxBytes + 1]));

    [Fact] public void WithLastOk_ChangesOnlyTheTime() =>
        Assert.Equal(Sample with { LastOkUtc = new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc) }, Sample.WithLastOk(new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc)));

    [Fact] public void NewDeviceId_IsValidAndRandom()
    {
        var a = SessionData.NewDeviceId();
        Assert.True(SessionData.IsDeviceId(a));
        Assert.NotEqual(a, SessionData.NewDeviceId());
        Assert.False(SessionData.IsDeviceId("short"));
        Assert.False(SessionData.IsDeviceId("has space in it"));
        Assert.False(SessionData.IsDeviceId(new string('a', 65)));
    }
}

public class OnlineGateTests
{
    static readonly DateTime Now = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
    static SessionData At(DateTime lastOk) => new("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ", "0f8fad5b-d9cb", new OnlineUser("1", "K"), lastOk);
    static SessionResult R(SessionStatus s) => new(s, null, null, null);

    [Fact] public void NoSession_Login()
    {
        Assert.Equal(GateState.Login, OnlineGate.Decide(null, null, Now));
        Assert.Equal(GateState.Login, OnlineGate.Decide(null, R(SessionStatus.Ok), Now));
    }

    [Fact] public void Ok_Open() => Assert.Equal(GateState.Open, OnlineGate.Decide(At(Now.AddDays(-30)), R(SessionStatus.Ok), Now));
    [Fact] public void SignedOut_Login() => Assert.Equal(GateState.Login, OnlineGate.Decide(At(Now), R(SessionStatus.SignedOut), Now));

    [Theory]
    [InlineData(0, GateState.Open)]
    [InlineData(-71, GateState.Open)]
    [InlineData(-72, GateState.Offline)]
    [InlineData(-200, GateState.Offline)]
    [InlineData(71, GateState.Open)]
    [InlineData(72, GateState.Offline)]
    public void Offline_ThreeDayGrace(int hours, GateState expected)
    {
        Assert.Equal(expected, OnlineGate.Decide(At(Now.AddHours(hours)), R(SessionStatus.Offline), Now));
        // No answer yet counts like a network failure.
        Assert.Equal(expected, OnlineGate.Decide(At(Now.AddHours(hours)), null, Now));
    }

    [Fact] public void Grace_IsThreeDays() => Assert.Equal(TimeSpan.FromDays(3), OnlineGate.Grace);
}

