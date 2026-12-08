namespace TrialsOverlay.Core;

/// <summary>A move key in a list of rows.</summary>
public enum ListMove { Up, Down, PageUp, PageDown, Home, End }

/// <summary>
/// Which row of a list takes keyboard focus (the Veriler list): after a move key, when tabbing into the list, and after a
/// row was removed. Rows are counted from 0; null means no row (an empty list).
/// </summary>
public static class ListFocus
{
    /// <summary>
    /// The row <paramref name="move"/> goes to from <paramref name="current"/> in a list of <paramref name="count"/> rows,
    /// <paramref name="page"/> rows to a page (at least one), stopping at the ends. With no current row (outside the
    /// list) End goes to the last row and every other key to the first.
    /// </summary>
    public static int? Move(int current, int count, ListMove move, int page)
    {
        if (count <= 0) return null;
        var last = count - 1;
        if (current < 0 || current > last) return move == ListMove.End ? last : 0;
        page = Math.Max(1, page);
        var target = move switch
        {
            ListMove.Up => current - 1,
            ListMove.Down => current + 1,
            ListMove.PageUp => current - page,
            ListMove.PageDown => current + page,
            ListMove.Home => 0,
            _ => last,
        };
        return Math.Clamp(target, 0, last);
    }

    /// <summary>
    /// The row that takes focus after the row at <paramref name="removed"/> went, with <paramref name="countAfter"/> rows
    /// left: the row now at the same index, the new last row when the last one went; null when no row is left.
    /// </summary>
    public static int? AfterRemove(int removed, int countAfter) =>
        countAfter <= 0 ? null : Math.Clamp(removed, 0, countAfter - 1);

    /// <summary>The row tabbing into the list focuses: the remembered row while it is in the list, else the first.</summary>
    public static int? Entry(int remembered, int count) =>
        count <= 0 ? null : remembered >= 0 && remembered < count ? remembered : 0;
}
