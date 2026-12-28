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
            WritePlace(w, "islandPlace", settings.IslandPlace);
            WritePlace(w, "panelPlace", settings.PanelPlace);
            w.WriteBoolean("panel", settings.Panel);
            w.WriteString("theme", settings.Theme == AppTheme.Outlast ? "outlast" : "modern");
            w.WriteString("scale", ScaleName(settings.Scale));
            w.WriteString("font", FontName(settings.Font));
            w.WriteBoolean("ambient", settings.Ambient);
            w.WriteNumber("islandSize", AppSettings.IsSize(settings.IslandSize) ? settings.IslandSize : 100);
            w.WriteNumber("panelSize", AppSettings.IsSize(settings.PanelSize) ? settings.PanelSize : 100);
            w.WriteNumber("panelPerRow", AppSettings.IsPerRow(settings.PanelPerRow) ? settings.PanelPerRow : 4);
            w.WriteString("panelFlow", settings.PanelFlow == PanelFlow.Columns ? "columns" : "rows");
            var keys = settings.BoundKeys.Normalized();
            WriteChord(w, "hideKey", keys.Hide);
            WriteChord(w, "infoKey", keys.Info);
            w.WriteBoolean("background", settings.Background);
            w.WriteBoolean("startup", settings.StartWithWindows);
            w.WriteBoolean("levelPanel", settings.LevelPanel);
            w.WriteString("levelDesign", LevelDesignName(settings.LevelDesign));
            WritePlace(w, "levelPlace", settings.LevelPlace);
            w.WriteNumber("levelSize", AppSettings.IsSize(settings.LevelSize) ? settings.LevelSize : 100);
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
        return new AppSettings(ReadDesign(root), ReadLanguage(root), ReadCursor(root), ReadTrue(root, "island"), ReadTrue(root, "islandInfo"), ReadIslandDesign(root),
            ReadPlace(root, "islandPlace"), ReadPlace(root, "panelPlace"), ReadOn(root, "panel"), ReadTheme(root), ReadScale(root), ReadFont(root), ReadAmbient(root),
            ReadSize(root, "islandSize"), ReadSize(root, "panelSize"), ReadPerRow(root), ReadPanelFlow(root),
            ReadKeys(root), ReadTrue(root, "background"), ReadTrue(root, "startup"),
            ReadOn(root, "levelPanel"), ReadLevelDesign(root), ReadPlace(root, "levelPlace"), ReadSize(root, "levelSize"));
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

    /// <summary>
    /// Numbers are written with the invariant culture (a '.' decimal) whatever the current culture. A place that is not
    /// <see cref="HudPlace.IsValid"/> is left out, so the default applies on read.
    /// </summary>
    static void WritePlace(Utf8JsonWriter w, string name, HudPlace? place)
    {
        if (place is null || !place.IsValid) return;
        w.WriteStartObject(name);
        w.WriteNumber("x", place.X);
        w.WriteNumber("y", place.Y);
        w.WriteEndObject();
    }

    /// <summary>An object with numbers x and y, both in [0, 1]; null (the default place) for anything else.</summary>
    static HudPlace? ReadPlace(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.Object) return null;
        if (!p.TryGetProperty("x", out var x) || x.ValueKind != JsonValueKind.Number || !x.TryGetDouble(out var xv)) return null;
        if (!p.TryGetProperty("y", out var y) || y.ValueKind != JsonValueKind.Number || !y.TryGetDouble(out var yv)) return null;
        var place = new HudPlace(xv, yv);
        return place.IsValid ? place : null;
    }

    /// <summary>On unless the JSON value is exactly false.</summary>
    static bool ReadOn(JsonElement root, string name) => !(root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.False);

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

    static string LevelDesignName(LevelDesign design) => design switch
    {
        LevelDesign.Capsule => "capsule",
        LevelDesign.Ring => "ring",
        LevelDesign.Bar => "bar",
        LevelDesign.Paper => "paper",
        _ => "plate",
    };

    /// <summary>One of the five names exactly; Plate for anything else.</summary>
    static LevelDesign ReadLevelDesign(JsonElement root) => ReadName(root, "levelDesign") switch
    {
        "capsule" => LevelDesign.Capsule,
        "ring" => LevelDesign.Ring,
        "bar" => LevelDesign.Bar,
        "paper" => LevelDesign.Paper,
        _ => LevelDesign.Plate,
    };

    static string? ReadName(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>"outlast" exactly; Modern for anything else.</summary>
    static AppTheme ReadTheme(JsonElement root) => ReadName(root, "theme") == "outlast" ? AppTheme.Outlast : AppTheme.Modern;

    static string ScaleName(UiScale scale) => scale switch
    {
        UiScale.Percent50 => "percent50",
        UiScale.Percent75 => "percent75",
        UiScale.Percent100 => "percent100",
        UiScale.Percent125 => "percent125",
        UiScale.Percent150 => "percent150",
        _ => "auto",
    };

    static UiScale ReadScale(JsonElement root) => ReadName(root, "scale") switch
    {
        "percent50" => UiScale.Percent50,
        "percent75" => UiScale.Percent75,
        "percent100" => UiScale.Percent100,
        "percent125" => UiScale.Percent125,
        "percent150" => UiScale.Percent150,
        _ => UiScale.Auto,
    };

    static string FontName(FontChoice font) => font switch
    {
        FontChoice.SegoeUi => "segoeui",
        FontChoice.Oswald => "oswald",
        FontChoice.CourierPrime => "courierprime",
        FontChoice.SpecialElite => "specialelite",
        _ => "inter",
    };

    static FontChoice ReadFont(JsonElement root) => ReadName(root, "font") switch
    {
        "segoeui" => FontChoice.SegoeUi,
        "oswald" => FontChoice.Oswald,
        "courierprime" => FontChoice.CourierPrime,
        "specialelite" => FontChoice.SpecialElite,
        _ => FontChoice.Inter,
    };

    /// <summary>On unless the JSON value is exactly false.</summary>
    static bool ReadAmbient(JsonElement root) => !(root.TryGetProperty("ambient", out var v) && v.ValueKind == JsonValueKind.False);

    /// <summary>A JSON number that is one of <see cref="AppSettings.Sizes"/>; 100 otherwise.</summary>
    static int ReadSize(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) && AppSettings.IsSize(n) ? n : 100;

    /// <summary>A JSON number from 1 to 8; 4 otherwise.</summary>
    static int ReadPerRow(JsonElement root) =>
        root.TryGetProperty("panelPerRow", out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) && AppSettings.IsPerRow(n) ? n : 4;

    /// <summary>"columns" exactly; Rows for anything else.</summary>
    static PanelFlow ReadPanelFlow(JsonElement root) => ReadName(root, "panelFlow") == "columns" ? PanelFlow.Columns : PanelFlow.Rows;

    /// <summary>
    /// A normalized chord's text as a JSON string. Written raw so its "+" stays readable (the writer's default would escape it); the text holds only
    /// letters, digits, spaces, "?" and "+", so it needs no escaping.
    /// </summary>
    static void WriteChord(Utf8JsonWriter w, string name, KeyChord chord)
    {
        w.WritePropertyName(name);
        w.WriteRawValue("\"" + chord.Text + "\"");
    }

    /// <summary>The two chord texts (JSON strings only; anything else is read as missing); null when they read as the defaults.</summary>
    static KeyBindings? ReadKeys(JsonElement root)
    {
        var keys = KeyBindings.Read(ReadName(root, "hideKey"), ReadName(root, "infoKey"));
        return keys == KeyBindings.Default ? null : keys;
    }

    /// <summary>A JSON true turns it on; anything else (missing, a string, a number, null) is off.</summary>
    static bool ReadTrue(JsonElement root, string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
