using System.Text;
using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>
/// The release signature (spec "A. Self-update", Signing): every update zip is signed offline with the release key
/// (ECDSA P-256, SHA-256, IEEE P1363 r || s, 64 bytes) over <see cref="Message"/>; the server passes the signature on
/// (<c>sig</c> in <c>/api/update</c>) and the app verifies it with the public key below before anything is staged
/// (AutoUpdater). Without a valid signature no update is accepted. The private half never leaves the owner's machine.
/// </summary>
public static class UpdateSignature
{
    /// <summary>The release key's public half as a SubjectPublicKeyInfo, base64.</summary>
    public const string PublicKeyBase64 =
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEcIdTrxWAKoU9WyeW/7FaL4I2NqCTl+wx1LpwJ6nwquJ0tCSeUhUsjTH2Vci2b4jK1F9Du15PkUgry6N3eyc6Pg==";

    /// <summary>The length of a signature (P-256 r and s, 32 bytes each).</summary>
    public const int Length = 64;

    // Canonical base64 of exactly 64 bytes: 86 characters and two padding characters, nothing else (no whitespace).
    static readonly Regex SignaturePattern = new(@"^[A-Za-z0-9+/]{86}==\z", RegexOptions.CultureInvariant);

    /// <summary>The public key (SubjectPublicKeyInfo bytes), a fresh copy on every call.</summary>
    public static byte[] PublicKey() => Convert.FromBase64String(PublicKeyBase64);

    /// <summary>
    /// The signed message: the UTF-8 bytes of <c>trials-overlay-update</c>, LF, the version as <see cref="AppVersion.ToString"/>
    /// gives it, LF, the zip's SHA-256 as 64 lowercase hex digits; no trailing newline.
    /// </summary>
    public static byte[] Message(AppVersion version, string sha256) =>
        Encoding.UTF8.GetBytes("trials-overlay-update\n" + version + "\n" + sha256.ToLowerInvariant());

    /// <summary>The 64 signature bytes of a base64 text, or null for anything else (null, whitespace, another length).</summary>
    public static byte[]? Decode(string? text)
    {
        if (text is null || !SignaturePattern.IsMatch(text)) return null;
        var bytes = Convert.FromBase64String(text);
        return bytes.Length == Length ? bytes : null;
    }
}
