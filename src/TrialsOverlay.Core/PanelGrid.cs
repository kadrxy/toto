namespace TrialsOverlay.Core;

/// <summary>One line of the panel's grid: a row (filled by rows) or a column (filled by columns) of <paramref name="Count"/> cells from cell <paramref name="First"/>.</summary>
/// <param name="Number">The line's place in the fill order (0 is the first line filled).</param>
public readonly record struct PanelLine(int Number, int First, int Count);

/// <summary>
/// The modifier panel's grid: how many cells show, how they split into lines and in which order the lines are drawn
/// (spec 2026-12-23-ui-redesign-design.md, section 11). Lines hold <see cref="PerRow"/> cells in fill order, the last may be short.
/// </summary>
public sealed class PanelGrid
{
    /// <summary>The most cells drawn; with more modifiers the last cell reads "+N".</summary>
    public const int Capacity = 16;

    /// <summary>The fewest cells in a line.</summary>
    public const int PerRowLeast = 1;

    /// <summary>The most cells in a line.</summary>
    public const int PerRowMost = 8;

    PanelGrid(int shown, int plus, int perRow, bool columns, HudAnchor lineAlign, IReadOnlyList<PanelLine> lines)
    {
        Shown = shown;
        Plus = plus;
        PerRow = perRow;
        Columns = columns;
        LineAlign = lineAlign;
        Lines = lines;
    }

    /// <summary>The cells drawn, the "+N" cell included; at most <see cref="Capacity"/>.</summary>
    public int Shown { get; }

    /// <summary>The modifiers the "+N" cell stands for plus itself (count - 15) when there are more than <see cref="Capacity"/>, else 0.</summary>
    public int Plus { get; }

    /// <summary>Cells per line, clamped to <see cref="PerRowLeast"/> to <see cref="PerRowMost"/>.</summary>
    public int PerRow { get; }

    /// <summary>The panel fills by columns (an unknown flow is rows).</summary>
    public bool Columns { get; }

    /// <summary>Where a short line sits across the panel: horizontally for rows, vertically for columns.</summary>
    public HudAnchor LineAlign { get; }

    /// <summary>The lines in drawing order: top to bottom for rows, left to right for columns.</summary>
    public IReadOnlyList<PanelLine> Lines { get; }

    /// <summary>The line (<see cref="PanelLine.Number"/>) and the slot in it of a cell, by fill order.</summary>
    public (int Line, int Slot) CellAt(int index)
    {
        if (index < 0 || index >= Shown) throw new ArgumentOutOfRangeException(nameof(index));
        return (index / PerRow, index % PerRow);
    }

    /// <summary>
    /// The grid for <paramref name="count"/> modifiers. The drawing order is the fill order reversed for rows at a bottom anchor (the
    /// first row nearest the bottom) and for columns at a right anchor (the first column nearest the right edge); a centre anchor keeps
    /// the fill order, so columns at a centre horizontal anchor fill from the left.
    /// </summary>
    public static PanelGrid Of(int count, int perRow, PanelFlow flow, HudAnchor horizontal, HudAnchor vertical)
    {
        var columns = flow == PanelFlow.Columns;
        perRow = Math.Clamp(perRow, PerRowLeast, PerRowMost);
        var shown = Math.Clamp(count, 0, Capacity);
        var plus = count > Capacity ? count - (Capacity - 1) : 0;
        var lines = new List<PanelLine>();
        for (var first = 0; first < shown; first += perRow)
            lines.Add(new PanelLine(lines.Count, first, Math.Min(perRow, shown - first)));
        if (columns ? horizontal == HudAnchor.End : vertical == HudAnchor.End) lines.Reverse();
        return new PanelGrid(shown, plus, perRow, columns, columns ? vertical : horizontal, lines);
    }
}
