namespace TrialsOverlay.Core.Tests;

// Release 1.3.0 (spec E): the player avatar art and chip, the Katkı verenler board and the maximized window geometry.
public class CreditsCoreTests
{
    static Contributor Person(string name, int count, int? icon = null, int? prestige = null, int? level = null) =>
        new(new PlayerCard(name, icon, prestige, level), count);

    static IReadOnlyList<Contributor> People(int n) =>
        Enumerable.Range(1, n).Select(i => Person("P" + i, 100 - i)).ToList();

    [Theory]
    [InlineData(0, "player_icon_00")]
    [InlineData(5, "player_icon_05")]
    [InlineData(38, "player_icon_38")]
    [InlineData(76, "player_icon_76")]
    public void PlayerIcon_InRange_IsTheTwoDigitArt(int icon, string expected) => Assert.Equal(expected, ArtNames.PlayerIcon(icon));

    [Theory]
    [InlineData(77)]
    [InlineData(-1)]
    [InlineData(100)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void PlayerIcon_OutOfRange_IsTheGenericAvatar(int icon) => Assert.Equal(ArtNames.AvatarGeneric, ArtNames.PlayerIcon(icon));

    [Fact] public void PlayerIcon_None_IsTheGenericAvatar() => Assert.Equal("avatar_generic", ArtNames.PlayerIcon(null));

    [Fact] public void ArtNames_AvatarArt() => Assert.Equal(("avatar_generic", "tag_unlock_relapse"), (ArtNames.AvatarGeneric, ArtNames.TagUnlockRelapse));

    [Fact] public void PlayerIcon_RangeIsZeroToSeventySix() => Assert.Equal((0, 76), (ArtNames.PlayerIconFirst, ArtNames.PlayerIconLast));

    [Fact] public void Chip_NoCard_None() => Assert.Null(PlayerChip.For(null));

    [Fact] public void Chip_NoPrestigeNoLevel_None() => Assert.Null(PlayerChip.For(new PlayerCard("A", 38, null, null)));

    [Fact] public void Chip_PrestigeZeroNoLevel_None() => Assert.Null(PlayerChip.For(new PlayerCard("A", 38, 0, null)));

    [Fact] public void Chip_PrestigeAndLevel() => Assert.Equal(new PlayerChip(12, 45), PlayerChip.For(new PlayerCard("A", 38, 12, 45)));

    [Fact] public void Chip_PrestigeZero_LevelOnly() => Assert.Equal(new PlayerChip(null, 29), PlayerChip.For(new PlayerCard("A", 38, 0, 29)));

    [Fact] public void Chip_NoPrestige_LevelOnly() => Assert.Equal(new PlayerChip(null, 29), PlayerChip.For(new PlayerCard("A", null, null, 29)));

    [Fact] public void Chip_PrestigeWithoutLevel_PrestigeOnly() => Assert.Equal(new PlayerChip(7, null), PlayerChip.For(new PlayerCard("A", 2, 7, null)));

    [Fact]
    public void Board_Empty()
    {
        var board = ContributorBoard.For(Array.Empty<Contributor>());
        Assert.True(board.IsEmpty);
        Assert.Empty(board.Podium);
        Assert.Empty(board.Rest);
        Assert.Equal((0, 0), (board.People, board.Codes));
    }

    [Fact]
    public void Board_PodiumIsTwoOneThree_RestFromFour()
    {
        var list = People(6);
        var board = ContributorBoard.For(list);
        Assert.False(board.IsEmpty);
        Assert.Equal(new[] { 2, 1, 3 }, board.Podium.Select(p => p.Rank));
        Assert.Same(list[1], board.Podium[0].Entry);
        Assert.Same(list[0], board.Podium[1].Entry);
        Assert.Same(list[2], board.Podium[2].Entry);
        Assert.Equal(new[] { 4, 5, 6 }, board.Rest.Select(p => p.Rank));
        Assert.Same(list[3], board.Rest[0].Entry);
        Assert.Equal(6, board.People);
        Assert.Equal(99 + 98 + 97 + 96 + 95 + 94, board.Codes);
    }

    [Fact]
    public void Board_TwoPeople_OnlyThoseInTwoOneOrder()
    {
        var board = ContributorBoard.For(People(2));
        Assert.Equal(new[] { 2, 1 }, board.Podium.Select(p => p.Rank));
        Assert.Empty(board.Rest);
    }

    [Fact]
    public void Board_OnePerson()
    {
        var board = ContributorBoard.For(People(1));
        Assert.Equal(new[] { 1 }, board.Podium.Select(p => p.Rank));
        Assert.Empty(board.Rest);
        Assert.Equal((1, 99), (board.People, board.Codes));
    }

    [Fact]
    public void Board_KeepsTheServerOrder()
    {
        // The server sorts (most first, ties by name); the board never re-sorts.
        var list = new[] { Person("B", 3), Person("A", 3), Person("C", 9) };
        var board = ContributorBoard.For(list);
        Assert.Equal(new[] { "A", "B", "C" }, board.Podium.Select(p => p.Entry.Player.Name));
    }

    [Fact]
    public void Board_CodesSumNeverOverflows()
    {
        var board = ContributorBoard.For(new[] { Person("A", int.MaxValue), Person("B", int.MaxValue) });
        Assert.Equal(int.MaxValue, board.Codes);
    }

    [Theory]
    [InlineData(800, 4)]
    [InlineData(1120, 4)]
    [InlineData(1339.5, 5)]
    [InlineData(1340, 5)]
    [InlineData(1560, 6)]
    [InlineData(1769, 6)]
    [InlineData(4000, 6)]
    [InlineData(double.NaN, 4)]
    [InlineData(double.PositiveInfinity, 4)]
    public void Board_ColumnsFromThePageWidth(double width, int columns) => Assert.Equal(columns, ContributorBoard.Columns(width));

    [Fact] public void Board_FourColumnsAreTheMockupsNineHundred() => Assert.Equal(900, ContributorBoard.ListWidth(4));

    [Fact] public void Board_ListWidthGrowsByATileAndAGap() => Assert.Equal(900 + 219 + 8, ContributorBoard.ListWidth(5));

    [Fact]
    public void Board_ListAlwaysFitsWithItsMargins()
    {
        for (var w = 1120.0; w <= 2600; w += 7)
            Assert.True(ContributorBoard.ListWidth(ContributorBoard.Columns(w)) <= w - 2 * ContributorBoard.MinSideMargin + 1e-9, w.ToString());
    }

    [Theory]
    [InlineData(1920, 1080, 1)]
    [InlineData(1120, 720, 1)]
    [InlineData(1366, 700, 700 / 720.0)]
    [InlineData(1024, 728, 1024 / 1120.0)]
    public void Frame_NormalScale_FitsTheDesignNeverAboveOne(double w, double h, double scale) =>
        Assert.Equal(scale, ShellFrame.NormalScale(w, h), 9);

    [Theory]
    [InlineData(1920, 1032, 720 * 1920 / 1032.0)]
    [InlineData(2560, 1392, 720 * 2560 / 1392.0)]
    [InlineData(3440, 1392, 720 * 3440 / 1392.0)]
    [InlineData(1280, 984, 1120)]
    [InlineData(1024, 728, 1120)]
    [InlineData(0, 1032, 1120)]
    [InlineData(1920, 0, 1120)]
    [InlineData(double.NaN, 1032, 1120)]
    [InlineData(1920, double.PositiveInfinity, 1120)]
    public void Frame_WideWidth_IsTheAreasAspectAtLeastTheDesign(double w, double h, double expected) =>
        Assert.Equal(expected, ShellFrame.WideWidth(w, h), 9);

    [Fact]
    public void Frame_DesignSize() =>
        Assert.Equal((1120.0, 720.0, 40.0, 36.0, 684.0),
            (ShellFrame.DesignWidth, ShellFrame.DesignHeight, ShellFrame.CaptionHeight, ShellFrame.TitleHeight, ShellFrame.PageHeight));

    [Fact]
    public void Frame_ScaleFitsTheWideShellIntoTheArea()
    {
        var width = ShellFrame.WideWidth(1920, 1032);
        Assert.Equal(1032 / 720.0, ShellFrame.Scale(1920, 1032, width), 9);
        // A narrow area keeps the 1120 design and letterboxes: the width decides.
        Assert.Equal(1024 / 1120.0, ShellFrame.Scale(1024, 728, ShellFrame.WideWidth(1024, 728)), 9);
    }

    // The owner's monitor (2560 x 1440 at 100 %, taskbar 72): the page fills the area under a title bar at its design size
    // (40 DIP, not 1.9 x 40), the shell is as wide and as high as the area and its design keeps the 684 page row.
    [Fact]
    public void Frame_Maximized_1440p_ChromeAtDesignSizeAndThePageFillsTheRest()
    {
        var frame = ShellFrame.Maximized(new Edges(7, 7, 7, 7), 2560, 1368);
        var page = 1332 / 684.0;
        Assert.Equal(page, frame.Scale, 9);
        Assert.Equal(1, frame.ChromeScale, 9);
        Assert.Equal(1 / page, frame.ChromeFactor, 9);
        Assert.Equal(2560 / page, frame.DesignWidth, 9);
        Assert.Equal(684 + 36 / page, frame.DesignHeight, 9);
        Assert.Equal(2560, frame.ShellWidth, 9);
        Assert.Equal(1368, frame.ShellHeight, 9);
        Assert.Equal(7, frame.ShellTop, 9);
        Assert.Equal(7 + 40, frame.CaptionHeight, 9);
        Assert.Equal(7 + 36, frame.PageTop, 9);
        Assert.Equal(7 + 1368, frame.PageBottom, 9);
    }

    // The same 1440p monitor at 150 % (the owner's screen): the work area is 2560 x 1368 device px, so 1706.67 x 912 DIP.
    // The height decides (876 / 684), the title row keeps its 36 DIP (54 device px), the title bar its 40 DIP (60 device px), and the page ends at the area's bottom.
    [Fact]
    public void Frame_Maximized_1440pAt150Percent_ChromeAtDesignSizeAndThePageFillsTheRest()
    {
        var frame = ShellFrame.Maximized(new Edges(7, 7, 7, 7), 2560 / 1.5, 1368 / 1.5);
        var page = 876 / 684.0;
        Assert.Equal(page, frame.Scale, 9);
        Assert.Equal(1, frame.ChromeScale, 9);
        Assert.Equal(684 / 876.0, frame.ChromeFactor, 9);
        Assert.Equal(2560 / 1.5 / page, frame.DesignWidth, 9);
        Assert.Equal(684 + 36 * 684 / 876.0, frame.DesignHeight, 9);
        Assert.Equal(2560 / 1.5, frame.ShellWidth, 9);
        Assert.Equal(912, frame.ShellHeight, 9);
        Assert.Equal(7 + 40, frame.CaptionHeight, 9);
        Assert.Equal(7 + 36, frame.PageTop, 9);
        Assert.Equal(7 + 912, frame.PageBottom, 9);
    }

    [Fact]
    public void Frame_Maximized_Wide_FillsTheWholeAreaUnderADesignSizeTitleBar()
    {
        var frame = ShellFrame.Maximized(new Edges(7, 7, 7, 7), 1920, 1032);
        var page = 996 / 684.0;
        Assert.Equal(page, frame.Scale, 9);
        Assert.Equal(1, frame.ChromeScale, 9);
        Assert.Equal(1920 / page, frame.DesignWidth, 9);
        Assert.Equal(1920, frame.ShellWidth, 9);
        Assert.Equal(1032, frame.ShellHeight, 9);
        Assert.Equal(7 + 40, frame.CaptionHeight, 9);
        Assert.Equal(7 + 1032, frame.PageBottom, 9);
    }

    [Fact]
    public void Frame_Maximized_UltraWide_FillsTheWholeAreaUnderADesignSizeTitleBar()
    {
        var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), 3440, 1392);
        var page = 1356 / 684.0;
        Assert.Equal(page, frame.Scale, 9);
        Assert.Equal(3440 / page, frame.DesignWidth, 9);
        Assert.Equal(1392, frame.ShellHeight, 9);
        Assert.Equal(40, frame.CaptionHeight, 9);
    }

    // A 5:4 monitor (1280 x 1024, taskbar 40): the width decides (1120 design width); the title bar stays at design size,
    // the spare height goes below the page, so the title bar starts at the visible top and the caption area ends exactly
    // at its bottom edge.
    [Fact]
    public void Frame_Maximized_FiveByFour_TopAlignedWithADesignSizeTitleBar()
    {
        var frame = ShellFrame.Maximized(new Edges(7, 7, 7, 7), 1280, 984);
        var page = 1280 / 1120.0;
        Assert.Equal(1120, frame.DesignWidth, 9);
        Assert.Equal(page, frame.Scale, 9);
        Assert.Equal(1, frame.ChromeScale, 9);
        Assert.Equal(0.875, frame.ChromeFactor, 9);
        Assert.Equal(684 + 31.5, frame.DesignHeight, 9);
        Assert.Equal(1280, frame.ShellWidth, 9);
        Assert.Equal(36 + 684 * page, frame.ShellHeight, 9);
        Assert.True(frame.ShellHeight < 984);
        Assert.Equal(7, frame.ShellTop, 9);
        Assert.Equal(7 + 40, frame.CaptionHeight, 9);
    }

    // Portrait 1080 x 1872: narrower than the design, so the page scale is below 1 and the whole shell scales as one
    // (exactly the frame before the chrome rule): 1120 design width, title bar at the top, spare height below the page.
    [Fact]
    public void Frame_Maximized_Portrait_ScalesAsOneWithTheCaptionOnTheTitleBar()
    {
        var frame = ShellFrame.Maximized(new Edges(8, 8, 8, 8), 1080, 1872);
        Assert.Equal(1120, frame.DesignWidth, 9);
        Assert.Equal(1080 / 1120.0, frame.Scale, 9);
        Assert.Equal(1080 / 1120.0, frame.ChromeScale, 9);
        Assert.Equal(1, frame.ChromeFactor, 9);
        Assert.Equal(720, frame.DesignHeight, 9);
        Assert.Equal(1080, frame.ShellWidth, 9);
        Assert.True(frame.ShellHeight < 1872 / 2.0);
        Assert.Equal(8, frame.ShellTop, 9);
        Assert.Equal(8 + 40 * 1080 / 1120.0, frame.CaptionHeight, 9);
    }

    // A small area (page scale below 1) gives the frame's numbers from before the chrome rule: the 720 design widened to
    // the aspect, one scale for chrome and page.
    [Theory]
    [InlineData(1024, 728, 1120, 1024 / 1120.0)]
    [InlineData(1280, 680, 720 * 1280 / 680.0, 680 / 720.0)]
    [InlineData(1366, 700, 720 * 1366 / 700.0, 700 / 720.0)]
    [InlineData(1100, 1000, 1120, 1100 / 1120.0)]
    public void Frame_Maximized_SmallArea_IsTheWholeShellScaledAsOne(double w, double h, double designWidth, double scale)
    {
        var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), w, h);
        Assert.Equal(designWidth, frame.DesignWidth, 9);
        Assert.Equal(designWidth, ShellFrame.WideWidth(w, h), 9);
        Assert.Equal(scale, frame.Scale, 9);
        Assert.Equal(ShellFrame.Scale(w, h, designWidth), frame.Scale, 9);
        Assert.Equal(1, frame.ChromeFactor);
        Assert.Equal(scale, frame.ChromeScale, 9);
        Assert.Equal(720, frame.DesignHeight, 9);
        Assert.Equal(40 * scale, frame.CaptionHeight, 9);
    }

    // Where the page scale reaches 1 (height-limited at 1400 x 720, width-limited at 1120 x 900) the two rules meet: a
    // hair smaller or larger gives the same frame within a hair, and exactly at the boundary the chrome factor is 1.
    [Theory]
    [InlineData(1400, 720, 0, 1e-4)]
    [InlineData(1120, 900, 1e-4, 0)]
    public void Frame_Maximized_IsContinuousWherePageScaleReachesOne(double w, double h, double dw, double dh)
    {
        var at = ShellFrame.Maximized(new Edges(0, 0, 0, 0), w, h);
        Assert.Equal(1, at.Scale, 9);
        Assert.Equal(1, at.ChromeFactor, 9);
        Assert.Equal(720, at.DesignHeight, 9);
        foreach (var near in new[] { ShellFrame.Maximized(new Edges(0, 0, 0, 0), w - dw, h - dh), ShellFrame.Maximized(new Edges(0, 0, 0, 0), w + dw, h + dh) })
        {
            Assert.Equal(at.Scale, near.Scale, 3);
            Assert.Equal(at.ChromeFactor, near.ChromeFactor, 3);
            Assert.Equal(at.DesignWidth, near.DesignWidth, 2);
            Assert.Equal(at.DesignHeight, near.DesignHeight, 2);
            Assert.Equal(at.CaptionHeight, near.CaptionHeight, 3);
        }
        Assert.True(ShellFrame.Maximized(new Edges(0, 0, 0, 0), w - dw, h - dh).ChromeFactor == 1);
        Assert.True(ShellFrame.Maximized(new Edges(0, 0, 0, 0), w + dw, h + dh).ChromeFactor < 1);
    }

    // Any usable area: the shell is as wide as the area, never taller, so top alignment puts the title bar at the top; the
    // chrome is never larger than at design size nor than the page; the page row keeps its 684 design height and, where
    // the height decides, ends at the area's bottom.
    [Theory]
    [InlineData(1024, 728)]
    [InlineData(1280, 680)]
    [InlineData(1280, 984)]
    [InlineData(1400, 1010)]
    [InlineData(1600, 1160)]
    [InlineData(1680, 1010)]
    [InlineData(1920, 1032)]
    [InlineData(2560, 1368)]
    [InlineData(2560 / 1.5, 1368 / 1.5)]
    [InlineData(2560, 1392)]
    [InlineData(3440, 1392)]
    [InlineData(3840, 2088)]
    [InlineData(5120, 1392)]
    [InlineData(1080, 1872)]
    [InlineData(1440, 2520)]
    [InlineData(768, 1336)]
    public void Frame_Maximized_FillsTheWidthAndFitsTheHeight(double w, double h)
    {
        var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), w, h);
        Assert.Equal(w, frame.ShellWidth, 6);
        Assert.True(frame.ShellHeight <= h + 1e-6, $"{frame.ShellHeight} > {h}");
        Assert.Equal(Math.Min(1, frame.Scale), frame.ChromeScale, 9);
        Assert.True(frame.ChromeFactor is > 0 and <= 1, frame.ChromeFactor.ToString());
        Assert.Equal(ShellFrame.CaptionHeight * frame.ChromeScale, frame.CaptionHeight, 9);
        Assert.Equal(ShellFrame.TitleHeight * frame.ChromeScale, frame.PageTop, 9);
        Assert.Equal(frame.PageTop + ShellFrame.PageHeight * frame.Scale, frame.PageBottom, 9);
        Assert.Equal(frame.ShellHeight, frame.PageBottom - frame.ShellTop, 6);
        Assert.Equal(ShellFrame.PageHeight + ShellFrame.TitleHeight * frame.ChromeFactor, frame.DesignHeight, 9);
        var heightLimited = (h - ShellFrame.TitleHeight * frame.ChromeScale) / ShellFrame.PageHeight <= w / ShellFrame.DesignWidth;
        if (heightLimited) Assert.Equal(h, frame.PageBottom, 6);
        else Assert.Equal(ShellFrame.DesignWidth, frame.DesignWidth, 6);
    }

    // An area that cannot hold a frame (infinite, NaN, empty or negative, as from a monitor query that failed) gives the
    // frame from before the chrome rule: the 1120 x 720 design at chrome factor 1, never an infinite or NaN design size.
    [Theory]
    [InlineData(double.PositiveInfinity, 1000)]
    [InlineData(double.NaN, 1032)]
    [InlineData(0, 0)]
    [InlineData(1920, -5)]
    public void Frame_Maximized_UnusableArea_IsTheOldFrame(double w, double h)
    {
        var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), w, h);
        Assert.Equal(1, frame.ChromeFactor);
        Assert.Equal(1120, frame.DesignWidth, 9);
        Assert.Equal(720, frame.DesignHeight, 9);
    }

    // The page art starts 36 design px above the page row at every chrome factor (the live design's own copy of it is cut
    // at that offset) and stays 720 high, so it ends at the shell's bottom.
    [Theory]
    [InlineData(1)]
    [InlineData(0.875)]
    [InlineData(684 / 1332.0)]
    public void Frame_ArtKeepsItsOffsetToThePageRow(double chrome)
    {
        Assert.Equal(36 * chrome, ShellFrame.TitleRow(chrome), 9);
        Assert.Equal(ShellFrame.TitleHeight, ShellFrame.TitleRow(chrome) - ShellFrame.ArtTop(chrome), 9);
        Assert.Equal(ShellFrame.PageHeight + ShellFrame.TitleRow(chrome), ShellFrame.ArtTop(chrome) + ShellFrame.DesignHeight, 9);
    }

    [Fact] public void Frame_ArtTop_IsZeroAtDesignSize() => Assert.Equal(0, ShellFrame.ArtTop(1));

    [Fact]
    public void Frame_Overhang_IsHowFarTheWindowReachesPastTheWorkArea()
    {
        var window = new ScreenRect(-7, -7, 1927, 1039);
        var work = new ScreenRect(0, 0, 1920, 1032);
        Assert.Equal(new Edges(7, 7, 7, 7), ShellFrame.Overhang(window, work));
    }

    [Fact]
    public void Frame_Overhang_OnASecondMonitorWithATopTaskbar()
    {
        var window = new ScreenRect(1912, 40, 4488, 1448);
        var work = new ScreenRect(1920, 48, 4480, 1440);
        Assert.Equal(new Edges(8, 8, 8, 8), ShellFrame.Overhang(window, work));
    }

    [Fact]
    public void Frame_Overhang_NeverNegative()
    {
        var window = new ScreenRect(10, 10, 100, 100);
        var work = new ScreenRect(0, 0, 1920, 1032);
        Assert.Equal(new Edges(0, 0, 0, 0), ShellFrame.Overhang(window, work));
    }

    [Fact] public void Edges_Divided_ConvertsDevicePixels() => Assert.Equal(new Edges(4, 6, 8, 10), new Edges(6, 9, 12, 15).Divided(1.5));

    [Fact] public void Edges_DividedByNothing_StaysAsItIs() => Assert.Equal(new Edges(1, 2, 3, 4), new Edges(1, 2, 3, 4).Divided(0));

    [Fact] public void ScreenRect_Size() => Assert.Equal((1920.0, 1032.0), (new ScreenRect(0, 48, 1920, 1080).Width, new ScreenRect(0, 48, 1920, 1080).Height));

    [Fact]
    public void Translators_GroupedByTheSameNamesInPickerOrder()
    {
        var rows = new[]
        {
            new TranslatorRow("Türkçe", "Kadrxy"),
            new TranslatorRow("English", "Kadrxy"),
            new TranslatorRow("Italiano", "Ada"),
            new TranslatorRow("中文", "Kadrxy"),
        };
        var groups = TranslatorList.Groups(rows);
        Assert.Equal(2, groups.Count);
        Assert.Equal(new[] { "Türkçe", "English", "中文" }, groups[0].Languages);
        Assert.Equal("Kadrxy", groups[0].Names);
        Assert.Equal(new[] { "Italiano" }, groups[1].Languages);
        Assert.Equal("Ada", groups[1].Names);
    }

    [Fact] public void Translators_NoRowsNoGroups() => Assert.Empty(TranslatorList.Groups(Array.Empty<TranslatorRow>()));

    [Fact]
    public void Translators_TheShippedFilesAreOneGroupOfTen()
    {
        var groups = TranslatorList.Groups(TranslatorList.Rows(TestLanguage.Load));
        var group = Assert.Single(groups);
        Assert.Equal(Locales.All.Select(Locales.NativeName), group.Languages);
        Assert.Equal("Kadrxy", group.Names);
    }
}
