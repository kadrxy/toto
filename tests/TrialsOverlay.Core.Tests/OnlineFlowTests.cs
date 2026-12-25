using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class OnlineFlowTests
{
    const string Token = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ";
    static readonly OnlineUser User = new("1234", "Kadrxy");
    static readonly TimeSpan Early = TimeSpan.FromSeconds(4);

    static LoginPoll Denied(LoginDenial reason) => new(PollStatus.Denied, Denial: reason);

    [Fact] public void Step_OkWithTokenAndUser_SignsIn() =>
        Assert.Equal(LoginStep.SignedIn, OnlineFlow.Step(new LoginPoll(PollStatus.Ok, Token, User), Early));

    [Fact] public void Step_OkAfterTheLimit_StillSignsIn() =>
        Assert.Equal(LoginStep.SignedIn, OnlineFlow.Step(new LoginPoll(PollStatus.Ok, Token, User), TimeSpan.FromMinutes(11)));

    [Fact] public void Step_OkWithoutTokenOrUser_KeepsPolling()
    {
        Assert.Equal(LoginStep.Pending, OnlineFlow.Step(new LoginPoll(PollStatus.Ok, null, User), Early));
        Assert.Equal(LoginStep.Pending, OnlineFlow.Step(new LoginPoll(PollStatus.Ok, Token, null), Early));
    }

    [Theory]
    [InlineData(LoginDenial.Cancelled, LoginStep.Cancelled)]
    [InlineData(LoginDenial.Error, LoginStep.Offline)]
    public void Step_Denied_GivesItsReason(LoginDenial reason, LoginStep expected) =>
        Assert.Equal(expected, OnlineFlow.Step(Denied(reason), Early));

    [Fact] public void Step_DeniedWithoutReason_IsOffline() =>
        Assert.Equal(LoginStep.Offline, OnlineFlow.Step(new LoginPoll(PollStatus.Denied), Early));

    [Fact] public void Step_ServerExpired_Expired() =>
        Assert.Equal(LoginStep.Expired, OnlineFlow.Step(new LoginPoll(PollStatus.Expired), Early));

    [Fact] public void Step_PendingOrNoAnswer_KeepsPollingWithinTheLimit()
    {
        Assert.Equal(LoginStep.Pending, OnlineFlow.Step(new LoginPoll(PollStatus.Pending), Early));
        Assert.Equal(LoginStep.Pending, OnlineFlow.Step(null, Early));
        Assert.Equal(LoginStep.Pending, OnlineFlow.Step(null, TimeSpan.FromMinutes(10) - TimeSpan.FromMilliseconds(1)));
    }

    [Fact] public void Step_PendingOrNoAnswer_ExpiresAtTenMinutes()
    {
        Assert.Equal(LoginStep.Expired, OnlineFlow.Step(new LoginPoll(PollStatus.Pending), TimeSpan.FromMinutes(10)));
        Assert.Equal(LoginStep.Expired, OnlineFlow.Step(null, TimeSpan.FromMinutes(12)));
    }

    [Fact] public void DeviceFor_PrefersStored_ThenSession_ThenNew()
    {
        var stored = SessionData.NewDeviceId();
        var session = new SessionData(Token, SessionData.NewDeviceId(), User, DateTime.UtcNow);
        Assert.Equal(stored, OnlineFlow.DeviceFor(stored, session));
        Assert.Equal(stored, OnlineFlow.DeviceFor(stored, null));
        Assert.Equal(session.DeviceId, OnlineFlow.DeviceFor(null, session));
        var fresh = OnlineFlow.DeviceFor(null, null);
        Assert.NotNull(DeviceFile.Parse(fresh));
    }

    [Fact] public void Timings_MatchTheSpec()
    {
        Assert.Equal(TimeSpan.FromSeconds(1), OnlineFlow.PollInterval);
        Assert.Equal(TimeSpan.FromMinutes(10), OnlineFlow.LoginLimit);
        Assert.Equal(TimeSpan.FromMinutes(5), OnlineFlow.CheckInterval);
    }

    [Fact] public void AfterOk_KeepsTokenAndDevice_TakesTimeAndServerName()
    {
        var old = new SessionData(Token, "0f8fad5b-d9cb", User, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        var now = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
        var renamed = new OnlineUser("1234", "Kadir");
        var next = OnlineFlow.AfterOk(old, new SessionResult(SessionStatus.Ok, renamed, null, "abc123def456"), now);
        Assert.Equal(new SessionData(Token, "0f8fad5b-d9cb", renamed, now), next);
    }

    [Fact] public void AfterOk_WithoutUser_KeepsTheSavedOne()
    {
        var old = new SessionData(Token, "0f8fad5b-d9cb", User, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        var now = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(User, OnlineFlow.AfterOk(old, new SessionResult(SessionStatus.Ok, null, null, null), now).User);
    }

    [Theory]
    [InlineData(null, "abc123def456", true)]
    [InlineData(null, null, true)]
    [InlineData("abc123def456", null, true)]
    [InlineData("abc123def456", "fff123def456", true)]
    [InlineData("abc123def456", "ABC123DEF456", true)]
    [InlineData("abc123def456", "abc123def456", false)]
    public void NeedsCodes_UnlessTheSameVersionIsCached(string? cached, string? server, bool expected) =>
        Assert.Equal(expected, OnlineFlow.NeedsCodes(cached, server));

    [Theory]
    [InlineData("1.2.0", "1.1.0", "1.2.0")]
    [InlineData("2.0.0", "1.9.9", "2.0.0")]
    [InlineData("1.0.2", "1.0.1", "1.0.2")]
    [InlineData("1.4.0", "1.4.0", null)]
    [InlineData("1.3.0", "1.4.0", null)]
    public void Update_OnlyANewerRelease(string latest, string own, string? expected)
    {
        Assert.True(AppVersion.TryParse(latest, out var l));
        Assert.True(AppVersion.TryParse(own, out var o));
        Assert.Equal(expected, OnlineFlow.Update(new LatestRelease(l, ""), o)?.ToString());
    }

    [Fact] public void Update_NoRelease_Nothing() => Assert.Null(OnlineFlow.Update(null, new AppVersion(1, 4, 0)));

    // The owner (2026-12-19): an unstamped dev build (the SDK default 1.0.0, no self-update) shows no update bar at all,
    // neither İndir nor the ready bar: it is offered nothing.
    [Theory]
    [InlineData("1.4.0")]
    [InlineData("2.0.0")]
    public void Update_DevBuild_OfferedNothing(string latest)
    {
        Assert.True(AppVersion.TryParse(latest, out var l));
        Assert.Null(OnlineFlow.Update(new LatestRelease(l, ""), new AppVersion(1, 0, 0)));
    }

    // I1 (fix round 1.2.0): an unstamped dev build reports the SDK default 1.0.0 and must never replace itself with the
    // release; every release is stamped (package.ps1) and 1.0.0 never had the self-update.
    [Theory]
    [InlineData(1, 0, 0, false)]
    [InlineData(0, 0, 0, false)]
    [InlineData(0, 9, 9, false)]
    [InlineData(1, 0, 1, true)]
    [InlineData(1, 1, 99, true)]
    [InlineData(1, 2, 0, true)]
    [InlineData(2, 0, 0, true)]
    public void SelfUpdates_NotForTheUnstampedDefault(int major, int minor, int patch, bool expected) =>
        Assert.Equal(expected, OnlineFlow.SelfUpdates(new AppVersion(major, minor, patch)));

    // The owner (2026-12-19): no download prompt. A network failure (no info, a missing chunk) never gives a version up;
    // the next session check tries again. Only a failed digest, signature or staging check and an unexpected exception
    // (the same bytes fail the same way again) give it up for the run, so İndir shows.
    [Theory]
    [InlineData(UpdateFailure.Network, false)]
    [InlineData(UpdateFailure.Check, true)]
    [InlineData(UpdateFailure.Unexpected, true)]
    public void GivesUp_NeverForANetworkFailure(UpdateFailure failure, bool expected) =>
        Assert.Equal(expected, OnlineFlow.GivesUp(failure));

    [Theory]
    [InlineData("296296", true)]
    [InlineData("8008", true)]
    [InlineData("999999", true)]
    [InlineData("1000999", false)]
    [InlineData("296297", false)]
    [InlineData("run:2026-12-07T10:00:00", false)]
    [InlineData("", true)]
    [InlineData("-1001", false)]
    public void Contributes_OnlyARealSeed(string seed, bool expected) =>
        Assert.Equal(expected, OnlineFlow.Contributes(new AnswerEntry("RES_MT01", seed, "714", null, DateTimeOffset.UnixEpoch)));

    [Theory]
    [InlineData("0", false)]
    [InlineData("1001", true)]
    public void Contributes_SeedZeroIsRefused(string seed, bool expected) =>
        Assert.Equal(expected, OnlineFlow.Contributes(new AnswerEntry("RES_MT01", seed, "714", null, DateTimeOffset.UnixEpoch)));

    [Fact] public void SessionData_ToString_HidesTheToken()
    {
        var text = new SessionData(Token, "device-0001", User, DateTime.UtcNow).ToString();
        Assert.DoesNotContain(Token, text);
        Assert.Contains("***", text);
    }

    [Fact] public void LoginPoll_ToString_HidesTheToken()
    {
        var text = new LoginPoll(PollStatus.Ok, Token, User).ToString();
        Assert.DoesNotContain(Token, text);
        Assert.Contains("***", text);
    }

    [Theory]
    [InlineData("https://other.example/api/session")]
    [InlineData("http://trials.example/api/session")]
    [InlineData("https://trials.example:8443/api/session")]
    public void RedirectedAway_IsNotTheServer(string url) =>
        Assert.False(ServerConfig.MayOpen(new Uri(url), new Uri("https://trials.example/")));

    // The Veriler page's contact button opens the server's /contact (a redirect to Kadrxy's Discord profile), which the
    // browser check allows because it is on the server's host.
    [Fact] public void Contact_IsTheServersContactPath()
    {
        var server = ServerConfig.Parse("https://trials.example");
        var contact = ServerConfig.Contact(server);
        Assert.Equal("https://trials.example/contact", contact?.AbsoluteUri);
        Assert.True(ServerConfig.MayOpen(contact, server));
        Assert.Null(ServerConfig.Contact(null));
    }

    // Contributor gating (spec goal 5): only a known non-contributor keeps a write local; until the first ok answer
    // (null) a write is tried, the server decides.
    [Theory, InlineData(null, true), InlineData(true, true), InlineData(false, false)]
    public void Writes_OnlyAKnownNonContributorKeepsItLocal(bool? contributor, bool writes) =>
        Assert.Equal(writes, OnlineFlow.Writes(contributor));

    [Theory, InlineData(true, true, true), InlineData(true, null, false), InlineData(true, false, false), InlineData(false, true, false)]
    public void ShowsVotes_NeedsTheOpenGateAndAKnownContributor(bool open, bool? contributor, bool shows) =>
        Assert.Equal(shows, OnlineFlow.ShowsVotes(open, contributor));

    [Fact] public void ReadProfileInput_EmptyClears_InvalidRefuses_ValidSendsNormalised()
    {
        const string Site = "https://outlasttrialsstats.com/";
        foreach (var empty in new[] { null, "", "  ", "\t\n", ((char)0xFEFF).ToString() })
            Assert.Equal(new ProfileInput(ProfileInputKind.Clear, ""), OnlineFlow.ReadProfileInput(empty));
        Assert.Equal(ProfileInputKind.Invalid, OnlineFlow.ReadProfileInput("x").Kind);
        Assert.Equal(ProfileInputKind.Invalid, OnlineFlow.ReadProfileInput(Site + "@a?x=1").Kind);
        Assert.Equal(new ProfileInput(ProfileInputKind.Send, Site + "@Kadrxy"), OnlineFlow.ReadProfileInput(Site + "@Kadrxy"));
        Assert.Equal(new ProfileInput(ProfileInputKind.Send, Site + "@a.b_c-d"), OnlineFlow.ReadProfileInput("  " + Site + "@a.b_c-d/  "));
        Assert.Equal(new ProfileInput(ProfileInputKind.Send, Site + "profile/0f8fad5b-d9cb-469f-a165-70867728950e"),
            OnlineFlow.ReadProfileInput(Site + "profile/0F8FAD5B-D9CB-469F-A165-70867728950E"));
        Assert.Equal(new ProfileInput(ProfileInputKind.Send, Site + "@" + new string('a', 64)),
            OnlineFlow.ReadProfileInput(Site + "@" + new string('a', 64)));
    }
}
