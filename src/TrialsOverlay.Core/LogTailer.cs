using System.Text;

namespace TrialsOverlay.Core;

/// <summary>CaughtUp is true when the poll read less than the per-poll cap (or nothing new), so the end of the file was reached.</summary>
public sealed record TailResult(bool Rotated, IReadOnlyList<string> Lines, bool CaughtUp);

/// <summary>
/// Reads new complete lines from a log file the game is still writing. The file is opened
/// read-only with every share flag for each poll and closed again, so it never blocks the
/// game (including its rename-on-start rotation). Rotation is detected by a shrunk file or
/// a changed header.
/// </summary>
public sealed class LogTailer
{
    const int HeaderSize = 64;
    const int MaxReadBytes = 4 * 1024 * 1024;
    static readonly UTF8Encoding Utf8 = new(false);
    static readonly TailResult Nothing = new(false, Array.Empty<string>(), false);

    readonly string path;
    readonly int step;
    long offset;
    byte[] header = [];
    readonly List<byte> pending = [];
    bool nextIsFirstLine = true;

    /// <param name="path">The log.</param>
    /// <param name="step">The most bytes one <see cref="Poll"/> reads.</param>
    public LogTailer(string path, int step = MaxReadBytes)
    {
        this.path = path;
        this.step = Math.Clamp(step, HeaderSize, MaxReadBytes);
    }

    /// <summary>True after a poll that opened the file, false after one that found no file (or folder); other IO errors keep the last value.</summary>
    public bool FileFound { get; private set; }

    /// <summary>
    /// Opens the log without ever obstructing the game: read-only, sharing read, write and delete,
    /// so the game can keep appending and rename the file while this handle is open.
    /// </summary>
    internal static FileStream OpenShared(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    /// <summary>
    /// Returns the complete lines added since the previous poll (at most about 4 MiB of new bytes per
    /// call; the rest follows on the next poll). Never throws for IO reasons: on failure it returns
    /// no lines and keeps its state. Not thread-safe; call from one thread at a time.
    /// </summary>
    public TailResult Poll()
    {
        try
        {
            var result = PollCore();
            FileFound = true;
            return result;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            FileFound = false;
            return Nothing;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Nothing;
        }
    }

    TailResult PollCore()
    {
        byte[] prefix;
        byte[] data;
        long newOffset;
        bool rotated;
        bool caughtUp;

        // The handle lives only for this block; state is committed after it succeeds.
        using (var fs = OpenShared(path))
        {
            long length = fs.Length;

            prefix = new byte[(int)Math.Min(HeaderSize, length)];
            fs.Position = 0;
            int prefixRead = ReadFully(fs, prefix);
            if (prefixRead < prefix.Length) prefix = prefix[..prefixRead];

            rotated = offset > 0 && (length < offset || PrefixDiffers(header, prefix));
            long start = rotated ? 0 : offset;

            long want = Math.Min(length - start, step);
            data = new byte[Math.Max(want, 0)];
            fs.Position = start;
            int got = ReadFully(fs, data);
            if (got < data.Length) data = data[..got];
            newOffset = start + got;
            caughtUp = got < step;
        }

        if (rotated)
        {
            pending.Clear();
            nextIsFirstLine = true;
        }
        offset = newOffset;
        header = prefix;

        var lines = new List<string>();
        ExtractLines(data, lines);
        return new TailResult(rotated, lines, caughtUp);
    }

    static bool PrefixDiffers(byte[] stored, byte[] current)
    {
        int n = Math.Min(stored.Length, current.Length);
        return !stored.AsSpan(0, n).SequenceEqual(current.AsSpan(0, n));
    }

    static int ReadFully(Stream s, byte[] buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = s.Read(buffer, total, buffer.Length - total);
            if (n <= 0) break;
            total += n;
        }
        return total;
    }

    void ExtractLines(ReadOnlySpan<byte> data, List<string> lines)
    {
        int start = 0;
        while (true)
        {
            int nl = data[start..].IndexOf((byte)0x0A);
            if (nl < 0) break;
            pending.AddRange(data.Slice(start, nl).ToArray());
            lines.Add(Decode());
            pending.Clear();
            start += nl + 1;
        }
        pending.AddRange(data[start..].ToArray());
    }

    const char ByteOrderMark = (char)0xFEFF;

    string Decode()
    {
        if (pending.Count > 0 && pending[^1] == 0x0D) pending.RemoveAt(pending.Count - 1);
        var text = Utf8.GetString(pending.ToArray());
        if (nextIsFirstLine)
        {
            nextIsFirstLine = false;
            if (text.Length > 0 && text[0] == ByteOrderMark) text = text[1..];
        }
        return text;
    }
}
