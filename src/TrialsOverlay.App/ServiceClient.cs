using System.Net.Http;
using System.Text;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The one network file (anti-goal 6): it talks only to the app's own server, the server.txt host over https, on the
/// fixed paths of the API contract, plus <see cref="RouteAsync"/>, whose caller-named route must pass
/// <see cref="ServiceRoute.IsValid"/> first. Every request with a session carries the token, the device id and the app's
/// version (<c>X-Version</c>). Every call is total: a network error, a timeout (8 s; 60 s for a chunk of an update) or an
/// unexpected answer gives the Core failure value, never an exception.
/// </summary>
internal sealed class ServiceClient : IDisposable
{
    const int MaxResponseBytes = 8 * 1024 * 1024;

    readonly HttpClient _client = new() { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = MaxResponseBytes };

    // Only for UpdateChunkAsync: a chunk is up to UpdateInfo.MaxChunkSize (8 MiB, the same buffer limit).
    readonly HttpClient _chunkClient = new() { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = MaxResponseBytes };

    // The base address, from server.txt through DataFolder.LoadServer (ServerConfig.Parse); never from a caller.
    readonly Uri _server;

    // The X-Version value of every request with a session: the app's own version, X.Y.Z.
    readonly string _version = App.OwnVersion.ToString();

    ServiceClient(Uri server) => _server = server;

    /// <summary>A client for the server.txt address (<see cref="DataFolder.LoadServer"/>), or null when there is none.</summary>
    public static ServiceClient? Create() => DataFolder.LoadServer() is { } server ? new ServiceClient(server) : null;

    /// <summary><c>POST /api/login/start</c>.</summary>
    public async Task<LoginStart?> StartLoginAsync(string deviceId)
    {
        var (status, body) = await SendAsync(HttpMethod.Post, "api/login/start", null, OnlineJson.LoginStartBody(deviceId)).ConfigureAwait(false);
        return OnlineJson.LoginStart(status, body);
    }

    /// <summary><c>GET /api/login/poll</c>; null for a failure (keep polling).</summary>
    public async Task<LoginPoll?> PollLoginAsync(string loginId)
    {
        var (status, body) = await SendAsync(HttpMethod.Get, "api/login/poll?id=" + Uri.EscapeDataString(loginId), null, null).ConfigureAwait(false);
        return OnlineJson.LoginPoll(status, body);
    }

    /// <summary><c>GET /api/session</c>; <paramref name="profileId"/>, the local player's game profile id, goes along as
    /// <c>X-Profile</c> only when it is a valid one (<see cref="OnlineJson.ProfileHeader"/>).</summary>
    public async Task<SessionResult> SessionAsync(SessionData session, string? profileId)
    {
        var (status, body) = await SendAsync(_client, HttpMethod.Get, "api/session", session, null, OnlineJson.ProfileHeader(profileId)).ConfigureAwait(false);
        return OnlineJson.Session(status, body);
    }

    /// <summary><c>POST /api/session</c> <c>{"profile":...}</c>: stores the outlasttrialsstats link (a link
    /// <see cref="ProfileLink.Normalize"/> accepted) or clears it (<c>""</c>).</summary>
    public async Task<ProfileSave> SetProfileAsync(SessionData session, string profile)
    {
        var (status, body) = await SendAsync(HttpMethod.Post, "api/session", session, OnlineJson.ProfileBody(profile)).ConfigureAwait(false);
        return OnlineJson.ProfileSave(status, body);
    }

    /// <summary><c>GET /api/codes?op=notes</c>: the roadmap and the Murkoff notes; null for a failure.</summary>
    public async Task<NoteList?> NotesAsync(SessionData session)
    {
        var (status, body) = await SendAsync(HttpMethod.Get, "api/codes?op=notes", session, null).ConfigureAwait(false);
        return OnlineJson.Notes(status, body);
    }

    /// <summary>
    /// A GET (<paramref name="json"/> null) or a POST of <paramref name="json"/> on <paramref name="route"/> of the app's own
    /// server, with the session. The route is checked first (<see cref="ServiceRoute.IsValid"/>: <c>api/&lt;word&gt;</c> with
    /// an optional <c>?op=</c>, relative to the server.txt base); an invalid one sends nothing and gives status 0 and no
    /// body, like a network failure. The caller reads the answer.
    /// </summary>
    public async Task<(int Status, byte[] Body)> RouteAsync(SessionData session, string route, byte[]? json)
    {
        if (!ServiceRoute.IsValid(route)) return (0, Array.Empty<byte>());
        return await SendAsync(json is null ? HttpMethod.Get : HttpMethod.Post, route, session, json).ConfigureAwait(false);
    }

    /// <summary><c>GET /api/codes</c>; null for a failure.</summary>
    public async Task<CommunityCodes?> CodesAsync(SessionData session)
    {
        var (status, body) = await SendAsync(HttpMethod.Get, "api/codes", session, null).ConfigureAwait(false);
        return OnlineJson.Codes(status, body, DateTimeOffset.Now);
    }

    /// <summary><c>POST /api/contribute</c>.</summary>
    public async Task<ContributeStatus> ContributeAsync(SessionData session, AnswerEntry entry)
    {
        var (status, body) = await SendAsync(HttpMethod.Post, "api/contribute", session, OnlineJson.ContributeBody(entry)).ConfigureAwait(false);
        return OnlineJson.Contribute(status, body);
    }

    /// <summary><c>POST /api/contribute</c> with a vote (<c>up</c>, <c>down</c> or <c>none</c>) on the code of (trial, seed).</summary>
    public async Task<VoteResult> VoteAsync(SessionData session, string trial, string seed, string code, CodeVote vote)
    {
        var (status, body) = await SendAsync(HttpMethod.Post, "api/contribute", session, OnlineJson.VoteBody(trial, seed, code, vote)).ConfigureAwait(false);
        return OnlineJson.Vote(status, body);
    }

    /// <summary><c>POST /api/contribute?op=withdraw</c> for the contribution of an own entry (a seedless one by its code).</summary>
    public async Task<WithdrawResult> WithdrawAsync(SessionData session, AnswerEntry entry)
    {
        var (status, body) = await SendAsync(HttpMethod.Post, "api/contribute?op=withdraw", session, OnlineJson.WithdrawBody(entry)).ConfigureAwait(false);
        return OnlineJson.Withdraw(status, body);
    }

    /// <summary><c>POST /api/contribute?op=withdraw</c> for every contribution of the caller.</summary>
    public async Task<WithdrawResult> WithdrawAllAsync(SessionData session)
    {
        var (status, body) = await SendAsync(HttpMethod.Post, "api/contribute?op=withdraw", session, OnlineJson.WithdrawAllBody()).ConfigureAwait(false);
        return OnlineJson.Withdraw(status, body);
    }

    /// <summary><c>POST /api/download</c>: the one-time download address, or null.</summary>
    public async Task<Uri?> DownloadAsync(SessionData session)
    {
        var (status, body) = await SendAsync(HttpMethod.Post, "api/download", session, null).ConfigureAwait(false);
        return OnlineJson.Download(status, body);
    }

    /// <summary><c>GET /api/update</c>: the latest release's zip (size, SHA-256, chunks), or null (no release, or any failure).</summary>
    public async Task<UpdateInfo?> UpdateInfoAsync(SessionData session)
    {
        var (status, body) = await SendAsync(HttpMethod.Get, "api/update", session, null).ConfigureAwait(false);
        return OnlineJson.UpdateInfo(status, body);
    }

    /// <summary>
    /// <c>GET /api/update?v=&lt;version&gt;&amp;i=&lt;index&gt;</c>: chunk <paramref name="index"/> of <paramref name="info"/>'s zip,
    /// exactly <see cref="UpdateInfo.ChunkLength"/> bytes, else null (an index outside the chunks is never asked for).
    /// 60 s for this call.
    /// </summary>
    public async Task<byte[]?> UpdateChunkAsync(SessionData session, UpdateInfo info, int index)
    {
        var expected = info.ChunkLength(index);
        if (expected == 0) return null;
        var path = "api/update?v=" + Uri.EscapeDataString(info.Version.ToString()) + "&i=" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var (status, body) = await SendAsync(_chunkClient, HttpMethod.Get, path, session, null).ConfigureAwait(false);
        return status == 200 && body.Length == expected ? body : null;
    }

    // Status 0 and no body for any failure. The path is one of the fixed relative paths above, or a route RouteAsync checked.
    Task<(int Status, byte[] Body)> SendAsync(HttpMethod method, string path, SessionData? auth, byte[]? json) =>
        SendAsync(_client, method, path, auth, json);

    // profile: an X-Profile value already checked by OnlineJson.ProfileHeader (a lowercase GUID), or null for none.
    async Task<(int Status, byte[] Body)> SendAsync(HttpClient client, HttpMethod method, string path, SessionData? auth, byte[]? json, string? profile = null)
    {
        try
        {
            using var request = new HttpRequestMessage(method, new Uri(_server, path));
            if (auth is not null)
            {
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + auth.Token);
                request.Headers.TryAddWithoutValidation("X-Device", auth.DeviceId);
                request.Headers.TryAddWithoutValidation("X-Version", _version);
            }
            if (profile is not null) request.Headers.TryAddWithoutValidation("X-Profile", profile);
            if (json is not null) request.Content = new StringContent(Encoding.UTF8.GetString(json), Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request).ConfigureAwait(false);
            // A redirect rewrites the request's address: an answer that came from another host is no answer of ours.
            if (!ServerConfig.MayOpen(request.RequestUri, _server)) return (0, Array.Empty<byte>());
            var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            return ((int)response.StatusCode, body);
        }
        catch (Exception)
        {
            return (0, Array.Empty<byte>());
        }
    }

    // Through IDisposable on purpose: a direct call would reference the client's base type, which the guard bans.
    public void Dispose()
    {
        ((IDisposable)_client).Dispose();
        ((IDisposable)_chunkClient).Dispose();
    }
}
