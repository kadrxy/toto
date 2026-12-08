using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace TrialsOverlay.Core;

/// <summary>
/// drafts.json: <c>{ "format": "trials-overlay-drafts", "version": 1, "entries": [ { "key", "draft", "at" } ] }</c>,
/// the entries newest first, <c>at</c> in UTC with milliseconds. <see cref="Parse"/> is total: anything wrong gives
/// <see cref="DraftTable.Empty"/>, a bad entry is skipped, at most <see cref="DraftTable.Max"/> are kept.
/// </summary>
public static class DraftFile
{
    /// <summary>The most the file is read (in bytes) and the longest text <see cref="Parse"/> takes (in characters).</summary>
    public const int MaxBytes = 128 * 1024;

    public const int MaxKeyLength = 80;

    /// <summary>The longest draft kept: a stored code's limit (a full four-device Win the Truth draft is about 340).</summary>
    public const int MaxDraftLength = AnswerCode.MaxLength;

    const string FormatName = "trials-overlay-drafts";
    const string AtFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    public static string Serialize(DraftTable table)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteString("format", FormatName);
            w.WriteNumber("version", 1);
            w.WriteStartArray("entries");
            foreach (var e in table.Entries)
            {
                w.WriteStartObject();
                w.WriteString("key", e.Key);
                w.WriteString("draft", e.Draft);
                w.WriteString("at", e.At.UtcDateTime.ToString(AtFormat, CultureInfo.InvariantCulture));
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    public static DraftTable Parse(string? text)
    {
        if (text is null || text.Length > MaxBytes) return DraftTable.Empty;
        // One leading byte order mark is skipped (an editor may add it).
        if (text.Length > 0 && text[0] == (char)0xFEFF) text = text[1..];
        try { return ParseValid(text); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException or FormatException) { return DraftTable.Empty; }
    }

    static DraftTable ParseValid(string text)
    {
        using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 4 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return DraftTable.Empty;
        if (!root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String || format.GetString() != FormatName) return DraftTable.Empty;
        if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var v) || v != 1) return DraftTable.Empty;
        if (!root.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array) return DraftTable.Empty;
        var found = new List<DraftEntry>();
        foreach (var item in entries.EnumerateArray())
            if (TryReadEntry(item, out var entry)) found.Add(entry);
        return DraftTable.FromEntries(found);
    }

    static bool TryReadEntry(JsonElement item, out DraftEntry entry)
    {
        entry = null!;
        if (item.ValueKind != JsonValueKind.Object) return false;
        if (!TryString(item, "key", out var key) || string.IsNullOrWhiteSpace(key) || key.Length > MaxKeyLength || key.Any(char.IsControl)) return false;
        if (!TryString(item, "draft", out var draft) || string.IsNullOrWhiteSpace(draft) || draft.Length > MaxDraftLength) return false;
        if (!TryString(item, "at", out var atText)
            || !DateTimeOffset.TryParseExact(atText, AtFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)) return false;
        entry = new DraftEntry(key, draft, at.ToLocalTime());
        return true;
    }

    static bool TryString(JsonElement obj, string name, out string value)
    {
        value = "";
        if (!obj.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.String) return false;
        value = p.GetString() ?? "";
        return true;
    }
}
