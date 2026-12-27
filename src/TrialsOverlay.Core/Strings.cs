namespace TrialsOverlay.Core;

/// <summary>The active UI language. Swapped on the UI thread; a reference swap, so any other thread reads either table whole.</summary>
public static class Strings
{
    public static StringTable Current { get; private set; } = StringTable.EnglishOnly;

    public static void Use(StringTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        Current = table;
    }
}
