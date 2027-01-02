namespace TrialsOverlay.Core;

/// <summary>Where a Discord sign-in stands after one poll.</summary>
public enum LoginStep { Pending, SignedIn, Cancelled, Offline, Expired }

/// <summary>Why a self-update download stopped: the network (no info, a missing chunk), a failed check (the digest,
/// the signature, the staging) or an unexpected exception.</summary>
public enum UpdateFailure { Network, Check, Unexpected }

/// <summary>
/// The online decisions around the gate (spec "App behaviour"): the sign-in poll, the session kept after an ok answer,
/// the update notice and what may be sent. <see cref="OnlineGate"/> decides the gate.
/// </summary>
public static class OnlineFlow
{
    /// <summary>How often a sign-in is polled.</summary>
    public static TimeSpan PollInterval { get; } = TimeSpan.FromSeconds(1);

    /// <summary>How long a sign-in is polled at most (the server's login also expires after 10 minutes).</summary>
    public static TimeSpan LoginLimit { get; } = TimeSpan.FromMinutes(10);

    /// <summary>How often the session is checked again while the app runs.</summary>
    public static TimeSpan CheckInterval { get; } = TimeSpan.FromMinutes(5);

    /// <summary>How often the session is asked while somebody joins the Discord server, and how long after the button was pressed.</summary>
    public static TimeSpan JoinInterval { get; } = TimeSpan.FromSeconds(5);

    public static TimeSpan JoinLimit { get; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// The device id for a sign-in: the one stored in device.txt, else the one of the session on the disk (a 1.1.0 install
    /// already has one), else a new one.
    /// </summary>
    public static string DeviceFor(string? stored, SessionData? session) =>
        stored ?? session?.DeviceId ?? SessionData.NewDeviceId();

    /// <summary>The game profile id to send with the session request: only when the session consented to it.</summary>
    public static string? ProfileFor(SessionData session, string? profileId) => session.SharesProfile ? profileId : null;

    /// <summary>
    /// The sign-in after one poll answer, <paramref name="elapsed"/> after polling began. Ok with a token and a user signs
    /// in; a denial gives its reason (a server error counts as offline); the server's expiry, or no decision within
    /// <see cref="LoginLimit"/> (no answer and pending alike), is <see cref="LoginStep.Expired"/>; anything else keeps polling.
    /// </summary>
    public static LoginStep Step(LoginPoll? poll, TimeSpan elapsed)
    {
        switch (poll?.Status)
        {
            case PollStatus.Ok when poll.Token is not null && poll.User is not null:
                return LoginStep.SignedIn;
            case PollStatus.Denied:
                return poll.Denial == LoginDenial.Cancelled ? LoginStep.Cancelled : LoginStep.Offline;
            case PollStatus.Expired:
                return LoginStep.Expired;
            default:
                return elapsed >= LoginLimit ? LoginStep.Expired : LoginStep.Pending;
        }
    }

    /// <summary>The session to keep after an ok session answer: the time of the answer and the name the server gives now
    /// (a nickname may have changed), and until when the account may join the Discord server (an answer that does not know keeps what was known);
    /// the token and the device stay.</summary>
    public static SessionData AfterOk(SessionData session, SessionResult result, DateTime nowUtc) =>
       session.WithLastOk(nowUtc) with { User = result.User ?? session.User, JoinBy = JoinBy(session, result, nowUtc) };

    /// <summary>When the window locks for an account out of the Discord server, null while it is in it: the end of the day its time ends on, as
    /// the bar names a day. What was named once is kept (the server's own time ends within that day), and an answer that does not know
    /// changes nothing.</summary>
    internal static DateTime? JoinBy(SessionData session, SessionResult result, DateTime nowUtc)
    {
        if (result.Server is not { } place) return session.JoinBy;
        if (place.Joined) return null;
        var ends = nowUtc.AddSeconds(place.LeftSeconds);
        // Only a day that was named, not the moment of a lock: a clock set back would open the window again. 25 hours: the longest day of a
        // year; anything later was named by a wrong clock.
        if (session.JoinBy is { } by && by > nowUtc && by == EndOfDay(by) && by >= ends.AddMinutes(-1) && by <= ends.AddHours(25)) return by;
        return place.LeftSeconds > 0 ? EndOfDay(ends) : nowUtc;
    }

    /// <summary>The last second of the local day of <paramref name="utc"/>.</summary>
    public static DateTime EndOfDay(DateTime utc) => utc.ToLocalTime().Date.AddDays(1).AddSeconds(-1).ToUniversalTime();

    /// <summary>The version to offer (the self-update, and the update bar that follows it): the latest release when it is
    /// newer than the app's own version and this build updates itself (<see cref="SelfUpdates"/>), else null. A dev build
    /// is offered nothing, so it shows no update bar at all (the owner, 2026-12-19).</summary>
    public static AppVersion? Update(LatestRelease? latest, AppVersion own) =>
        SelfUpdates(own) && latest is { } release && release.Version > own ? release.Version : null;

    /// <summary>
    /// Whether this build updates itself (downloads, stages, applies, finishes): only a stamped release, newer than the
    /// SDK default 1.0.0 an unstamped dev build reports (1.0.0 itself never had the self-update). A dev build shows no
    /// update bar (<see cref="Update"/>) and never touches its folder.
    /// </summary>
    public static bool SelfUpdates(AppVersion own) => own > new AppVersion(1, 0, 0);

    /// <summary>Whether a failed download gives its version up for the run (İndir from then on): a failed check and an
    /// unexpected exception do (the same bytes fail the same way again); a network failure never does, the next session
    /// check (every 5 minutes) tries again (the owner, 2026-12-19: no download prompt).</summary>
    public static bool GivesUp(UpdateFailure failure) => failure != UpdateFailure.Network;

    /// <summary>The profile field's text as the save reads it: empty or white space clears the saved link
    /// (<c>""</c> goes to the server); a link <see cref="ProfileLink.Normalize"/> accepts is sent in its normal form;
    /// anything else is refused.</summary>
    public static ProfileInput ReadProfileInput(string? text)
    {
        if (text is null || JsText.Trim(text).Length == 0) return new ProfileInput(ProfileInputKind.Clear, "");
        return ProfileLink.Normalize(text) is { } link
            ? new ProfileInput(ProfileInputKind.Send, link)
            : new ProfileInput(ProfileInputKind.Invalid, "");
    }

    /// <summary>
    /// The consent bar (review I1): a session signed in under the 1.2.0 text (<see cref="SessionData.SharesProfile"/>
    /// false) is asked once to accept the new one, while the gate is open. Until then its profile id is never sent
    /// (<see cref="ProfileFor"/>).
    /// </summary>
    public static bool AsksConsent(SessionData? session, bool open) => open && session is { SharesProfile: false };

    /// <summary>Whether the local player's profile id <paramref name="now"/> calls for a session check right away: it is a
    /// valid id (<see cref="OnlineJson.ProfileHeader"/>) that the last check did not send (<paramref name="sent"/>), the
    /// first one the log names in a run or another player's. Losing the id never does.</summary>
    public static bool SendsProfile(string? sent, string? now) =>
        OnlineJson.ProfileHeader(now) is { } id && !string.Equals(id, sent, StringComparison.Ordinal);

    /// <summary>
    /// Whether a log tick runs a session check (review N2): the start's first check (<paramref name="startDue"/>), which
    /// waits for the first tick so it carries the profile id the log names and a start makes one check, not two; after
    /// it, only an id the running or last check did not send (<see cref="SendsProfile"/>). <paramref name="now"/> is the
    /// id the session may send (<see cref="ProfileFor"/>).
    /// </summary>
    public static bool ChecksOnTick(bool startDue, string? sent, string? now) => startDue || SendsProfile(sent, now);
}
