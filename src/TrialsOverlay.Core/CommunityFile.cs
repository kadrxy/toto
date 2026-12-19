using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;

namespace TrialsOverlay.Core;

/// <summary>
/// The community codes as the server last sent them, with the server's version of that answer, and what the server says
/// about them (release 1.3.0, spec B and D): the metadata of each code (<see cref="MetaFor"/>), the contributors (most
/// codes first) and the app owner's card. Codes without metadata (a cache from before 1.3.0, or a seedless code) have none of these.
/// <see cref="Version"/> is null when it is unknown (a format-1 cache): the next session check fetches the codes.
/// </summary>
public sealed record CommunityCodes(string? Version, AnswerTable Table)
{
    // Keyed like the table (AnswerTable.KeyOf), only for keys the table holds.
    ImmutableDictionary<(string Trial, string Seed, string Code), CodeMeta> MetaByKey { get; init; } =
        ImmutableDictionary<(string Trial, string Seed, string Code), CodeMeta>.Empty;

    /// <summary>Everyone with an added code, most codes first (at most <see cref="OnlineJson.MaxContributors"/>).</summary>
    public IReadOnlyList<Contributor> Contributors { get; init; } = Array.Empty<Contributor>();

    /// <summary>The app owner's card (the Emeği geçenler developer row), or null.</summary>
    public PlayerCard? Owner { get; init; }

    /// <summary>No codes, no version (an empty version reads back as no cache).</summary>
    public static CommunityCodes Empty { get; } = new("", AnswerTable.Empty);

    /// <summary>Codes with their metadata (null: none for that code); for a key given twice the last one wins, its
    /// metadata included.</summary>
    public static CommunityCodes Create(string? version, IEnumerable<(AnswerEntry Entry, CodeMeta? Meta)> entries,
        IEnumerable<Contributor>? contributors = null, PlayerCard? owner = null)
    {
        var list = entries.ToArray();
        var meta = ImmutableDictionary.CreateBuilder<(string Trial, string Seed, string Code), CodeMeta>();
        foreach (var (entry, m) in list)
        {
            var key = AnswerTable.KeyOf(entry);
            // A seedless code has no votes and no source line: it keeps no metadata, whatever the server sent.
            if (m is null || entry.IsSeedless) meta.Remove(key);
            else meta[key] = m;
        }
        return new CommunityCodes(version, AnswerTable.FromEntries(list.Select(x => x.Entry)))
        {
            MetaByKey = meta.ToImmutable(),
            Contributors = contributors?.ToArray() ?? Array.Empty<Contributor>(),
            Owner = owner,
        };
    }

    /// <summary>What the server says about the community code of (trial, seed), or null (no such code, or no metadata).</summary>
    public CodeMeta? MetaFor(string trial, string seed) => MetaByKey.TryGetValue(AnswerTable.KeyOf(trial, seed), out var m) ? m : null;

    /// <summary>These codes with <paramref name="meta"/> for (trial, seed); a key the table does not hold gives this instance.</summary>
    public CommunityCodes WithMeta(string trial, string seed, CodeMeta meta) =>
        Table.Find(trial, seed) is null ? this : this with { MetaByKey = MetaByKey.SetItem(AnswerTable.KeyOf(trial, seed), meta) };
}

/// <summary>
/// The community cache community.bin (protected by the App with DPAPI). Format 2 (release 1.3.0): the entries carry their
/// metadata in the <c>/api/codes</c> shape (by, up, down, mine, own), next to the contributors and the owner, and the
/// codes version round-trips (null: unknown). Format 1 (1.2.0, or a 1.3.0 build before format 2) reads with its codes,
/// metadata, contributors and owner but no codes version (final review I1: a 1.2.0 app stored a 1.3.0 server's version
/// next to codes it read without metadata, so that version would stop the first fetch). An empty codes version (the
/// sign-out's empty cache) and any other format read as no cache.
/// </summary>
public static class CommunityFile
{
    public const long MaxBytes = AnswerFile.MaxBytes;

    const string FormatName = "trials-overlay-community";
    const int Format = 2;
    const string SavedAtWriteFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    public static byte[] Serialize(CommunityCodes c)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteString("format", FormatName);
            w.WriteNumber("version", Format);
            if (c.Version is null) w.WriteNull("codesVersion"); else w.WriteString("codesVersion", c.Version);
            w.WriteStartArray("entries");
            foreach (var e in c.Table.Entries)
            {
                w.WriteStartObject();
                w.WriteString("trial", e.Trial);
                w.WriteString("seed", e.Seed);
                w.WriteString("code", e.Code);
                if (e.Difficulty is null) w.WriteNull("difficulty"); else w.WriteString("difficulty", e.Difficulty);
                w.WriteString("savedAt", e.SavedAt.UtcDateTime.ToString(SavedAtWriteFormat, CultureInfo.InvariantCulture));
                if (c.MetaFor(e.Trial, e.Seed) is { } meta)
                {
                    if (meta.By is { } by) WriteCard(w, "by", by);
                    w.WriteNumber("up", meta.Up);
                    w.WriteNumber("down", meta.Down);
                    if (meta.Mine != CodeVote.None) w.WriteString("mine", meta.Mine == CodeVote.Up ? "up" : "down");
                    if (meta.Own) w.WriteBoolean("own", true);
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            if (c.Contributors.Count > 0)
            {
                w.WriteStartArray("contributors");
                foreach (var person in c.Contributors)
                {
                    w.WriteStartObject();
                    WriteCardFields(w, person.Player);
                    w.WriteNumber("count", person.Count);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }
            if (c.Owner is { } owner) WriteCard(w, "owner", owner);
            w.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }

    static void WriteCard(Utf8JsonWriter w, string name, PlayerCard card)
    {
        w.WriteStartObject(name);
        WriteCardFields(w, card);
        w.WriteEndObject();
    }

    // name, then icon, prestige and level when known.
    static void WriteCardFields(Utf8JsonWriter w, PlayerCard card)
    {
        w.WriteString("name", card.Name);
        if (card.Icon is { } icon) w.WriteNumber("icon", icon);
        if (card.Prestige is { } prestige) w.WriteNumber("prestige", prestige);
        if (card.Level is { } level) w.WriteNumber("level", level);
    }

    /// <summary>Total: anything wrong gives null (no cache).</summary>
    public static CommunityCodes? Parse(ReadOnlySpan<byte> bytes) => Parse(bytes, DateTimeOffset.Now);

    public static CommunityCodes? Parse(ReadOnlySpan<byte> bytes, DateTimeOffset now) => OnlineJson.Read<CommunityCodes?>(bytes, MaxBytes, root =>
    {
        if (OnlineJson.Str(root, "format") != FormatName) return null;
        if (!root.TryGetProperty("version", out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var n) || n is not (1 or Format)) return null;
        if (!root.TryGetProperty("codesVersion", out var cv)) return null;
        string? version;
        if (cv.ValueKind == JsonValueKind.Null && n == Format) version = null;
        else if (cv.ValueKind == JsonValueKind.String && cv.GetString() is { Length: > 0 } text) version = n == Format ? text : null;
        else return null;
        return OnlineJson.Community(root, version, now);
    });
}
