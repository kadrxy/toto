namespace TrialsOverlay.App;

/// <summary>A code entry control: it holds a partial code until it is complete and valid.</summary>
public interface ICodeInput
{
    /// <summary>The finished code, or null until the input is complete and valid.</summary>
    string? Code { get; }

    /// <summary>
    /// What the input holds as a draft text (<see cref="TrialsOverlay.Core.CodeDraft"/>), partial parts included; null
    /// when it holds nothing.
    /// </summary>
    string? Draft { get; }

    /// <summary>Fires whenever the content of the input changes.</summary>
    event EventHandler? Changed;

    /// <summary>Fills the input from a stored code (null = empty).</summary>
    void Load(string? code);

    /// <summary>
    /// Fills the input from a draft text; null or a text that does not parse empties it. The cursor (and Win the
    /// Truth's shown round) go where <see cref="Load"/> puts them. <see cref="Changed"/> fires only on a real change.
    /// </summary>
    void LoadDraft(string? draft);

    void Clear();

    /// <summary>Returns true when the key was consumed.</summary>
    bool HandleKey(System.Windows.Input.Key key);
}
