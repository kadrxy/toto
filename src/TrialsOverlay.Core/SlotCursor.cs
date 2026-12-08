namespace TrialsOverlay.Core;

/// <summary>
/// The cursor of a code entered into a fixed number of slots (the murder machines, the Beguile monitors): what each
/// slot holds, which slot is active, and the entry rules every such input shares. A null slot is empty, so
/// <typeparamref name="T"/> must be a nullable type (<c>int?</c>, <c>string?</c>, a record).
/// <see cref="Put"/> fills the active slot and, once that slot is complete, moves to the next incomplete slot, wrapping
/// round, and stays when none is left. <see cref="Backspace"/> clears the active slot when it holds something, otherwise
/// the last filled slot before it (never wrapping), and makes that slot active. Pure: no UI.
/// </summary>
public sealed class SlotCursor<T>
{
    readonly T?[] values;
    readonly Func<T?, bool> complete;

    /// <param name="count">The number of slots (at least one).</param>
    /// <param name="isComplete">When a slot counts as complete (default: it is not empty). A slot can hold a part of its value and still be incomplete.</param>
    public SlotCursor(int count, Func<T?, bool>? isComplete = null)
    {
        if (default(T) is not null) throw new ArgumentException("The slot type must be nullable: null is the empty slot.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        values = new T?[count];
        complete = isComplete ?? (value => value is not null);
    }

    public int Count => values.Length;

    /// <summary>The slot the next <see cref="Put"/> fills.</summary>
    public int Active { get; private set; }

    /// <summary>A copy of the slots; null is empty.</summary>
    public IReadOnlyList<T?> Values => values.ToArray();

    /// <summary>Every slot is complete.</summary>
    public bool IsComplete => values.All(complete);

    /// <summary>Sets the active slot; when that slot is now complete, moves to the next incomplete one (wrapping), staying when there is none.</summary>
    public void Put(T value)
    {
        values[Active] = value;
        if (!complete(value)) return;
        for (var step = 1; step < values.Length; step++)
        {
            var next = (Active + step) % values.Length;
            if (!complete(values[next])) { Active = next; return; }
        }
    }

    /// <summary>
    /// Clears the active slot when it holds something, else the last filled slot before it (the active slot is usually
    /// empty right after a <see cref="Put"/>), and makes the cleared slot active. False when there was nothing to clear.
    /// </summary>
    public bool Backspace()
    {
        var target = Active;
        while (target >= 0 && values[target] is null) target--;
        if (target < 0) return false;
        values[target] = default;
        Active = target;
        return true;
    }

    /// <summary>Makes slot <paramref name="index"/> active; an index out of range is ignored.</summary>
    public void Select(int index)
    {
        if (index >= 0 && index < values.Length) Active = index;
    }

    /// <summary>Makes the first incomplete slot active, or the first slot when all are complete. Changes no slot.</summary>
    public void SelectFirstIncomplete()
    {
        var first = Array.FindIndex(values, value => !complete(value));
        Active = first < 0 ? 0 : first;
    }

    /// <summary>
    /// Replaces every slot (null empties them all) and makes the first incomplete slot active, or the first slot when
    /// all are complete. True when a slot's value changed.
    /// </summary>
    public bool Load(IReadOnlyList<T?>? loaded)
    {
        if (loaded is not null && loaded.Count != values.Length)
            throw new ArgumentException($"Expected {values.Length} values, got {loaded.Count}.", nameof(loaded));
        var changed = false;
        for (var i = 0; i < values.Length; i++)
        {
            var value = loaded is null ? default : loaded[i];
            if (!EqualityComparer<T?>.Default.Equals(values[i], value)) changed = true;
            values[i] = value;
        }
        SelectFirstIncomplete();
        return changed;
    }
}
