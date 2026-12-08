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

/// <summary>Why a sign-in was refused: no access (release 1.3.0: the allowlist; the old <c>not-member</c> reason reads as
/// this too), cancelled on the Discord page, or anything else.</summary>
public enum LoginDenial { NoRole, Cancelled, Error }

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

public enum SessionStatus { Ok, NoRole, SignedOut, Offline }

/// <summary>The answer to <c>GET /api/session</c>. Anything but the server's own answer is <see cref="SessionStatus.Offline"/>.</summary>
public sealed record SessionResult(SessionStatus Status, OnlineUser? User, LatestRelease? Latest, string? CodesVersion)
{
    public static SessionResult Offline { get; } = new(SessionStatus.Offline, null, null, null);
}

/// <summary>The answer to <c>POST /api/contribute</c>; <see cref="Failed"/> covers the network and anything unexpected.</summary>
public enum ContributeStatus { Added, Same, Conflict, Invalid, Limit, Failed }

/// <summary>How a vote ended (spec B): counted, the code is no longer the current one (stale), there is no code for the
/// trial and seed (the server's <c>none</c>), or anything else (the network, a bad request, signed out, no role).</summary>
public enum VoteStatus { Voted, Stale, NoCode, Failed }

/// <summary>The answer to a vote (<c>POST /api/contribute</c> with <c>vote</c>); <see cref="Up"/> and <see cref="Down"/>
/// are the server's counts after a <see cref="VoteStatus.Voted"/> answer, else 0.</summary>
public sealed record VoteResult(VoteStatus Status, int Up = 0, int Down = 0)
{
    public static VoteResult Failed { get; } = new(VoteStatus.Failed);
}

/// <summary>The answer to <c>POST /api/contribute?op=withdraw</c>: <see cref="Ok"/> with how many contributions the server removed
/// (<see cref="Removed"/>), or <see cref="Failed"/> (the network, signed out, a bad request, anything unexpected).</summary>
public sealed record WithdrawResult(bool Ok, int Removed = 0)
{
    public static WithdrawResult Failed { get; } = new(false);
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
