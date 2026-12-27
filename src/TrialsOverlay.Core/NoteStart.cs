namespace TrialsOverlay.Core;

/// <summary>
/// What the app's start makes of notes.json. A file it can read gives its notes; a broken one is set aside under another name, so the next
/// save writes a new one; and one that cannot be read now is never taken for none (<see cref="Unread"/>: nothing may be written over it).
/// </summary>
/// <param name="Notes">The saved notes.</param>
/// <param name="Unread">The file is there and could not be read or set aside.</param>
/// <param name="Aside">The name a broken file was kept under, or null.</param>
public sealed record NoteStart(IReadOnlyList<TrialNote> Notes, bool Unread = false, string? Aside = null)
{
    /// <summary>How often the file is read, and the time between two tries: another program may hold it, or be writing it, for a moment.</summary>
    public const int Tries = 5;

    public static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(60);

    /// <param name="read">The file's bytes; throws as reading a file does.</param>
    /// <param name="setAside">Gives the file another name and returns it; throws as moving a file does.</param>
    /// <param name="wait">Waits for <see cref="Wait"/>.</param>
    /// <param name="now">The time a note without a readable one counts as saved at.</param>
    public static NoteStart Load(Func<byte[]> read, Func<string> setAside, Action wait, DateTimeOffset now)
    {
        for (var left = Tries - 1; ; left--)
        {
            try
            {
                if (NoteFile.Parse(read(), now) is { } notes) return new(notes);
                if (left == 0) return new([], Aside: setAside());
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                return new([]);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (left == 0) return new([], Unread: true);
            }
            wait();
        }
    }
}
