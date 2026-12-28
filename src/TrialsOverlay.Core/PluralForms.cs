namespace TrialsOverlay.Core;

/// <summary>The forms of a noun after a number that the ten languages need.</summary>
public enum PluralForm { One, Few, Many }

/// <summary>Which form a whole number takes (the rules of Unicode's CLDR, as far as the app's words differ by them).</summary>
public static class PluralForms
{
    /// <summary><paramref name="language"/>: the two letters of the language (<c>ru</c>).</summary>
    public static PluralForm Of(string language, int count)
    {
        var (ones, tens) = (count % 10, count % 100);
        return language switch
        {
            "ru" when ones == 1 && tens != 11 => PluralForm.One,
            "ru" when ones is >= 2 and <= 4 && tens is < 12 or > 14 => PluralForm.Few,
            "ru" => PluralForm.Many,
            "pl" when ones is >= 2 and <= 4 && tens is < 12 or > 14 => PluralForm.Few,
            "ar" when tens is >= 3 and <= 10 => PluralForm.Few,
            _ => count == 1 ? PluralForm.One : PluralForm.Many,
        };
    }
}
