using System.Buffers;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>
/// The signed-in session kept in session.bin (protected by the App with DPAPI): the token, the random device id made at
/// the first login, the user and the time of the last ok answer from the server (for the offline grace).
/// </summary>
public sealed record SessionData(string Token, string DeviceId, OnlineUser User, DateTime LastOkUtc, int Consent = SessionData.ProfileConsent)
{
    /// <summary>Signed in under the 1.2.0 consent text (no game profile id); a session.bin without a consent field.</summary>
    public const int LegacyConsent = 1;

    /// <summary>Signed in under the 1.3.0 text, which names the game profile id.</summary>
    public const int ProfileConsent = 2;

    /// <summary>The game profile id may be sent to the server.</summary>
    public bool SharesProfile => Consent >= ProfileConsent;


    /// <summary>When the window locks for an account that is not in the app's Discord server; null: it is in there, or nobody said yet. Kept
    /// so that it holds without the server too.</summary>
    public DateTime? JoinBy { get; init; }

    /// <summary>Clamped to 1..1000, the range <see cref="SessionFile.Parse"/> accepts.</summary>
    public SessionData WithConsent(int consent) => this with { Consent = Math.Clamp(consent, 1, 1000) };

    static readonly Regex DevicePattern = new(@"^[A-Za-z0-9-]{8,64}\z", RegexOptions.CultureInvariant);
    static readonly Regex TokenPattern = new(@"^[A-Za-z0-9_-]{32,256}\z", RegexOptions.CultureInvariant);

    /// <summary>A new random device id (a GUID, 36 characters).</summary>
    public static string NewDeviceId() => Guid.NewGuid().ToString("D", CultureInfo.InvariantCulture);

    /// <summary>8-64 characters of <c>[A-Za-z0-9-]</c> (the server's rule).</summary>
    public static bool IsDeviceId(string? id) => id is not null && DevicePattern.IsMatch(id);

    internal static bool IsToken(string? token) => token is not null && TokenPattern.IsMatch(token);

    public SessionData WithLastOk(DateTime utc) => this with { LastOkUtc = utc };

    // The token never reaches a log or a debugger view through ToString.
    bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append("Token = ***, DeviceId = ").Append(DeviceId).Append(", User = ").Append(User).Append(", LastOkUtc = ").Append(LastOkUtc.ToString("O", CultureInfo.InvariantCulture));
        return true;
    }
}

public static class SessionFile
{
    public const int MaxBytes = 16384;

    const string FormatName = "trials-overlay-session";

    public static byte[] Serialize(SessionData s)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteString("format", FormatName);
            w.WriteNumber("version", 1);
            w.WriteString("token", s.Token);
            w.WriteString("device", s.DeviceId);
            w.WriteStartObject("user");
            w.WriteString("id", s.User.Id);
            w.WriteString("name", s.User.Name);
            w.WriteEndObject();
            w.WriteString("lastOk", DateTime.SpecifyKind(s.LastOkUtc, DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture));
            w.WriteNumber("consent", s.Consent);
            if (s.JoinBy is { } by) w.WriteString("joinBy", DateTime.SpecifyKind(by, DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture));
            w.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>Total: anything wrong (format, version, a missing or invalid field) gives null (no session).</summary>
    public static SessionData? Parse(ReadOnlySpan<byte> bytes) => OnlineJson.Read<SessionData?>(bytes, MaxBytes, root =>
    {
        if (OnlineJson.Str(root, "format") != FormatName) return null;
        if (!root.TryGetProperty("version", out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var n) || n != 1) return null;
        var token = OnlineJson.Str(root, "token");
        var device = OnlineJson.Str(root, "device");
        if (!SessionData.IsToken(token) || !SessionData.IsDeviceId(device)) return null;
        if (!root.TryGetProperty("user", out var u) || u.ValueKind != JsonValueKind.Object) return null;
        if (OnlineUser.Create(OnlineJson.Str(u, "id"), OnlineJson.Str(u, "name")) is not { } user) return null;
        if (!DateTime.TryParse(OnlineJson.Str(root, "lastOk"), CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var lastOk)) return null;
        var consent = SessionData.LegacyConsent;
        if (root.TryGetProperty("consent", out var c))
        {
            if (c.ValueKind != JsonValueKind.Number || !c.TryGetInt32(out consent) || consent < 1 || consent > 1000) return null;
        }
        DateTime? joinBy = null;
        if (root.TryGetProperty("joinBy", out var j))
        {
            if (j.ValueKind != JsonValueKind.String || !DateTime.TryParse(j.GetString(), CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var by)) return null;
            joinBy = DateTime.SpecifyKind(by, DateTimeKind.Utc);
        }
       return new SessionData(token!, device!, user, DateTime.SpecifyKind(lastOk, DateTimeKind.Utc), consent) { JoinBy = joinBy };
    });
}
