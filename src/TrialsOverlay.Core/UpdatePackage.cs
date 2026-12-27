namespace TrialsOverlay.Core;

/// <summary>
/// The release zip's entry check (spec "A. Self-update", staging), a pure function over the entry names and their
/// uncompressed lengths, run before anything is written. Names are normalised (<c>\</c> to <c>/</c>); every entry lies
/// under the root <see cref="Root"/>; the files are exactly <c>TrialsOverlay.exe</c> (required, once),
/// <c>server.txt</c> and <c>assets/**</c> with a file type the 1.1.0 zip ships; directory entries (a trailing <c>/</c>,
/// length 0) are allowed and skipped. No segment is empty, <c>.</c> or <c>..</c>, ends in a dot or a space, holds a
/// character Windows does not allow in a name (<c>:</c> included, so no drive or stream) or is a device name. At most
/// <see cref="MaxEntries"/> entries and <see cref="MaxTotalBytes"/> uncompressed bytes.
/// </summary>
public static class UpdatePackage
{
    /// <summary>The folder every entry lies under (the release zip holds the app folder).</summary>
    public const string Root = "TrialsOverlay/";

    /// <summary>The app's exe, the one required file.</summary>
    public const string ExeName = "TrialsOverlay.exe";

    const string AssetsFolder = "assets/";

    public const int MaxEntries = 1000;

    public const long MaxTotalBytes = 64L * 1024 * 1024;

    // The asset file types of the 1.1.0 zip (art .webp/.png, fonts .ttf with their .txt licences, locales .json); exact case.
    static readonly string[] AssetExtensions = { ".json", ".png", ".ttf", ".txt", ".webp" };

    // Windows reserves the superscript digits too (COM¹ is a device like COM1).
    static readonly string[] DeviceNames =
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    };

    /// <summary>
    /// The files to write, as paths relative to the root with <c>/</c> separators (zip order), or null when any entry
    /// breaks a rule, the exe is missing or there are too many entries or bytes.
    /// </summary>
    public static IReadOnlyList<string>? Files(IEnumerable<(string Name, long Length)> entries)
    {
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var count = 0;
        long total = 0;
        var exe = false;
        foreach (var (rawName, length) in entries)
        {
            if (++count > MaxEntries || length < 0 || length > MaxTotalBytes - total) return null;
            total += length;
            var name = rawName.Replace('\\', '/');
            if (!name.StartsWith(Root, StringComparison.Ordinal)) return null;
            var relative = name[Root.Length..];
            if (relative.Length == 0 || relative.EndsWith('/'))
            {
                // A directory entry: nothing to write, but its name must be as clean as a file's.
                if (length != 0 || (relative.Length != 0 && !SafeSegments(relative[..^1]))) return null;
                continue;
            }
            if (!IsAllowedFile(relative) || !seen.Add(relative)) return null;
            if (relative == ExeName) exe = true;
            files.Add(relative);
        }
        return exe ? files : null;
    }

    /// <summary>
    /// True when <paramref name="relative"/> (relative to the app folder, <c>/</c> separators) is a file an update may
    /// place: <c>TrialsOverlay.exe</c>, <c>server.txt</c> or <c>assets/**</c> with an allowed file type and clean segments.
    /// </summary>
    public static bool IsAllowedFile(string relative)
    {
        if (relative == ExeName || relative == ServerConfig.FileName) return true;
        if (!relative.StartsWith(AssetsFolder, StringComparison.Ordinal) || !SafeSegments(relative)) return false;
        var name = relative[(relative.LastIndexOf('/') + 1)..];
        var dot = name.LastIndexOf('.');
        return dot > 0 && AssetExtensions.Contains(name[dot..], StringComparer.Ordinal);
    }

    // Zip record signatures and sizes (APPNOTE 4.3.12, 4.3.14, 4.3.15, 4.3.16).
    const uint CentralHeaderSignature = 0x02014B50, EndSignature = 0x06054B50, Zip64EndSignature = 0x06064B50, Zip64LocatorSignature = 0x07064B50;
    const int CentralHeaderSize = 46, EndSize = 22, Zip64EndSize = 56, Zip64LocatorSize = 20, MaxCommentLength = 0xFFFF;

    /// <summary>
    /// The number of entries a zip declares, read the way <c>System.IO.Compression.ZipArchive</c> reads it, so a zip that
    /// declares more than <see cref="MaxEntries"/> is turned away before any entry object exists: the end record nearest
    /// the end within the last 22 + 65535 bytes; when it marks a Zip64 field (0xFFFF or 0xFFFFFFFF), the Zip64 end record
    /// its locator (right before it) points to. Null when no end record is found, the Zip64 record or the central
    /// directory lies outside the zip, or the central directory holds more headers than declared (ZipArchive reads every
    /// header before it compares the count).
    /// </summary>
    public static long? DeclaredEntries(ReadOnlySpan<byte> zip)
    {
        if (zip.Length < EndSize) return null;
        var end = -1;
        for (var p = zip.Length - EndSize; p >= Math.Max(0, zip.Length - EndSize - MaxCommentLength); p--)
        {
            if (U32(zip, p) != EndSignature) continue;
            end = p;
            break;
        }
        if (end < 0) return null;
        long count = U16(zip, end + 10);
        long directory = U32(zip, end + 16);
        if (U16(zip, end + 4) == 0xFFFF || count == 0xFFFF || directory == 0xFFFFFFFF)
        {
            var locator = end - Zip64LocatorSize;
            // No locator right before the end record: ZipArchive keeps the classic values.
            if (locator >= 0 && U32(zip, locator) == Zip64LocatorSignature)
            {
                var record = U64(zip, locator + 8);
                if (zip.Length < Zip64EndSize || record > (ulong)(zip.Length - Zip64EndSize) || U32(zip, (int)record) != Zip64EndSignature) return null;
                var total = U64(zip, (int)record + 32);
                var start = U64(zip, (int)record + 48);
                if (total > long.MaxValue || start > long.MaxValue) return null;
                count = (long)total;
                directory = (long)start;
            }
        }
        if (directory > zip.Length) return null;
        // Walk the central headers as ZipArchive does (until the signature stops), never past the declared count.
        long headers = 0;
        for (var p = directory; p <= zip.Length - CentralHeaderSize && U32(zip, (int)p) == CentralHeaderSignature;
             p += CentralHeaderSize + U16(zip, (int)p + 28) + U16(zip, (int)p + 30) + U16(zip, (int)p + 32))
        {
            if (++headers > count) return null;
        }
        return count;
    }

    static ushort U16(ReadOnlySpan<byte> b, int at) => System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(at, 2));
    static uint U32(ReadOnlySpan<byte> b, int at) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(at, 4));
    static ulong U64(ReadOnlySpan<byte> b, int at) => System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(b.Slice(at, 8));

    static bool SafeSegments(string path) => path.Split('/').All(SafeSegment);

    static bool SafeSegment(string segment)
    {
        if (segment.Length == 0 || segment.EndsWith('.') || segment.EndsWith(' ')) return false;
        foreach (var c in segment)
            if (c < ' ' || c == (char)0x7F || c is '<' or '>' or ':' or '"' or '|' or '?' or '*' or '/' or (char)92) return false;
        var stem = segment.Split('.')[0].TrimEnd(' ');
        return !DeviceNames.Contains(stem, StringComparer.OrdinalIgnoreCase);
    }
}
