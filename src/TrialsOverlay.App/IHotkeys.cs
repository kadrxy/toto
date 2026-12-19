namespace TrialsOverlay.App;

/// <summary>The seam over system-wide hotkeys (<c>RegisterHotKey</c>): the island registers keys through it, a test double stands in for it.</summary>
public interface IHotkeys
{
    /// <summary>Registers <paramref name="virtualKey"/> with <paramref name="modifiers"/> under <paramref name="id"/>; false when another app holds the key.</summary>
    bool Register(int id, uint modifiers, uint virtualKey);

    /// <summary>Releases the key registered under <paramref name="id"/>; does nothing for an id that is not held.</summary>
    void Unregister(int id);
}
