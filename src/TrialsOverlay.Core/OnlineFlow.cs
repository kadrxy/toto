namespace TrialsOverlay.Core;

/// <summary>Where a Discord sign-in stands after one poll.</summary>
public enum LoginStep { Pending, SignedIn, Cancelled, Offline, Expired }

/// <summary>Why a self-update download stopped: the network (no info, a missing chunk), a failed check (the digest,
/// the signature, the staging) or an unexpected exception.</summary>
public enum UpdateFailure { Network, Check, Unexpected }

/// <summary>
/// The online decisions around the gate (spec "App behaviour"): the sign-in poll, the session kept after an ok answer,
/// the codes sync, the update notice and which saved codes are contributed. <see cref="OnlineGate"/> decides the gate.
/// </summary>
public static class OnlineFlow
{
    /// <summary>How often a sign-in is polled.</summary>
    public static TimeSpan PollInterval { get; } = TimeSpan.FromSeconds(1);

    /// <summary>How long a sign-in is polled at most (the server's login also expires after 10 minutes).</summary>
    public static TimeSpan LoginLimit { get; } = TimeSpan.FromMinutes(10);

    /// <summary>How often the session is checked again while the app runs.</summary>
    public static TimeSpan CheckInterval { get; } = TimeSpan.FromMinutes(5);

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
    /// (a nickname may have changed); the token and the device stay.</summary>
    public static SessionData AfterOk(SessionData session, SessionResult result, DateTime nowUtc) =>
        session.WithLastOk(nowUtc) with { User = result.User ?? session.User };

    /// <summary>True when the community codes must be fetched: nothing is cached, the server named no version, or the
    /// two versions differ.</summary>
    public static bool NeedsCodes(string? cachedVersion, string? serverVersion) =>
        cachedVersion is null || serverVersion is null || !string.Equals(cachedVersion, serverVersion, StringComparison.Ordinal);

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

    /// <summary>Whether a newly saved code goes to the server: one with a real log seed (n x 1001, the server's rule,
    /// 1 to 999; never seed 0), or a seedless one that is a complete code of its trial's format and whose trial has piece
    /// candidates (<see cref="CodeCandidates.Supports"/>: a seedless code feeds nothing elsewhere, final review M4). A
    /// seedless entry is saved locally either way.</summary>
    public static bool Contributes(AnswerEntry entry) =>
        MayVote(entry.Seed) || (entry.IsSeedless && CodeCandidates.Supports(entry.Trial) && PuzzleCatalog.Parses(entry.Trial, entry.Code));

    /// <summary>Whether deleting an own entry asks the server to withdraw it: a seedless one of a trial that can be shared
    /// (never sent otherwise, so nothing to withdraw), or one with a real seed.</summary>
    public static bool Withdraws(AnswerEntry entry) => (entry.IsSeedless && CodeCandidates.Supports(entry.Trial)) || MayVote(entry.Seed);

    /// <summary>Whether a vote on the code of a run with <paramref name="seed"/> may go to the server: only a real log
    /// seed (a seedless code gets no votes).</summary>
    public static bool MayVote(string seed) => SeedNumber.Short(seed) is > 0;

    /// <summary>
    /// Whether a contribution or a withdrawal goes to the server: <paramref name="contributor"/> is the flag of the
    /// session's last ok answer, null before the first one (the server decides then). Only a known non-contributor keeps
    /// its codes local.
    /// </summary>
    public static bool Writes(bool? contributor) => contributor != false;

    /// <summary>Whether the vote row shows: the gate is open and the session is known to be a contributor (a vote is a
    /// write, and a person who cannot write sees no row).</summary>
    public static bool ShowsVotes(bool open, bool? contributor) => open && contributor == true;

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
