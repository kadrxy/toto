using System.Windows;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>Makes a language the active one, from the locale files next to the exe (<see cref="Art.Locale"/>).</summary>
public static class UiLanguage
{
    /// <summary>
    /// The language's file, then the English file, then the compiled English. A missing or broken file never shows a raw
    /// key: its strings come from the next step.
    /// </summary>
    public static void Use(string id) =>
        Strings.Use(StringTable.Build(id, Art.Locale(id), Art.Locale(Locales.English)));

    /// <summary>A message box's reading order in the active language: right to left and right-aligned for Arabic, else the default.</summary>
    public static MessageBoxOptions BoxOptions =>
        Strings.Current.RightToLeft ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : MessageBoxOptions.None;
}
