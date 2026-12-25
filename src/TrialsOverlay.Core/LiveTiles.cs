namespace TrialsOverlay.Core;

/// <summary>The rules of the live view's two small tiles: the difficulty meter and the ping bars.</summary>
public static class LiveTiles
{
    /// <summary>How many segments (and bars) a tile draws.</summary>
    public const int Segments = 4;

    /// <summary>Filled segments of the difficulty meter: Easy 1, Normal 2, Hard 3, Insane 4, anything else 0.</summary>
    public static int Level(string? logDifficulty) => logDifficulty switch
    {
        "Easy" => 1,
        "Normal" => 2,
        "Hard" => 3,
        "Insane" => 4,
        _ => 0,
    };

    /// <summary>Lit bars of the ping tile: under 60 ms 4, under 100 ms 3, under 150 ms 2, else 1; no (or a negative) ping 0.</summary>
    public static int Bars(int? pingMs) => pingMs switch
    {
        null or < 0 => 0,
        < 60 => 4,
        < 100 => 3,
        < 150 => 2,
        _ => 1,
    };
}
