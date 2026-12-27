using System.Globalization;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

[Collection("Language")]
public class UiScaleTests
{
    [Theory]
    [InlineData(1920, 1032, UiScale.Auto, 1.0)] [InlineData(2560, 1392, UiScale.Auto, 1.25)]
    [InlineData(3440, 1392, UiScale.Auto, 1.25)] [InlineData(3840, 2112, UiScale.Auto, 1.5)]
    [InlineData(1366, 728, UiScale.Auto, 1.0)] [InlineData(1280, 672, UiScale.Auto, 0.9333)]
    [InlineData(1080, 1872, UiScale.Auto, 0.9122)] [InlineData(1920, 1032, UiScale.Percent150, 1.4333)]
    [InlineData(1920, 1032, UiScale.Percent50, 0.5)]
    public void NormalScale_SpecTable(double w, double h, UiScale choice, double expected) =>
        Assert.Equal(expected, ShellFrame.NormalScale(w, h, UiScales.Factor(choice, h)), 4);

    [Theory]
    [InlineData(1032, 1.0)] [InlineData(1249.9, 1.0)] [InlineData(1250, 1.25)] [InlineData(1392, 1.25)]
    [InlineData(1499.9, 1.25)] [InlineData(1500, 1.5)] [InlineData(2112, 1.5)] [InlineData(728, 1.0)]
    [InlineData(double.NaN, 1.0)] [InlineData(0, 1.0)] [InlineData(-5, 1.0)]
    public void AutoStep_Rule(double workHeight, double expected) => Assert.Equal(expected, UiScales.AutoStep(workHeight));

    [Fact]
    public void Percents_AreFiftyToOneFifty() =>
        Assert.Equal([0.5, 0.75, 1.0, 1.25, 1.5], UiScales.Percents.Select(UiScales.PercentOf));

    [Fact] public void PercentOf_AutoIsOne() => Assert.Equal(1.0, UiScales.PercentOf(UiScale.Auto));

    [Fact] public void Factor_AutoFollowsTheStep() => Assert.Equal(1.25, UiScales.Factor(UiScale.Auto, 1392));

    [Fact] public void Factor_FixedIgnoresTheArea() => Assert.Equal(0.75, UiScales.Factor(UiScale.Percent75, 2112));

    [Fact] public void Next_AutoLarger_StepsFromTheAutoFactor() => Assert.Equal(UiScale.Percent125, UiScales.Next(UiScale.Auto, 1032, ScaleShortcut.Larger));

    [Fact] public void Next_AutoSmaller_StepsFromTheAutoFactor() => Assert.Equal(UiScale.Percent100, UiScales.Next(UiScale.Auto, 1392, ScaleShortcut.Smaller));

    [Theory]
    [InlineData(500)] [InlineData(1032)] [InlineData(2112)]
    public void Next_Percent75Larger_IsPercent100(double h) => Assert.Equal(UiScale.Percent100, UiScales.Next(UiScale.Percent75, h, ScaleShortcut.Larger));

    [Fact] public void Next_PastTheLargest_DoesNothing() => Assert.Null(UiScales.Next(UiScale.Percent150, 1032, ScaleShortcut.Larger));

    [Fact] public void Next_PastTheSmallest_DoesNothing() => Assert.Null(UiScales.Next(UiScale.Percent50, 1032, ScaleShortcut.Smaller));

    [Fact] public void Next_ResetGivesAuto() => Assert.Equal(UiScale.Auto, UiScales.Next(UiScale.Percent125, 1032, ScaleShortcut.Reset));

    // Ctrl+0 while the scale is already Otomatik gives Otomatik again: the window applies its size for the monitor it is on now.
    [Fact] public void Next_ResetWhileAuto_GivesAutoAgain() => Assert.Equal(UiScale.Auto, UiScales.Next(UiScale.Auto, 1032, ScaleShortcut.Reset));

    // What a maximized window draws at <choice> on a w x h work area: the chrome's and the page's scale from its frame, and the fit.
    static MaximizedScales Drawn(double w, double h, UiScale choice)
    {
        var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), w, h, choice);
        return new MaximizedScales(frame.ChromeScale, frame.Scale, ShellFrame.Fit(w, h));
    }

    // Maximized under Otomatik the window draws the chrome at c and the page at p (c <= fit <= p); a fixed percent f draws both at
    // m = min(f, fit), so the largest picture a percent gives is the whole shell at the fit. Ruling L32 (Plus; L26's smallest m above c
    // shrank the page on common displays): Plus gives the smallest percent at or above the fit, only when the fit is above c, else
    // nothing. Ruling L26 (Minus; stepping from p made Minus enlarge the chrome): the largest percent whose m is at most c and below p,
    // else nothing. c, p and the fit are read from the frame (and pinned); the answers are written out. The owner's display (1706.67 x
    // 912 DIP, c 1, p 1.2807, fit 1.2667): Plus 150 % (the whole shell at the fit: the chrome grows, the page stays within a hair), Minus
    // 100 % (the chrome as it is, the page at 1). Portrait: the whole shell at the fit already, so no Plus. 4K at 100 % and 1440p at
    // 100 %: no percent reaches the fit, so no Plus; Minus is the chrome's own step.
    [Theory]
    [InlineData(2560 / 1.5, 912, 1.0, 1.2807, 1.2667, UiScale.Percent150, UiScale.Percent100)]
    [InlineData(1080, 1872, 0.9122, 0.9122, 0.9122, null, UiScale.Percent75)]
    [InlineData(1920, 1032, 1.0, 1.4561, 1.4333, UiScale.Percent150, UiScale.Percent100)]
    [InlineData(3840, 2112, 1.5, 3.0088, 2.9333, null, UiScale.Percent150)]
    [InlineData(2560, 1392, 1.25, 1.9693, 1.9333, null, UiScale.Percent125)]
    [InlineData(1366, 728, 1.0, 1.0117, 1.0111, UiScale.Percent125, UiScale.Percent100)]
    public void Next_MaximizedAuto_StepsByWhatTheChromeAndThePageDraw(double w, double h, double chrome, double page, double fit, UiScale? plus, UiScale? minus)
    {
        var drawn = Drawn(w, h, UiScale.Auto);
        Assert.Equal(chrome, drawn.Chrome, 4);
        Assert.Equal(page, drawn.Page, 4);
        Assert.Equal(fit, drawn.Fit, 4);
        Assert.Equal(plus, UiScales.Next(UiScale.Auto, h, ScaleShortcut.Larger, drawn));
        Assert.Equal(minus, UiScales.Next(UiScale.Auto, h, ScaleShortcut.Smaller, drawn));
    }

    // A fit that is exactly a percent is reached by that percent: 1920 x 900 (c 1, p 1.2632, fit 900 / 720 = 1.25) gives Plus 125 %.
    [Fact]
    public void Next_MaximizedAuto_AFitEqualToAPercent_PlusIsThatPercent()
    {
        var drawn = Drawn(1920, 900, UiScale.Auto);
        Assert.Equal(1.0, drawn.Chrome, 4);
        Assert.Equal(1.2632, drawn.Page, 4);
        Assert.Equal(1.25, drawn.Fit);
        Assert.Equal(UiScale.Percent125, UiScales.Next(UiScale.Auto, 900, ScaleShortcut.Larger, drawn));
        Assert.Equal(UiScale.Percent100, UiScales.Next(UiScale.Auto, 900, ScaleShortcut.Smaller, drawn));
    }

    // Scales within 1e-6 of each other count as equal: the chrome at 1 give or take a rounding is what 100 % draws (Minus 100 %); a chrome
    // a hair below the fit is already at it (no Plus; 1480 x 1300 draws c = p = fit = 1.25); a fit a hair above 125 % is reached by 125 %.
    [Theory]
    [InlineData(1 - 1e-9, 876 / 684.0, 912 / 720.0, UiScale.Percent150, UiScale.Percent100)]
    [InlineData(1 + 1e-9, 876 / 684.0, 912 / 720.0, UiScale.Percent150, UiScale.Percent100)]
    [InlineData(1.25 - 1e-9, 1.25, 1.25, null, UiScale.Percent100)]
    [InlineData(1.0, 1.3, 1.25 + 1e-9, UiScale.Percent125, UiScale.Percent100)]
    public void Next_MaximizedAuto_ScalesWithinAHairCountAsEqual(double chrome, double page, double fit, UiScale? plus, UiScale? minus)
    {
        var drawn = new MaximizedScales(chrome, page, fit);
        Assert.Equal(plus, UiScales.Next(UiScale.Auto, 912, ScaleShortcut.Larger, drawn));
        Assert.Equal(minus, UiScales.Next(UiScale.Auto, 912, ScaleShortcut.Smaller, drawn));
    }

    [Fact] public void Next_MaximizedAutoReset_GivesAuto() => Assert.Equal(UiScale.Auto, UiScales.Next(UiScale.Auto, 912, ScaleShortcut.Reset, Drawn(2560 / 1.5, 912, UiScale.Auto)));

    // A fixed percent steps from its percent also while maximized (150 % capped at 1.27 on that display still steps down to 125 %).
    [Fact] public void Next_MaximizedFixedPercent_StepsFromThePercent() => Assert.Equal(UiScale.Percent125, UiScales.Next(UiScale.Percent150, 912, ScaleShortcut.Smaller, Drawn(2560 / 1.5, 912, UiScale.Percent150)));

    // From what a step under Otomatik gave, the keys step as a fixed percent does. On the owner's display Plus lands on 150 % (then Minus
    // 125 %, Plus nothing) and Minus on 100 % (then Minus 75 %, Plus 125 %).
    [Fact]
    public void Next_MaximizedAfterAStep_StepsAsAFixedPercent()
    {
        var at150 = Drawn(2560 / 1.5, 912, UiScale.Percent150);
        Assert.Equal(UiScale.Percent125, UiScales.Next(UiScale.Percent150, 912, ScaleShortcut.Smaller, at150));
        Assert.Null(UiScales.Next(UiScale.Percent150, 912, ScaleShortcut.Larger, at150));
        var at100 = Drawn(2560 / 1.5, 912, UiScale.Percent100);
        Assert.Equal(UiScale.Percent75, UiScales.Next(UiScale.Percent100, 912, ScaleShortcut.Smaller, at100));
        Assert.Equal(UiScale.Percent125, UiScales.Next(UiScale.Percent100, 912, ScaleShortcut.Larger, at100));
    }

    // Scales that are not usable numbers are ignored: the step starts from Otomatik's factor, as in a normal window.
    [Theory]
    [InlineData(double.NaN, 1.0, 1.0)]
    [InlineData(1.0, 0, 1.0)]
    [InlineData(1.0, 1.0, -1)]
    [InlineData(double.PositiveInfinity, 1.4, 1.4)]
    public void Next_MaximizedScalesNotUsable_StepFromTheFactor(double chrome, double page, double fit) =>
        Assert.Equal(UiScale.Percent125, UiScales.Next(UiScale.Auto, 1032, ScaleShortcut.Larger, new MaximizedScales(chrome, page, fit)));

    static T InLanguage<T>(string id, Func<T> read)
    {
        var previous = Strings.Current;
        try
        {
            Strings.Use(StringTable.Build(id, TestLanguage.Load(id), TestLanguage.Load(Locales.English)));
            return read();
        }
        finally { Strings.Use(previous); }
    }

    [Fact] public void Label_TurkishPutsThePercentFirst() => Assert.Equal("%50", InLanguage(Locales.Turkish, () => UiScales.Label(UiScale.Percent50, Locales.Turkish)));

    [Fact] public void Label_English() => Assert.Equal("50%", InLanguage(Locales.English, () => UiScales.Label(UiScale.Percent50, Locales.English)));

    [Fact] public void Label_AutoIsTheLanguagesWord() => Assert.Equal("Automatic", InLanguage(Locales.English, () => UiScales.Label(UiScale.Auto, Locales.English)));

    [Fact]
    public void Label_HasNoFormatCharacters()
    {
        foreach (var id in Locales.All)
            foreach (var scale in Enum.GetValues<UiScale>())
            {
                var text = InLanguage(id, () => UiScales.Label(scale, id));
                Assert.NotEmpty(text);
                Assert.DoesNotContain(text, c => char.GetUnicodeCategory(c) == UnicodeCategory.Format);
            }
    }

    static readonly ScreenRect Work = new(0, 0, 1920, 1032);

    [Fact]
    public void Recentred_KeepsTheCentre()
    {
        var window = new ScreenRect(400, 200, 1584, 920);
        var moved = ShellFrame.Recentred(window, 592, 360, Work);
        Assert.Equal((window.Left + window.Right) / 2, (moved.Left + moved.Right) / 2, 9);
        Assert.Equal((window.Top + window.Bottom) / 2, (moved.Top + moved.Bottom) / 2, 9);
        Assert.Equal((592.0, 360.0), (moved.Width, moved.Height));
    }

    [Theory]
    [InlineData(-300, 200)] [InlineData(1700, 200)] [InlineData(400, -300)] [InlineData(400, 900)]
    public void Recentred_ClampsIntoTheWorkArea(double left, double top)
    {
        var moved = ShellFrame.Recentred(new ScreenRect(left, top, left + 1184, top + 720), 1480, 900, Work);
        Assert.True(moved.Left >= Work.Left && moved.Top >= Work.Top && moved.Right <= Work.Right && moved.Bottom <= Work.Bottom, moved.ToString());
    }

    [Fact]
    public void Recentred_LargerThanTheArea_SitsAtTopLeft()
    {
        var work = new ScreenRect(100, 50, 1100, 650);
        var moved = ShellFrame.Recentred(new ScreenRect(300, 200, 1484, 920), 1184, 720, work);
        Assert.Equal((100.0, 50.0), (moved.Left, moved.Top));
        Assert.Equal((1284.0, 770.0), (moved.Right, moved.Bottom));
    }

    [Theory]
    [InlineData(double.NaN, 1032, 1.5, 1.0)] [InlineData(1920, 0, 1.25, 1.0)] [InlineData(-5, 1032, 1.5, 1.0)]
    [InlineData(double.PositiveInfinity, 1032, 0.5, 0.5)]
    public void NormalScale_UnusableArea_IsTheFactorAtMostOne(double w, double h, double factor, double expected) =>
        Assert.Equal(expected, ShellFrame.NormalScale(w, h, factor));

    // A pick made while maximized: the restored window (its old rectangle) takes the new scale's size around its own centre.
    [Fact]
    public void NormalWindow_AfterAMaximizedPick_ResizesTheRestoredRectangleAroundItsCentre()
    {
        var restored = new ScreenRect(368, 156, 368 + 1184, 156 + 720);
        var placed = ShellFrame.NormalWindow(restored, Work, 0.5);
        Assert.Equal(0.5, placed.Scale);
        Assert.Equal((592.0, 360.0), (placed.Rect.Width, placed.Rect.Height));
        Assert.Equal((restored.Left + restored.Right) / 2, (placed.Rect.Left + placed.Rect.Right) / 2, 9);
        Assert.Equal((restored.Top + restored.Bottom) / 2, (placed.Rect.Top + placed.Rect.Bottom) / 2, 9);
    }

    [Fact]
    public void NormalWindow_LargeChoice_IsFittedAndMovedIntoTheArea()
    {
        var placed = ShellFrame.NormalWindow(new ScreenRect(1500, 700, 1500 + 1184, 700 + 720), Work, 1.5);
        Assert.Equal(1032 / 720.0, placed.Scale, 9);
        Assert.True(placed.Rect.Left >= 0 && placed.Rect.Top >= 0 && placed.Rect.Right <= Work.Right + 1e-9 && placed.Rect.Bottom <= Work.Bottom + 1e-9);
        Assert.Equal(1184 * placed.Scale, placed.Rect.Width, 9);
    }

    [Fact]
    public void NormalWindow_UnusableArea_GivesScaleAtMostOne() =>
        Assert.Equal(1.0, ShellFrame.NormalWindow(new ScreenRect(10, 20, 1194, 740), new ScreenRect(0, 0, double.NaN, 0), 1.5).Scale);

    // The window refitted to the monitor it is on (final fix wave, Important 1): a 4K work area at 100 % (Otomatik 1.5) with a 1080p one
    // right of it (Otomatik 1), in the window's device-independent pixels.
    static readonly ScreenRect Uhd = new(0, 0, 3840, 2112);
    static readonly ScreenRect Hd = new(3840, 0, 5760, 1032);

    static ScreenRect Sized(double left, double top, double scale) => new(left, top, left + 1184 * scale, top + 720 * scale);

    static NormalPlacement Acted(NormalPlacement? placed) => placed ?? throw new Xunit.Sdk.XunitException("the window was left as it was");

    static bool Inside(ScreenRect rect, ScreenRect work) =>
        rect.Left >= work.Left - 1e-9 && rect.Top >= work.Top - 1e-9 && rect.Right <= work.Right + 1e-9 && rect.Bottom <= work.Bottom + 1e-9;

    [Fact]
    public void Refit_AutoOnASmallerMonitor_ShrinksToFit()
    {
        // The 4K screen's 1776 x 1080 window dropped onto the 1080p one, taller than its work area.
        var dropped = Sized(3700, 100, 1.5);
        var placed = Acted(ShellFrame.Refit(dropped, Hd, UiScale.Auto, maximized: false));
        Assert.Equal(1.0, placed.Scale);
        Assert.Equal((1184.0, 720.0), (placed.Rect.Width, placed.Rect.Height));
        Assert.True(Inside(placed.Rect, Hd), placed.Rect.ToString());
        Assert.Equal(ShellFrame.NormalWindow(dropped, Hd, 1.0), placed);
    }

    [Fact]
    public void Refit_AutoOnALargerMonitor_GrowsToItsAutoStep()
    {
        // The 1080p screen's 1184 x 720 window started (or dropped) on the 4K screen: Otomatik is 1.5 there.
        var dropped = Sized(1200, 600, 1);
        var placed = Acted(ShellFrame.Refit(dropped, Uhd, UiScale.Auto, maximized: false));
        Assert.Equal(1.5, placed.Scale);
        Assert.Equal((1776.0, 1080.0), (placed.Rect.Width, placed.Rect.Height));
        // It fits around its old centre, so it keeps that centre.
        Assert.Equal((dropped.Left + dropped.Right) / 2, (placed.Rect.Left + placed.Rect.Right) / 2, 9);
        Assert.Equal((dropped.Top + dropped.Bottom) / 2, (placed.Rect.Top + placed.Rect.Bottom) / 2, 9);
    }

    [Fact]
    public void Refit_FixedPercentThatDoesNotFit_IsCappedAsTheSpecTableSays()
    {
        // 150 % from the 4K screen dropped on a 1920 x 1032 work area: the spec's table gives 1.4333 there.
        var dropped = Sized(4000, 0, 1.5);
        var placed = Acted(ShellFrame.Refit(dropped, Hd, UiScale.Percent150, maximized: false));
        Assert.Equal(1.4333, placed.Scale, 4);
        Assert.Equal(1032.0, placed.Rect.Height, 9);
        Assert.True(Inside(placed.Rect, Hd), placed.Rect.ToString());
    }

    [Fact]
    public void Refit_MustMove_MovesTheLeastDistanceIntoTheWorkArea()
    {
        // Grown near the 4K area's bottom right corner: the new size around the old centre sticks out, so it moves just inside.
        var dropped = Sized(3200, 1700, 1);
        var placed = Acted(ShellFrame.Refit(dropped, Uhd, UiScale.Auto, maximized: false));
        Assert.Equal((Uhd.Right, Uhd.Bottom), (placed.Rect.Right, placed.Rect.Bottom));
        Assert.Equal((1776.0, 1080.0), (placed.Rect.Width, placed.Rect.Height));
    }

    [Theory]
    [InlineData(368, 156)] [InlineData(30, 300)] [InlineData(1500, 700)] [InlineData(-400, 500)]
    public void Refit_AlreadyTheRightSize_IsLeftWhereItIs(double left, double top)
    {
        // A drag on the same monitor, also one that leaves the window partly off the work area: no resize and no move.
        Assert.Null(ShellFrame.Refit(Sized(left, top, 1), Work, UiScale.Auto, maximized: false));
        Assert.Null(ShellFrame.Refit(Sized(left, top, 0.75), Work, UiScale.Percent75, maximized: false));
    }

    [Fact]
    public void Refit_OnAnotherMonitorWithTheSameSize_KeepsItsPlace() =>
        // Dropped across two 1080p screens: the size is already right there, so it stays as the user dropped it.
        Assert.Null(ShellFrame.Refit(Sized(3500, 200, 1), Hd, UiScale.Auto, maximized: false));

    [Fact]
    public void Refit_WithinADipOfTheSize_IsLeftAlone() =>
        // A DPI change rounds the window to whole device pixels: a fraction of a DIP is no reason to resize.
        Assert.Null(ShellFrame.Refit(new ScreenRect(368, 156, 368 + 1184.6, 156 + 719.5), Work, UiScale.Auto, maximized: false));

    [Fact]
    public void Refit_Maximized_IsNeverResized() =>
        Assert.Null(ShellFrame.Refit(Sized(3700, 100, 1.5), Hd, UiScale.Auto, maximized: true));

    [Fact]
    public void Refit_UnusableWorkArea_IsLeftAlone() =>
        Assert.Null(ShellFrame.Refit(Sized(10, 20, 1.5), new ScreenRect(0, 0, double.NaN, 0), UiScale.Auto, maximized: false));

    // The window sets its place and size one property at a time; the order keeps each step inside the larger rectangle that lies in the work
    // area, so no step puts most of the window on another monitor (which would hand it that monitor's DPI half way).
    [Fact]
    public void MovesFirst_Growing_TakesItsPlaceFirst() =>
        Assert.True(ShellFrame.MovesFirst(Sized(1200, 600, 1), Sized(996, 480, 1.5), Uhd));

    [Fact]
    public void MovesFirst_ShrinkingInsideTheWorkArea_TakesItsSizeFirst() =>
        Assert.False(ShellFrame.MovesFirst(Sized(100, 0, 1.25), Sized(248, 90, 1), Work));

    [Fact]
    public void MovesFirst_ShrinkingAcrossAMonitorEdge_TakesItsPlaceFirst() =>
        // Mostly on the 1080p screen with its left part still on the 4K one: shrinking in place first would leave most of it on the 4K screen.
        Assert.True(ShellFrame.MovesFirst(Sized(3248, 100, 1.25), Sized(3840, 190, 1), Hd));
}
