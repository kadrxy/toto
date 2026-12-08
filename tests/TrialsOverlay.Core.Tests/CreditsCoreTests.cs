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

    [Fact] public void Frame_DesignSize() => Assert.Equal((1120.0, 720.0, 40.0), (ShellFrame.DesignWidth, ShellFrame.DesignHeight, ShellFrame.CaptionHeight));

    [Fact]
    public void Frame_ScaleFitsTheWideShellIntoTheArea()
    {
        var width = ShellFrame.WideWidth(1920, 1032);
        Assert.Equal(1032 / 720.0, ShellFrame.Scale(1920, 1032, width), 9);
        // A narrow area keeps the 1120 design and letterboxes: the width decides.
        Assert.Equal(1024 / 1120.0, ShellFrame.Scale(1024, 728, ShellFrame.WideWidth(1024, 728)), 9);
    }

    // A 5:4 monitor (1280 x 1024, taskbar 40): the 1120 design fills the width; the spare height goes below the page,
    // so the title bar starts at the visible top and the caption area ends exactly at the title bar's bottom edge.
    [Fact]
    public void Frame_Maximized_FiveByFour_TopAlignedWithTheCaptionOnTheTitleBar()
    {
        var frame = ShellFrame.Maximized(new Edges(7, 7, 7, 7), 1280, 984);
        Assert.Equal(1120, frame.DesignWidth, 9);
        Assert.Equal(1280 / 1120.0, frame.Scale, 9);
        Assert.Equal(1280, frame.ShellWidth, 9);
        Assert.Equal(720 * 1280 / 1120.0, frame.ShellHeight, 9);
        Assert.True(frame.ShellHeight < 984);
        Assert.Equal(7, frame.ShellTop, 9);
        Assert.Equal(7 + 40 * 1280 / 1120.0, frame.CaptionHeight, 9);
    }

    [Fact]
    public void Frame_Maximized_Portrait_TopAlignedWithTheCaptionOnTheTitleBar()
    {
        var frame = ShellFrame.Maximized(new Edges(8, 8, 8, 8), 1080, 1872);
        Assert.Equal(1120, frame.DesignWidth, 9);
        Assert.Equal(1080 / 1120.0, frame.Scale, 9);
        Assert.Equal(1080, frame.ShellWidth, 9);
        Assert.True(frame.ShellHeight < 1872 / 2.0);
        Assert.Equal(8, frame.ShellTop, 9);
        Assert.Equal(8 + 40 * 1080 / 1120.0, frame.CaptionHeight, 9);
    }

    [Fact]
    public void Frame_Maximized_Wide_FillsTheWholeArea()
    {
        var frame = ShellFrame.Maximized(new Edges(7, 7, 7, 7), 1920, 1032);
        Assert.Equal(720 * 1920 / 1032.0, frame.DesignWidth, 9);
        Assert.Equal(1032 / 720.0, frame.Scale, 9);
        Assert.Equal(1920, frame.ShellWidth, 9);
        Assert.Equal(1032, frame.ShellHeight, 9);
        Assert.Equal(7 + 40 * 1032 / 720.0, frame.CaptionHeight, 9);
    }

    // Any usable area: the shell is as wide as the area, never taller, so top alignment puts the title bar at the top.
    [Theory]
    [InlineData(1024, 728)]
    [InlineData(1280, 984)]
    [InlineData(1400, 1010)]
    [InlineData(1600, 1160)]
    [InlineData(1680, 1010)]
    [InlineData(1920, 1032)]
    [InlineData(2560, 1392)]
    [InlineData(3440, 1392)]
    [InlineData(5120, 1392)]
    [InlineData(1080, 1872)]
    [InlineData(1440, 2520)]
    [InlineData(768, 1336)]
    public void Frame_Maximized_FillsTheWidthAndFitsTheHeight(double w, double h)
    {
        var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), w, h);
        Assert.Equal(w, frame.ShellWidth, 6);
        Assert.True(frame.ShellHeight <= h + 1e-6, $"{frame.ShellHeight} > {h}");
        Assert.Equal(ShellFrame.CaptionHeight * frame.Scale, frame.CaptionHeight, 9);
    }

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
