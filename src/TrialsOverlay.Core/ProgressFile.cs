using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace TrialsOverlay.Core;

/// <summary>
/// progress.json: <see cref="ProgressState"/> as <c>{ "format": "trials-overlay-progress", "version": 1, … }</c>. <see cref="Parse"/> is
/// total: anything that is not such a file gives <see cref="ProgressState.Empty"/>, a value out of its bounds its default.
/// </summary>
public static class ProgressFile
{
    public const int MaxBytes = 128 * 1024;

    /// <summary>The most kinds of trials kept: every trial in every difficulty, in both programs, fits.</summary>
    public const int MaxRuns = 600;

    const string FormatName = "trials-overlay-progress";
    const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fff";

    public static string Serialize(ProgressState s)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteString("format", FormatName);
            w.WriteNumber("version", 1);
            w.WriteNumber("prestige", s.Prestige);
            w.WriteNumber("level", s.Level);
            w.WriteNumber("xp", s.Xp);
            w.WriteNumber("tokens", s.Tokens);
            w.WriteNumber("eventTokens", s.EventTokens);
            w.WriteBoolean("useEvents", s.UseEvents);
            w.WriteNumber("goal", s.Goal);
            WriteTime(w, "levelAt", s.LevelAt);
            WriteTime(w, "lastRun", s.LastRun);
            w.WriteNumber("lastGain", s.LastGain);
            w.WriteBoolean("unsure", s.Unsure);
            if (s.PickTrial is { } pick) w.WriteString("trial", pick);
            w.WriteString("difficulty", s.PickDifficulty);
            w.WriteBoolean("escalation", s.PickEscalation);
            w.WriteBoolean("manual", s.Manual);
            w.WriteNumber("manualXp", s.ManualXp);
            w.WriteNumber("rebirths", s.Rebirths);
            w.WriteNumber("rebirthMinutes", Math.Round(s.RebirthMinutes, 2));
            w.WriteBoolean("historyRead", s.HistoryRead);
            w.WriteStartArray("runs");
            foreach (var r in s.Runs.Take(MaxRuns))
            {
                w.WriteStartObject();
                w.WriteString("trial", r.TrialId);
                w.WriteString("difficulty", r.Difficulty);
                w.WriteBoolean("escalation", r.Escalation);
                w.WriteNumber("count", r.Count);
                w.WriteNumber("completion", r.Completion);
                w.WriteNumber("grade", r.Grade);
                w.WriteNumber("performance", r.Performance);
                w.WriteNumber("bonus", r.Bonus);
                w.WriteNumber("timed", r.Timed);
                w.WriteNumber("minutes", Math.Round(r.Minutes, 2));
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    static void WriteTime(Utf8JsonWriter w, string name, DateTime? at)
    {
        if (at is { } time) w.WriteString(name, time.ToString(TimeFormat, CultureInfo.InvariantCulture));
    }

    public static ProgressState Parse(string? text)
    {
        if (text is null || text.Length > MaxBytes) return ProgressState.Empty;
        if (text.Length > 0 && text[0] == (char)0xFEFF) text = text[1..];
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 4 });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || Text(root, "format") != FormatName || Whole(root, "version", 0, 9) != 1) return ProgressState.Empty;
            return Read(root);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException or FormatException) { return ProgressState.Empty; }
    }

    static ProgressState Read(JsonElement root)
    {
        var level = (int)Whole(root, "level", 0, XpRules.MaxLevel);
        var runs = ImmutableList.CreateBuilder<TrialRuns>();
        if (root.TryGetProperty("runs", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var item in list.EnumerateArray())
                if (runs.Count < MaxRuns && item.ValueKind == JsonValueKind.Object && ReadRuns(item) is { } r && !runs.Any(x => x.Is(r.TrialId, r.Difficulty, r.Escalation)))
                    runs.Add(r);
        var goal = (int)Whole(root, "goal", 2, XpRules.MaxLevel);
        return new ProgressState
        {
            Prestige = (int)Whole(root, "prestige", 0, 999),
            Level = level,
            Xp = level is 0 or XpRules.MaxLevel ? 0 : (int)Whole(root, "xp", 0, XpRules.Need(level) - 1),
            Tokens = (int)Whole(root, "tokens", 0, XpRules.MaxTokens),
            EventTokens = (int)Whole(root, "eventTokens", 0, XpRules.MaxEventTokens),
            UseEvents = !(root.TryGetProperty("useEvents", out var use) && use.ValueKind == JsonValueKind.False),
            Goal = goal == 0 ? XpRules.MaxLevel : goal,
            LevelAt = Time(root, "levelAt"),
            LastRun = Time(root, "lastRun"),
            LastGain = (int)Whole(root, "lastGain", 0, 99999),
            Unsure = Flag(root, "unsure"),
            PickTrial = Trial(root),
            PickDifficulty = Difficulty(root) ?? ProgressState.Empty.PickDifficulty,
            PickEscalation = Flag(root, "escalation"),
            Manual = Flag(root, "manual"),
            ManualXp = (int)Whole(root, "manualXp", 0, 99999),
            Rebirths = (int)Whole(root, "rebirths", 0, 1_000_000),
            RebirthMinutes = Number(root, "rebirthMinutes"),
            HistoryRead = Flag(root, "historyRead"),
            Runs = runs.ToImmutable(),
        };
    }

    static TrialRuns? ReadRuns(JsonElement item)
    {
        const long most = 1_000_000_000_000;
        if (Trial(item) is not { } trial || Difficulty(item) is not { } difficulty) return null;
        var count = (int)Whole(item, "count", 0, 1_000_000);
        var timed = (int)Whole(item, "timed", 0, count);
        return count == 0 ? null : new TrialRuns(trial, difficulty, Flag(item, "escalation"), count, Whole(item, "completion", 0, most),
            Whole(item, "grade", 0, most), Whole(item, "performance", 0, most), Whole(item, "bonus", 0, most), timed, timed == 0 ? 0 : Number(item, "minutes"));
    }

    // A trial id as the log writes it; only what the rules can count.
    static string? Trial(JsonElement e) =>
        Text(e, "trial") is { Length: > 0 and <= 32 } id && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') && XpRules.IsMain(id) is not null ? id : null;

    static string? Difficulty(JsonElement e) => Text(e, "difficulty") is "Easy" or "Normal" or "Hard" or "Insane" ? Text(e, "difficulty") : null;

    static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static bool Flag(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    // A whole number in its bounds, else 0.
    static long Whole(JsonElement e, string name, long least, long most) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) && n >= least && n <= most ? n : 0;

    static double Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var n) && n is >= 0 and < 1e9 ? n : 0;

    static DateTime? Time(JsonElement e, string name) =>
        Text(e, name) is { } text && DateTime.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : null;
}
