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
        var r = OnlineJson.LoginPoll(200, U("{\"status\":\"ok\",\"token\":\"" + Token + "\",\"user\":{\"id\":\"123456789012345678\",\"name\":\"Kadir\"}}"))!;
        Assert.Equal(PollStatus.Ok, r.Status);
        Assert.Equal(Token, r.Token);
        Assert.Equal(new OnlineUser("123456789012345678", "Kadir"), r.User);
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
        var r = OnlineJson.Session(200, U("{\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"Kadir\"},\"latest\":{\"version\":\"1.1.0\",\"notes\":\"Yeni\"},\"codesVersion\":\"0123456789ab\"}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.Equal(new OnlineUser("1", "Kadir"), r.User);
        Assert.Equal(new AppVersion(1, 1, 0), r.Latest!.Version);
        Assert.Equal("Yeni", r.Latest.Notes);
        Assert.Equal("0123456789ab", r.CodesVersion);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"version\":\"bad\",\"notes\":\"x\"}")]
    [InlineData("{\"notes\":\"x\"}")]
    public void Session_Ok_BadOrMissingLatestIsNull(string latest)
    {
        var r = OnlineJson.Session(200, U("{\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"K\"},\"latest\":" + latest + ",\"codesVersion\":\"abc\"}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.Null(r.Latest);
    }

    [Fact] public void Session_Ok_LatestWithoutNotes()
    {
        var r = OnlineJson.Session(200, U("{\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"K\"},\"latest\":{\"version\":\"v2.0.0\"}}"));
        Assert.Equal("", r.Latest!.Notes);
        Assert.Null(r.CodesVersion);
    }

    [Fact] public void Session_BadCodesVersionIsNull() =>
        Assert.Null(OnlineJson.Session(200, U("{\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"K\"},\"codesVersion\":\"a/b\"}")).CodesVersion);

    [Fact] public void Session_SignedOut() =>
        Assert.Equal(SessionStatus.SignedOut, OnlineJson.Session(401, U("{\"ok\":false,\"reason\":\"signed-out\"}")).Status);

    [Fact] public void Session_403IsOffline() =>
        Assert.Equal(SessionStatus.Offline, OnlineJson.Session(403, U("{\"ok\":false,\"reason\":\"no-role\"}")).Status);

    const string SessionUser = "\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"Kadir\"}";

    [Fact] public void Session_OkReadsContributorAndProfile()
    {
        var r = OnlineJson.Session(200, U("{" + SessionUser + ",\"contributor\":true,\"profile\":\"https://outlasttrialsstats.com/@Kadrxy\",\"latest\":null,\"codesVersion\":\"abc\"}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.True(r.Contributor);
        Assert.Equal("https://outlasttrialsstats.com/@Kadrxy", r.Profile);
        Assert.Equal("abc", r.CodesVersion);
    }

    // Only a JSON true makes a contributor; anything else is the default (no permission) and the answer still opens the app.
    [Theory]
    [InlineData("")]
    [InlineData(",\"contributor\":\"true\"")]
    [InlineData(",\"contributor\":1")]
    [InlineData(",\"contributor\":null")]
    [InlineData(",\"contributor\":false")]
    [InlineData(",\"contributor\":{}")]
    public void Session_ContributorOnlyForJsonTrue(string field)
    {
        var r = OnlineJson.Session(200, U("{" + SessionUser + field + "}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.False(r.Contributor);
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
        var r = OnlineJson.Session(200, U("{" + SessionUser + ",\"contributor\":true,\"profile\":" + profile + ",\"latest\":null,\"codesVersion\":\"abc\"}"));
        Assert.Equal(SessionStatus.Ok, r.Status);
        Assert.Equal("Kadir", r.User!.Name);
        Assert.True(r.Contributor);
        Assert.Equal("abc", r.CodesVersion);
        Assert.Null(r.Profile);
    }

    [Fact] public void Session_WithoutTheNewFields_Defaults()
    {
        var r = OnlineJson.Session(200, U("{" + SessionUser + "}"));
        Assert.False(r.Contributor);
        Assert.Null(r.Profile);
        Assert.False(SessionResult.Offline.Contributor);
        Assert.Null(SessionResult.Offline.Profile);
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

    [Fact] public void Codes_Ok_SkipsInvalidEntries()
    {
        var r = OnlineJson.Codes(200, U("{\"version\":\"v1\",\"entries\":[{\"trial\":\"PF_Trial\",\"seed\":\"8008\",\"code\":\"4601\"},{\"trial\":\"bad trial\",\"seed\":\"1\",\"code\":\"1\"},{\"trial\":\"X\",\"seed\":\"1\",\"code\":\"\"}]}"), Now);
        Assert.NotNull(r);
        Assert.Equal("v1", r!.Version);
        Assert.Equal(1, r.Table.Count);
        var e = r.Table.Find("PF_TRIAL", "8008")!;
        Assert.Equal("4601", e.Code);
        Assert.Null(e.Difficulty);
        Assert.Equal(Now, e.SavedAt);
    }

    [Fact] public void Codes_IgnoresAnOwnerField()
    {
        const string entry = "{\"trial\":\"PF_Trial\",\"seed\":\"8008\",\"code\":\"4601\"}";
        var without = OnlineJson.Codes(200, U("{\"version\":\"v1\",\"entries\":[" + entry + "]}"), Now)!;
        foreach (var owner in new[] { "{\"name\":\"Kadrxy\",\"icon\":38}", "null", "\"Kadrxy\"", "{\"icon\":38}" })
        {
            var with = OnlineJson.Codes(200, U("{\"version\":\"v1\",\"entries\":[" + entry + "],\"owner\":" + owner + "}"), Now)!;
            Assert.Equal(without.Version, with.Version);
            Assert.Equal(without.Table.Entries, with.Table.Entries);
            Assert.Equal(without.Contributors, with.Contributors);
        }
    }

    [Theory]
    [InlineData(500, "{\"version\":\"v1\",\"entries\":[]}")]
    [InlineData(200, "{\"entries\":[]}")]
    [InlineData(200, "{\"version\":\"v1\"}")]
    [InlineData(200, "{\"version\":\"v1\",\"entries\":{}}")]
    [InlineData(200, "{\"version\":\"\",\"entries\":[]}")]
    [InlineData(200, "nope")]
    public void Codes_Failures(int status, string body) => Assert.Null(OnlineJson.Codes(status, U(body), Now));

    [Theory]
    [InlineData(200, "{\"status\":\"added\"}", ContributeStatus.Added)]
    [InlineData(200, "{\"status\":\"same\"}", ContributeStatus.Same)]
    [InlineData(200, "{\"status\":\"conflict\"}", ContributeStatus.Conflict)]
    [InlineData(400, "{\"error\":\"invalid\"}", ContributeStatus.Invalid)]
    [InlineData(429, "{\"error\":\"limit\"}", ContributeStatus.Limit)]
    [InlineData(200, "{\"status\":\"other\"}", ContributeStatus.Failed)]
    [InlineData(500, "{\"status\":\"added\"}", ContributeStatus.Failed)]
    [InlineData(200, "garbage", ContributeStatus.Failed)]
    public void Contribute(int status, string body, ContributeStatus expected) => Assert.Equal(expected, OnlineJson.Contribute(status, U(body)));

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
        Assert.Equal("{\"trial\":\"PF_Trial\",\"seed\":\"8008\",\"code\":\"a\\u0022b\"}",
            Encoding.UTF8.GetString(OnlineJson.ContributeBody(new AnswerEntry("PF_Trial", "8008", "a\"b", null, Now))));
    }
}

public class SessionFileTests
{
    static readonly SessionData Sample = new("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ", "0f8fad5b-d9cb-469f-a165-70867728950e",
        new OnlineUser("123", "Kadir"), new DateTime(2026, 12, 7, 10, 30, 0, DateTimeKind.Utc));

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

public class CommunityFileTests
{
    static readonly DateTimeOffset T = new(2026, 12, 7, 5, 0, 0, TimeSpan.Zero);

    [Fact] public void RoundTrip()
    {
        var table = AnswerTable.Empty.Put(new AnswerEntry("PF_Trial", "8008", "4601", "Hard", T)).Put(new AnswerEntry("RES_MT01", "665665", "714", null, T));
        var back = CommunityFile.Parse(CommunityFile.Serialize(new CommunityCodes("abc123", table)));
        Assert.NotNull(back);
        Assert.Equal("abc123", back!.Version);
        Assert.Equal(2, back.Table.Count);
        Assert.Equal(new AnswerEntry("PF_Trial", "8008", "4601", "Hard", T), back.Table.Find("PF_Trial", "8008"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("x")]
    [InlineData("{\"format\":\"trials-overlay-community\",\"version\":3,\"codesVersion\":\"a\",\"entries\":[]}")]
    [InlineData("{\"format\":\"trials-overlay-answers\",\"version\":1,\"codesVersion\":\"a\",\"entries\":[]}")]
    [InlineData("{\"format\":\"trials-overlay-community\",\"version\":1,\"entries\":[]}")]
    public void Parse_FailuresAreNull(string text) => Assert.Null(CommunityFile.Parse(Encoding.UTF8.GetBytes(text)));
}

public class AnswerOverlayTests
{
    static readonly DateTimeOffset T = new(2026, 12, 7, 5, 0, 0, TimeSpan.Zero);
    static AnswerEntry E(string trial, string seed, string code) => new(trial, seed, code, null, T);

    static readonly AnswerTable Community = AnswerTable.Empty.Put(E("A", "1001", "c1")).Put(E("A", "2002", "c2")).Put(E("B", "1001", "x"));

    [Fact] public void Overlay_OwnWins()
    {
        var own = AnswerTable.Empty.Put(E("A", "1001", "mine")).Put(E("C", "3003", "only"));
        var t = AnswerTable.Overlay(Community, own);
        Assert.Equal(4, t.Count);
        Assert.Equal("mine", t.Find("A", "1001")!.Code);
        Assert.Equal("c2", t.Find("a", "2002")!.Code);
        Assert.Equal("only", t.Find("C", "3003")!.Code);
    }

    [Fact] public void Overlay_EmptySideReturnsTheOtherInstance()
    {
        var own = AnswerTable.Empty.Put(E("A", "1001", "mine"));
        Assert.Same(own, AnswerTable.Overlay(AnswerTable.Empty, own));
        Assert.Same(Community, AnswerTable.Overlay(Community, AnswerTable.Empty));
    }

    static AnswerStore Store(AnswerTable own, List<AnswerTable>? saves = null, string? error = null) =>
        new(own, t => { saves?.Add(t); return error; });

    [Fact] public void Store_TableIsOverlayAndOwnIsOwn()
    {
        var s = Store(AnswerTable.Empty.Put(E("C", "3003", "x")));
        var changed = 0;
        s.Changed += () => changed++;
        s.SetCommunity(Community);
        Assert.Equal(1, changed);
        Assert.Equal(4, s.Table.Count);
        Assert.Equal(1, s.Own.Count);
        Assert.Same(Community, s.Community);
    }

    [Fact] public void Store_SetCommunity_KeepsOwnEqualToCommunityAndDoesNotSave()
    {
        var saves = new List<AnswerTable>();
        var s = Store(AnswerTable.Empty.Put(E("A", "1001", "c1")).Put(E("C", "3003", "x")), saves);
        s.SetCommunity(Community);
        Assert.Empty(saves);
        Assert.Equal(2, s.Own.Count);
        Assert.Equal("c1", s.Own.Find("A", "1001")!.Code);
        Assert.Equal("c1", s.Table.Find("A", "1001")!.Code);
    }

    [Fact] public void Store_SetCommunity_OwnEqualToCommunityStillShowsCommunityAndMeta()
    {
        var meta = new CodeMeta(null, 2, 1, CodeVote.None);
        var s = Store(AnswerTable.Empty.Put(E("A", "1001", "C1")));
        s.SetCommunity(CommunityCodes.Create("v", new (AnswerEntry, CodeMeta?)[] { (E("A", "1001", "c1"), meta) }));
        Assert.NotNull(s.Own.Find("A", "1001"));
        Assert.True(s.ShowsCommunity("A", "1001"));
        Assert.Equal(meta, s.MetaFor("A", "1001"));
    }

    [Fact] public void Store_SetCommunity_SaveFailureCannotHappenOwnStaysWhole()
    {
        var s = Store(AnswerTable.Empty.Put(E("A", "1001", "c1")), error: "locked");
        s.SetCommunity(Community);
        Assert.Equal(1, s.Own.Count);
        Assert.Equal(3, s.Table.Count);
    }

    [Fact] public void Store_Put_ChangesOwnOnlyAndRaisesSavedForNewCodes()
    {
        var saves = new List<AnswerTable>();
        var s = Store(AnswerTable.Empty, saves);
        s.SetCommunity(Community);
        var saved = new List<AnswerEntry>();
        var changed = 0;
        s.Saved += saved.Add;
        s.Changed += () => changed++;

        var fresh = E("C", "3003", "new");
        Assert.Null(s.Put(fresh));
        Assert.Same(s.Own, saves[^1]);
        Assert.Equal(new[] { fresh }, saved);

        // The same code as the community one (any case) is not new.
        Assert.Null(s.Put(E("A", "1001", "C1")));
        Assert.Single(saved);

        // A different code for a community key is new (a correction).
        var fix = E("A", "2002", "fixed");
        Assert.Null(s.Put(fix));
        Assert.Equal(fix, saved[^1]);
        Assert.Equal("fixed", s.Table.Find("A", "2002")!.Code);

        // Saving the own code again unchanged is not new.
        Assert.Null(s.Put(E("C", "3003", "NEW")));
        Assert.Equal(2, saved.Count);
        Assert.Equal(4, changed);
        Assert.Equal(3, s.Own.Count);
    }

    [Fact] public void Store_Put_FailedSaveRaisesNothing()
    {
        var s = Store(AnswerTable.Empty, error: "disk");
        var events = 0;
        s.Saved += _ => events++;
        s.Changed += () => events++;
        Assert.Equal("disk", s.Put(E("C", "3003", "x")));
        Assert.Equal(0, events);
        Assert.Equal(0, s.Table.Count);
    }

    [Fact] public void Store_RemoveAndClearTouchOwnOnly()
    {
        var s = Store(AnswerTable.Empty.Put(E("A", "1001", "mine")).Put(E("C", "3003", "x")));
        s.SetCommunity(Community);
        Assert.Null(s.Remove(E("A", "1001", "mine")));
        Assert.Equal("c1", s.Table.Find("A", "1001")!.Code);
        Assert.Null(s.Clear());
        Assert.Equal(0, s.Own.Count);
        Assert.Equal(3, s.Table.Count);
    }

    [Fact] public void Store_Merge_ComparesWithTheOverlayAndAddsToOwn()
    {
        var s = Store(AnswerTable.Empty);
        s.SetCommunity(Community);
        var (error, added, same, differing) = s.Merge(new[] { E("A", "1001", "C1"), E("A", "2002", "zzz"), E("D", "4004", "d") });
        Assert.Null(error);
        Assert.Equal((1, 1, 1), (added, same, differing));
        Assert.Equal(1, s.Own.Count);
        Assert.Equal("d", s.Own.Find("D", "4004")!.Code);
        Assert.Equal(4, s.Table.Count);
    }
}
