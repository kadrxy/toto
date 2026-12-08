using System.Runtime.CompilerServices;

namespace TrialsOverlay.Core.Tests;

/// <summary>
/// Every test starts in Turkish, built from the repo's own <c>locales/</c> files the way the app builds it. Tests that
/// switch the language run in the <c>Language</c> collection and put the previous table back.
/// </summary>
internal static class TestLanguage
{
    /// <summary>The repo's <c>locales/</c> folder (read only).</summary>
    public static string LocalesFolder => Path.Combine(SafetyGuardTests.RepoRoot(), "locales");

    /// <summary>The parsed <c>locales/&lt;id&gt;.json</c>, or null when it is missing or invalid.</summary>
    public static LocaleData? Load(string id)
    {
        var path = Path.Combine(LocalesFolder, id + ".json");
        return File.Exists(path) ? LocaleFile.Parse(File.ReadAllBytes(path)) : null;
    }

#pragma warning disable CA2255 // A test assembly, not a library: the language must be set before any test reads a string.
    [ModuleInitializer]
    internal static void UseTurkish() =>
        Strings.Use(StringTable.Build(Locales.Turkish, Load(Locales.Turkish), Load(Locales.English)));
#pragma warning restore CA2255
}
