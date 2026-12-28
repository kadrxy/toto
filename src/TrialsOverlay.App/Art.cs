using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The widths art is decoded at where it is drawn far below its own size (<see cref="Art.Image"/>), in the picture's px. One width per
/// art, so that no art is held twice; the trial photos have two (the hero's own size, a list's) and so has the grain (design 7's desk, the
/// cursor tile). Art drawn near its full size (the page art, the desk, the newspaper, design 6's strip, the hero's photo) and art of
/// 128 px or less is asked for as it is.
/// </summary>
internal static class ArtWidths
{
    /// <summary>The dark plate (list_background_double) behind the cards, panels and keys, drawn up to 660 px wide: sharp to 150 %.</summary>
    public const int Plate = 990;


    /// <summary>The grain behind the cursor of Genel's cursor tile, drawn about 476 px wide: sharp to 150 %.</summary>
    public const int Tile = 720;

    /// <summary>A trial photo in Not defteri's list, drawn 66 px wide without its black sides: every trial has one.</summary>
    public const int ListPhoto = 132;
}

/// <summary>Loads the bundled game art, fonts, locale files and release notes from the assets folder next to the exe. Read-only.</summary>
public static class Art
{
    // The images by name and by the width they were asked at (0: the file's own, NativeWidth).
    static readonly Dictionary<(string Name, int Width), ImageSource?> Cache = new();
    // The art of the miniature being built (Miniature), null at any other time.
    static MiniatureArt? small;
    // The name of every decoded image that is still held somewhere, a miniature's too.
    static readonly ConditionalWeakTable<ImageSource, string> Names = new();
    static readonly Dictionary<string, BitmapSource?> AmbientCache = new();
    static BitmapSource? ambientGlow;
    static readonly Dictionary<string, LocaleData?> LocaleCache = new(StringComparer.Ordinal);
    static string folder = Path.Combine(AppContext.BaseDirectory, "assets");
    static string? localesFolder;
    static string? notesFolder;
    static IReadOnlyList<ReleaseNote>? releaseNotes;
    static FontFamily? title, ui, mono, sign;
    static readonly Dictionary<FontChoice, FontFamily> Choices = new();

    /// <summary>The assets folder (holds art/, fonts/, locales/ and notes/). The harness may point it elsewhere.</summary>
    public static string Folder
    {
        get => folder;
        set
        {
            folder = value;
            Cache.Clear();
            AmbientCache.Clear();
            LocaleCache.Clear();
            releaseNotes = null;
            title = ui = mono = sign = null;
            Choices.Clear();
        }
    }

    /// <summary>The image names asked for (<see cref="Image"/>) since the last <see cref="ClearImages"/> or change of <see cref="Folder"/>.</summary>
    public static IReadOnlyCollection<string> AskedImages => Cache.Keys.Select(key => key.Name).Distinct().ToList();

    /// <summary>The art name <paramref name="image"/> was decoded from (<see cref="Image"/>), or null when it is none of the bundled images.</summary>
    public static string? NameOf(ImageSource? image) => image is not null && Names.TryGetValue(image, out var name) ? name : null;

    /// <summary>The images held now with their decoded size in px, the largest first (the memory they take is width x height x 4).</summary>
    public static IReadOnlyList<(string Name, int Width, int Height)> Loaded => Cache
        .Where(held => held.Value is BitmapSource)
        .Select(held => (held.Key.Name, Image: (BitmapSource)held.Value!))
        .Select(held => (held.Name, Width: held.Image.PixelWidth, Height: held.Image.PixelHeight))
        .OrderByDescending(held => (long)held.Width * held.Height).ThenBy(held => held.Name, StringComparer.Ordinal)
        .ToList();

    /// <summary>
    /// Forgets the loaded images and ambient images (a theme switch, <see cref="ShellSetup.Rebuild"/>): the old shell's textures can be
    /// collected with it, and the new shell loads what it shows again. Fonts, locale files and notes stay.
    /// </summary>
    public static void ClearImages()
    {
        Cache.Clear();
        AmbientCache.Clear();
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

    /// <summary>The release notes' folder: <c>&lt;Folder&gt;/notes</c> unless set (the harness sets it to the repo's <c>notes/</c>). Setting
    /// it clears the cached notes.</summary>
    public static string NotesFolder
    {
        get => notesFolder ?? Path.Combine(folder, "notes");
        set
        {
            notesFolder = value;
            releaseNotes = null;
        }
    }

    public static FontFamily TitleFont => title ??= Load("Special Elite", "Segoe UI, Microsoft YaHei UI");
    public static FontFamily UiFont => ui ??= Load("Inter", "Segoe UI, Microsoft YaHei UI");
    public static FontFamily MonoFont => mono ??= Load("Courier Prime", "Consolas, Segoe UI, Microsoft YaHei UI");
    public static FontFamily SignFont => sign ??= Load("Oswald", "Segoe UI, Microsoft YaHei UI");

    // The characters a scaled face draws (Latin, Latin-1, Latin Extended-A and B, Latin Extended Additional, punctuation, currency and
    // letterlike symbols); every other script keeps today's fallback at its own size.
    const string ScaledRanges = "0000-024F,1E00-1EFF,2000-206F,20A0-20CF,2100-214F";

    /// <summary>
    /// The UI font <paramref name="choice"/> (Ayarlar > Genel > Yazı tipi), cached per choice. A face whose factor
    /// (<see cref="FontChoices.Scale"/>) is 1 is the family as the fixed fonts load it (Segoe UI from Windows); a wider face is a
    /// composite family that draws its Latin text at the factor through the face (and its fallback) and every other character in
    /// <c>Segoe UI, Microsoft YaHei UI</c> at its own size, so it is no wider than Inter at the same font size.
    /// </summary>
    public static FontFamily ChoiceFont(FontChoice choice)
    {
        if (Choices.TryGetValue(choice, out var cached)) return cached;
        var family = FontChoices.Family(choice);
        var fallback = FontChoices.Fallback(choice);
        var factor = FontChoices.Scale(choice);
        var result = !FontChoices.Bundled(choice) ? new FontFamily(family + ", " + fallback)
            : factor < 1 ? Scaled(family, fallback, factor)
            : Load(family, fallback);
        Choices[choice] = result;
        return result;
    }

    // The sign PNGs are 1024 px and are never drawn larger than this.
    const int PngWidth = 256;

    /// <summary>
    /// The art image <c>art/&lt;name&gt;.webp</c> (else <c>.png</c>), or null when it is missing or cannot be decoded. 0 asks for the file's
    /// own size (a sign PNG's: <see cref="PngWidth"/> at most); <paramref name="decodeWidth"/> px (<see cref="ArtWidths"/>) decodes it at
    /// that width and its own aspect, so that only what is drawn is held. An image is never made larger: a width at or above the file's own
    /// gives the one image of its own size. Cached per name and width.
    /// </summary>
    public static ImageSource? Image(string name, int decodeWidth = 0)
    {
        var width = Math.Max(0, decodeWidth);
        if (small is { } miniature) return miniature.Image(name, width);
        if (Cache.TryGetValue((name, width), out var cached)) return cached;
        if (width > 0 && !(NativeWidth(name) > width)) return Image(name);
        return Cache[(name, width)] = Decode(name, width);
    }

    /// <summary>
    /// The art image as <see cref="Image"/> gives it, but held by whoever draws it alone: a large photo of the open trial, one of sixty the
    /// player may walk through. One that is held already is that one.
    /// </summary>
    internal static ImageSource? Passing(string name, int decodeWidth = 0)
    {
        var width = decodeWidth > 0 && NativeWidth(name) > decodeWidth ? decodeWidth : 0;
        return Cache.TryGetValue((name, width), out var held) ? held : Decode(name, width);
    }

    /// <summary>
    /// Runs <paramref name="build"/>, which builds one of Tasarım's miniatures, with small art: an image over 256 px wide comes at a quarter
    /// of its own width, and nothing it loads enters the cache, so a page can never be handed a miniature's image. The images live as long as
    /// <paramref name="art"/>: one for the three miniatures. Only the building belongs in here, never a layout pass: that would also lay out
    /// the pages, and what they ask for then must be their own.
    /// </summary>
    internal static T Miniature<T>(MiniatureArt art, Func<T> build)
    {
        var before = small;
        small = art;
        try
        {
            return build();
        }
        finally
        {
            small = before;
        }
    }

    /// <summary>The images of Tasarım's miniatures while they are built (<see cref="Miniature"/>).</summary>
    internal sealed class MiniatureArt
    {
        // Art up to this width is taken as it is; anything wider at a quarter.
        const int Whole = 256;

        readonly Dictionary<(string Name, int Width), ImageSource?> images = new();

        internal ImageSource? Image(string name, int width)
        {
            if (images.TryGetValue((name, width), out var held)) return held;
            ImageSource? result = null;
            if (NativeWidth(name) is { } native)
                result = native > Whole ? Decode(name, Math.Min(width == 0 ? native : width, native / 4))
                    : Cache.TryGetValue((name, 0), out var cached) ? cached
                    : Decode(name, 0);
            return images[(name, width)] = result;
        }
    }

    // The width an image has when it is asked for as it is: the held one's, else read from the file's header (no pixel is decoded). Null when
    // the file is missing or is no image.
    static int? NativeWidth(string name)
    {
        if (Cache.TryGetValue((name, 0), out var held)) return (held as BitmapSource)?.PixelWidth;
        try
        {
            if (Find(name) is not { } file) return null;
            using var stream = File.OpenRead(file.Path);
            var width = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0].PixelWidth;
            return file.Png ? Math.Min(width, PngWidth) : width;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // The file of an image: the WebP, else the PNG; null when there is neither.
    static (string Path, bool Png)? Find(string name)
    {
        var path = Path.Combine(folder, "art", name + ".webp");
        if (File.Exists(path)) return (path, false);
        path = Path.Combine(folder, "art", name + ".png");
        return File.Exists(path) ? (path, true) : null;
    }

    // Reads an image at <width> px (0: its own size, a PNG at its cap); null when it is missing or cannot be decoded.
    static BitmapSource? Decode(string name, int width)
    {
        try
        {
            if (Find(name) is not { } file) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            if (width > 0) bmp.DecodePixelWidth = width;
            else if (file.Png) bmp.DecodePixelWidth = PngWidth;
            bmp.UriSource = new Uri(file.Path);
            bmp.EndInit();
            var drawn = AsDrawn(bmp);
            Names.Add(drawn, name);
            return drawn;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// The ambient light's picture of the photo <c>art/&lt;photo&gt;.webp</c> (else <c>.png</c>): the photo decoded again at 64 px wide,
    /// turned into <see cref="AmbientLight.Width"/> x <see cref="AmbientLight.Height"/> opaque pixels by <see cref="AmbientLight.Make"/>
    /// and <see cref="AmbientLight.Compose"/> and frozen. Cached per name in its own cache (emptied with the images); null, also cached,
    /// when the file is missing or cannot be decoded.
    /// </summary>
    public static BitmapSource? Ambient(string photo)
    {
        if (AmbientCache.TryGetValue(photo, out var cached)) return cached;
        BitmapSource? result = null;
        try
        {
            string path = Path.Combine(folder, "art", photo + ".webp");
            if (!File.Exists(path)) path = Path.Combine(folder, "art", photo + ".png");
            if (File.Exists(path))
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 64;
                bmp.UriSource = new Uri(path);
                bmp.EndInit();
                var bgra = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
                int width = bgra.PixelWidth, height = bgra.PixelHeight;
                var pixels = new byte[width * height * 4];
                bgra.CopyPixels(pixels, width * 4, 0);
                var light = AmbientLight.Make(new ReadOnlySpan<byte>(pixels), width, height); // not AsSpan: System.Memory is not an App reference
                result = Opaque(AmbientLight.Compose(new ReadOnlySpan<byte>(light)), AmbientLight.Width, AmbientLight.Height);
            }
        }
        catch (Exception)
        {
            result = null;
        }
        AmbientCache[photo] = result;
        return result;
    }

    /// <summary>The ambient light's picture where there is no photo: the red glow (<see cref="AmbientLight.ComposeGlow"/>), made once.</summary>
    public static BitmapSource AmbientGlow => ambientGlow ??= Opaque(AmbientLight.ComposeGlow(), AmbientLight.Width, AmbientLight.Height);

    /// <summary>
    /// <paramref name="picture"/>'s pixels, frozen, in the format WPF draws from: premultiplied, or without transparency when every pixel is
    /// opaque. WPF keeps a second copy of a picture in any other format, and of a RenderTargetBitmap, for as long as it is drawn.
    /// </summary>
    internal static BitmapSource AsDrawn(BitmapSource picture)
    {
        BitmapSource source = picture.Format == PixelFormats.Pbgra32 ? picture : new FormatConvertedBitmap(picture, PixelFormats.Pbgra32, null, 0);
        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        // A few rows at a time: one array for a page's art would leave a hole of 8 MB in the managed heap.
        var rows = Math.Clamp(StripBytes / stride, 1, height);
        var strip = new byte[rows * stride];
        Int32Rect Read(int top)
        {
            var part = new Int32Rect(0, top, width, Math.Min(rows, height - top));
            source.CopyPixels(part, strip, stride, 0);
            return part;
        }

        var opaque = true;
        for (var top = 0; opaque && top < height; top += rows)
        {
            var end = Read(top).Height * stride;
            for (var i = 3; opaque && i < end; i += 4) opaque = strip[i] == 255;
        }
        var drawn = new WriteableBitmap(width, height, picture.DpiX, picture.DpiY, opaque ? PixelFormats.Bgr32 : PixelFormats.Pbgra32, null);
        for (var top = 0; top < height; top += rows) drawn.WritePixels(Read(top), strip, stride, 0);
        drawn.Freeze();
        return drawn;
    }

    // Below the size from which .NET keeps an array in its large object heap (85 000 bytes).
    const int StripBytes = 80_000;

    /// <summary>A frozen picture of <paramref name="pixels"/>, 4 bytes each (B, G, R and one that is not read), with no transparency.</summary>
    internal static BitmapSource Opaque(byte[] pixels, int width, int height)
    {
        var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
        image.Freeze();
        return image;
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

    /// <summary>
    /// The bundled release notes, <c>&lt;NotesFolder&gt;/updates.json</c> through <see cref="TrialsOverlay.Core.ReleaseNotes.Parse"/>, read
    /// once and cached. Read-only, at most <see cref="TrialsOverlay.Core.ReleaseNotes.MaxBytes"/> + 1 bytes (so an oversized file is refused
    /// by the parser); a missing, unreadable or invalid file gives none.
    /// </summary>
    public static IReadOnlyList<ReleaseNote> ReleaseNotes()
    {
        if (releaseNotes is { } cached) return cached;
        IReadOnlyList<ReleaseNote> result;
        try
        {
            using var stream = File.OpenRead(Path.Combine(NotesFolder, "updates.json"));
            var buffer = new byte[TrialsOverlay.Core.ReleaseNotes.MaxBytes + 1];
            var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            result = TrialsOverlay.Core.ReleaseNotes.Parse(new ReadOnlySpan<byte>(buffer, 0, read)); // not AsSpan: System.Memory is not an App reference
        }
        catch (Exception)
        {
            result = Array.Empty<ReleaseNote>();
        }
        releaseNotes = result;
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

    // A composite family: the face (with its fallback) at the factor for ScaledRanges, today's fallback at its own size for the rest.
    // The face is named by the fonts folder's absolute URI (a composite in code has no base URI to resolve "./" against), its commas
    // escaped: the target is a family list split at each comma, and AbsoluteUri leaves a comma of the install path as it is. No fonts
    // folder: the fallback alone, as Load gives it.
    static FontFamily Scaled(string family, string fallback, double factor)
    {
        try
        {
            string dir = Path.Combine(folder, "fonts");
            if (Directory.Exists(dir))
            {
                var fonts = new Uri(Path.GetFullPath(dir) + Path.DirectorySeparatorChar).AbsoluteUri.Replace(",", "%2C");
                var composite = new FontFamily();
                composite.FamilyMaps.Add(new FontFamilyMap { Unicode = ScaledRanges, Target = fonts + "#" + family + ", " + fallback, Scale = factor });
                composite.FamilyMaps.Add(new FontFamilyMap { Unicode = "0000-10FFFF", Target = "Segoe UI, Microsoft YaHei UI", Scale = 1 });
                return composite;
            }
        }
        catch (Exception)
        {
        }
        return new FontFamily(fallback);
    }
}
