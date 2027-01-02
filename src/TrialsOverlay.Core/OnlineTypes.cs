using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>The signed-in Discord member: the Discord id and the display name the server chose.</summary>
public sealed record OnlineUser(string Id, string Name)
{
    public const int MaxName = 100;

    static readonly Regex IdPattern = new(@"^[A-Za-z0-9_-]{1,64}\z", RegexOptions.CultureInvariant);

    /// <summary>A valid user, or null: the id is 1-64 of <c>[A-Za-z0-9_-]</c> and the name is a string. Any name is
    /// accepted (a rejected one would waste the one-time login token): control characters are removed, the rest is
    /// trimmed and cut to <see cref="MaxName"/> characters; a name that is empty after that becomes the id.</summary>
    public static OnlineUser? Create(string? id, string? name)
    {
        if (id is null || !IdPattern.IsMatch(id) || name is null) return null;
        var n = DisplayName.Clean(name, MaxName);
        return new OnlineUser(id, n.Length == 0 ? id : n);
    }
}

/// <summary>The answer to <c>POST /api/login/start</c>: the login id to poll and the address to open in the browser.</summary>
public sealed record LoginStart(string Id, Uri Url);

public enum PollStatus { Pending, Ok, Denied, Expired }

/// <summary>Why a sign-in was refused: cancelled on the Discord page, or anything else (open access, 2026-12-22: the
/// server no longer refuses an account; an old <c>no-role</c> or <c>not-member</c> reason reads as an error).</summary>
public enum LoginDenial { Cancelled, Error }

/// <summary>The answer to <c>GET /api/login/poll</c>. <see cref="Token"/> and <see cref="User"/> are set only for
/// <see cref="PollStatus.Ok"/>, <see cref="Denial"/> only for <see cref="PollStatus.Denied"/>.</summary>
public sealed record LoginPoll(PollStatus Status, string? Token = null, OnlineUser? User = null, LoginDenial? Denial = null)
{
    // The token never reaches a log or a debugger view through ToString.
    bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append("Status = ").Append(Status).Append(", Token = ").Append(Token is null ? "null" : "***").Append(", User = ").Append(User).Append(", Denial = ").Append(Denial);
        return true;
    }
}

/// <summary>The newest release the server knows of.</summary>
public sealed record LatestRelease(AppVersion Version, string Notes);

/// <summary>How many play the game on Steam now (<see cref="Game"/>) and how many have the app open now (<see cref="App"/>); null: not
/// known. At least one of them is known.</summary>
public sealed record OnlineCounts(int? Game, int? App)
{
    /// <summary>A count outside 1 to this is not known.</summary>
    public const int Max = 10_000_000;

    /// <summary>A count in the culture's own grouping, without invisible marks.</summary>
    public static string Text(int count, System.Globalization.CultureInfo culture) => Locales.WithoutFormatCharacters(count.ToString("N0", culture));
}

public enum SessionStatus { Ok, SignedOut, Offline }

/// <summary>The prestige and level the server last read from the player's stats page.</summary>
public sealed record StatsLevel(int Prestige, int Level);

/// <summary>The announcement on the main page: a Turkish and an English text, each one line, at least one of them. Every new one has an id of its own.</summary>
public sealed record Announcement(long Id, string? Turkish, string? English)
{
    /// <summary>The longest text, in UTF-16 code units.</summary>
    public const int MaxText = 300;

    /// <summary>The Turkish text under a Turkish interface, else the English one; the one there is when the other is missing.</summary>
    public string In(bool turkish) => (turkish ? Turkish ?? English : English ?? Turkish) ?? "";
}

/// <summary>Whether the account is in the app's Discord server, and for one that is not, the seconds it has left to join (0: none).</summary>
public sealed record ServerPlace(bool Joined, int LeftSeconds = 0)
{
    /// <summary>More time than this is not believed.</summary>
    public const int MaxLeft = 366 * 24 * 3600;
}

/// <summary>The answer to <c>GET /api/session</c>. Anything but the server's own answer is <see cref="SessionStatus.Offline"/>.
/// <see cref="Profile"/>: the stored outlasttrialsstats link (<see cref="ProfileLink.Normalize"/>), or null;
/// <see cref="Online"/>: the counts of the lobby's line, or null; <see cref="Level"/>: the prestige and level last read from that page, or null;
/// <see cref="Announcement"/>: the one that stands now, or null.</summary>
public sealed record SessionResult(SessionStatus Status, OnlineUser? User, LatestRelease? Latest, string? Profile = null, OnlineCounts? Online = null,
    StatsLevel? Level = null, Announcement? Announcement = null)
{
    /// <summary>Where the account stands with the Discord server; null: not known, which locks nobody.</summary>
    public ServerPlace? Server { get; init; }

    /// <summary>The account supports the app (TOTO+).</summary>
    public bool Plus { get; init; }

    public static SessionResult Offline { get; } = new(SessionStatus.Offline, null, null);
}

/// <summary>
/// The answer to <c>GET /api/update</c> (spec "A. Self-update"): the latest release's zip, <see cref="Size"/> bytes with
/// the SHA-256 <see cref="Sha256"/> (64 lowercase hex digits) and the release <see cref="Signature"/> (base64 of the 64
/// bytes <see cref="UpdateSignature"/> verifies), served in <see cref="Chunks"/> pieces of <see cref="ChunkSize"/> bytes
/// (the last one holds the rest). <see cref="OnlineJson.UpdateInfo"/> checks every field.
/// </summary>
public sealed record UpdateInfo(AppVersion Version, long Size, string Sha256, string Signature, int ChunkSize, int Chunks)
{
    /// <summary>The largest zip the app downloads (64 MiB).</summary>
    public const long MaxSize = 64L * 1024 * 1024;

    /// <summary>The largest chunk the app accepts (8 MiB; the server sends 4 MiB).</summary>
    public const int MaxChunkSize = 8 * 1024 * 1024;

    /// <summary>The most chunks the app asks for (the server serves the indexes 0 to 999).</summary>
    public const int MaxChunks = 1000;

    /// <summary>The 64 signature bytes (a fresh copy); <see cref="OnlineJson.UpdateInfo"/> only builds an info whose
    /// <see cref="Signature"/> decodes to them.</summary>
    public byte[] SignatureBytes() => UpdateSignature.Decode(Signature) ?? Array.Empty<byte>();

    /// <summary>The exact length of chunk <paramref name="index"/>; 0 for an index outside the chunks.</summary>
    public int ChunkLength(int index) =>
        index < 0 || index >= Chunks ? 0 : (int)Math.Min(ChunkSize, Size - (long)index * ChunkSize);

    /// <summary>True when <paramref name="sha256"/> (a 32-byte digest) is this release's hash.</summary>
    public bool MatchesDigest(ReadOnlySpan<byte> sha256) =>
        sha256.Length == 32 && string.Equals(Convert.ToHexString(sha256), Sha256, StringComparison.OrdinalIgnoreCase);
}

/// <summary>How saving the profile link ended (<c>POST /api/session</c>, spec goal 7): stored (or cleared), refused as not a
/// profile link, signed out, or anything else (the network, an answer that is not the server's own).</summary>
public enum ProfileSaveStatus { Saved, Invalid, SignedOut, Offline }

/// <summary>The answer to saving the profile link: <see cref="Profile"/> is the link the server now holds (null: none) for
/// <see cref="ProfileSaveStatus.Saved"/>, else null.</summary>
public sealed record ProfileSave(ProfileSaveStatus Status, string? Profile);

/// <summary>The two kinds of server notes (spec goal 8): the roadmap (Yakında) and the Murkoff notes.</summary>
public enum NoteKind { Roadmap, Murkoff }

/// <summary>A roadmap item's state: Planlandı or Yapılıyor.</summary>
public enum NoteState { Planned, Doing }

/// <summary>
/// One server note (<see cref="OnlineJson.Note"/> checks it against <see cref="NoteRules"/>). A roadmap item has a
/// <see cref="Title"/>, a <see cref="State"/> and a one-line <see cref="Text"/> (may be empty); a Murkoff note has
/// <see cref="Who"/>, a <see cref="Date"/>, a <see cref="Text"/> that may hold line breaks and an optional
/// <see cref="Source"/>. The <c>En</c> fields are the optional English texts.
/// </summary>
public sealed record NoteItem(int Id, NoteKind Kind, string? Title, string? TitleEn, string Text, string? TextEn,
    NoteState? State, string? Who, string? Source, DateOnly? Date)
{
    /// <summary>The title to show: Turkish shows <see cref="Title"/>, every other language <see cref="TitleEn"/>, else
    /// <see cref="Title"/>.</summary>
    public string? TitleFor(bool turkish) => turkish ? Title : TitleEn ?? Title;

    /// <summary>The text to show: Turkish shows <see cref="Text"/>, every other language <see cref="TextEn"/>, else
    /// <see cref="Text"/>.</summary>
    public string TextFor(bool turkish) => turkish ? Text : TextEn ?? Text;
}

/// <summary>The server's notes, each kind in the server's order, at most
/// <see cref="NoteRules.MaxPerKind"/> each.</summary>
public sealed record NoteList(IReadOnlyList<NoteItem> Roadmap, IReadOnlyList<NoteItem> Murkoff)
{
    /// <summary>True when <paramref name="other"/> holds the same notes in the same order (the lists compare by their items; the
    /// record's own equality compares the list objects).</summary>
    public bool SameAs(NoteList? other) =>
        other is not null && Roadmap.SequenceEqual(other.Roadmap) && Murkoff.SequenceEqual(other.Murkoff)
        ;
}

/// <summary>What the profile field's text means (<see cref="OnlineFlow.ReadProfileInput"/>): empty clears the saved link,
/// a profile link is sent, anything else is refused before any request.</summary>
public enum ProfileInputKind { Clear, Invalid, Send }

/// <summary>The profile field read once: <see cref="Send"/> is <c>""</c> for a clear, the normalised link for a send.</summary>
public sealed record ProfileInput(ProfileInputKind Kind, string Send);
