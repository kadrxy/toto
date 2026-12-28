using System.Collections.Immutable;
using System.Text.Json;

namespace TrialsOverlay.Core;

/// <summary>
/// Reads a <c>locales/&lt;id&gt;.json</c> file:
/// <c>{ "meta": { "language", "translators" }, "app": { ... }, "game": { "difficulties", "programs", "variators" }, "trials": { ... }, "maps": { ... }, "variators": { ... } }</c>
/// (<c>trials</c>: trial id to the trial's name in this language; <c>maps</c>: map code to the map's name, upper case; the root
/// <c>variators</c>: modifier terms the game's export lacks; all kept at the root so the game-terms import never touches them).
/// </summary>
public static class LocaleFile
{
    public const int MaxBytes = 1_048_576;

    /// <summary>
    /// Total: invalid UTF-8, bad JSON, a duplicate key anywhere, a wrong shape or more than <see cref="MaxBytes"/> bytes give null.
    /// <c>game</c>, its groups, <c>trials</c>, <c>maps</c> and the root <c>variators</c> are optional, <c>game.programs</c> and unknown
    /// members are ignored, a <c>null</c> value is skipped. A root <c>variators</c> that is not an object of strings is left out (an
    /// extra the rest of the file does not depend on).
    /// </summary>
    public static LocaleData? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MaxBytes) return null;
        // One leading UTF-8 BOM is skipped (editors add it); invalid UTF-8 never reaches the JSON reader.
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) bytes = bytes[3..];
        if (!System.Text.Unicode.Utf8.IsValid(bytes)) return null;
        try { return ParseValid(bytes); }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return null; }
    }

    static LocaleData? ParseValid(ReadOnlySpan<byte> bytes)
    {
        using var doc = JsonDocument.Parse(bytes.ToArray(), new JsonDocumentOptions { MaxDepth = 8 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || HasDuplicateKey(root)) return null;

        if (!root.TryGetProperty("meta", out var meta) || meta.ValueKind != JsonValueKind.Object) return null;
        if (!meta.TryGetProperty("language", out var language) || language.ValueKind != JsonValueKind.String) return null;
        if (!meta.TryGetProperty("translators", out var translators) || translators.ValueKind != JsonValueKind.Array) return null;
        var names = ImmutableArray.CreateBuilder<string>();
        foreach (var name in translators.EnumerateArray())
        {
            if (name.ValueKind != JsonValueKind.String) return null;
            names.Add(name.GetString()!);
        }

        if (!root.TryGetProperty("app", out var appGroup) || Group(appGroup) is not { } app) return null;

        var difficulties = ImmutableDictionary<string, string>.Empty;
        var variators = ImmutableDictionary<string, string>.Empty;
        var programs = ImmutableDictionary<string, string>.Empty;
        if (root.TryGetProperty("game", out var game))
        {
            if (game.ValueKind != JsonValueKind.Object) return null;
            if (OptionalGroup(game, "difficulties") is not { } d || OptionalGroup(game, "variators") is not { } v) return null;
            difficulties = d;
            variators = v;
            if (game.TryGetProperty("programs", out var named) && Group(named) is { } p) programs = p;
        }
        if (OptionalGroup(root, "trials") is not { } trials || OptionalGroup(root, "maps") is not { } maps) return null;
        var extraVariators = root.TryGetProperty("variators", out var extra) && Group(extra) is { } e ? e : ImmutableDictionary<string, string>.Empty;
        return new LocaleData(language.GetString()!, names.ToImmutable(), app, difficulties, variators)
        {
            Trials = trials, Maps = maps, ExtraVariators = extraVariators, Programs = programs,
        };
    }

    /// <summary>A missing group is empty; a present one must be valid.</summary>
    static ImmutableDictionary<string, string>? OptionalGroup(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var group) ? Group(group) : ImmutableDictionary<string, string>.Empty;

    /// <summary>An object of string values; a <c>null</c> value is skipped, any other kind gives null.</summary>
    static ImmutableDictionary<string, string>? Group(JsonElement group)
    {
        if (group.ValueKind != JsonValueKind.Object) return null;
        var values = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        foreach (var p in group.EnumerateObject())
        {
            if (p.Value.ValueKind == JsonValueKind.Null) continue;
            if (p.Value.ValueKind != JsonValueKind.String) return null;
            values[p.Name] = p.Value.GetString()!;
        }
        return values.ToImmutable();
    }

    // JsonDocument keeps every duplicate and TryGetProperty would silently pick one, so they are rejected up front.
    // The recursion is bounded by MaxDepth.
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
