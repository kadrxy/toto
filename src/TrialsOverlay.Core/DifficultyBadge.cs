namespace TrialsOverlay.Core;

public sealed record DifficultyBadge(string Label, string Title, string Color)
{
    /// <summary>
    /// The badge of the four difficulties; null for any other id (<c>Undefined</c> too). The title is the active
    /// language's game term (else the English name), the label that title upper-cased with the language's culture.
    /// </summary>
    public static DifficultyBadge? For(string? logDifficulty)
    {
        var color = logDifficulty switch
        {
            "Easy" => "#D4E157",
            "Normal" => "#FFB300",
            "Hard" => "#F44336",
            "Insane" => "#D50000",
            _ => null,
        };
        if (color is null) return null;
        var table = Strings.Current;
        // TrialCatalog names each of the four, so the English fallback is never null here.
        var title = table.Difficulty(logDifficulty) ?? TrialCatalog.DifficultyName(logDifficulty)!;
        return new(title.ToUpper(table.Culture), title, color);
    }
}
