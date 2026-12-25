namespace TrialsOverlay.Core.Tests;

// The player avatar art and chip, and the maximized window geometry (kept from the credits page's tests; the page itself is gone).
public class PlayerAndFrameTests
{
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

    [Theory]
    [InlineData(1920, 1080, 1)]
    [InlineData(1184, 720, 1)]
    [InlineData(1366, 700, 700 / 720.0)]
    [InlineData(1024, 728, 1024 / 1184.0)]
    public void Frame_NormalScale_FitsTheDesignNeverAboveOne(double w, double h, double scale) =>
        Assert.Equal(scale, ShellFrame.NormalScale(w, h, 1), 9);

    [Fact]
    public void Frame_DesignSize() =>
        Assert.Equal((1184.0, 64.0, 1120.0, 720.0, 40.0, 36.0, 684.0),
            (ShellFrame.DesignWidth, ShellFrame.RailWidth, ShellFrame.PageWidth, ShellFrame.DesignHeight, ShellFrame.CaptionHeight,
                ShellFrame.TitleHeight, ShellFrame.PageHeight));

    [Theory]
    [InlineData(1920, 1032, 1032 / 720.0)]
    [InlineData(1024, 728, 1024 / 1184.0)]
    [InlineData(1080, 1872, 1080 / 1184.0)]
    public void Frame_Fit_IsTheLargestScaleTheWholeShellFitsAt(double w, double h, double expected) =>
        Assert.Equal(expected, ShellFrame.Fit(w, h), 9);

    static MaximizedFrame Max(double w, double h, UiScale choice) => ShellFrame.Maximized(new Edges(0, 0, 0, 0), w, h, choice);

    // The live feedback of 2026-12-24 (the owner: "bu % ler sadece navbarda işliyor"): a fixed percent draws the whole maximized
    // shell at that percent, capped at the fit, the chrome at its own size in it; Otomatik keeps the chrome at its step and fits
    // the page; either way the shell fills the work area. The owner's display is 2560 x 1440 at 150 %: 1706.67 x 912 DIP.
    [Theory]
    [InlineData(2560 / 1.5, 912, UiScale.Auto, 1.2807, 0.7808, 1332.6027, 712.1096)]
    [InlineData(2560 / 1.5, 912, UiScale.Percent50, 0.5, 1, 3413.3333, 1824)]
    [InlineData(2560 / 1.5, 912, UiScale.Percent75, 0.75, 1, 2275.5556, 1216)]
    [InlineData(2560 / 1.5, 912, UiScale.Percent100, 1, 1, 1706.6667, 912)]
    [InlineData(2560 / 1.5, 912, UiScale.Percent125, 1.25, 1, 1365.3333, 729.6)]
    [InlineData(2560 / 1.5, 912, UiScale.Percent150, 1.2667, 1, 1347.3684, 720)]
    [InlineData(1920, 1032, UiScale.Auto, 1.4561, 0.6867, 1318.5542, 708.7229)]
    [InlineData(1920, 1032, UiScale.Percent75, 0.75, 1, 2560, 1376)]
    [InlineData(1920, 1032, UiScale.Percent150, 1.4333, 1, 1339.5349, 720)]
    [InlineData(3840, 2112, UiScale.Auto, 3.0088, 0.4985, 1276.2682, 701.9475)]
    [InlineData(3840, 2112, UiScale.Percent150, 1.5, 1, 2560, 1408)]
    [InlineData(1080, 1872, UiScale.Auto, 0.9122, 1, 1184, 2052.2667)]
    [InlineData(1080, 1872, UiScale.Percent50, 0.5, 1, 2160, 3744)]
    public void Frame_Maximized_ExpectedFrames(double w, double h, UiScale choice, double scale, double chrome, double designWidth, double designHeight)
    {
        var frame = Max(w, h, choice);
        Assert.Equal(scale, frame.Scale, 4);
        Assert.Equal(chrome, frame.ChromeFactor, 4);
        Assert.Equal(designWidth, frame.DesignWidth, 4);
        Assert.Equal(designHeight, frame.DesignHeight, 4);
    }

    // Any usable area at any of the six choices: the shell fills it in both directions (the rail reaches the window's bottom, the
    // caption buttons its right edge); the page area is never below 1120 x 684 design px; a fixed percent is never drawn above its
    // percent (exactly min(percent, fit)) and draws the chrome at its own size; the chrome's places follow the frame.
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
    [InlineData(2560 / 1.25, 1368 / 1.25)]
    [InlineData(2560, 1392)]
    [InlineData(3440, 1392)]
    [InlineData(3840, 2088)]
    [InlineData(3840, 2112)]
    [InlineData(5120, 1392)]
    [InlineData(1080, 1872)]
    [InlineData(1440, 2520)]
    [InlineData(768, 1336)]
    [InlineData(800, 560)]
    public void Frame_Maximized_FillsTheAreaAtEveryChoice(double w, double h)
    {
        foreach (var choice in Enum.GetValues<UiScale>())
        {
            var frame = ShellFrame.Maximized(new Edges(3, 5, 7, 9), w, h, choice);
            var at = $"{w} x {h} at {choice}";
            Assert.True(Math.Abs(frame.ShellWidth - w) < 1e-6, $"{at}: the shell is {frame.ShellWidth} wide");
            Assert.True(Math.Abs(frame.ShellHeight - h) < 1e-6, $"{at}: the shell is {frame.ShellHeight} high");
            Assert.True(frame.PageAreaWidth >= ShellFrame.PageWidth - 1e-6, $"{at}: the page area is {frame.PageAreaWidth} design px wide");
            Assert.True(frame.PageAreaHeight >= ShellFrame.PageHeight - 1e-6, $"{at}: the page area is {frame.PageAreaHeight} design px high");
            Assert.True(frame.ChromeFactor is > 0 and <= 1, $"{at}: chrome factor {frame.ChromeFactor}");
            Assert.Equal(5 + ShellFrame.CaptionHeight * frame.ChromeScale, frame.CaptionHeight, 9);
            Assert.Equal(3 + ShellFrame.RailWidth * frame.ChromeScale, frame.PageLeft, 9);
            Assert.Equal(5 + ShellFrame.TitleHeight * frame.ChromeScale, frame.PageTop, 9);
            Assert.Equal(5 + h, frame.PageBottom, 6);
            Assert.Equal(frame.DesignHeight - ShellFrame.TitleHeight * frame.ChromeFactor, frame.PageAreaHeight, 9);
            if (choice == UiScale.Auto) continue;
            var percent = UiScales.PercentOf(choice);
            Assert.True(frame.Scale <= percent + 1e-12, $"{at}: drawn at {frame.Scale}");
            Assert.Equal(1, frame.ChromeFactor);
            Assert.Equal(Math.Min(percent, ShellFrame.Fit(w, h)), frame.Scale, 12);
        }
    }

    // Otomatik on an area where the height decides keeps the frame it had before the live feedback (the old rule written out: the
    // chrome at the step, the page row 684 design px high under the title row drawn at step / page, the shell as wide as the area).
    [Theory]
    [InlineData(1920, 1032)]
    [InlineData(2560, 1368)]
    [InlineData(2560 / 1.5, 1368 / 1.5)]
    [InlineData(2560 / 1.25, 1368 / 1.25)]
    [InlineData(2560, 1392)]
    [InlineData(3440, 1392)]
    [InlineData(3840, 2112)]
    [InlineData(5120, 1392)]
    [InlineData(1500, 720)]
    public void Frame_Maximized_AutoWhereTheHeightDecides_IsTheFrameItWas(double w, double h)
    {
        var step = UiScales.AutoStep(h);
        var byHeight = (h - 36 * step) / 684;
        var page = Math.Min((w - 64 * step) / 1120, byHeight);
        Assert.True(page == byHeight && page >= step, "not an area where the height decides at Otomatik's step");
        var frame = Max(w, h, UiScale.Auto);
        Assert.Equal(page, frame.Scale, 9);
        Assert.Equal(step / page, frame.ChromeFactor, 9);
        Assert.Equal(step, frame.ChromeScale, 9);
        Assert.Equal(w / page, frame.DesignWidth, 9);
        Assert.Equal(684 + 36 * step / page, frame.DesignHeight, 9);
    }

    // The owner's monitor at 100 % (2560 x 1440, taskbar 72) at Otomatik (its step 1.25 there): the page fills the area right of the
    // rail and under the title bar, both at the step (80 and 50 DIP, not the page's 1.93), and the shell is as wide and as high as the area.
    [Fact]
    public void Frame_Maximized_1440p_Auto_ChromeAtTheStepAndThePageFillsTheRest()
    {
        var frame = ShellFrame.Maximized(new Edges(7, 7, 7, 7), 2560, 1368, UiScale.Auto);
        var page = (1368 - 36 * 1.25) / 684;
        Assert.Equal(page, frame.Scale, 9);
        Assert.Equal(1.25, frame.ChromeScale, 9);
        Assert.Equal(1.25 / page, frame.ChromeFactor, 9);
        Assert.Equal(2560 / page, frame.DesignWidth, 9);
        Assert.Equal(1368 / page, frame.DesignHeight, 9);
        Assert.Equal(64 * 1.25 / page, frame.RailWidth, 9);
        Assert.Equal(2560, frame.ShellWidth, 9);
        Assert.Equal(1368, frame.ShellHeight, 9);
        Assert.Equal(7, frame.ShellTop, 9);
        Assert.Equal(7 + 50, frame.CaptionHeight, 9);
        Assert.Equal(7 + 45, frame.PageTop, 9);
        Assert.Equal(7 + 1368, frame.PageBottom, 9);
        Assert.Equal(7 + 80, frame.PageLeft, 9);
    }

    // The same monitor at 150 % (the owner's screen: 1706.67 x 912 DIP) at Otomatik (step 1): the height decides (876 / 684), the
    // title row keeps its 36 DIP (54 device px), the title bar its 40 DIP (60 device px), and the page ends at the area's bottom.
    [Fact]
    public void Frame_Maximized_1440pAt150Percent_Auto_ChromeAtDesignSizeAndThePageFillsTheRest()
    {
        var frame = ShellFrame.Maximized(new Edges(7, 7, 7, 7), 2560 / 1.5, 1368 / 1.5, UiScale.Auto);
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
        Assert.Equal(7 + 64, frame.PageLeft, 9);
    }

    // 125 % on a 1080p work area: the whole shell at 1.25 (the normal window's look at that percent), the chrome at its own size in
    // it, the page area 1472 x 789.6 design px.
    [Fact]
    public void Frame_Maximized_Percent125_WholeShellAtThePercent()
    {
        var frame = Max(1920, 1032, UiScale.Percent125);
        Assert.Equal(1.25, frame.Scale, 9);
        Assert.Equal(1, frame.ChromeFactor);
        Assert.Equal(1.25, frame.ChromeScale, 9);
        Assert.Equal(50, frame.CaptionHeight, 9);
        Assert.Equal(80, frame.PageLeft, 9);
        Assert.Equal(1536, frame.DesignWidth, 9);
        Assert.Equal(825.6, frame.DesignHeight, 9);
        Assert.Equal(1472, frame.PageAreaWidth, 9);
        Assert.Equal(789.6, frame.PageAreaHeight, 9);
        Assert.Equal(1920, frame.ShellWidth, 9);
        Assert.Equal(1032, frame.ShellHeight, 9);
    }

    // A percent above the fit is capped there: the whole 1184 x 720 shell as large as it fits, never larger than the area.
    [Fact]
    public void Frame_Maximized_PercentAboveTheFit_IsCappedAtTheFit()
    {
        var frame = Max(1920, 1032, UiScale.Percent150);
        Assert.Equal(1, frame.ChromeFactor);
        Assert.Equal(1032 / 720.0, frame.Scale, 9);
        Assert.Equal(720, frame.DesignHeight, 9);
        Assert.Equal(1032, frame.ShellHeight, 9);
    }

    // 50 %: maximizing adds room, it does not zoom (the rail 32 DIP, the page drawn at 0.5 too).
    [Fact]
    public void Frame_Maximized_Percent50_AddsRoom()
    {
        var frame = Max(1920, 1032, UiScale.Percent50);
        Assert.Equal(0.5, frame.Scale, 9);
        Assert.Equal(0.5, frame.ChromeScale, 9);
        Assert.Equal(32, frame.PageLeft, 9);
        Assert.Equal(3840, frame.DesignWidth, 9);
        Assert.Equal(2064, frame.DesignHeight, 9);
    }

    // Otomatik's two rules meet where the page scale reaches the step: height-limited at 1500 x 720 and width-limited at 1184 x 900
    // (step 1), width-limited at 1480 x 1300 (step 1.25) and 1776 x 1600 (step 1.5; a height-limited meeting point would need an area
    // whose step is lower). A hair smaller or larger gives the same frame within a hair; exactly there the chrome factor is 1.
    [Theory]
    [InlineData(1500, 720, 0, 1e-4, 1)]
    [InlineData(1184, 900, 1e-4, 0, 1)]
    [InlineData(1480, 1300, 1e-4, 0, 1.25)]
    [InlineData(1776, 1600, 1e-4, 0, 1.5)]
    public void Frame_Maximized_Auto_IsContinuousWhereThePageReachesTheStep(double w, double h, double dw, double dh, double step)
    {
        var at = Max(w, h, UiScale.Auto);
        Assert.Equal(step, at.Scale, 9);
        Assert.Equal(1, at.ChromeFactor, 9);
        var smaller = Max(w - dw, h - dh, UiScale.Auto);
        var larger = Max(w + dw, h + dh, UiScale.Auto);
        foreach (var near in new[] { smaller, larger })
        {
            Assert.Equal(at.Scale, near.Scale, 3);
            Assert.Equal(at.ChromeScale, near.ChromeScale, 3);
            Assert.Equal(at.DesignWidth, near.DesignWidth, 2);
            Assert.Equal(at.DesignHeight, near.DesignHeight, 2);
            Assert.Equal(at.CaptionHeight, near.CaptionHeight, 3);
        }
        Assert.Equal(1, smaller.ChromeFactor);
        Assert.True(larger.ChromeFactor < 1);
    }

    [Fact]
    public void Frame_Maximized_Wide_Auto_FillsTheWholeAreaUnderADesignSizeTitleBar()
    {
        var frame = ShellFrame.Maximized(new Edges(7, 7, 7, 7), 1920, 1032, UiScale.Auto);
        var page = 996 / 684.0;
        Assert.Equal(page, frame.Scale, 9);
        Assert.Equal(1, frame.ChromeScale, 9);
        Assert.Equal(1920 / page, frame.DesignWidth, 9);
        Assert.Equal(1032 / page, frame.DesignHeight, 9);
        Assert.Equal(1920, frame.ShellWidth, 9);
        Assert.Equal(1032, frame.ShellHeight, 9);
        Assert.Equal(7 + 40, frame.CaptionHeight, 9);
        Assert.Equal(7 + 1032, frame.PageBottom, 9);
        Assert.Equal(7 + 64, frame.PageLeft, 9);
    }

    // Ultrawide at Otomatik (its step 1.25 there): the page fills the whole area under a title bar at the step.
    [Fact]
    public void Frame_Maximized_UltraWide_Auto_FillsTheWholeAreaUnderATitleBarAtTheStep()
    {
        var frame = Max(3440, 1392, UiScale.Auto);
        var page = (1392 - 36 * 1.25) / 684;
        Assert.Equal(page, frame.Scale, 9);
        Assert.Equal(1.25, frame.ChromeScale, 9);
        Assert.Equal(3440 / page, frame.DesignWidth, 9);
        Assert.Equal(1392, frame.ShellHeight, 9);
        Assert.Equal(50, frame.CaptionHeight, 9);
        Assert.Equal(80, frame.PageLeft, 9);
    }

    // A 5:4 monitor (1280 x 1024, taskbar 40) at Otomatik (step 1): the width decides (the page area keeps its 1120 design width right
    // of the rail); the title bar and the rail stay at design size and the shell fills the height too: the page area is taller than
    // 684 design px and the rail reaches the window's bottom (before the live feedback the spare height lay below the shell).
    [Fact]
    public void Frame_Maximized_FiveByFour_Auto_FillsTheHeightUnderADesignSizeTitleBar()
    {
        var frame = ShellFrame.Maximized(new Edges(7, 7, 7, 7), 1280, 984, UiScale.Auto);
        var page = 1216 / 1120.0;
        Assert.Equal(page, frame.Scale, 9);
        Assert.Equal(1, frame.ChromeScale, 9);
        Assert.Equal(1120 / 1216.0, frame.ChromeFactor, 9);
        Assert.Equal(1280 / page, frame.DesignWidth, 9);
        Assert.Equal(1120, frame.PageAreaWidth, 9);
        Assert.Equal(984 / page, frame.DesignHeight, 9);
        Assert.Equal(948 / page, frame.PageAreaHeight, 9);
        Assert.True(frame.PageAreaHeight > 684);
        Assert.Equal(1280, frame.ShellWidth, 9);
        Assert.Equal(984, frame.ShellHeight, 9);
        Assert.Equal(7, frame.ShellTop, 9);
        Assert.Equal(7 + 40, frame.CaptionHeight, 9);
        Assert.Equal(71, frame.PageLeft, 9);
        Assert.Equal(7 + 984, frame.PageBottom, 9);
    }

    // Portrait 1080 x 1872: narrower than the design, so Otomatik (step 1.5) and 100 % both scale the whole shell as one at the fit,
    // 1184 design px wide and as high as the area (2052.27 design px); the title bar at the top.
    [Theory]
    [InlineData(UiScale.Auto)]
    [InlineData(UiScale.Percent100)]
    public void Frame_Maximized_Portrait_ScalesAsOneAndFillsTheHeight(UiScale choice)
    {
        var frame = ShellFrame.Maximized(new Edges(8, 8, 8, 8), 1080, 1872, choice);
        var fit = 1080 / 1184.0;
        Assert.Equal(1184, frame.DesignWidth, 9);
        Assert.Equal(fit, frame.Scale, 9);
        Assert.Equal(fit, frame.ChromeScale, 9);
        Assert.Equal(1, frame.ChromeFactor, 9);
        Assert.Equal(1872 / fit, frame.DesignHeight, 9);
        Assert.Equal(1080, frame.ShellWidth, 9);
        Assert.Equal(1872, frame.ShellHeight, 9);
        Assert.Equal(8, frame.ShellTop, 9);
        Assert.Equal(8 + 40 * fit, frame.CaptionHeight, 9);
        Assert.Equal(8 + 64 * fit, frame.PageLeft, 9);
    }

    // A small area at Otomatik (the page does not reach the step) scales the whole shell as one at the fit, filling the area.
    [Theory]
    [InlineData(1024, 728, 1024 / 1184.0)]
    [InlineData(1280, 680, 680 / 720.0)]
    [InlineData(1366, 700, 700 / 720.0)]
    [InlineData(1100, 1000, 1100 / 1184.0)]
    public void Frame_Maximized_SmallArea_Auto_IsTheWholeShellScaledAsOne(double w, double h, double scale)
    {
        var frame = Max(w, h, UiScale.Auto);
        Assert.Equal(scale, frame.Scale, 9);
        Assert.Equal(ShellFrame.Fit(w, h), frame.Scale, 9);
        Assert.Equal(1, frame.ChromeFactor);
        Assert.Equal(scale, frame.ChromeScale, 9);
        Assert.Equal(w / scale, frame.DesignWidth, 9);
        Assert.Equal(h / scale, frame.DesignHeight, 9);
        Assert.Equal(40 * scale, frame.CaptionHeight, 9);
    }

    // An area that cannot hold a frame (infinite, NaN, empty or negative, as from a monitor query that failed) gives the 1184 x 720
    // design at scale 1 and chrome factor 1 at every choice, never an infinite, NaN or negative size: the caption height the window
    // hands to WindowChrome is the title bar's 40 (review Minor 5).
    [Theory]
    [InlineData(double.PositiveInfinity, 1000)]
    [InlineData(double.NaN, 1032)]
    [InlineData(1920, double.NaN)]
    [InlineData(0, 0)]
    [InlineData(0, 1032)]
    [InlineData(1920, -5)]
    [InlineData(-5, 1032)]
    public void Frame_Maximized_UnusableArea_IsTheDesign(double w, double h)
    {
        foreach (var choice in Enum.GetValues<UiScale>())
        {
            var frame = Max(w, h, choice);
            Assert.Equal(1, frame.Scale);
            Assert.Equal(1, frame.ChromeFactor);
            Assert.Equal(1, frame.ChromeScale);
            Assert.Equal(ShellFrame.CaptionHeight, frame.CaptionHeight);
            Assert.Equal(1184, frame.DesignWidth, 9);
            Assert.Equal(720, frame.DesignHeight, 9);
        }
    }

    // The page art starts 36 design px above the page row at every chrome factor (the live design's own copy of it is cut
    // at that offset); 720 high at the normal page area (ShellFrame.ArtBoxFor), it ends at the 1184 x 720 shell's bottom.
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
}
