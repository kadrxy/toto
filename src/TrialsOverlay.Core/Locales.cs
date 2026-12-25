using System.Globalization;

namespace TrialsOverlay.Core;

/// <summary>The ten UI languages (the locale ids of the community translations), their own names and cultures.</summary>
public static class Locales
{
    public const string English = "en-US";
    public const string Turkish = "tr-TR";

    const string Arabic = "ar-SA";

    /// <summary>Every language, in picker order.</summary>
    public static IReadOnlyList<string> All { get; } =
        [Turkish, English, "it-IT", "zh-CN", "ru-RU", "fr-FR", "de-DE", "es-ES", "pl-PL", Arabic];

    /// <summary>The language's name written in that language; an unknown id gives the id.</summary>
    public static string NativeName(string id) => id switch
    {
        Turkish => "Türkçe",
        English => "English",
        "it-IT" => "Italiano",
        "zh-CN" => "中文",
        "ru-RU" => "Русский",
        "fr-FR" => "Français",
        "de-DE" => "Deutsch",
        "es-ES" => "Español",
        "pl-PL" => "Polski",
        Arabic => "العربية",
        _ => id,
    };

    /// <summary>The id itself when it is exactly (ordinal) one of <see cref="All"/>, else null.</summary>
    public static string? Canonical(string? id) => All.FirstOrDefault(known => string.Equals(known, id, StringComparison.Ordinal));

    /// <summary>The language for a Windows UI culture name, matched on the language part (<c>zh-TW</c> gives <c>zh-CN</c>), else English.</summary>
    public static string ForUiCulture(string? cultureName)
    {
        if (string.IsNullOrEmpty(cultureName)) return English;
        var language = LanguagePart(cultureName);
        foreach (var id in All)
            if (LanguagePart(id).Equals(language, StringComparison.OrdinalIgnoreCase)) return id;
        return English;
    }

    public static bool IsRightToLeft(string id) => id == Arabic;

    /// <summary>
    /// A writable culture that ignores the user's regional overrides, so a customised date or number format never changes
    /// the output. Arabic uses the Gregorian calendar (no Hijri years). An id outside <see cref="All"/> gives English's culture.
    /// </summary>
    public static CultureInfo Culture(string id)
    {
        var culture = new CultureInfo(Canonical(id) ?? English, useUserOverride: false);
        if (id == Arabic) culture.DateTimeFormat.Calendar = new GregorianCalendar();
        // Shown dates carry no invisible direction marks (Arabic's date separator is a right-to-left mark and a slash):
        // the slash of a DateFormat is shown as written, and the text flow decides the direction.
        var format = culture.DateTimeFormat;
        format.DateSeparator = WithoutFormatCharacters(format.DateSeparator);
        format.TimeSeparator = WithoutFormatCharacters(format.TimeSeparator);
        return culture;
    }

    /// <summary>A date as <paramref name="culture"/> writes it (its short date) without invisible format characters: Arabic's
    /// short-date pattern itself holds right-to-left marks, which the bundled fonts draw as boxes. Shown left to right, like all data.</summary>
    public static string ShortDate(DateOnly date, CultureInfo culture) => WithoutFormatCharacters(date.ToString("d", culture));

    /// <summary>The text without its invisible format characters (Unicode category Format: direction and letter marks),
    /// which the bundled fonts draw as boxes.</summary>
    internal static string WithoutFormatCharacters(string text) =>
        string.Concat(text.Where(c => char.GetUnicodeCategory(c) != UnicodeCategory.Format));

    static ReadOnlySpan<char> LanguagePart(string name)
    {
        var dash = name.IndexOf('-');
        return name.AsSpan(0, dash < 0 ? name.Length : dash);
    }
}
