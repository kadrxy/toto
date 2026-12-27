namespace TrialsOverlay.Core;

/// <summary>
/// What stands in a note field between the keys and the <see cref="NoteBook"/>: the text goes into the book <see cref="Pause"/> after the
/// last key (<see cref="Tick"/>), and at once when another trial is opened or <see cref="Save"/> is called.
/// </summary>
public sealed class NoteDraft
{
    /// <summary>How long after the last key a note is saved.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(500);

    readonly NoteBook _book;
    readonly Func<long> _clock;
    string? _text; // typed and not in the book yet
    long _due;
    bool _refused; // the open trial's note was not taken by the book

    /// <param name="book">The notes the field reads and writes.</param>
    /// <param name="clock">Milliseconds that only go forward (tests); the system's when null.</param>
    public NoteDraft(NoteBook book, Func<long>? clock = null)
    {
        _book = book;
        _clock = clock ?? (() => Environment.TickCount64);
    }

    /// <summary>The trial whose note is in the field, or null before the first one.</summary>
    public string? Trial { get; private set; }

    /// <summary>Whether the field holds a text the book does not have yet.</summary>
    public bool Typed => _text is not null;

    /// <summary>Whether the text in the field was saved since it was opened, with nothing typed after it.</summary>
    public bool Saved { get; private set; }

    /// <summary>Why the text in the field is not saved, in the active language, or null: the last save failed, or the trial can have no note.</summary>
    public string? Problem => _book.Problem ?? (_refused ? WindowText.NoteTrialUnfit : null);

    /// <summary>The time until the text is saved, or null when there is nothing to save.</summary>
    public TimeSpan? Left => _text is null ? null : TimeSpan.FromMilliseconds(Math.Max(0, _due - _clock()));

    /// <summary>Opens <paramref name="trialId"/>'s note and gives its text; what was typed for the one before is saved first.</summary>
    public string Open(string trialId)
    {
        Save();
        Trial = trialId;
        Saved = _refused = false;
        return _book.Text(trialId);
    }

    /// <summary>The trial's note as the book has it now: another field wrote it, and nothing is typed here.</summary>
    public string Read()
    {
        Saved = false;
        return Trial is null ? "" : _book.Text(Trial);
    }

    /// <summary>The field's text after a key; the pause starts again.</summary>
    public void Type(string text)
    {
        if (Trial is null) return;
        _text = text;
        _due = _clock() + (long)Pause.TotalMilliseconds;
        Saved = false;
    }

    /// <summary>Saves when the pause is over. True when it did.</summary>
    public bool Tick()
    {
        if (_text is null || _clock() < _due) return false;
        Save();
        return true;
    }

    /// <summary>Saves what was typed now, and tries again after a save that failed; nothing when all is saved.</summary>
    public void Save()
    {
        if (Trial is null || (_text is null && _book.Problem is null)) return;
        var typed = _text;
        // The book keeps the text even when the file cannot be written.
        _text = null;
        var error = typed is null ? _book.Retry() : _book.Set(Trial, typed);
        if (typed is not null) _refused = !NoteBook.IsTrialId(Trial);
        Saved = error is null && !_refused;
    }
}
