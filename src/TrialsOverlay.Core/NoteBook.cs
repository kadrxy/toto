using System.Text;

namespace TrialsOverlay.Core;

/// <summary>
/// The player's own notes, one per trial (ids compare without case). Every view reads <see cref="Text"/> and writes with <see cref="Set"/>,
/// which saves through the function it was given (notes.json). The notes stay on this PC.
/// </summary>
public sealed class NoteBook
{
    /// <summary>The most characters (UTF-16 units) of a note.</summary>
    public const int MaxLength = 4000;

    readonly Dictionary<string, TrialNote> _notes = new(StringComparer.OrdinalIgnoreCase);
    readonly Func<IEnumerable<TrialNote>, string?> _save;
    readonly Func<DateTimeOffset> _now;
    NoteStart? _start; // until a save works
    // A plain accessor (single-threaded use): a field-like event would pull in System.Threading, which Core may not reference.
    Action<string>? _changed;

    /// <param name="notes">The saved notes; of two for one trial the later one counts.</param>
    /// <param name="save">Writes all notes; null on success, else the error to show.</param>
    /// <param name="now">The clock (tests); the system's when null.</param>
    public NoteBook(IEnumerable<TrialNote> notes, Func<IEnumerable<TrialNote>, string?> save, Func<DateTimeOffset>? now = null)
    {
        foreach (var note in notes)
            if (!_notes.TryGetValue(note.Trial, out var other) || other.SavedAt <= note.SavedAt) _notes[note.Trial] = note;
        _save = save;
        _now = now ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>The notes the app's start found, and what is to be said about their file (<see cref="Notice"/>).</summary>
    public NoteBook(NoteStart start, Func<IEnumerable<TrialNote>, string?> save, Func<DateTimeOffset>? now = null) : this(start.Notes, save, now) => _start = start;

    /// <summary>Raised with the trial's id after its note changed, and with an empty id when only <see cref="Problem"/> did.</summary>
    public event Action<string>? Changed { add => _changed += value; remove => _changed -= value; }

    /// <summary>The trials that have a note, in no order.</summary>
    public IReadOnlyCollection<string> Trials => _notes.Keys;

    /// <summary>Why the notes could not be saved the last time, or null: every note is kept for this session then.</summary>
    public string? Problem { get; private set; }

    /// <summary>
    /// What the player has to know of the file as the start found it, in the active language: it could not be read, or was broken and is kept
    /// under another name. Null when all was well, and once a save has worked.
    /// </summary>
    public string? Notice =>
        _start is { Unread: true } ? WindowText.DataLocked : _start?.Aside is { } name ? WindowText.BrokenFile(name) : null;

    /// <summary>The trial's note, or an empty text.</summary>
    public string Text(string trialId) => _notes.TryGetValue(trialId, out var note) ? note.Text : "";

    /// <summary>When the trial's note was saved, or null without one.</summary>
    public DateTimeOffset? SavedAt(string trialId) => _notes.TryGetValue(trialId, out var note) ? note.SavedAt : null;

    /// <summary>
    /// Keeps <paramref name="text"/> (<see cref="Clean"/>) as the trial's note and saves; an empty one takes the note away. The same text again
    /// saves nothing. Null on success, else the error to show: the note is kept for this session then, and the next call saves again. A trial
    /// no note can be kept for (<see cref="IsTrialId"/>) is an error of its own, which leaves the other notes and <see cref="Problem"/> alone.
    /// </summary>
    public string? Set(string trialId, string text)
    {
        if (!IsTrialId(trialId)) return WindowText.NoteTrialUnfit;
        var clean = Clean(text);
        if (clean == Text(trialId)) return Retry();
        if (clean.Length == 0) _notes.Remove(trialId);
        else _notes[trialId] = new TrialNote(trialId, clean, _now().ToUniversalTime());
        var error = Save();
        _changed?.Invoke(trialId);
        return error;
    }

    /// <summary>Saves again when the last save failed; null when all is saved, else the error to show.</summary>
    public string? Retry()
    {
        if (Problem is null) return null;
        var before = Problem;
        if (Save() != before) _changed?.Invoke("");
        return Problem;
    }

    string? Save()
    {
        Problem = _save(_notes.Values);
        if (Problem is null) _start = null;
        return Problem;
    }

    /// <summary>
    /// An id a note can be kept under: 1 to 64 characters, none of them a control character. The game's are letters, digits and underscores
    /// today, but the log gives whatever it writes there, and a trial the app does not know has its note too.
    /// </summary>
    public static bool IsTrialId(string id) => id.Length is >= 1 and <= 64 && !id.Any(char.IsControl);

    /// <summary>
    /// The text as it is stored: line ends are <c>\n</c>, no other control characters but the tab and no half characters, at most
    /// <see cref="MaxLength"/> long (never cut inside a character); white space alone is an empty text.
    /// </summary>
    public static string Clean(string text)
    {
        var kept = new StringBuilder(Math.Min(text.Length, MaxLength));
        for (var i = 0; i < text.Length && kept.Length < MaxLength; i++)
        {
            var c = text[i];
            if (c == '\r')
            {
                kept.Append('\n');
                if (i + 1 < text.Length && text[i + 1] == '\n') i++;
            }
            else if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                if (kept.Length + 2 > MaxLength) break;
                kept.Append(c).Append(text[++i]);
            }
            else if (!char.IsSurrogate(c) && (!char.IsControl(c) || c is '\n' or '\t'))
            {
                kept.Append(c);
            }
        }
        var result = kept.ToString();
        return string.IsNullOrWhiteSpace(result) ? "" : result;
    }
}
