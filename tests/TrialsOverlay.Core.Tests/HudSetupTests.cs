using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

// What Düzen sets: when a piece shows, what it says, and the values put back when they are none of their own.
public class HudSetupTests
{
    static readonly DateTime Now = new(2026, 12, 29, 12, 0, 0);

    [Theory]
    [InlineData(HudShow.Always, true, true)] [InlineData(HudShow.Trial, true, false)] [InlineData(HudShow.Lobby, false, true)] [InlineData(HudShow.Off, false, false)]
    public void When_FollowsTheTrial(HudShow show, bool inTrial, bool inLobby)
    {
        var moment = new HudMoment();
        Assert.Equal((inTrial, inLobby), (moment.Shows(new HudWhen(show), true, 1, Now), moment.Shows(new HudWhen(show), false, 1, Now)));
        // Neither a change nor time moves these.
        Assert.Equal(inLobby, moment.Shows(new HudWhen(show), false, 2, Now.AddHours(1)));
    }

    [Fact]
    public void Change_ShowsForItsSecondsAfterWhatThePieceSaysChanged()
    {
        var (moment, when) = (new HudMoment(), new HudWhen(HudShow.Change, 5));
        Assert.True(moment.Shows(when, true, "a", Now));
        Assert.True(moment.Shows(when, true, "a", Now.AddSeconds(4.9)));
        Assert.False(moment.Shows(when, true, "a", Now.AddSeconds(5)));
        Assert.False(moment.Shows(when, true, new string('a', 1), Now.AddSeconds(60)));
        Assert.True(moment.Shows(when, true, "b", Now.AddSeconds(61)));
        Assert.False(moment.Shows(when, false, "b", Now.AddSeconds(66)));
        Assert.True(moment.Shows(when, false, null, Now.AddSeconds(67)));
        // More seconds bring it back at once, and a clock set back does not hold it.
        Assert.False(moment.Shows(when, false, null, Now.AddSeconds(80)));
        Assert.True(moment.Shows(new HudWhen(HudShow.Change, 30), false, null, Now.AddSeconds(80)));
        Assert.True(moment.Shows(when, false, null, Now));
        Assert.False(moment.Shows(when, false, null, Now.AddSeconds(5)));
    }

    [Fact]
    public void WhatChangedWhileNobodyAsked_ShowsAtTheNextLook()
    {
        var (moment, when) = (new HudMoment(), new HudWhen(HudShow.Change, 10));
        Assert.True(moment.Shows(when, false, 1, Now));
        Assert.True(moment.Shows(when, false, 2, Now.AddHours(2)));
        Assert.False(moment.Shows(when, false, 2, Now.AddHours(2).AddSeconds(10)));
    }

    [Fact]
    public void AnUnknownShowOrTime_IsTheDefault()
    {
        Assert.Equal(HudWhen.Always, new HudWhen((HudShow)9, 7).Valid());
        Assert.Equal(new HudWhen(HudShow.Change, 60), new HudWhen(HudShow.Change, 60).Valid());
        Assert.Equal((true, false), (HudWhen.Never.IsOff, HudWhen.Always.IsOff));
    }

    static IslandSetup Island(bool info, IslandParts parts) => HudSetup.Default.Island with { Info = info, Parts = parts };

    [Fact]
    public void Island_SaysTheInfoRowsPartsOnlyWhileItIsOn()
    {
        Assert.Equal(IslandParts.Time, Island(false, IslandParts.All).Says);
        Assert.Equal(IslandParts.None, Island(false, IslandParts.Map).Says);
        Assert.Equal(IslandParts.All, Island(true, IslandParts.All).Says);
    }

    [Fact]
    public void Island_AChipPressedTurnsItsPartOver()
    {
        // The time has nothing to do with the info row.
        Assert.Equal(Island(false, IslandParts.All & ~IslandParts.Time), Island(false, IslandParts.All).Toggle(IslandParts.Time));
        // The row is off: the chip asks for its own part alone.
        Assert.Equal(Island(true, IslandParts.Time | IslandParts.Map), Island(false, IslandParts.All).Toggle(IslandParts.Map));
        Assert.Equal(Island(true, IslandParts.Time | IslandParts.Map | IslandParts.Result), Island(true, IslandParts.Time | IslandParts.Map).Toggle(IslandParts.Result));
        // The last part takes the row with it, which comes back whole with the info key.
        Assert.Equal(Island(false, IslandParts.Map | IslandParts.Difficulty | IslandParts.Result), Island(true, IslandParts.Map).Toggle(IslandParts.Map));
        foreach (var part in new[] { IslandParts.Time, IslandParts.Map, IslandParts.Difficulty, IslandParts.Result })
            foreach (var info in new[] { true, false })
                Assert.Equal(!Island(info, IslandParts.All).Says.HasFlag(part), Island(info, IslandParts.All).Toggle(part).Says.HasFlag(part));
    }

    [Fact]
    public void Island_CutsWhatItLeavesOut()
    {
        var result = new TrialResult("A", 10200);
        var badge = new DifficultyBadge("X", "Normal", "#FFFFFF");
        var model = new IslandModel(IslandKind.Compact, "T") { Time = "1:00", Info = new IslandInfo("MAP", badge, result, 12) };
        Assert.Same(model, Island(true, IslandParts.All).Cut(model));
        Assert.Equal(model with { Time = null }, Island(true, IslandParts.All & ~IslandParts.Time).Cut(model));
        Assert.Equal(model with { Info = new IslandInfo("MAP", null) }, Island(true, IslandParts.Time | IslandParts.Map).Cut(model));
        Assert.Equal(model with { Info = new IslandInfo(null, badge) }, Island(true, IslandParts.Time | IslandParts.Difficulty).Cut(model));
        Assert.Equal(model with { Info = new IslandInfo(null, null, result, 12) }, Island(true, IslandParts.Time | IslandParts.Result).Cut(model));
        // Nothing left of the row: no row.
        Assert.Equal(model with { Info = null }, Island(true, IslandParts.Time).Cut(model));
        Assert.Equal(new IslandModel(IslandKind.Start, "T"), Island(true, IslandParts.None).Cut(new IslandModel(IslandKind.Start, "T")));
    }

    [Fact]
    public void Valid_PutsEveryBadValueBack()
    {
        var (nowhere, never) = (new HudPlace(double.NaN, 2), new HudWhen((HudShow)(-1), 0));
        var bad = new HudSetup(
            new IslandSetup((IslandDesign)77, nowhere, 60, 0, never, false, IslandParts.All | (IslandParts)64, HudSide.Free),
            new PanelSetup(nowhere, new PanelShape(1, 40, (PanelFlow)5), 101, never, true),
            new LevelSetup((LevelDesign)77, nowhere, 0, -5, never, LevelParts.All | (LevelParts)64),
            new GoalSetup((HudSide)77, nowhere, 0, 12, never));
        Assert.Equal(HudSetup.Default with { Panel = HudSetup.Default.Panel with { Shape = new PanelShape(100, PanelGrid.PerRowMost, PanelFlow.Rows) } }, bad.Valid());
        Assert.Equal(HudSetup.Default, HudSetup.Default.Valid());
    }

    [Fact]
    public void Reset_KeepsTheLooksAndTheInfoRow()
    {
        var hud = new HudSetup(
            new IslandSetup(IslandDesign.Capsule, new HudPlace(0.1, 0.2), 125, 85, HudWhen.Never, true, IslandParts.Time, HudSide.Left),
            new PanelSetup(new HudPlace(0.3, 0.4), new PanelShape(75, 3, PanelFlow.Columns), 70, HudWhen.Never, false),
            new LevelSetup(LevelDesign.Ring, new HudPlace(0.5, 0.6), 150, 55, HudWhen.Never, LevelParts.Numbers),
            new GoalSetup(HudSide.Free, new HudPlace(0.7, 0.8), 50, 40, HudWhen.Never));
        var expected = HudSetup.Default with
        {
            Island = HudSetup.Default.Island with { Design = IslandDesign.Capsule, Info = true }, Level = HudSetup.Default.Level with { Design = LevelDesign.Ring },
        };
        Assert.Equal(expected, hud.Reset());
        Assert.Equal(HudSetup.Default, HudSetup.Default.Reset());
    }

    // A piece of 100 x 20 at (200, 100).
    [Theory]
    [InlineData(250, 130, HudSide.Below)] [InlineData(250, 90, HudSide.Above)] [InlineData(190, 110, HudSide.Left)] [InlineData(310, 110, HudSide.Right)]
    [InlineData(250, 112, HudSide.Below)] [InlineData(250, 108, HudSide.Above)] [InlineData(203, 110, HudSide.Left)] [InlineData(297, 110, HudSide.Right)]
    [InlineData(180, 125, HudSide.Left)] [InlineData(195, 139, HudSide.Below)]
    [InlineData(250, 141, HudSide.Free)] [InlineData(250, 79, HudSide.Free)] [InlineData(149, 110, HudSide.Free)] [InlineData(351, 110, HudSide.Free)]
    public void ADraggedPart_HangsOnTheNearestSideOrComesFree(double x, double y, HudSide expected)
    {
        Assert.Equal(expected, HudDock.SideAt(x, y, 200, 100, 100, 20, 50, 20));
        if (expected != HudSide.Free) Assert.Equal(expected, HudDock.Nearest(x, y, 200, 100, 100, 20));
        else Assert.NotEqual(HudSide.Free, HudDock.Nearest(x, y, 200, 100, 100, 20));
    }

    [Fact]
    public void Default_IsTheOverlayAsItAlwaysWas()
    {
        var hud = HudSetup.Default;
        Assert.All(new[] { hud.Island.When, hud.Panel.When, hud.Level.When, hud.Goal.When }, when => Assert.Equal(HudWhen.Always, when));
        Assert.All(new[] { hud.Island.Opacity, hud.Panel.Opacity, hud.Level.Opacity, hud.Goal.Opacity }, opacity => Assert.Equal(100, opacity));
        Assert.Equal((HudSide.Below, HudSide.Below, true, false), (hud.Goal.Side, hud.Island.MapSide, hud.Panel.Names, hud.Goal.IsFree));
        Assert.Contains(HudSize.Opaque, HudSize.Opacities);
        Assert.Contains(HudWhen.DefaultSeconds, HudWhen.Times);
    }
}
