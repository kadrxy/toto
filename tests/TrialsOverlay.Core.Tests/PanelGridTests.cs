using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class PanelGridTests
{
    const HudAnchor S = HudAnchor.Start, C = HudAnchor.Center, E = HudAnchor.End;

    static readonly HudAnchor[] Anchors = [S, C, E];

    static PanelLine[] L(PanelGrid grid) => grid.Lines.ToArray();

    [Fact]
    public void Of_SixAtFour_TwoRows() =>
        Assert.Equal([new PanelLine(0, 0, 4), new PanelLine(1, 4, 2)], L(PanelGrid.Of(6, 4, PanelFlow.Rows, S, S)));

    [Fact]
    public void Of_BottomAnchor_FirstRowNearestBottom() =>
        Assert.Equal([new PanelLine(1, 4, 2), new PanelLine(0, 0, 4)], L(PanelGrid.Of(6, 4, PanelFlow.Rows, S, E)));

    [Fact]
    public void Of_Columns_FillTopToBottom()
    {
        var grid = PanelGrid.Of(6, 4, PanelFlow.Columns, S, S);
        Assert.True(grid.Columns);
        Assert.Equal([new PanelLine(0, 0, 4), new PanelLine(1, 4, 2)], L(grid));
        Assert.Equal((1, 1), grid.CellAt(5));
    }

    [Fact]
    public void Of_ColumnsRightAnchor_FirstColumnNearestRight() =>
        Assert.Equal([new PanelLine(1, 4, 2), new PanelLine(0, 0, 4)], L(PanelGrid.Of(6, 4, PanelFlow.Columns, E, S)));

    [Fact]
    public void Of_ColumnsCentre_FillsFromTheLeft() =>
        Assert.Equal([new PanelLine(0, 0, 4), new PanelLine(1, 4, 2)], L(PanelGrid.Of(6, 4, PanelFlow.Columns, C, E)));

    [Theory]
    [InlineData(HudAnchor.Start, HudAnchor.Start)]
    [InlineData(HudAnchor.Start, HudAnchor.Center)]
    [InlineData(HudAnchor.Start, HudAnchor.End)]
    [InlineData(HudAnchor.Center, HudAnchor.Start)]
    [InlineData(HudAnchor.Center, HudAnchor.Center)]
    [InlineData(HudAnchor.Center, HudAnchor.End)]
    [InlineData(HudAnchor.End, HudAnchor.Start)]
    [InlineData(HudAnchor.End, HudAnchor.Center)]
    [InlineData(HudAnchor.End, HudAnchor.End)]
    public void LineAlign_RowsFollowHorizontal_ColumnsFollowVertical(HudAnchor horizontal, HudAnchor vertical)
    {
        Assert.Equal(horizontal, PanelGrid.Of(6, 4, PanelFlow.Rows, horizontal, vertical).LineAlign);
        Assert.Equal(vertical, PanelGrid.Of(6, 4, PanelFlow.Columns, horizontal, vertical).LineAlign);
    }

    [Fact]
    public void Of_Seventeen_FifteenAndPlusTwo()
    {
        var grid = PanelGrid.Of(17, 4, PanelFlow.Rows, S, S);
        Assert.Equal(16, grid.Shown);
        Assert.Equal(2, grid.Plus);
        Assert.Equal(0, PanelGrid.Of(16, 4, PanelFlow.Rows, S, S).Plus);
        Assert.Equal(16, PanelGrid.Of(16, 4, PanelFlow.Rows, S, S).Shown);
        Assert.Equal(25, PanelGrid.Of(40, 4, PanelFlow.Rows, S, S).Plus);
    }

    [Fact]
    public void Of_SixteenAtOne_SixteenLines() =>
        Assert.Equal(16, PanelGrid.Of(16, 1, PanelFlow.Rows, S, S).Lines.Count);

    [Fact]
    public void Of_PerRowEight_TwoLines() =>
        Assert.Equal([new PanelLine(0, 0, 8), new PanelLine(1, 8, 8)], L(PanelGrid.Of(16, 8, PanelFlow.Rows, S, S)));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(9, 8)]
    [InlineData(int.MaxValue, 8)]
    public void Of_PerRowOutOfRange_Clamps(int perRow, int expected) =>
        Assert.Equal(expected, PanelGrid.Of(6, perRow, PanelFlow.Rows, S, S).PerRow);

    [Fact]
    public void Of_UnknownFlow_IsRows()
    {
        var grid = PanelGrid.Of(6, 4, PanelFlow.Rows, S, E);
        var unknown = PanelGrid.Of(6, 4, (PanelFlow)7, S, E);
        Assert.False(unknown.Columns);
        Assert.Equal(L(grid), L(unknown));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Of_Empty_NoLines(int count)
    {
        var grid = PanelGrid.Of(count, 4, PanelFlow.Rows, S, S);
        Assert.Equal(0, grid.Shown);
        Assert.Empty(grid.Lines);
    }

    [Fact]
    public void CellAt_OutOfRange_Throws()
    {
        var grid = PanelGrid.Of(6, 4, PanelFlow.Rows, S, S);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.CellAt(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.CellAt(grid.Shown));
    }

    [Fact]
    public void Lines_CoverEveryCellOnce_AllShapes()
    {
        foreach (var flow in new[] { PanelFlow.Rows, PanelFlow.Columns })
            foreach (var h in Anchors)
                foreach (var v in Anchors)
                    for (var perRow = 1; perRow <= 8; perRow++)
                        for (var count = 1; count <= 20; count++)
                        {
                            var grid = PanelGrid.Of(count, perRow, flow, h, v);
                            var ordered = grid.Lines.OrderBy(line => line.Number).ToArray();
                            var next = 0;
                            for (var i = 0; i < ordered.Length; i++)
                            {
                                Assert.Equal(i, ordered[i].Number);
                                Assert.Equal(next, ordered[i].First);
                                if (i < ordered.Length - 1) Assert.Equal(perRow, ordered[i].Count);
                                else Assert.InRange(ordered[i].Count, 1, perRow);
                                for (var slot = 0; slot < ordered[i].Count; slot++)
                                    Assert.Equal((i, slot), grid.CellAt(ordered[i].First + slot));
                                next += ordered[i].Count;
                            }
                            Assert.Equal(grid.Shown, next);
                            Assert.Equal(Math.Min(count, PanelGrid.Capacity), grid.Shown);
                        }
    }
}
