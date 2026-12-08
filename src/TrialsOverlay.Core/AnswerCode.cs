namespace TrialsOverlay.Core;

public static class AnswerCode
{
    public const int MaxLength = 400;

    public static bool IsValid(string? code) =>
        code is not null && code.Length is >= 1 and <= MaxLength && code == code.Trim() && !code.Any(char.IsControl);
}
