using System.Buffers;
using System.Text.Json;

namespace TrialsOverlay.Core;

public static class SettingsFile
{
    public const int MaxBytes = 65536;

    const string FormatName = "trials-overlay-settings";
    const string CursorGame = "game";
    const string CursorSystem = "system";

    public static byte[] Serialize(AppSettings settings)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteString("format", FormatName);
            w.WriteNumber("version", 1);
            w.WriteNumber("design", (int)settings.Design);
            if (settings.Language is { } language) w.WriteString("language", language);
            w.WriteString("cursor", settings.Cursor == CursorChoice.System ? CursorSystem : CursorGame);
            w.WriteBoolean("island", settings.Island);
            w.WriteBoolean("islandInfo", settings.IslandInfo);
            w.WriteString("islandDesign", DesignName(settings.IslandDesign));
            w.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>
    /// Total: unreadable bytes or a wrong format or version give <see cref="AppSettings.Default"/>; otherwise a field
    /// that is missing or invalid takes its own default and the others are kept.
    /// </summary>
    public static AppSettings Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MaxBytes) return AppSettings.Default;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) bytes = bytes[3..];
        if (!System.Text.Unicode.Utf8.IsValid(bytes)) return AppSettings.Default;
        try { return ParseValid(bytes); }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return AppSettings.Default; }
    }

    static AppSettings ParseValid(ReadOnlySpan<byte> bytes)
    {
        using var doc = JsonDocument.Parse(bytes.ToArray(), new JsonDocumentOptions { MaxDepth = 4 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return AppSettings.Default;
        if (!root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String || format.GetString() != FormatName) return AppSettings.Default;
        if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var v) || v != 1) return AppSettings.Default;
        return new AppSettings(ReadDesign(root), ReadLanguage(root), ReadCursor(root), ReadIsland(root), ReadIslandInfo(root), ReadIslandDesign(root));
    }

    static DesignId ReadDesign(JsonElement root) =>
        root.TryGetProperty("design", out var design) && design.ValueKind == JsonValueKind.Number && design.TryGetInt32(out var d)
            && Designs.All.Contains((DesignId)d) ? (DesignId)d : Designs.Default;

    /// <summary>One of the ten locale ids, exactly; null (follow Windows) otherwise.</summary>
    static string? ReadLanguage(JsonElement root) =>
        root.TryGetProperty("language", out var language) && language.ValueKind == JsonValueKind.String
            ? Locales.Canonical(language.GetString()) : null;

    static CursorChoice ReadCursor(JsonElement root) =>
        root.TryGetProperty("cursor", out var cursor) && cursor.ValueKind == JsonValueKind.String && cursor.GetString() == CursorSystem
            ? CursorChoice.System : CursorChoice.Game;

    /// <summary>A JSON bool; anything else (missing, a string, a number, null) is off.</summary>
    static bool ReadIsland(JsonElement root) =>
        root.TryGetProperty("island", out var island) && island.ValueKind == JsonValueKind.True;

    /// <summary>A JSON bool; anything else (missing, a string, a number, null) is off.</summary>
    static bool ReadIslandInfo(JsonElement root) =>
        root.TryGetProperty("islandInfo", out var info) && info.ValueKind == JsonValueKind.True;

    static string DesignName(IslandDesign design) => design switch
    {
        IslandDesign.Strip => "strip",
        IslandDesign.Dossier => "dossier",
        IslandDesign.Capsule => "capsule",
        _ => "classic",
    };

    /// <summary>One of the four lower-case names, exactly; Classic for anything else (missing, another case, a number, null).</summary>
    static IslandDesign ReadIslandDesign(JsonElement root) =>
        root.TryGetProperty("islandDesign", out var design) && design.ValueKind == JsonValueKind.String ? design.GetString() switch
        {
            "strip" => IslandDesign.Strip,
            "dossier" => IslandDesign.Dossier,
            "capsule" => IslandDesign.Capsule,
            _ => IslandDesign.Classic,
        } : IslandDesign.Classic;
}
