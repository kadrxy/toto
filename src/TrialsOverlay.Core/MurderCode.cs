namespace TrialsOverlay.Core;

public static class MurderCode
{
    public static bool TryParse(string? text, out int[] digits)
    {
        digits = Array.Empty<int>();
        var t = text?.Trim();
        if (t is null || t.Length != 3) return false;
        var result = new int[3];
        for (var i = 0; i < 3; i++)
        {
            if (t[i] < '0' || t[i] > '9') return false;
            result[i] = t[i] - '0';
        }
        digits = result;
        return true;
    }

    public static string Format(IReadOnlyList<int> digits) => string.Concat(digits);
}
