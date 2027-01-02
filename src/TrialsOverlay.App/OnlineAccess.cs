using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The online gate and what follows it (spec "App behaviour"): the session check at the start and every 5 minutes
/// (with the local player's profile id), the Discord sign-in, the server notes, the update notice, the profile link and sign-out.
/// It drives the window
/// once <see cref="Attach"/> hands it over; the island shows only while <see cref="IsOpen"/> says the gate is open. Everything runs on the
/// UI thread with await (ServiceClient resumes there), and no exception leaves it for the dispatcher. The network is
/// reached only through <see cref="ServiceClient"/>, the browser only through <see cref="LinkOpener"/>. Anyone signs in.
/// </summary>
internal sealed partial class OnlineAccess : IDisposable
{
    readonly ServiceClient? _client;
    readonly DispatcherTimer _recheck = new() { Interval = OnlineFlow.CheckInterval };
    // Runs while somebody may be joining the Discord server just now, until _joinEnds (Environment.TickCount64).
    readonly DispatcherTimer _joinCheck = new() { Interval = OnlineFlow.JoinInterval };
    long _joinEnds;
    // The run's one word to a hidden window about the days left (JoinTold).
    bool _joinTold;
    Func<bool>? _inTrial;
    SessionData? _session;
    bool _open;
    // What the access view shows while the gate is closed.
    AccessState _shown = AccessState.Login;
    ShellView? _shell;
    // The running sign-in; null when none runs.
    CancellationTokenSource? _login;
    // _again: a check was asked for while one ran (a sign-in that ended meanwhile, Tekrar dene); it runs right after.
    // _startDue: Start asked for the first check; the first log tick runs it (NoteProfile), so it carries the profile id
    // the log names and a start makes one check, not two (review N2). Any check that begins first takes its place.
    bool _started, _checking, _again, _downloading, _disposed, _startDue;
    // The self-update (release 1.2.0); only with a window attached, and only in a build that updates itself.
    AutoUpdater? _updater;
    // The newer release the last ok session answer named (window and island alike): what the exit applies when staged.
    AppVersion? _newer;
    // The local player's game profile id as the log names it now (spec D); null until the App hands a provider over.
    Func<string?>? _profile;
    // The X-Profile value the last session check sent (null: none); a new id in the log asks for a check (NoteProfile).
    string? _sentProfile;
    // Sonra on the consent bar: hidden for the rest of this run (review I1).
    bool _consentLater;
    // The account supports the app, as of the last ok answer.
    bool _plus;
    // The profile link the field last took from the server (null link or not known yet), so a session check puts it in
    // the field only when it changed and never replaces what the player is typing every 5 minutes.
    bool _profileKnown;
    string? _profileShown;
    // The token of the session whose profile save is in flight (null: none). It belongs to that session: a sign-out
    // clears it, so a quick re-sign-in saves and takes the session's profile at once while the old answer is dropped.
    string? _profileSendingFor;
    // The server notes of Notlar (Yakında, Murkoff notları): when the last fetch for this session succeeded and its notes were
    // shown (Environment.TickCount64; null: none yet) and the session token of the fetch in flight (null: none). Memory only.
    long? _notesAt;
    string? _notesFetching;
    static readonly TimeSpan NotesFresh = TimeSpan.FromSeconds(60);

    /// <summary>Reads server.txt through <see cref="ServiceClient.Create"/>; without a valid address the gate stays closed
    /// on the no-server text.</summary>
    public OnlineAccess()
    {
        _recheck.Tick += (_, _) => Check();
        _joinCheck.Tick += (_, _) => LookForJoin();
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

    /// <summary>The server told the prestige and level it last read from the player's stats page.</summary>
    public event Action<StatsLevel>? LevelKnown;

    // Whether the self-update may show its bar and offer the browser download.
   // A window locked for an account out of the Discord server updates too.
   bool Updates => _open || _shown == AccessState.NotJoined;

    /// <summary>The own name has the TOTO+ badge.</summary>
    public bool HasPlus => _open && _plus;

    /// <summary>Hands over the window: the gate shows on it from now on, and the access view, the update bar and Çıkış yap work.</summary>
    public void Attach(ShellView shell)
    {
        _shell = shell;
        WireShell(shell);
        // An unstamped dev build (1.0.0) never updates itself and shows no update bar (ShowUpdate).
        if (_client is not null && App.SelfUpdates) _updater ??= new AutoUpdater(_client, shell.Update, App.OwnVersion, () => Updates && !_disposed);
        Render();
    }

    /// <summary>
    /// Hands over the shell that replaced the attached one (a theme switch, <see cref="ShellSetup.Rebuild"/>): the gate shows on it, its
    /// access view, update bar, consent bar, Çıkış yap and profile row work, the self-update drives its bar, the profile field shows the
    /// link the old one last took, and Notlar fetches the server notes again when it opens. Before <see cref="Attach"/> nothing happens.
    /// </summary>
    public void UseShell(ShellView shell)
    {
        if (_disposed || _shell is null || ReferenceEquals(_shell, shell)) return;
        _shell = shell;
        WireShell(shell);
        _updater?.UseBar(shell.Update);
        shell.Settings.ShowProfile(_profileShown);
        // A profile save on the way keeps the row off on the new shell too; its answer comes back to the shell shown then.
        if (_profileSendingFor is not null) shell.Settings.SetProfileBusy(true);
        _notesAt = null;
        Render();
    }

    // The shell's own controls that reach the server: the access view, the update bar's İndir, Çıkış yap, the profile row, the consent
    // bar and Notlar.
    void WireShell(ShellView shell)
    {
        shell.Access.LoginRequested += StartLogin;
        shell.Access.CancelRequested += CancelLogin;
        shell.Access.RetryRequested += Retry;
        shell.Access.JoinRequested += JoinServer;
        shell.Access.SignOutRequested += SignOut;
        shell.Join.JoinRequested += JoinServer;
        shell.Update.DownloadRequested += Download;
        shell.Settings.SignOutRequested += SignOut;
        shell.Settings.ProfileSaveRequested += SaveProfile;
        shell.Settings.ProfileClearRequested += ClearProfile;
        shell.Consent.AcceptRequested += AcceptConsent;
        shell.Consent.LaterRequested += ConsentLater;
        shell.NotesOpened += () => FetchNotes(false);
    }

    /// <summary>The local player's game profile id (spec D) for every session check from now on, read when the check
    /// starts: sent as <c>X-Profile</c> only when it is a valid one and the session consented to it
    /// (<see cref="OnlineFlow.ProfileFor"/>; a 1.2.0 session first accepts the consent bar). Held in memory only.</summary>
    public void UseProfile(Func<string?> profileId) => _profile = profileId;

    /// <summary>Whether a trial runs now: the window does not lock in the middle of one for the Discord server.</summary>
    public void UseTrial(Func<bool> inTrial) => _inTrial = inTrial;

    /// <summary>The account is not in the Discord server: once in a run while there is time left, and when the window locks. A hidden window
    /// shows neither the bar nor the lock.</summary>
    public event Action<string>? JoinTold;

    /// <summary>
    /// Called on every log tick (window and island), after the log was read (or failed to be): the first tick after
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
        _joinCheck.Stop();
        _login?.Cancel();
        _login = null;
        _updater?.Dispose();
        _client?.Dispose();
    }

    // The session check. The gate follows the server's answer; an ok answer also renews the session and refreshes the
    // update bar. Skipped while a sign-in runs (it ends with a check of its own).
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
            // The next check locks it.
            if (gate == GateState.NotJoined && _open && _inTrial?.Invoke() == true) gate = GateState.Open;
            if (result.Status == SessionStatus.Ok)
            {
                _session = OnlineFlow.AfterOk(session, result, now);
                _plus = result.Plus;
                DataFolder.SaveSession(_session);
                NoteProfileAnswer(result.Profile);
                // While somebody may be joining a check runs every few seconds: the notes are then asked for as rarely as on opening the page.
                if (gate == GateState.Open) FetchNotes(!_joinCheck.IsEnabled);
            }
            else if (result.Status == SessionStatus.SignedOut)
            {
                Forget();
            }
            // Counts of an answer that is not ok are old: the line goes until the next ok one.
            Hook(() => _shell?.Live.ShowOnline(result.Online));
            if (result.Level is { } known) Hook(() => LevelKnown?.Invoke(known));
            // Out of the Discord server, and locked just now or signed in just now: it may be joining already (the page after the sign-in leads there).
            var locks = gate == GateState.NotJoined && (_open || _shown != AccessState.NotJoined);
            var enters = gate == GateState.Open && !_open && _shown == AccessState.Waiting;
            SetGate(gate);
            if (locks || enters && _session?.JoinBy is not null) WatchJoin();
            if (_session?.JoinBy is not { } by) _joinTold = false;
            else if (locks || gate == GateState.Open && !_joinTold)
            {
                _joinTold = true;
                Hook(() => JoinTold?.Invoke(locks ? WindowText.AccessNotJoined : JoinBar.TextFor(by)));
            }
            if (gate == GateState.Open && result.Status == SessionStatus.Ok)
            {
                Hook(() => _shell?.Announcement.Show(result.Announcement));
                ShowUpdate(result.Latest);
            }
           // Locked for an account out of the Discord server: a self-update still downloads and applies.
           else if (gate == GateState.NotJoined && result.Status == SessionStatus.Ok) ShowUpdate(result.Latest);
        }
        catch (Exception)
        {
            // Nothing reaches the dispatcher; the next check tries again. A sign-in waits for this one to open (SignIn).
            if (!_open && _shown == AccessState.Waiting && _login is null && !_disposed) Hook(() => SetGate(OnlineGate.Decide(_session, null, DateTime.UtcNow)));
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

    // The server notes of Notlar (Yakında, Murkoff notları) into the page: forced after every ok session answer, and when
    // the page opens only when the last success is older than a minute (or there is none). One fetch per session runs at a
    // time; an answer for a session that is gone (signed out, signed in again, closing) is dropped. A failed fetch keeps the
    // notes this session already shows; with none shown yet both pages say offline. Nothing is kept on disk. Without a server
    // address the pages say offline at once.
    async void FetchNotes(bool force)
    {
        if (_disposed || _shell is not { } shell) return;
        try
        {
            if (_client is null)
            {
                shell.Notes.ShowServer(null);
                return;
            }
            if (_session is not { } session || _notesFetching == session.Token) return;
            if (!force && _notesAt is { } at && Environment.TickCount64 - at < (long)NotesFresh.TotalMilliseconds) return;
            _notesFetching = session.Token;
            NoteList? notes;
            try
            {
                notes = await _client.NotesAsync(session);
            }
            catch (Exception)
            {
                notes = null;
            }
            finally
            {
                if (_notesFetching == session.Token) _notesFetching = null;
            }
            // A theme switch meanwhile replaced the shell: the notes go to the one shown now.
            if (_shell is { } shown) shell = shown;
            if (_disposed || _session is not { } now || now.Token != session.Token) return;
            if (notes is not null)
            {
                _notesAt = Environment.TickCount64;
                shell.Notes.ShowServer(notes);
            }
            else if (_notesAt is null)
            {
                shell.Notes.ShowServer(null);
            }
        }
        catch (Exception)
        {
            // A page that failed to draw never reaches the dispatcher; the next open tries again.
        }
    }

    // The update bar and the self-update (AutoUpdater) after an ok answer with the gate open: the one place they start.
    // A dev build has no self-update and is offered nothing (OnlineFlow.Update): it shows no update bar at all.
    void ShowUpdate(LatestRelease? latest)
    {
        _newer = OnlineFlow.Update(latest, App.OwnVersion);
        if (_updater is not null)
        {
            if (_session is { } session) _updater.Offer(_newer, session);
            return;
        }
        _shell?.Update.HideBar();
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

    // Discord ile giriş (the view enforces the consent): the stable device id, the server's Discord page in the browser, then
    // a poll every 1 s for at most 10 minutes. Cancelled by Vazgeç, Escape or the window closing.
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
        // The view goes on waiting for the answer: only that says whether the account comes in, and the window does not open for a moment
        // to be locked again.
        Check();
    }

    // Discord'a katıl, on the locked window or on the bar: the server's own address in the browser, which leads to the invite.
    void JoinServer()
    {
        if (_client is null || _session?.JoinBy is null || _disposed) return;
        if (ServerConfig.Join(DataFolder.LoadServer()) is { } invite && LinkOpener.Open(invite)) WatchJoin();
    }

    // The session is asked every few seconds for some minutes, so who joined does not wait for the next check.
    void WatchJoin()
    {
        _joinEnds = Environment.TickCount64 + (long)OnlineFlow.JoinLimit.TotalMilliseconds;
        _joinCheck.Start();
        _shell?.Access.ShowJoining(true);
    }

    void LookForJoin()
    {
        if (_session?.JoinBy is not null && Environment.TickCount64 < _joinEnds)
        {
            Check();
            return;
        }
        _joinCheck.Stop();
        _shell?.Access.ShowJoining(false);
    }

    void EndLogin(CancellationTokenSource login, AccessState state)
    {
        if (!ReferenceEquals(_login, login)) return;
        _login = null;
        Close(state);
    }

    // Vazgeç (or Escape) while waiting: the poll stops and the login view comes back. The browser may be done already and only the first
    // check be on its way: then the new session goes again.
    void CancelLogin()
    {
        if (_login is not { } login)
        {
            if (!_open && _shown == AccessState.Waiting && _session is not null) SignOut();
            return;
        }
        _login = null;
        login.Cancel();
        Close(AccessState.Login);
    }

    // İndir on the update bar: a one-time download address from the server, opened in the browser.
    async void Download()
    {
        if (!Updates || _client is null || _session is not { } session || _downloading || _disposed) return;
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

    // Çıkış yap: the session leaves the disk, and the window locks on the login view.
    void SignOut()
    {
        Forget();
        Close(AccessState.Login);
    }

    // Forgets the session (session.bin emptied).
    void Forget()
    {
        _session = null;
        _plus = false;
        _joinCheck.Stop();
        _profileKnown = false;
        _profileShown = null;
        _profileSendingFor = null;
        Hook(() => _shell?.Settings.ShowProfile(null));
        Hook(() => _shell?.Settings.SetProfileBusy(false));
        // A failed save of the empty session must not keep the gate open: the caller still closes it.
        try { DataFolder.SaveSession(null); } catch (Exception) { }
        _notesAt = null;
        _notesFetching = null;
    }

    // A step of the window that throws never takes the app down.
    static void Hook(Action call)
    {
        try { call(); }
        catch (Exception) { }
    }

    // A session answer's saved profile link goes into the field when it differs from what the field last took from the
    // server, so a link the player is typing is not replaced by the same answer every 5 minutes. A save in flight sets it itself.
    void NoteProfileAnswer(string? profile)
    {
        // Skip only while a save of the current session is in flight (one of an ended session can no longer fill the field).
        if (_profileSendingFor is { } sending && sending == _session?.Token) return;
        if (_profileKnown && string.Equals(_profileShown, profile, StringComparison.Ordinal)) return;
        _profileKnown = true;
        _profileShown = profile;
        _shell?.Settings.ShowProfile(profile);
    }

    // Kaydet (or Enter) on the profile field: its text as typed.
    void SaveProfile(string text) => SendProfile(OnlineFlow.ReadProfileInput(text));

    // Temizle on the profile field: an empty link removes the saved one.
    void ClearProfile() => SendProfile(OnlineFlow.ReadProfileInput(""));

    // The save: a text that is no profile link is refused here and sends nothing; no client or session reads as offline
    // (both refusals go through Hook, so nothing reaches the dispatcher);
    // else one request at a time, and its answer is dropped when the session it was sent for is gone.
    async void SendProfile(ProfileInput input)
    {
        if (_disposed || _profileSendingFor is not null || _shell?.Settings is not { } settings) return;
        if (input.Kind == ProfileInputKind.Invalid)
        {
            Hook(() => settings.ShowProfileError(ProfileProblem.Invalid));
            return;
        }
        if (_client is null || _session is not { } session)
        {
            Hook(() => settings.ShowProfileError(ProfileProblem.Offline));
            return;
        }
        _profileSendingFor = session.Token;
        try
        {
            settings.SetProfileBusy(true);
            settings.ShowProfileError(null);
            ProfileSave result;
            try
            {
                result = await _client.SetProfileAsync(session, input.Send);
            }
            catch (Exception)
            {
                result = new ProfileSave(ProfileSaveStatus.Offline, null);
            }
            // A theme switch meanwhile replaced the shell: the answer goes to the one shown now.
            if (_shell?.Settings is { } shown) settings = shown;
            // Closing, or signed out (or in as another account) meanwhile: the answer is for a session that is gone.
            if (_disposed || _session is not { } now || now.Token != session.Token) return;
            switch (result.Status)
            {
                case ProfileSaveStatus.Saved:
                    _profileKnown = true;
                    _profileShown = result.Profile;
                    settings.ShowProfile(result.Profile);
                    break;
                case ProfileSaveStatus.Invalid:
                    settings.ShowProfileError(ProfileProblem.Invalid);
                    break;
                case ProfileSaveStatus.SignedOut:
                    Forget();
                    SetGate(GateState.Login);
                    break;
                default:
                    settings.ShowProfileError(ProfileProblem.Offline);
                    break;
            }
        }
        catch (Exception)
        {
            // Whatever the answer reached threw: nothing goes on to the dispatcher.
        }
        finally
        {
            // Only this save's own marker: a sign-out has cleared it (and the busy state), and a save of a newer session may own it.
            if (_profileSendingFor == session.Token)
            {
                _profileSendingFor = null;
                if (!_disposed) Hook(() => settings.SetProfileBusy(false));
            }
        }
    }

    void SetGate(GateState gate)
    {
        if (gate != GateState.Open)
        {
            Close(gate switch
            {
                GateState.Offline => AccessState.Offline,
                GateState.NotJoined => AccessState.NotJoined,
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

    // The gate on the window: open with the account row (and the bar with the last day to join the Discord server, and the consent bar for
    // a 1.2.0 session until it accepts or Sonra), or locked behind the access view with no account row and no bar.
    void Render()
    {
        if (_shell is null) return;
        if (_open)
        {
            _shell.Unlock();
            _shell.Settings.SetAccount(_session?.User.Name);
            _shell.Join.Show(_session?.JoinBy);
            if (OnlineFlow.AsksConsent(_session, _open) && !_consentLater) _shell.Consent.ShowBar();
            else _shell.Consent.HideBar();
            return;
        }
        _shell.Lock(_shown);
        _shell.Access.ShowJoining(_joinCheck.IsEnabled);
        _shell.Settings.SetAccount(null);
        _shell.Join.Show(null);
        _shell.Announcement.Show(null);
        _shell.Update.HideBar();
        _shell.Consent.HideBar();
    }
}
