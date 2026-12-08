using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The online gate and what follows it (spec "App behaviour"): the session check at the start and every 5 minutes
/// (with the local player's profile id, release 1.3.0), the Discord sign-in, the community codes sync (with their
/// metadata, the contributors and the owner), the update notice, contributions, votes and sign-out. It drives the window
/// once <see cref="Attach"/> hands it over; in overlay mode it only keeps <see cref="IsOpen"/>. Everything runs on the
/// UI thread with await (ServiceClient resumes there), and no exception leaves it for the dispatcher. The network is
/// reached only through <see cref="ServiceClient"/>, the browser only through <see cref="LinkOpener"/>.
/// </summary>
internal sealed class OnlineAccess : IDisposable
{
    readonly ServiceClient? _client;
    readonly DispatcherTimer _recheck = new() { Interval = OnlineFlow.CheckInterval };
    SessionData? _session;
    bool _open;
    // What the access view shows while the gate is closed.
    AccessState _shown = AccessState.Login;
    ShellView? _shell;
    AnswerStore? _store;
    // The version of the community codes in the store; null when there are none.
    string? _codesVersion;
    // The running sign-in; null when none runs.
    CancellationTokenSource? _login;
    // _again: a check was asked for while one ran (a sign-in that ended meanwhile, Tekrar dene); it runs right after.
    // _startDue: Start asked for the first check; the first log tick runs it (NoteProfile), so it carries the profile id
    // the log names and a start makes one check, not two (review N2). Any check that begins first takes its place.
    bool _started, _checking, _again, _downloading, _disposed, _startDue;
    // The self-update (release 1.2.0); only with a window attached, and only in a build that updates itself.
    AutoUpdater? _updater;
    // The newer release the last ok session answer named (window and overlay alike): what the exit applies when staged.
    AppVersion? _newer;
    // The local player's game profile id as the log names it now (spec D); null until the App hands a provider over.
    Func<string?>? _profile;
    // The X-Profile value the last session check sent (null: none); a new id in the log asks for a check (NoteProfile).
    string? _sentProfile;
    // The vote requests in flight, one per (trial, seed) (review M2, M3). A sign-out starts a new queue: a vote call still
    // awaiting keeps the old one, so its answer never counts for a press made after a new sign-in.
    VoteQueue _votes = new();
    // Sonra on the consent bar: hidden for the rest of this run (review I1).
    bool _consentLater;

    /// <summary>Reads server.txt through <see cref="ServiceClient.Create"/>; without a valid address the gate stays closed
    /// on the no-server text.</summary>
    public OnlineAccess()
    {
        _recheck.Tick += (_, _) => Check();
        _client = ServiceClient.Create();
        if (_client is null)
        {
            _shown = AccessState.NoServer;
            return;
        }
        _session = DataFolder.LoadSession();
        // No answer yet: within the grace period a signed-in person is not held up by a slow network.
        SetGate(OnlineGate.Decide(_session, null, DateTime.UtcNow));
    }

    /// <summary>True while the app may be used.</summary>
    public bool IsOpen => _open;

    /// <summary>
    /// Hands over the window: the gate shows on it from now on, the cached community codes go into the store (so the
    /// grace period works offline), new own codes are contributed, and the access view, the update bar and Çıkış yap work.
    /// </summary>
    public void Attach(ShellView shell, AnswerStore store)
    {
        _shell = shell;
        _store = store;
        if (_client is not null && DataFolder.LoadCommunity() is { } cached)
        {
            // Null for a format-1 cache (1.2.0's): the first session check fetches the codes and their metadata.
            _codesVersion = cached.Version;
            store.SetCommunity(cached);
        }
        store.Saved += Contribute;
        store.Removed += Withdraw;
        store.Cleared += WithdrawAll;
        shell.Access.LoginRequested += StartLogin;
        shell.Access.OtherAccountRequested += StartLogin;
        shell.Access.CancelRequested += CancelLogin;
        shell.Access.RetryRequested += Retry;
        shell.Update.DownloadRequested += Download;
        shell.Settings.SignOutRequested += SignOut;
        shell.Consent.AcceptRequested += AcceptConsent;
        shell.Consent.LaterRequested += ConsentLater;
        // An unstamped dev build (1.0.0) never updates itself: it keeps the 1.1.0 bar (ShowUpdate).
        if (_client is not null && App.SelfUpdates) _updater ??= new AutoUpdater(_client, shell.Update, App.OwnVersion, () => _open && !_disposed);
        Render();
    }

    /// <summary>The local player's game profile id (spec D) for every session check from now on, read when the check
    /// starts: sent as <c>X-Profile</c> only when it is a valid one and the session consented to it
    /// (<see cref="OnlineFlow.ProfileFor"/>; a 1.2.0 session first accepts the consent bar). Held in memory only.</summary>
    public void UseProfile(Func<string?> profileId) => _profile = profileId;

    /// <summary>
    /// The vote row (spec B): <paramref name="pressed"/> on the code of (trial, seed). Only while the gate is open, for a
    /// real seed and for the community code the store shows (<paramref name="code"/>, any case). The store changes the
    /// row at once (<see cref="AnswerStore.ApplyVote"/>), then the vote goes to the server, one request at a time per
    /// (trial, seed) (<see cref="VoteQueue"/>, review M2): a press while one is in flight only changes the row, and the
    /// latest wanted vote follows when the answer arrives. The answer to the last request puts the server's counts in
    /// (<see cref="AnswerStore.ApplyVoteCounts"/>; refused, because a codes sync replaced the row, it forces a codes sync).
    /// A stale, no-code or failed answer puts the row back as it was before the presses, or as the server last counted it
    /// (<see cref="AnswerStore.RestoreMeta"/>, review M3), and forces a codes sync, started now; a stale answer for an old
    /// code sends the press made on the new code instead. An own contribution (<see cref="CodeMeta.Own"/>) takes no vote. Nothing, a store handler's exception included, leaves it for the dispatcher (review M4).
    /// </summary>
    public async void Vote(string trial, string seed, string code, CodeVote pressed)
    {
        if (!_open || _client is null || _store is not { } store || _session is null || _disposed) return;
        // Set while this call owns the request in flight for the key; a way out that did not end the burst drops it.
        (string Trial, string Seed)? owned = null;
        var votes = _votes;
        try
        {
            // An own contribution takes no vote (the server answers "none"): no optimistic change, no request (final review M1).
            if (!OnlineFlow.MayVote(seed) || store.Community.Find(trial, seed) is not { } shown
                || !string.Equals(shown.Code, code, StringComparison.OrdinalIgnoreCase) || store.MetaFor(trial, seed) is not { Own: false } before) return;
            if (store.ApplyVote(trial, seed, pressed) is not { } wanted) return;
            // One in flight already: its answer sends the latest wanted vote.
            if (!votes.Press(shown.Trial, shown.Seed, shown.Code, before, wanted)) return;
            owned = (shown.Trial, shown.Seed);
            var (sendCode, vote) = (shown.Code, wanted);
            while (true)
            {
                VoteResult result;
                try
                {
                    // The server compares the code exactly: the community code as it sent it.
                    result = _session is { } session
                        ? await _client.VoteAsync(session, shown.Trial, shown.Seed, sendCode, vote)
                        : VoteResult.Failed;
                }
                catch (Exception)
                {
                    result = VoteResult.Failed;
                }
                // Closing, or signed out meanwhile (a new queue): the answer is for a session that is gone.
                if (_disposed || !ReferenceEquals(votes, _votes)) return;
                var step = votes.Answer(shown.Trial, shown.Seed, result);
                if (step.Kind == VoteStepKind.Send)
                {
                    // The next press waits only while the gate is open and the store still shows that code.
                    if (_open && _session is not null && store.Community.Find(shown.Trial, shown.Seed) is { } still
                        && string.Equals(still.Code, step.Code, StringComparison.OrdinalIgnoreCase))
                    {
                        (sendCode, vote) = (step.Code, step.Vote);
                        continue;
                    }
                    owned = null;
                    if (votes.Drop(shown.Trial, shown.Seed) is { } baseline) store.RestoreMeta(shown.Trial, shown.Seed, step.Code, baseline);
                    return;
                }
                owned = null;
                if (step.Kind == VoteStepKind.Apply)
                {
                    // Refused: a codes sync replaced the row between the press and the answer; a fresh sync brings the
                    // counted vote within seconds instead of at the next 5-minute check (final review M2).
                    if (!store.ApplyVoteCounts(shown.Trial, shown.Seed, step.Code, step.Vote, step.Up, step.Down))
                    {
                        _codesVersion = null;
                        Check();
                    }
                }
                else if (step.Kind == VoteStepKind.Restore)
                {
                    if (step.Meta is { } meta) store.RestoreMeta(shown.Trial, shown.Seed, step.Code, meta);
                    _codesVersion = null;
                    Check();
                }
                return;
            }
        }
        catch (Exception)
        {
            // A store handler threw: nothing reaches the dispatcher.
        }
        finally
        {
            // Never leave a key blocked: a burst this call still owns ends here.
            if (owned is { } key) votes.Drop(key.Trial, key.Seed);
        }
    }

    /// <summary>
    /// Called on every log tick (window and overlay), after the log was read (or failed to be): the first tick after
    /// <see cref="Start"/> runs the start's session check, with the profile id the log names; after it, when the log names
    /// a local profile id the running or last session check did not send (another player's, or the first one in a long
    /// log), one session check runs now (spec D), so <c>X-Profile</c> reaches the server without waiting for the 5-minute
    /// check. A check already running asks for one more after it. Only the id the session may send counts
    /// (<see cref="OnlineFlow.ProfileFor"/>; <see cref="OnlineFlow.ChecksOnTick"/>).
    /// </summary>
    public void NoteProfile()
    {
        if (!_started || _disposed || _client is null) return;
        var due = _startDue;
        _startDue = false;
        // Signed out or signing in: a sign-in ends with a check of its own.
        if (_session is not { } session || _login is not null) return;
        // A session without the new consent never sends the id, so it never asks for a profile check either (review I1).
        if (OnlineFlow.ChecksOnTick(due, _sentProfile, OnlineFlow.ProfileFor(session, _profile?.Invoke()))) Check();
    }

    /// <summary>The newer release this run's session answers named, when it is staged for this folder (its exe not yet
    /// applied): what the app puts in place when it closes. Null otherwise, and always in a build that does not update
    /// itself.</summary>
    public AppVersion? StagedUpdate =>
        App.SelfUpdates && _newer is { } version && version > App.OwnVersion && DataFolder.IsStaged(version) ? version : null;

    /// <summary>Şimdi yeniden başlat: true when the ready release's exe is now in place (the app restarts); false leaves
    /// the İndir bar.</summary>
    public bool ApplyForRestart() => _updater?.ApplyForRestart() ?? false;

    /// <summary>Starts the session checks: one on the first log tick (<see cref="NoteProfile"/>, when signed in), then one
    /// every 5 minutes. Only the first call counts.</summary>
    public void Start()
    {
        if (_client is null || _started || _disposed) return;
        _started = true;
        _recheck.Start();
        _startDue = true;
    }

    /// <summary>Stops the checks and any sign-in poll (the window is closing); answers still on the way are dropped.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _recheck.Stop();
        _login?.Cancel();
        _login = null;
        _updater?.Dispose();
        _client?.Dispose();
    }

    // The session check. The gate follows the server's answer; an ok answer also renews the session and refreshes the
    // update bar and the community codes. Skipped while a sign-in runs (it ends with a check of its own).
    async void Check()
    {
        if (_client is null || _session is not { } session || _login is not null || _disposed) return;
        if (_checking)
        {
            _again = true;
            return;
        }
        _checking = true;
        _startDue = false;
        try
        {
            // Only a session that accepted the new consent text sends the id (review I1).
            var profile = OnlineFlow.ProfileFor(session, _profile?.Invoke());
            _sentProfile = OnlineJson.ProfileHeader(profile);
            var result = await _client.SessionAsync(session, profile);
            // Signed out, signed in again or closing meanwhile: the answer is for a session that is gone.
            if (_disposed || _login is not null || !ReferenceEquals(session, _session)) return;
            var now = DateTime.UtcNow;
            var gate = OnlineGate.Decide(session, result, now);
            if (result.Status == SessionStatus.Ok)
            {
                _session = OnlineFlow.AfterOk(session, result, now);
                DataFolder.SaveSession(_session);
            }
            else if (result.Status == SessionStatus.SignedOut)
            {
                Forget();
            }
            else if (result.Status == SessionStatus.NoRole)
            {
                // A definite "no role" ends the offline grace: only a new ok answer opens the app again.
                _session = OnlineFlow.AfterNoRole(session);
                DataFolder.SaveSession(_session);
            }
            SetGate(gate);
            if (gate == GateState.Open && result.Status == SessionStatus.Ok)
            {
                ShowUpdate(result.Latest);
                await SyncCodes(result.CodesVersion);
            }
        }
        catch (Exception)
        {
            // Nothing reaches the dispatcher; the next check tries again.
        }
        finally
        {
            _checking = false;
            if (_again)
            {
                _again = false;
                Check();
            }
        }
    }

    // Fetches the community codes when the server has a version the store does not, then saves and shows them.
    async Task SyncCodes(string? serverVersion)
    {
        if (_client is null || _store is null || _session is not { } session || !OnlineFlow.NeedsCodes(_codesVersion, serverVersion)) return;
        var codes = await _client.CodesAsync(session);
        if (codes is null || _disposed || !_open || !ReferenceEquals(session, _session)) return;
        _codesVersion = codes.Version;
        // A failed save only means the next start fetches them again.
        DataFolder.SaveCommunity(codes);
        // The metadata, the contributors and the owner come along (an optimistic vote is replaced).
        _store.SetCommunity(codes);
    }

    // The update bar and the self-update (AutoUpdater) after an ok answer with the gate open: the one place they start.
    // Without the self-update (a dev build) the bar is the 1.1.0 one: İndir opens the download in the browser.
    void ShowUpdate(LatestRelease? latest)
    {
        _newer = OnlineFlow.Update(latest, App.OwnVersion);
        if (_updater is not null)
        {
            if (_session is { } session) _updater.Offer(_newer, session);
            return;
        }
        if (_shell is null) return;
        if (_newer is { } version) _shell.Update.Show(version.ToString());
        else _shell.Update.HideBar();
    }

    // Kabul ediyorum on the consent bar (review I1): the session takes the new consent, is saved (a failed save keeps it
    // for this run only: the next run asks again), the bar goes and a session check runs now, so the profile id goes at
    // once when the log names one.
    void AcceptConsent()
    {
        if (_session is not { } session || _disposed) return;
        _session = session.WithConsent(SessionData.ProfileConsent);
        try { DataFolder.SaveSession(_session); } catch (Exception) { }
        Render();
        Check();
    }

    // Sonra (the close glyph) on the consent bar: hidden for the rest of this run; the profile id stays unsent.
    void ConsentLater()
    {
        _consentLater = true;
        Render();
    }

    // Tekrar dene on the offline view: the session check again (no session: the login view).
    void Retry()
    {
        if (_client is null) return;
        if (_session is null) Close(AccessState.Login);
        else Check();
    }

    // Discord ile giriş (the view enforces the consent) and Başka hesapla giriş: the stable device id, the server's Discord page
    // in the browser, then a poll every 1 s for at most 10 minutes. Cancelled by Vazgeç, Escape or the window closing.
    async void StartLogin()
    {
        if (_client is null || _login is not null || _disposed) return;
        var login = new CancellationTokenSource();
        _login = login;
        Close(AccessState.Waiting);
        try
        {
            var stored = DataFolder.LoadDeviceId();
            var device = OnlineFlow.DeviceFor(stored, _session);
            if (stored is null) DataFolder.SaveDeviceId(device); // a failed save is ignored: the id still serves this login
            var start = await _client.StartLoginAsync(device);
            if (login.IsCancellationRequested) return;
            // No answer, or an address the browser may not open (not the server's host): the server cannot be used.
            if (start is null || !LinkOpener.Open(start.Url))
            {
                EndLogin(login, AccessState.Offline);
                return;
            }
            var began = Environment.TickCount64;
            while (true)
            {
                await Task.Delay(OnlineFlow.PollInterval, login.Token);
                var poll = await _client.PollLoginAsync(start.Id);
                if (login.IsCancellationRequested) return;
                var step = OnlineFlow.Step(poll, TimeSpan.FromMilliseconds(Environment.TickCount64 - began));
                if (step == LoginStep.Pending) continue;
                if (step == LoginStep.SignedIn && poll is { Token: { } token, User: { } user })
                    SignIn(login, new SessionData(token, device, user, DateTime.UtcNow));
                else
                    EndLogin(login, step switch
                    {
                        LoginStep.NoRole => AccessState.NoRole,
                        LoginStep.Cancelled => AccessState.Login,
                        LoginStep.Expired => AccessState.Expired,
                        _ => AccessState.Offline,
                    });
                return;
            }
        }
        catch (OperationCanceledException)
        {
            // Cancelled while waiting: whoever cancelled has already shown what comes next.
        }
        catch (Exception)
        {
            EndLogin(login, AccessState.Offline);
        }
    }

    void SignIn(CancellationTokenSource login, SessionData session)
    {
        if (!ReferenceEquals(_login, login)) return;
        _login = null;
        _session = session;
        DataFolder.SaveSession(session);
        SetGate(GateState.Open);
        // The sync: the update bar and the community codes.
        Check();
    }

    void EndLogin(CancellationTokenSource login, AccessState state)
    {
        if (!ReferenceEquals(_login, login)) return;
        _login = null;
        Close(state);
    }

    // Vazgeç (or Escape) while waiting: the poll stops and the login view comes back.
    void CancelLogin()
    {
        if (_login is not { } login) return;
        _login = null;
        login.Cancel();
        Close(AccessState.Login);
    }

    // A new own code with a real seed goes to the server in the background (consent comes from the login checkbox); the
    // answer is ignored and nothing is queued offline.
    async void Contribute(AnswerEntry entry)
    {
        if (!_open || _client is null || _session is not { } session || !OnlineFlow.Contributes(entry)) return;
        try
        {
            await _client.ContributeAsync(session, entry);
        }
        catch (Exception)
        {
            // Ignored on purpose: a contribution never shows anything and never blocks a save.
        }
    }

    // A deleted own entry with a real seed is withdrawn from the community in the background (same rules as a
    // contribution: gate open, a session, nothing queued offline); a removed code makes the next check refetch the codes.
    void Withdraw(string trial, string seed)
    {
        if (!OnlineFlow.MayVote(seed)) return;
        WithdrawCore((client, session) => client.WithdrawAsync(session, trial, seed));
    }

    void WithdrawAll() => WithdrawCore((client, session) => client.WithdrawAllAsync(session));

    async void WithdrawCore(Func<ServiceClient, SessionData, Task<WithdrawResult>> send)
    {
        if (!_open || _client is null || _session is not { } session || _disposed) return;
        try
        {
            var result = await send(_client, session);
            if (result.Removed > 0 && !_disposed && _open && ReferenceEquals(session, _session))
            {
                _codesVersion = null;
                Check();
            }
        }
        catch (Exception)
        {
            // Ignored on purpose: a withdrawal never shows anything and never blocks a delete.
        }
    }

    // İndir on the update bar: a one-time download address from the server, opened in the browser.
    async void Download()
    {
        if (!_open || _client is null || _session is not { } session || _downloading || _disposed) return;
        _downloading = true;
        try
        {
            if (await _client.DownloadAsync(session) is { } url && !_disposed) LinkOpener.Open(url);
        }
        catch (Exception)
        {
            // Nothing to show: the bar stays and can be pressed again.
        }
        finally
        {
            _downloading = false;
        }
    }

    // Çıkış yap: the session and the community codes leave the disk and the store, and the window locks on the login view.
    void SignOut()
    {
        Forget();
        Close(AccessState.Login);
    }

    // Forgets the session (session.bin emptied) and the community codes with their metadata, contributors and owner
    // (the store and community.bin).
    void Forget()
    {
        _session = null;
        _votes = new VoteQueue();
        // A failed save of the empty session must not keep the gate open: the caller still closes it.
        try { DataFolder.SaveSession(null); } catch (Exception) { }
        _codesVersion = null;
        _store?.SetCommunity(CommunityCodes.Empty);
        // An empty version reads back as no cache (CommunityFile), so community.bin keeps no codes.
        DataFolder.SaveCommunity(CommunityCodes.Empty);
    }

    void SetGate(GateState gate)
    {
        if (gate != GateState.Open)
        {
            Close(gate switch
            {
                GateState.NoRole => AccessState.NoRole,
                GateState.Offline => AccessState.Offline,
                _ => AccessState.Login,
            });
            return;
        }
        _open = true;
        Render();
    }

    void Close(AccessState state)
    {
        _open = false;
        _shown = state;
        Render();
    }

    // The gate on the window: open with the account row (and the consent bar for a 1.2.0 session until it accepts or
    // Sonra), or locked behind the access view with no account row, no update bar and no consent bar.
    void Render()
    {
        if (_shell is null) return;
        if (_open)
        {
            _shell.Unlock();
            _shell.Settings.SetAccount(_session?.User.Name);
            if (OnlineFlow.AsksConsent(_session, _open) && !_consentLater) _shell.Consent.ShowBar();
            else _shell.Consent.HideBar();
            return;
        }
        _shell.Lock(_shown);
        _shell.Settings.SetAccount(null);
        _shell.Update.HideBar();
        _shell.Consent.HideBar();
    }
}
