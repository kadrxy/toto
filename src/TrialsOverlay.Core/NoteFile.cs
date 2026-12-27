using System.Buffers;
using System.Globalization;
using System.Text.Json;

namespace TrialsOverlay.Core;

/// <summary>One saved note: the trial's id, its text (<see cref="NoteBook.Clean"/>, never empty) and when it was saved (UTC).</summary>
public sealed record TrialNote(string Trial, string Text, DateTimeOffset SavedAt);

/// <summary>notes.json: the player's own notes, one per trial.</summary>
public static class NoteFile
{
    public const int MaxBytes = 4 * 1024 * 1024;

    const string FormatName = "trials-overlay-notes";
    const string SavedAtFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    public static byte[] Serialize(IEnumerable<TrialNote> notes)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteString("format", FormatName);
            w.WriteNumber("version", 1);
            w.WriteStartArray("notes");
            foreach (var note in notes.OrderBy(n => n.Trial, StringComparer.OrdinalIgnoreCase))
            {
                w.WriteStartObject();
                w.WriteString("trial", note.Trial);
                w.WriteString("text", note.Text);
                w.WriteString("savedAt", note.SavedAt.UtcDateTime.ToString(SavedAtFormat, CultureInfo.InvariantCulture));
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>
    /// The notes, or null when the file is not one of ours (too big, not UTF-8, not JSON, another format or version). A note without a
    /// usable trial id or text is left out; one without a readable time counts as saved <paramref name="now"/>. Never throws.
    /// </summary>
    public static IReadOnlyList<TrialNote>? Parse(ReadOnlySpan<byte> bytes, DateTimeOffset now)
    {
        if (bytes.Length > MaxBytes) return null;
        // One leading BOM is skipped (editors add it).
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) bytes = bytes[3..];
        if (!System.Text.Unicode.Utf8.IsValid(bytes)) return null;
        try
        {
            using var doc = JsonDocument.Parse(bytes.ToArray(), new JsonDocumentOptions { MaxDepth = 8, AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || Str(root, "format") != FormatName) return null;
            if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var v) || v != 1) return null;
            if (!root.TryGetProperty("notes", out var notes) || notes.ValueKind != JsonValueKind.Array) return null;
            var result = new List<TrialNote>();
            foreach (var item in notes.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Object && Str(item, "trial") is { } trial && NoteBook.IsTrialId(trial)
                    && Str(item, "text") is { } raw && NoteBook.Clean(raw) is { Length: > 0 } text)
                    result.Add(new TrialNote(trial, text, Time(Str(item, "savedAt")) ?? now));
            return result;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    static string? Str(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    static DateTimeOffset? Time(string? text) =>
        DateTimeOffset.TryParseExact(text, SavedAtFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at) ? at : null;
}
