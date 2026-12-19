using System.Buffers;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

public sealed record AnswerFileResult(AnswerTable? Table, int Invalid);

public static class AnswerFile
{
    public const long MaxBytes = 4 * 1024 * 1024;
    public const int MaxEntries = 100_000;

    const string FormatName = "trials-overlay-answers";
    const string SavedAtWriteFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";
    static readonly string[] SavedAtReadFormats = { "yyyy-MM-dd'T'HH:mm:sszzz", "yyyy-MM-dd'T'HH:mm:ss'Z'" };

    static readonly Regex TrialPattern = new(@"^[A-Za-z0-9_]{1,32}\z", RegexOptions.CultureInvariant);
    static readonly Regex SeedPattern = new(@"^-?[0-9]{1,12}\z", RegexOptions.CultureInvariant);

    public static byte[] Serialize(AnswerTable t)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteString("format", FormatName);
            w.WriteNumber("version", 1);
            w.WriteStartArray("entries");
            foreach (var e in t.Entries)
            {
                w.WriteStartObject();
                w.WriteString("trial", e.Trial);
                w.WriteString("seed", e.Seed);
                w.WriteString("code", e.Code);
                if (e.Difficulty is null) w.WriteNull("difficulty"); else w.WriteString("difficulty", e.Difficulty);
                w.WriteString("savedAt", e.SavedAt.UtcDateTime.ToString(SavedAtWriteFormat, CultureInfo.InvariantCulture));
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }

    public static AnswerFileResult Parse(ReadOnlySpan<byte> bytes) => Parse(bytes, DateTimeOffset.Now);

    public static AnswerFileResult Parse(ReadOnlySpan<byte> bytes, DateTimeOffset now)
    {
        var rejected = new AnswerFileResult(null, 0);
        if (bytes.Length > MaxBytes) return rejected;
        // One leading UTF-8 BOM is skipped (editors add it); invalid UTF-8 never reaches the JSON reader,
        // because GetString() would throw on it later.
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) bytes = bytes[3..];
        if (!System.Text.Unicode.Utf8.IsValid(bytes)) return rejected;
        try { return ParseValid(bytes, rejected, now); }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return rejected; }
    }

    static AnswerFileResult ParseValid(ReadOnlySpan<byte> bytes, AnswerFileResult rejected, DateTimeOffset now)
    {
        using (var doc = JsonDocument.Parse(bytes.ToArray(), new JsonDocumentOptions { MaxDepth = 8, AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return rejected;
            if (!root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String || format.GetString() != FormatName) return rejected;
            if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var v) || v != 1) return rejected;
            if (!root.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array) return rejected;
            if (entries.GetArrayLength() > MaxEntries) return rejected;

            var valid = new List<AnswerEntry>();
            var invalid = 0;
            foreach (var item in entries.EnumerateArray())
            {
                if (TryReadEntry(item, now, out var entry)) valid.Add(entry);
                else invalid++;
            }
            return new AnswerFileResult(AnswerTable.FromEntries(valid), invalid);
        }
    }

    internal static bool TryReadEntry(JsonElement item, DateTimeOffset now, out AnswerEntry entry)
    {
        entry = null!;
        if (item.ValueKind != JsonValueKind.Object) return false;
        if (!TryString(item, "trial", out var trial) || !TrialPattern.IsMatch(trial)) return false;
        if (!TryString(item, "seed", out var seed) || (seed.Length > 0 && !SeedPattern.IsMatch(seed))) return false;
        if (!TryString(item, "code", out var code) || !AnswerCode.IsValid(code)) return false;
        var savedAt = now;
        if (TryString(item, "savedAt", out var savedAtText)
            && DateTimeOffset.TryParseExact(savedAtText, SavedAtReadFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            savedAt = parsed.ToLocalTime();
        string? difficulty = null;
        if (item.TryGetProperty("difficulty", out var d))
        {
            if (d.ValueKind == JsonValueKind.String) difficulty = d.GetString();
            else if (d.ValueKind != JsonValueKind.Null) return false;
        }
        entry = new AnswerEntry(trial, seed, code, difficulty, savedAt);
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
