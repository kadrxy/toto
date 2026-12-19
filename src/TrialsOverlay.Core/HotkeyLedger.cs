namespace TrialsOverlay.Core;

/// <summary>What a registration request is, set against the keys already held.</summary>
public enum HotkeyClaim { Free, Held, Conflict }

/// <summary>
/// The id-to-key book of a hotkey registrar: an id maps to one (modifiers, key) pair. The same pair again is already held; a
/// different pair under a held id is a conflict (the registrar refuses it, it never reports it as held).
/// </summary>
public sealed class HotkeyLedger
{
    readonly Dictionary<int, (uint Modifiers, uint Key)> held = new();

    public IReadOnlyCollection<int> Ids => held.Keys;

    public HotkeyClaim Check(int id, uint modifiers, uint key) =>
        !held.TryGetValue(id, out var have) ? HotkeyClaim.Free
        : have == (modifiers, key) ? HotkeyClaim.Held : HotkeyClaim.Conflict;

    public void Add(int id, uint modifiers, uint key) => held[id] = (modifiers, key);

    public bool Remove(int id) => held.Remove(id);

    public bool Contains(int id) => held.ContainsKey(id);
}
