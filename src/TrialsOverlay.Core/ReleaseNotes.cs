using System.Globalization;
using System.Text.Json;

namespace TrialsOverlay.Core;

/// <summary>One line of a release's notes in both languages.</summary>
public sealed record ReleaseLine(string Tr, string En)
{
    /// <summary>The line to show: Turkish shows <see cref="Tr"/>, every other language <see cref="En"/>, else <see cref="Tr"/>.</summary>
    public string For(bool turkish) => turkish || string.IsNullOrWhiteSpace(En) ? Tr : En;
}

/// <summary>One release of the bundled notes: its version text (a version or a range), its date (null until it is released) and its lines.</summary>
public sealed record ReleaseNote(string Version, DateOnly? Date, IReadOnlyList<ReleaseLine> Lines);

/// <summary>
/// Reads the bundled release notes, <c>notes/updates.json</c> (spec goal 8, Güncellemeler):
/// <c>{"releases":[{"version":s,"date":"YYYY-MM-DD"|null,"lines":[{"tr":s,"en":s}]}]}</c>, newest first.
/// </summary>
public static class ReleaseNotes
{
    public const int MaxBytes = 262144, MaxReleases = 200, MaxLines = 20, MaxLine = 300, MaxVersion = 24;

    /// <summary>
    /// Total, like <see cref="LocaleFile"/>: a leading BOM is fine; more than <see cref="MaxBytes"/> bytes, invalid UTF-8, not JSON, a
    /// duplicate key anywhere, more than 8 levels or a root that is not <c>{"releases":[...]}</c> give no releases. A release whose version
    /// (1 to <see cref="MaxVersion"/> characters, one line) or date (a real <c>YYYY-MM-DD</c> date, null or absent) is bad is skipped, so is a
    /// line without both languages (1 to <see cref="MaxLine"/> characters each, one line, <see cref="NoteRules.IsClean"/>) and a release left
    /// with no line; past <see cref="MaxLines"/> lines and <see cref="MaxReleases"/> releases the rest is left out. The file's order is kept.
    /// </summary>
    public static IReadOnlyList<ReleaseNote> Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MaxBytes) return Array.Empty<ReleaseNote>();
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) bytes = bytes[3..];
        if (!System.Text.Unicode.Utf8.IsValid(bytes)) return Array.Empty<ReleaseNote>();
        try { return ParseValid(bytes); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException) { return Array.Empty<ReleaseNote>(); }
    }

    static IReadOnlyList<ReleaseNote> ParseValid(ReadOnlySpan<byte> bytes)
    {
        using var doc = JsonDocument.Parse(bytes.ToArray(), new JsonDocumentOptions { MaxDepth = 8 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || HasDuplicateKey(root)) return Array.Empty<ReleaseNote>();
        if (!root.TryGetProperty("releases", out var releases) || releases.ValueKind != JsonValueKind.Array) return Array.Empty<ReleaseNote>();
        var result = new List<ReleaseNote>();
        foreach (var item in releases.EnumerateArray())
        {
            if (result.Count == MaxReleases) break;
            if (Release(item) is { } release) result.Add(release);
        }
        return result.ToArray();
    }

    static ReleaseNote? Release(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;
        if (!item.TryGetProperty("version", out var versionValue) || Text(versionValue, MaxVersion) is not { } version) return null;
        DateOnly? date = null;
        if (item.TryGetProperty("date", out var dateValue) && dateValue.ValueKind != JsonValueKind.Null)
        {
            if (dateValue.ValueKind != JsonValueKind.String
                || !DateOnly.TryParseExact(dateValue.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return null;
            date = day;
        }
        if (!item.TryGetProperty("lines", out var linesValue) || linesValue.ValueKind != JsonValueKind.Array) return null;
        var lines = new List<ReleaseLine>();
        foreach (var lineValue in linesValue.EnumerateArray())
        {
            if (lines.Count == MaxLines) break;
            if (lineValue.ValueKind != JsonValueKind.Object) continue;
            if (!lineValue.TryGetProperty("tr", out var tr) || Text(tr, MaxLine) is not { } turkish) continue;
            if (!lineValue.TryGetProperty("en", out var en) || Text(en, MaxLine) is not { } english) continue;
            lines.Add(new ReleaseLine(turkish, english));
        }
        return lines.Count == 0 ? null : new ReleaseNote(version, date, lines.ToArray());
    }

    // A string of 1 to max UTF-16 code units, not blank, on one line and clean (no control, bidi or lone surrogate); else null.
    static string? Text(JsonElement value, int max)
    {
        if (value.ValueKind != JsonValueKind.String) return null;
        var text = value.GetString()!;
        return text.Length <= max && !string.IsNullOrWhiteSpace(text) && NoteRules.IsClean(text, multiLine: false) ? text : null;
    }

    // JsonDocument keeps every duplicate and TryGetProperty would silently pick one, so they are rejected up front (as in
    // LocaleFile). The recursion is bounded by MaxDepth.
    static bool HasDuplicateKey(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                if (HasDuplicateKey(item)) return true;
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in element.EnumerateObject())
                if (!seen.Add(p.Name) || HasDuplicateKey(p.Value)) return true;
        }
        return false;
    }
}
