using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>device.txt: the stable device id, one lowercase GUID ("D" format) as text.</summary>
public static class DeviceFile
{
    public const int MaxBytes = 256;

    /// <summary>The trimmed id when it is exactly a lowercase GUID in the <see cref="SessionData.NewDeviceId"/> format, else null.</summary>
    public static string? Parse(string? text)
    {
        var t = text?.Trim();
        if (string.IsNullOrEmpty(t) || t.Length != 36) return null;
        if (!Guid.TryParseExact(t, "D", out var g)) return null;
        return g.ToString("D", CultureInfo.InvariantCulture) == t ? t : null;
    }

    public static string Serialize(string id) => id;
}
