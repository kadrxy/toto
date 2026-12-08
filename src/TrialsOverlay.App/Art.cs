using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>Loads the bundled game art, fonts and locale files from the assets folder next to the exe. Read-only.</summary>
public static class Art
{
    static readonly Dictionary<string, ImageSource?> Cache = new();
    static readonly Dictionary<string, LocaleData?> LocaleCache = new(StringComparer.Ordinal);
    static string folder = Path.Combine(AppContext.BaseDirectory, "assets");
    static string? localesFolder;
    static FontFamily? title, ui, mono, sign;

    /// <summary>The assets folder (holds art/, fonts/ and locales/). The harness may point it elsewhere.</summary>
    public static string Folder
    {
        get => folder;
        set
        {
            folder = value;
            Cache.Clear();
            LocaleCache.Clear();
            title = ui = mono = sign = null;
        }
    }

    /// <summary>The locale files' folder: <c>&lt;Folder&gt;/locales</c> unless set (the harness sets it). Setting it clears the locale cache.</summary>
    public static string LocalesFolder
    {
        get => localesFolder ?? Path.Combine(folder, "locales");
        set
        {
            localesFolder = value;
            LocaleCache.Clear();
        }
    }

    public static FontFamily TitleFont => title ??= Load("Special Elite", "Segoe UI, Microsoft YaHei UI");
    public static FontFamily UiFont => ui ??= Load("Inter", "Segoe UI, Microsoft YaHei UI");
    public static FontFamily MonoFont => mono ??= Load("Courier Prime", "Consolas, Segoe UI, Microsoft YaHei UI");
    public static FontFamily SignFont => sign ??= Load("Oswald", "Segoe UI, Microsoft YaHei UI");

    /// <summary>The art image <c>art/&lt;name&gt;.webp</c>, or null when it is missing or cannot be decoded.</summary>
    public static ImageSource? Image(string name)
    {
        if (Cache.TryGetValue(name, out var cached)) return cached;
        ImageSource? result = null;
        try
        {
            string path = Path.Combine(folder, "art", name + ".webp");
            bool png = false;
            if (!File.Exists(path))
            {
                path = Path.Combine(folder, "art", name + ".png");
                png = true;
            }
            if (File.Exists(path))
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                if (png) bmp.DecodePixelWidth = 256; // the sign PNGs are 1024 px
                bmp.UriSource = new Uri(path);
                bmp.EndInit();
                bmp.Freeze();
                result = bmp;
            }
        }
        catch (Exception)
        {
            result = null;
        }
        Cache[name] = result;
        return result;
    }

    /// <summary>
    /// The parsed <c>&lt;LocalesFolder&gt;/&lt;id&gt;.json</c> for one of the ten language ids, cached per id. Read-only,
    /// at most <see cref="LocaleFile.MaxBytes"/> + 1 bytes (so an oversized file is rejected by the parser); a missing,
    /// unreadable or invalid file, or an unknown id, gives null.
    /// </summary>
    public static LocaleData? Locale(string id)
    {
        if (Locales.Canonical(id) is not { } known) return null;
        if (LocaleCache.TryGetValue(known, out var cached)) return cached;
        LocaleData? result = null;
        try
        {
            using var stream = File.OpenRead(Path.Combine(LocalesFolder, known + ".json"));
            var buffer = new byte[LocaleFile.MaxBytes + 1];
            var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            result = LocaleFile.Parse(new ReadOnlySpan<byte>(buffer, 0, read)); // not AsSpan: System.Memory is not an App reference
        }
        catch (Exception)
        {
            result = null;
        }
        LocaleCache[known] = result;
        return result;
    }

    /// <summary>Puts the font families into <paramref name="target"/> under TitleFont, UiFont, MonoFont and SignFont.</summary>
    public static void Apply(ResourceDictionary target)
    {
        target["TitleFont"] = TitleFont;
        target["UiFont"] = UiFont;
        target["MonoFont"] = MonoFont;
        target["SignFont"] = SignFont;
    }

    static FontFamily Load(string family, string fallback)
    {
        try
        {
            string dir = Path.Combine(folder, "fonts");
            if (Directory.Exists(dir))
            {
                // A trailing separator makes the URI a folder; "#name" selects the family inside it.
                var baseUri = new Uri(Path.GetFullPath(dir) + Path.DirectorySeparatorChar);
                return new FontFamily(baseUri, "./#" + family + ", " + fallback);
            }
        }
        catch (Exception)
        {
        }
        return new FontFamily(fallback);
    }
}
