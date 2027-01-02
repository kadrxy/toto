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
    /// <summary>The most bytes of a small answer.</summary>
    public const int MaxSmallBytes = 65536;

    static readonly Regex LoginIdPattern = new(@"^[A-Za-z0-9_-]{1,128}\z", RegexOptions.CultureInvariant);
    static readonly Regex TokenPattern = new(@"^[A-Za-z0-9_-]{32,256}\z", RegexOptions.CultureInvariant);

    public static byte[] LoginStartBody(string deviceId) => Write(w => w.WriteString("device", deviceId));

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
            "denied" => new LoginPoll(PollStatus.Denied, Denial: Str(root, "reason") == "cancelled" ? LoginDenial.Cancelled : LoginDenial.Error),
            "ok" => Str(root, "token") is { } token && TokenPattern.IsMatch(token) && User(root) is { } user
                ? new LoginPoll(PollStatus.Ok, token, user)
                : null,
            _ => null,
        });
    }

    /// <summary>
    /// <c>GET /api/session</c>. Signed out only when the server itself says so (401 with its own JSON); any other answer, a
    /// proxy page and a 403 included, is <see cref="SessionStatus.Offline"/>. An ok answer also carries
    /// <see cref="SessionResult.Profile"/> (only a valid profile link, normalised; anything else is null and the answer stays ok), and
    /// <see cref="SessionResult.Online"/> (null when neither count is a whole number from 1 to <see cref="OnlineCounts.Max"/>).
    /// </summary>
    public static SessionResult Session(int status, ReadOnlySpan<byte> body)
    {
        var parsed = Read<SessionResult?>(body, MaxSmallBytes, root =>
        {
            if (!root.TryGetProperty("ok", out var ok)) return null;
            if (status == 200 && ok.ValueKind == JsonValueKind.True)
                return User(root) is { } user ? new SessionResult(SessionStatus.Ok, user, Latest(root), SessionProfile(root), Online(root), Level(root), Told(root))
                    { Server = Place(root), Plus = Yes(root, "plus") } : null;
            if (status == 401 && ok.ValueKind == JsonValueKind.False && Str(root, "reason") == "signed-out")
                return new SessionResult(SessionStatus.SignedOut, null, null);
            return null;
        });
        return parsed ?? SessionResult.Offline;
    }

    static bool Yes(JsonElement root, string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    // "server": in, or out with the seconds left to join. Anything else is not known (the answer stays ok).
    static ServerPlace? Place(JsonElement root)
    {
        if (!root.TryGetProperty("server", out var s) || s.ValueKind != JsonValueKind.Object || !s.TryGetProperty("joined", out var joined)) return null;
        if (joined.ValueKind == JsonValueKind.True) return new ServerPlace(true);
        return joined.ValueKind == JsonValueKind.False && s.TryGetProperty("leftS", out var l) && l.ValueKind == JsonValueKind.Number
            && l.TryGetInt32(out var left) && left is >= 0 and <= ServerPlace.MaxLeft ? new ServerPlace(false, left) : null;
    }

    // The announcement ("notice"): a text that breaks a rule reads as missing, and without a text or an id there is none (the answer stays ok).
    static Announcement? Told(JsonElement root)
    {
        if (!root.TryGetProperty("notice", out var n) || n.ValueKind != JsonValueKind.Object) return null;
        if (!n.TryGetProperty("id", out var i) || i.ValueKind != JsonValueKind.Number || !i.TryGetInt64(out var id) || id <= 0) return null;
        var (turkish, english) = (Line(n, "tr"), Line(n, "en"));
        return turkish is null && english is null ? null : new Announcement(id, turkish, english);
    }

    /// <summary>One text of an announcement, or null when it is missing, empty or breaks a rule.</summary>
    internal static string? Line(JsonElement notice, string name) =>
        Str(notice, name) is { } raw && NoteRules.Normalize(raw) is { Length: > 0 and <= Announcement.MaxText } text && NoteRules.IsClean(text, false) ? text : null;

    // Both numbers in range, else null (the answer stays ok).
    static StatsLevel? Level(JsonElement root) =>
        root.TryGetProperty("level", out var l) && l.ValueKind == JsonValueKind.Object
        && l.TryGetProperty("prestige", out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var prestige) && prestige is >= 0 and <= 999
        && l.TryGetProperty("level", out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out var level) && level is >= 1 and <= XpRules.MaxLevel
            ? new StatsLevel(prestige, level) : null;

    static OnlineCounts? Online(JsonElement root)
    {
        if (!root.TryGetProperty("online", out var o) || o.ValueKind != JsonValueKind.Object) return null;
        return (Count("game"), Count("app")) is var (game, app) && (game ?? app) is not null ? new OnlineCounts(game, app) : null;

        int? Count(string key) =>
            o.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) && n is >= 1 and <= OnlineCounts.Max ? n : null;
    }

    // The answer's saved profile link, normalised; null for anything else. Text that is not well-formed (a lone surrogate
    // escape makes GetString throw) drops this one field, not the whole answer.
    static string? SessionProfile(JsonElement root)
    {
        try { return ProfileLink.Normalize(Str(root, "profile")); }
        catch (InvalidOperationException) { return null; }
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

    /// <summary>The profile link to store, or <c>""</c> to clear it (<c>POST /api/session</c>): <c>{"profile":"…"}</c>. The
    /// caller sends only a link <see cref="ProfileLink.Normalize"/> accepted, or the empty text.</summary>
    public static byte[] ProfileBody(string profile) => Write(w => w.WriteString("profile", profile));

    /// <summary>
    /// <c>POST /api/session</c> with a profile link: 200 <c>{"ok":true,"profile":link|null}</c> is saved with the link the
    /// server now holds (a link that is not a valid one makes the answer <see cref="ProfileSaveStatus.Offline"/>);
    /// 400 <c>invalid</c> and 401 <c>signed-out</c> only when the server itself says so (<c>{"ok":false,"reason":...}</c>);
    /// anything else is <see cref="ProfileSaveStatus.Offline"/>.
    /// </summary>
    public static ProfileSave ProfileSave(int status, ReadOnlySpan<byte> body) => Read<ProfileSave?>(body, MaxSmallBytes, root =>
    {
        if (!root.TryGetProperty("ok", out var ok)) return null;
        if (status == 200)
        {
            if (ok.ValueKind != JsonValueKind.True || !root.TryGetProperty("profile", out var p)) return null;
            if (p.ValueKind == JsonValueKind.Null) return new ProfileSave(ProfileSaveStatus.Saved, null);
            return p.ValueKind == JsonValueKind.String && ProfileLink.Normalize(p.GetString()) is { } link
                ? new ProfileSave(ProfileSaveStatus.Saved, link)
                : null;
        }
        if (ok.ValueKind != JsonValueKind.False) return null;
        return (status, Str(root, "reason")) switch
        {
            (400, "invalid") => new ProfileSave(ProfileSaveStatus.Invalid, null),
            (401, "signed-out") => new ProfileSave(ProfileSaveStatus.SignedOut, null),
            _ => null,
        };
    }) ?? new ProfileSave(ProfileSaveStatus.Offline, null);

    /// <summary>The most bytes of a notes answer.</summary>
    public const int MaxNotesBytes = 2 * 1024 * 1024;

    /// <summary>
    /// The notes request: 200 <c>{"ok":true,"notes":[...]}</c> gives the notes of each kind in the server's
    /// order; a note that breaks a field rule (<see cref="Note"/>) is left out, and so is every note of a kind after its
    /// first <see cref="NoteRules.MaxPerKind"/>. Null for any failure (another status, not ok, no notes array, not JSON,
    /// over <see cref="MaxNotesBytes"/>).
    /// </summary>
    public static NoteList? Notes(int status, ReadOnlySpan<byte> body)
    {
        if (status != 200) return null;
        return Read(body, MaxNotesBytes, root =>
        {
            if (!root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True) return null;
            if (!root.TryGetProperty("notes", out var notes) || notes.ValueKind != JsonValueKind.Array) return null;
            var roadmap = new List<NoteItem>();
            var murkoff = new List<NoteItem>();
            foreach (var item in notes.EnumerateArray())
            {
                if (Note(item) is not { } note) continue;
                var list = note.Kind == NoteKind.Roadmap ? roadmap : murkoff;
                if (list.Count < NoteRules.MaxPerKind) list.Add(note);
            }
            return new NoteList(roadmap.ToArray(), murkoff.ToArray());
        });
    }


    static readonly Regex DatePattern = new(@"^[0-9]{4}-[0-9]{2}-[0-9]{2}\z", RegexOptions.CultureInvariant);

    /// <summary>
    /// One note of the wire shape (<c>{id, kind, title, titleEn, text, textEn, state, who, source, date}</c>), or null when it
    /// breaks a rule of G5 (<see cref="NoteRules"/>): every string field is normalised first (CRLF and CR to LF, trimmed;
    /// an optional field that is absent, null or empty is null), then checked for its kind: a roadmap item needs a title
    /// and a state (<c>planned</c>, <c>doing</c>), its text may be empty, and it has no who, source or date; a Murkoff note
    /// needs a text, who and a date (<c>YYYY-MM-DD</c>, a real day in 2000-2099) and has no title or state. A field of the
    /// wrong JSON type, a lone surrogate or a refused character drops the note; nothing throws.
    /// </summary>
    internal static NoteItem? Note(JsonElement item)
    {
        try
        {
            if (item.ValueKind != JsonValueKind.Object || Whole(item, "id", 1, int.MaxValue) is not { } id) return null;
            switch (Str(item, "kind"))
            {
                case "roadmap":
                    if (!Field(item, "title", NoteRules.MaxTitle, false, out var title) || title is null) return null;
                    if (!Field(item, "titleEn", NoteRules.MaxTitle, false, out var titleEn)) return null;
                    if (!Field(item, "text", NoteRules.MaxRoadmapText, false, out var roadText)) return null;
                    if (!Field(item, "textEn", NoteRules.MaxRoadmapText, false, out var roadTextEn)) return null;
                    NoteState? state = Str(item, "state") switch { "planned" => NoteState.Planned, "doing" => NoteState.Doing, _ => null };
                    if (state is null || !Absent(item, "who") || !Absent(item, "source") || !Absent(item, "date")) return null;
                    return new NoteItem(id, NoteKind.Roadmap, title, titleEn, roadText ?? "", roadTextEn, state, null, null, null);
                case "murkoff":
                    if (!Field(item, "text", NoteRules.MaxMurkoffText, true, out var text) || text is null) return null;
                    if (!Field(item, "textEn", NoteRules.MaxMurkoffText, true, out var textEn)) return null;
                    if (!Field(item, "who", NoteRules.MaxWho, false, out var who) || who is null) return null;
                    if (!Field(item, "source", NoteRules.MaxSource, false, out var source)) return null;
                    if (!Field(item, "date", 10, false, out var day) || Day(day) is not { } date) return null;
                    if (!Absent(item, "title") || !Absent(item, "titleEn") || !Absent(item, "state")) return null;
                    return new NoteItem(id, NoteKind.Murkoff, null, null, text, textEn, null, who, source, date);
                default:
                    return null;
            }
        }
        catch (InvalidOperationException)
        {
            // A string with a lone surrogate escape cannot be read: that note goes, the others stay.
            return null;
        }
    }

    // A string field after normalising (NoteRules.Normalize): absent, JSON null or empty after it is null (true); otherwise
    // at most max UTF-16 units of clean text (true with the value); a value of another JSON type or a broken rule is false.
    static bool Field(JsonElement item, string name, int max, bool multiLine, out string? value)
    {
        value = null;
        if (!item.TryGetProperty(name, out var p) || p.ValueKind == JsonValueKind.Null) return true;
        if (p.ValueKind != JsonValueKind.String) return false;
        var text = NoteRules.Normalize(p.GetString()!);
        if (text.Length == 0) return true;
        if (text.Length > max || !NoteRules.IsClean(text, multiLine)) return false;
        value = text;
        return true;
    }

    // A field the note's kind does not have: absent, null or empty (after normalising) only.
    static bool Absent(JsonElement item, string name) => Field(item, name, 0, false, out _);

    // YYYY-MM-DD of a real day in 2000-2099, or null.
    static DateOnly? Day(string? text) =>
        text is not null && DatePattern.IsMatch(text)
        && DateOnly.TryParseExact(text, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day)
        && day.Year is >= 2000 and <= 2099 ? day : null;

    // A whole JSON number (no fraction, no exponent), or null.
    static long? Int(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt64(out var value) ? value : null;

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

    internal static byte[] Write(Action<Utf8JsonWriter> fields)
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
