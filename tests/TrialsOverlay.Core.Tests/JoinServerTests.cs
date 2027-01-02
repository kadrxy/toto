using System.Text;

namespace TrialsOverlay.Core.Tests;

// Everybody has to be in the app's Discord server; who leaves has some days (spec 2026-12-31-discord-server-downloads-plus).
public class JoinServerTests
{
    static readonly DateTime Now = new(2027, 1, 3, 12, 0, 0, DateTimeKind.Utc);
    const string Token = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ";

    static SessionData Session(DateTime? joinBy, DateTime? lastOk = null) => new(Token, "0f8fad5b-d9cb", new OnlineUser("1", "K"), lastOk ?? Now) { JoinBy = joinBy };

    static SessionResult Ok(ServerPlace? place) => new(SessionStatus.Ok, new OnlineUser("1", "K"), null, null) { Server = place };

    static readonly ServerPlace In = new(true);

    static ServerPlace Out(int left) => new(false, left);

    [Fact] public void An_answer_decides_whatever_was_known()
    {
        foreach (var known in new DateTime?[] { null, Now.AddDays(-1), Now.AddDays(3) })
        {
            Assert.Equal(GateState.Open, OnlineGate.Decide(Session(known), Ok(In), Now));
            Assert.Equal(GateState.Open, OnlineGate.Decide(Session(known), Ok(Out(1)), Now));
            Assert.Equal(GateState.NotJoined, OnlineGate.Decide(Session(known), Ok(Out(0)), Now));
        }
    }

    // Discord down, or the server set up without one: the answer does not know, and nobody new is locked out.
    [Fact] public void An_answer_that_does_not_know_keeps_what_was_known()
    {
        foreach (var result in new[] { Ok(null), SessionResult.Offline, null })
        {
            Assert.Equal(GateState.Open, OnlineGate.Decide(Session(null), result, Now));
            Assert.Equal(GateState.Open, OnlineGate.Decide(Session(Now.AddSeconds(1)), result, Now));
            Assert.Equal(GateState.NotJoined, OnlineGate.Decide(Session(Now), result, Now));
        }
        Assert.Equal(GateState.Offline, OnlineGate.Decide(Session(Now.AddDays(-1), Now.AddDays(-3)), null, Now));
        Assert.Equal(GateState.Login, OnlineGate.Decide(null, Ok(Out(0)), Now));
    }

    [Fact] public void The_last_day_is_kept()
    {
        Assert.Equal(OnlineFlow.EndOfDay(Now.AddDays(3)), OnlineFlow.AfterOk(Session(null), Ok(Out(3 * 86400)), Now).JoinBy);
        Assert.Equal(Now, OnlineFlow.AfterOk(Session(null), Ok(Out(0)), Now).JoinBy);
        Assert.Null(OnlineFlow.AfterOk(Session(Now), Ok(In), Now).JoinBy);
        Assert.Equal(Now.AddDays(1), OnlineFlow.AfterOk(Session(Now.AddDays(1)), Ok(null), Now).JoinBy);
    }

    // The bar names a day: the window locks when that day is over, not at the hour the server's own time ends.
    [Fact] public void The_named_day_counts_to_its_end()
    {
        var end = OnlineFlow.EndOfDay(Now);
        Assert.Equal(DateTimeKind.Utc, end.Kind);
        Assert.Equal((Now.ToLocalTime().Date, new TimeSpan(23, 59, 59)), (end.ToLocalTime().Date, end.ToLocalTime().TimeOfDay));

        var named = OnlineFlow.AfterOk(Session(null), Ok(Out(3 * 86400)), Now);
        var by = named.JoinBy!.Value;
        // Later answers do not move it, also one that would fall on the next day by a second.
        Assert.Equal(by, OnlineFlow.AfterOk(named, Ok(Out(2 * 86400)), Now.AddDays(1)).JoinBy);
        Assert.Equal(by, OnlineFlow.AfterOk(named, Ok(Out((int)(by - Now).TotalSeconds + 2)), Now).JoinBy);
        // The server's time is over, the day is not.
        foreach (var at in new[] { Now.AddDays(3), by.AddSeconds(-1) })
        {
            Assert.Equal(GateState.Open, OnlineGate.Decide(named, Ok(Out(0)), at));
            Assert.Equal(by, OnlineFlow.AfterOk(named, Ok(Out(0)), at).JoinBy);
        }
        Assert.Equal(GateState.NotJoined, OnlineGate.Decide(named, Ok(Out(0)), by));
        Assert.Equal(by, OnlineFlow.AfterOk(named, Ok(Out(0)), by).JoinBy);
        // Locked, and the clock is set back after it: it stays locked.
        Assert.Equal(GateState.NotJoined, OnlineGate.Decide(OnlineFlow.AfterOk(Session(null), Ok(Out(0)), Now), Ok(Out(0)), Now.AddHours(-1)));
        // Named while the clock was wrong: the answer decides.
        Assert.Equal(GateState.NotJoined, OnlineGate.Decide(Session(Now.AddDays(300)), Ok(Out(0)), Now));
        Assert.Equal(OnlineFlow.EndOfDay(Now.AddDays(1)), OnlineFlow.AfterOk(Session(Now.AddDays(300)), Ok(Out(86400)), Now).JoinBy);
        Assert.Equal(OnlineFlow.EndOfDay(Now.AddDays(3)), OnlineFlow.AfterOk(Session(Now.AddHours(1)), Ok(Out(3 * 86400)), Now).JoinBy);
    }

    [Theory]
    [InlineData("", null, 0)]
    [InlineData(",\"server\":null", null, 0)]
    [InlineData(",\"server\":true", null, 0)]
    [InlineData(",\"server\":{}", null, 0)]
    [InlineData(",\"server\":{\"joined\":1}", null, 0)]
    [InlineData(",\"server\":{\"joined\":true}", true, 0)]
    [InlineData(",\"server\":{\"joined\":true,\"leftS\":5}", true, 0)]
    [InlineData(",\"server\":{\"joined\":false,\"leftS\":259200}", false, 259200)]
    [InlineData(",\"server\":{\"joined\":false,\"leftS\":0}", false, 0)]
    [InlineData(",\"server\":{\"joined\":false}", null, 0)]
    [InlineData(",\"server\":{\"joined\":false,\"leftS\":-1}", null, 0)]
    [InlineData(",\"server\":{\"joined\":false,\"leftS\":1.5}", null, 0)]
    [InlineData(",\"server\":{\"joined\":false,\"leftS\":\"5\"}", null, 0)]
    [InlineData(",\"server\":{\"joined\":false,\"leftS\":31622401}", null, 0)]
    public void The_answer_is_read_strictly(string part, bool? joined, int left)
    {
        var result = OnlineJson.Session(200, Encoding.UTF8.GetBytes("{\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"a\"}" + part + "}"));
        Assert.Equal(SessionStatus.Ok, result.Status);
        Assert.Equal(joined is { } j ? new ServerPlace(j, left) : null, result.Server);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData(",\"plus\":true", true)]
    [InlineData(",\"plus\":false", false)]
    [InlineData(",\"plus\":1", false)]
    [InlineData(",\"plus\":\"true\"", false)]
    public void Only_a_true_is_plus(string part, bool plus) =>
        Assert.Equal(plus, OnlineJson.Session(200, Encoding.UTF8.GetBytes("{\"ok\":true,\"user\":{\"id\":\"1\",\"name\":\"a\"}" + part + "}")).Plus);

    static string Stored(string part) =>
        "{\"format\":\"trials-overlay-session\",\"version\":1,\"token\":\"" + Token + "\",\"device\":\"0f8fad5b-d9cb\","
        + "\"user\":{\"id\":\"1\",\"name\":\"a\"},\"lastOk\":\"2026-12-07T10:30:00Z\"" + part + "}";

    [Fact] public void The_file_keeps_the_last_day()
    {
        foreach (var by in new DateTime?[] { null, Now, Now.AddTicks(1234567) })
        {
            var session = Session(by);
            Assert.Equal(session, SessionFile.Parse(SessionFile.Serialize(session)));
        }
        Assert.Null(SessionFile.Parse(Encoding.UTF8.GetBytes(Stored("")))!.JoinBy);
        foreach (var bad in new[] { "null", "5", "\"soon\"" }) Assert.Null(SessionFile.Parse(Encoding.UTF8.GetBytes(Stored(",\"joinBy\":" + bad))));
    }

    [Fact] public void The_button_opens_the_apps_own_server()
    {
        var server = new Uri("https://trials.example/");
        Assert.Equal("https://trials.example/join", ServerConfig.Join(server)!.AbsoluteUri);
        Assert.True(ServerConfig.MayOpen(ServerConfig.Join(server), server));
        Assert.Null(ServerConfig.Join(null));
    }

    [Fact] public void Every_language_has_its_texts()
    {
        foreach (var id in Locales.All)
        {
            var texts = TestLanguage.Load(id)!.App;
            foreach (var key in new[] { "AccessNotJoined", "AccessJoin", "JoinBefore" }) Assert.False(string.IsNullOrWhiteSpace(texts[key]), id + " " + key);
            Assert.Contains("{date}", texts["JoinBefore"], StringComparison.Ordinal);
            Assert.Contains("Discord", texts["AccessNotJoined"], StringComparison.Ordinal);
            // What is looked up at Discord is told before the sign-in and to who signed in before.
            Assert.Contains("Discord", texts["AccessConsent"], StringComparison.Ordinal);
            Assert.Contains("Discord", texts["ConsentNew"], StringComparison.Ordinal);
        }
    }

    static string App(string file) => File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", file)).ReplaceLineEndings("\n");

    static string Method(string text, string head)
    {
        var from = text.IndexOf(head, StringComparison.Ordinal);
        Assert.True(from >= 0, head);
        return text[from..text.IndexOf("\n    }", from, StringComparison.Ordinal)];
    }

    // The App needs a window: its wiring is read from the source.
    [Fact] public void The_app_asks_and_waits_for_the_answer()
    {
        var text = App("OnlineAccess.cs");
        Assert.Contains("\"api/session?server=1\"", App("ServiceClient.cs"), StringComparison.Ordinal);
        // A sign-in opens nothing by itself, and a check that throws leaves nobody waiting.
        var signIn = Method(text, "void SignIn(");
        Assert.DoesNotContain("SetGate(", signIn, StringComparison.Ordinal);
        Assert.Contains("Check();", signIn, StringComparison.Ordinal);
        Assert.Contains("_shown == AccessState.Waiting", Method(text, "async void Check()"), StringComparison.Ordinal);
        // Asked every few seconds only after the button (or the lock), for some minutes, and no notes with it.
        var look = Method(text, "void LookForJoin()");
        Assert.Contains("_session?.JoinBy is not null && Environment.TickCount64 < _joinEnds", look, StringComparison.Ordinal);
        Assert.Contains("_joinCheck.Stop();", look, StringComparison.Ordinal);
        foreach (var end in new[] { "void Forget()", "public void Dispose()" }) Assert.Contains("_joinCheck.Stop();", Method(text, end), StringComparison.Ordinal);
        Assert.Contains("if (gate == GateState.Open) FetchNotes(!_joinCheck.IsEnabled);", text, StringComparison.Ordinal);
        // The watch redraws nothing else: a locked window's update bar stays.
        foreach (var watch in new[] { look, Method(text, "void WatchJoin()") }) Assert.DoesNotContain("Render();", watch, StringComparison.Ordinal);
        // Vazgeç works until the first answer, no lock falls into a running trial, and a hidden window is told by the tray icon.
        Assert.Contains("_shown == AccessState.Waiting && _session is not null) SignOut();", Method(text, "void CancelLogin()"), StringComparison.Ordinal);
        Assert.Contains("if (gate == GateState.NotJoined && _open && _inTrial?.Invoke() == true) gate = GateState.Open;", text, StringComparison.Ordinal);
        var app = App("App.xaml.cs");
        Assert.Contains("_online?.UseTrial(inTrial);", app, StringComparison.Ordinal);
        Assert.Contains("if (!window.IsVisible) _tray?.Tell(text);", app, StringComparison.Ordinal);
        foreach (var from in new[] { "shell.Access.JoinRequested += JoinServer;", "shell.Join.JoinRequested += JoinServer;", "shell.Access.SignOutRequested += SignOut;" })
            Assert.Contains(from, text, StringComparison.Ordinal);
    }

    [Fact] public void The_badge_beside_the_own_name_is_the_supporters()
    {
        var text = App("OnlineAccess.cs");
        Assert.Contains("public bool HasPlus => _open && _plus;", text, StringComparison.Ordinal);
        Assert.Contains("_plus = result.Plus;", text, StringComparison.Ordinal);
        Assert.Contains("_plus = false;", Method(text, "void Forget()"), StringComparison.Ordinal);
        Assert.Contains("Live.ShowPlus(", App("App.xaml.cs"), StringComparison.Ordinal);
    }
}
