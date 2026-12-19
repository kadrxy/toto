using System.Buffers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>
/// The server's JSON (spec "API contract"): request bodies, and a parser per response. Every parser is total: it takes
/// the HTTP status and the body, and anything unexpected (bad status, bad JSON, a missing or invalid field) gives the
/// defined failure value, never an exception.
/// </summary>
public static class OnlineJson
{
    /// <summary>The most bytes of a small answer (everything but the codes).</summary>
    public const int MaxSmallBytes = 65536;

    static readonly Regex LoginIdPattern = new(@"^[A-Za-z0-9_-]{1,128}\z", RegexOptions.CultureInvariant);
    static readonly Regex TokenPattern = new(@"^[A-Za-z0-9_-]{32,256}\z", RegexOptions.CultureInvariant);
    static readonly Regex VersionPattern = new(@"^[A-Za-z0-9._-]{1,64}\z", RegexOptions.CultureInvariant);

    public static byte[] LoginStartBody(string deviceId) => Write(w => w.WriteString("device", deviceId));

    public static byte[] ContributeBody(AnswerEntry e) => Write(w =>
    {
        w.WriteString("trial", e.Trial);
        w.WriteString("seed", e.Seed);
        w.WriteString("code", e.Code);
    });

    /// <summary>A vote on the community code of (trial, seed) (spec B): <c>{trial, seed, code, vote}</c>, the vote
    /// <c>up</c>, <c>down</c> or <c>none</c> (clears it).</summary>
    public static byte[] VoteBody(string trial, string seed, string code, CodeVote vote) => Write(w =>
    {
        w.WriteString("trial", trial);
        w.WriteString("seed", seed);
        w.WriteString("code", code);
        w.WriteString("vote", vote switch { CodeVote.Up => "up", CodeVote.Down => "down", _ => "none" });
    });

    /// <summary>Withdraws the contribution of an own entry: <c>{trial, seed}</c>; a seedless one also names its code,
    /// <c>{trial, seed: "", code}</c>.</summary>
    public static byte[] WithdrawBody(AnswerEntry entry) => Write(w =>
    {
        w.WriteString("trial", entry.Trial);
        w.WriteString("seed", entry.Seed);
        if (entry.IsSeedless) w.WriteString("code", entry.Code);
    });

    /// <summary>Withdraws every contribution of the caller: <c>{"all":true}</c>.</summary>
    public static byte[] WithdrawAllBody() => Write(w => w.WriteBoolean("all", true));

    /// <summary>The session check's <c>X-Profile</c> header value (spec D): the game profile id when it is a valid one
    /// (<see cref="LocalPlayer.IsProfileId"/>), else null (no header).</summary>
    public static string? ProfileHeader(string? profileId) => LocalPlayer.IsProfileId(profileId) ? profileId : null;

    /// <summary><c>POST /api/login/start</c>: null unless 200 with a safe login id and an absolute https url.</summary>
    public static LoginStart? LoginStart(int status, ReadOnlySpan<byte> body)
    {
        if (status != 200) return null;
        return Read(body, MaxSmallBytes, root =>
            Str(root, "id") is { } id && LoginIdPattern.IsMatch(id) && Https(Str(root, "url")) is { } url ? new LoginStart(id, url) : null);
    }

    /// <summary><c>GET /api/login/poll</c>: null for a network or format failure (keep polling).</summary>
    public static LoginPoll? LoginPoll(int status, ReadOnlySpan<byte> body)
    {
        if (status != 200) return null;
        return Read<LoginPoll?>(body, MaxSmallBytes, root => Str(root, "status") switch
        {
            "pending" => new LoginPoll(PollStatus.Pending),
            "expired" => new LoginPoll(PollStatus.Expired),
            "denied" => new LoginPoll(PollStatus.Denied, Denial: Str(root, "reason") switch
            {
                "no-role" or "not-member" => LoginDenial.NoRole,
                "cancelled" => LoginDenial.Cancelled,
                _ => LoginDenial.Error,
            }),
            "ok" => Str(root, "token") is { } token && TokenPattern.IsMatch(token) && User(root) is { } user
                ? new LoginPoll(PollStatus.Ok, token, user)
                : null,
            _ => null,
        });
    }

    /// <summary>
    /// <c>GET /api/session</c>. Signed out and no role only when the server itself says so (401 / 403 with its own JSON);
    /// any other answer, a proxy page included, is <see cref="SessionStatus.Offline"/>.
    /// </summary>
    public static SessionResult Session(int status, ReadOnlySpan<byte> body)
    {
        var parsed = Read<SessionResult?>(body, MaxSmallBytes, root =>
        {
            if (!root.TryGetProperty("ok", out var ok)) return null;
            if (status == 200 && ok.ValueKind == JsonValueKind.True)
            {
                if (User(root) is not { } user) return null;
                var codes = Str(root, "codesVersion") is { } v && VersionPattern.IsMatch(v) ? v : null;
                return new SessionResult(SessionStatus.Ok, user, Latest(root), codes);
            }
            if (ok.ValueKind != JsonValueKind.False) return null;
            var reason = Str(root, "reason");
            if (status == 401 && reason == "signed-out") return new SessionResult(SessionStatus.SignedOut, null, null, null);
            if (status == 403 && reason == "no-role") return new SessionResult(SessionStatus.NoRole, null, null, null);
            return null;
        });
        return parsed ?? SessionResult.Offline;
    }

    /// <summary>The longest name on a player card (the server cuts names to 64 as well).</summary>
    public const int MaxCardName = 64;

    /// <summary>The most contributors kept from one answer (the server sends at most 500).</summary>
    public const int MaxContributors = 500;

    // Avatar number, prestige and level: 0 to 999, else absent.
    const int MaxCardNumber = 999;

    /// <summary>
    /// <c>GET /api/codes</c>: the community codes with their metadata, the contributors and the owner, or null. Invalid
    /// entries are skipped; an entry without a <c>savedAt</c> gets <paramref name="now"/>. A bad metadata field drops only
    /// that entry's metadata (the code stays), a bad <c>contributors</c> gives none, a bad <c>owner</c> gives null.
    /// </summary>
    public static CommunityCodes? Codes(int status, ReadOnlySpan<byte> body, DateTimeOffset now)
    {
        if (status != 200) return null;
        return Read(body, AnswerFile.MaxBytes, root =>
            Str(root, "version") is { } version && VersionPattern.IsMatch(version) ? Community(root, version, now) : null);
    }

    /// <summary><c>POST /api/contribute</c>.</summary>
    public static ContributeStatus Contribute(int status, ReadOnlySpan<byte> body)
    {
        if (status == 400) return ContributeStatus.Invalid;
        if (status == 429) return ContributeStatus.Limit;
        if (status != 200) return ContributeStatus.Failed;
        return Read<ContributeStatus?>(body, MaxSmallBytes, root => Str(root, "status") switch
        {
            "added" => ContributeStatus.Added,
            "same" => ContributeStatus.Same,
            "conflict" => ContributeStatus.Conflict,
            _ => null,
        }) ?? ContributeStatus.Failed;
    }

    /// <summary>
    /// <c>POST /api/contribute</c> with a vote: 200 <c>{"status":"voted","up":n,"down":n}</c> is voted with the counts;
    /// stale (409) and no code (404) only when the server itself says so (<c>{"ok":false,"reason":...}</c>); anything else
    /// is <see cref="VoteResult.Failed"/>.
    /// </summary>
    public static VoteResult Vote(int status, ReadOnlySpan<byte> body) => Read<VoteResult?>(body, MaxSmallBytes, root =>
    {
        if (status == 200)
            return Str(root, "status") == "voted" && Whole(root, "up", 0, int.MaxValue) is { } up && Whole(root, "down", 0, int.MaxValue) is { } down
                ? new VoteResult(VoteStatus.Voted, up, down)
                : null;
        if (!root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.False) return null;
        return (status, Str(root, "reason")) switch
        {
            (409, "stale") => new VoteResult(VoteStatus.Stale),
            (404, "none") => new VoteResult(VoteStatus.NoCode),
            _ => null,
        };
    }) ?? VoteResult.Failed;

    /// <summary><c>POST /api/contribute?op=withdraw</c>: 200 <c>{"ok":true,"removed":n}</c> is ok with the count (an absent or invalid
    /// count is 0); anything else is <see cref="WithdrawResult.Failed"/>.</summary>
    public static WithdrawResult Withdraw(int status, ReadOnlySpan<byte> body)
    {
        if (status != 200) return WithdrawResult.Failed;
        return Read<WithdrawResult?>(body, MaxSmallBytes, root =>
            root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True
                ? new WithdrawResult(true, Whole(root, "removed", 0, int.MaxValue) ?? 0)
                : null) ?? WithdrawResult.Failed;
    }

    /// <summary><c>POST /api/download</c>: the one-time download address, or null (no release, or any failure).</summary>
    public static Uri? Download(int status, ReadOnlySpan<byte> body) =>
        status == 200 ? Read(body, MaxSmallBytes, root => Https(Str(root, "url"))) : null;

    static readonly Regex Sha256Pattern = new(@"^[0-9A-Fa-f]{64}\z", RegexOptions.CultureInvariant);

    /// <summary>
    /// <c>GET /api/update</c>: null unless 200 with a version, a size of 1 byte to 64 MiB, a 64-digit hex SHA-256 (kept
    /// lowercase), a release signature (<c>sig</c>: base64 of exactly 64 bytes, <see cref="UpdateSignature.Decode"/>), a
    /// chunk size of 1 byte to 8 MiB and exactly the chunks that size needs, at most <see cref="Core.UpdateInfo.MaxChunks"/>.
    /// A 404 (no release, or no signed one) is null too.
    /// </summary>
    public static UpdateInfo? UpdateInfo(int status, ReadOnlySpan<byte> body)
    {
        if (status != 200) return null;
        return Read(body, MaxSmallBytes, root =>
        {
            if (!AppVersion.TryParse(Str(root, "version"), out var version)) return null;
            if (Int(root, "size") is not { } size || size < 1 || size > Core.UpdateInfo.MaxSize) return null;
            if (Str(root, "sha256") is not { } sha || !Sha256Pattern.IsMatch(sha)) return null;
            if (Str(root, "sig") is not { } sig || UpdateSignature.Decode(sig) is null) return null;
            if (Int(root, "chunkSize") is not { } chunkSize || chunkSize < 1 || chunkSize > Core.UpdateInfo.MaxChunkSize) return null;
            if (Int(root, "chunks") is not { } chunks || chunks != (size + chunkSize - 1) / chunkSize || chunks > Core.UpdateInfo.MaxChunks) return null;
            return new UpdateInfo(version, size, sha.ToLowerInvariant(), sig, (int)chunkSize, (int)chunks);
        });
    }

    // A whole JSON number (no fraction, no exponent), or null.
    static long? Int(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt64(out var value) ? value : null;

    // The /api/codes shape, which community.bin keeps too: the entries of the answers-file shape (trial, seed, code;
    // difficulty and savedAt optional) with their metadata (by, up, down, mine, own), the contributors and the owner. Null
    // without an entries array or with too many entries.
    internal static CommunityCodes? Community(JsonElement root, string? version, DateTimeOffset now)
    {
        if (!root.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array) return null;
        if (entries.GetArrayLength() > AnswerFile.MaxEntries) return null;
        var valid = new List<(AnswerEntry, CodeMeta?)>();
        foreach (var item in entries.EnumerateArray())
            if (AnswerFile.TryReadEntry(item, now, out var entry)) valid.Add((entry, Meta(item)));
        return CommunityCodes.Create(version, valid, Contributors(root), root.TryGetProperty("owner", out var owner) ? Card(owner) : null);
    }

    // An entry's metadata: up and down (whole numbers from 0) are required, mine ("up" / "down"), by (a card) and own (a
    // boolean: the caller contributed it) are optional; any of them present in a wrong shape gives none. A by card without
    // a usable name is left out.
    static CodeMeta? Meta(JsonElement item)
    {
        if (Whole(item, "up", 0, int.MaxValue) is not { } up || Whole(item, "down", 0, int.MaxValue) is not { } down) return null;
        var mine = CodeVote.None;
        if (item.TryGetProperty("mine", out var m) && m.ValueKind != JsonValueKind.Null)
        {
            switch (m.ValueKind == JsonValueKind.String ? m.GetString() : null)
            {
                case "up": mine = CodeVote.Up; break;
                case "down": mine = CodeVote.Down; break;
                default: return null;
            }
        }
        PlayerCard? by = null;
        if (item.TryGetProperty("by", out var b) && b.ValueKind != JsonValueKind.Null)
        {
            if (b.ValueKind != JsonValueKind.Object) return null;
            by = Card(b);
        }
        var own = false;
        if (item.TryGetProperty("own", out var o))
        {
            switch (o.ValueKind)
            {
                case JsonValueKind.True: own = true; break;
                case JsonValueKind.False or JsonValueKind.Null: break;
                default: return null;
            }
        }
        return new CodeMeta(by, up, down, mine, own);
    }

    // The contributors in the server's order (most codes first): an item without a usable name or a count of at least 1
    // is skipped, at most MaxContributors are kept; anything but an array gives none.
    static Contributor[] Contributors(JsonElement root)
    {
        if (!root.TryGetProperty("contributors", out var list) || list.ValueKind != JsonValueKind.Array) return Array.Empty<Contributor>();
        var result = new List<Contributor>();
        foreach (var item in list.EnumerateArray())
        {
            if (result.Count == MaxContributors) break;
            if (Card(item) is { } card && Whole(item, "count", 1, int.MaxValue) is { } count) result.Add(new Contributor(card, count));
        }
        return result.ToArray();
    }

    // A player card: the name cleaned like OnlineUser's (none left: no card), icon, prestige and level 0 to 999 or absent.
    static PlayerCard? Card(JsonElement obj)
    {
        if (obj.ValueKind != JsonValueKind.Object || Str(obj, "name") is not { } raw) return null;
        var name = DisplayName.Clean(raw, MaxCardName);
        return name.Length == 0 ? null
            : new PlayerCard(name, Whole(obj, "icon", 0, MaxCardNumber), Whole(obj, "prestige", 0, MaxCardNumber), Whole(obj, "level", 0, MaxCardNumber));
    }

    // A whole number from min to max, or null.
    static int? Whole(JsonElement obj, string name, int min, int max) => Int(obj, name) is { } v && v >= min && v <= max ? (int)v : null;

    // A null, missing or non-string name counts as empty (it becomes the id): the server's ok answer has already used up
    // the one-time login token, so no name may make the client drop it.
    static OnlineUser? User(JsonElement root) =>
        root.TryGetProperty("user", out var u) && u.ValueKind == JsonValueKind.Object ? OnlineUser.Create(Str(u, "id"), Str(u, "name") ?? "") : null;

    static LatestRelease? Latest(JsonElement root)
    {
        if (!root.TryGetProperty("latest", out var l) || l.ValueKind != JsonValueKind.Object) return null;
        if (!AppVersion.TryParse(Str(l, "version"), out var version)) return null;
        var notes = Str(l, "notes") ?? "";
        return new LatestRelease(version, notes.Length > 4000 ? notes[..4000] : notes);
    }

    static Uri? Https(string? text) =>
        text is not null && Uri.TryCreate(text, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.UserInfo.Length == 0 ? u : null;

    internal static string? Str(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    // Total JSON read: too long, not UTF-8, not JSON or not an object gives default; so does anything read throws.
    internal static T? Read<T>(ReadOnlySpan<byte> body, long maxBytes, Func<JsonElement, T?> read)
    {
        if (body.Length == 0 || body.Length > maxBytes) return default;
        if (body.Length >= 3 && body[0] == 0xEF && body[1] == 0xBB && body[2] == 0xBF) body = body[3..];
        if (!System.Text.Unicode.Utf8.IsValid(body)) return default;
        try
        {
            using var doc = JsonDocument.Parse(body.ToArray(), new JsonDocumentOptions { MaxDepth = 8 });
            return doc.RootElement.ValueKind == JsonValueKind.Object ? read(doc.RootElement) : default;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException or FormatException)
        {
            return default;
        }
    }

    static byte[] Write(Action<Utf8JsonWriter> fields)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            fields(w);
            w.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }
}
