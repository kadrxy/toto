namespace TrialsOverlay.Core;

/// <summary>One person on the Katkı verenler board: the rank (1 = the most codes) and the server's entry.</summary>
public sealed record RankedContributor(int Rank, Contributor Entry);

/// <summary>
/// The Katkı verenler block of Emeği geçenler (spec E): the podium (the first three, drawn in the order 2-1-3; fewer
/// people: only those), the ranked list from #4, the totals, and the list's column count for a page width (4 at the
/// 1120 design width, up to 6 on a wider page). The order is the server's (most codes first, ties by name), never re-sorted.
/// </summary>
public sealed class ContributorBoard
{
    /// <summary>One ranked-list tile: a quarter of the 900 px column at the design width, less the gaps.</summary>
    public const double TileWidth = 219;
    public const double TileGap = 8;
    /// <summary>The least room the list leaves on each side of the page.</summary>
    public const double MinSideMargin = 100;
    public const int MinColumns = 4;
    public const int MaxColumns = 6;

    static readonly int[] PodiumRanks = { 2, 1, 3 };

    ContributorBoard(IReadOnlyList<RankedContributor> podium, IReadOnlyList<RankedContributor> rest, int people, int codes)
    {
        Podium = podium;
        Rest = rest;
        People = people;
        Codes = codes;
    }

    /// <summary>The podium in drawing order (#2, #1, #3), only the ranks that exist.</summary>
    public IReadOnlyList<RankedContributor> Podium { get; }

    /// <summary>Everyone from #4 on, in rank order.</summary>
    public IReadOnlyList<RankedContributor> Rest { get; }

    /// <summary>The number of people on the board.</summary>
    public int People { get; }

    /// <summary>Their codes added up (capped at <see cref="int.MaxValue"/>).</summary>
    public int Codes { get; }

    /// <summary>True when nobody is on the board: the page hides the whole block.</summary>
    public bool IsEmpty => People == 0;

    /// <summary>The board of <paramref name="list"/> as the server sent it.</summary>
    public static ContributorBoard For(IReadOnlyList<Contributor> list)
    {
        var podium = new List<RankedContributor>();
        foreach (var rank in PodiumRanks)
            if (rank <= list.Count) podium.Add(new RankedContributor(rank, list[rank - 1]));
        var rest = new List<RankedContributor>();
        for (var i = PodiumRanks.Length; i < list.Count; i++) rest.Add(new RankedContributor(i + 1, list[i]));
        long codes = 0;
        foreach (var entry in list) codes += Math.Max(0, entry.Count);
        return new ContributorBoard(podium, rest, list.Count, (int)Math.Min(codes, int.MaxValue));
    }

    /// <summary>
    /// The ranked list's column count for a page <paramref name="pageWidth"/> wide: as many tiles as fit with
    /// <see cref="MinSideMargin"/> on each side, from <see cref="MinColumns"/> to <see cref="MaxColumns"/>; a width that
    /// is not a finite number gives <see cref="MinColumns"/>.
    /// </summary>
    public static int Columns(double pageWidth)
    {
        if (!double.IsFinite(pageWidth)) return MinColumns;
        var fit = Math.Floor((pageWidth - 2 * MinSideMargin + TileGap) / (TileWidth + TileGap));
        return (int)Math.Clamp(fit, MinColumns, MaxColumns);
    }

    /// <summary>The ranked list's width with <paramref name="columns"/> columns (900 for 4).</summary>
    public static double ListWidth(int columns) => columns * TileWidth + (columns - 1) * TileGap;
}
