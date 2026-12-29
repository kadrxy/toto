namespace TrialsOverlay.Core.Tests;

// The numbers are the game's own Progress pages of 2026-12-28 and the tables behind them.
public sealed class XpRulesTests
{
    [Theory]
    [InlineData("programCoreCH", "DT_Trial", "Hard", "BPlus", 1165, true, null, 1500, 975, 1165, 500, 0, 4140)]
    [InlineData("programCoreAR", "RES_MT01", "Insane", "AMinus", 325, false, null, 1500, 825, 325, 0, 0, 2650)]
    [InlineData("programCoreAR", "RES_MT01", "Insane", "AMinus", 225, false, null, 1500, 825, 225, 0, 0, 2550)]
    [InlineData("programChristmas3", "CHJ_MT03", "Insane", "AMinus", 905, true, null, 1500, 825, 905, 500, 0, 3730)]
    [InlineData("programCHAIN", "CHJ_MT03", "Insane", "A", 640, true, 10, 1500, 900, 640, 500, 1000, 4540)]
    [InlineData("programCHAIN", "SM_Trial", "Easy", "F", 0, false, 1, 500, 225, 0, 0, 0, 725)]
    public void For_IsTheProgressPage(string program, string trial, string difficulty, string grade, int performance, bool secondary, int? stage,
        int completion, int gradeXp, int counted, int second, int stageXp, int total)
    {
        var xp = XpRules.For(program, trial, difficulty, grade, performance, secondary, stage)!;
        Assert.Equal(new MatchXp(completion, gradeXp, counted, second, stageXp), xp);
        Assert.Equal(total, xp.Total);
    }

    [Theory]
    [InlineData(1, 0)] [InlineData(2, 250)] [InlineData(3, 250)] [InlineData(4, 500)] [InlineData(6, 500)] [InlineData(7, 750)] [InlineData(9, 750)]
    [InlineData(10, 1000)] [InlineData(25, 1000)]
    public void For_AnEscalationStageHasItsBonus(int stage, int bonus) =>
        Assert.Equal(bonus, XpRules.For("programCHAIN", "RES_MT01", "Hard", "B", 100, false, stage)!.Stage);

    [Fact] public void For_PerformanceHasItsBounds()
    {
        Assert.Equal(3000, XpRules.For("programCoreCH", "SM_Trial", "Normal", "APlus", 4125, false, null)!.Performance);
        Assert.Equal(0, XpRules.For("programCoreCH", "SM_Trial", "Normal", "APlus", -5, false, null)!.Performance);
    }

    // No number is shown rather than a wrong one.
    [Theory]
    [InlineData("programWeekly", "RES_MT01", "Hard", "B", null)]
    [InlineData("programReborn", "RES_MT01", "Hard", "B", null)]
    [InlineData("programCoreCH", "RES_Hunt", "Hard", "B", null)]
    [InlineData("programCoreCH", "RES_MT01", "Ultra", "B", null)]
    [InlineData("programCoreCH", "RES_MT01", null, "B", null)]
    [InlineData("programCoreCH", "RES_MT01", "Hard", "S", null)]
    [InlineData("programCHAIN", "RES_MT01", "Hard", "B", null)]
    public void For_WhatIsNotKnown_IsNull(string program, string trial, string? difficulty, string grade, int? stage) =>
        Assert.Null(XpRules.For(program, trial, difficulty, grade, 100, false, stage));

    [Theory]
    [InlineData("SM_Trial", true)] [InlineData("RES_MT01", false)] [InlineData("chj_mt02", false)]
    [InlineData("MT01", null)] [InlineData("RES_MT1", null)] [InlineData("RES_MTxx", null)] [InlineData("", null)]
    public void IsMain_ReadsTheId(string id, bool? main) => Assert.Equal(main, XpRules.IsMain(id));

    [Fact] public void Tokens_MainTen_ChallengeFive() =>
        Assert.Equal((10, 5, 0), (XpRules.Tokens("SM_Trial"), XpRules.Tokens("RES_MT01"), XpRules.Tokens("Lobby")));

    [Theory]
    [InlineData(1, 1000)] [InlineData(2, 1025)] [InlineData(3, 1050)] [InlineData(12, 1325)] [InlineData(85, 3525)] [InlineData(86, 3550)] [InlineData(87, 3575)]
    [InlineData(96, 3900)] [InlineData(97, 3950)] [InlineData(98, 4000)]
    public void Need_IsTheGamesBar(int level, int need) => Assert.Equal(need, XpRules.Need(level));

    [Fact] public void Need_GrowsInTheGamesSteps()
    {
        for (var level = 1; level < XpRules.MaxLevel - 1; level++)
        {
            var step = XpRules.Need(level + 1) - XpRules.Need(level);
            Assert.True(step is 25 or 50, level + ": " + step);
        }
    }

    // The first trial after the owner's prestige: 2550 XP, and the game's page said level 3, 525/1050.
    // After five such trials it said level 12, 100/1325: the bars from 1 to 11 are 12650 together.
    [Theory] [InlineData(1, 3, 525)] [InlineData(5, 12, 100)]
    public void Advance_FromTheStartOfAPrestige_IsTheGamesPage(int trials, int level, int xp)
    {
        var at = (Level: 1, Xp: 0);
        for (var i = 0; i < trials; i++) at = XpRules.Advance(at.Level, at.Xp, 2550);
        Assert.Equal((level, xp), at);
    }

    [Theory]
    [InlineData(87, 1485, 2650, 88, 560)]
    [InlineData(87, 0, 3574, 87, 3574)]
    [InlineData(87, 0, 3575, 88, 0)]
    [InlineData(87, 1485, 10000, 90, 660)]
    [InlineData(96, 1810, 2600, 97, 510)]
    [InlineData(98, 3800, 10000, 99, 0)]
    [InlineData(99, 0, 10000, 99, 0)]
    [InlineData(5, 100, -50, 5, 100)]
    public void Advance_TakesTheLevels(int level, int xp, int gain, int nextLevel, int nextXp) =>
        Assert.Equal((nextLevel, nextXp), XpRules.Advance(level, xp, gain));

    // Whatever the way is cut into, it ends at the goal: the sum the calculator counts with is the sum the levels take.
    [Fact] public void Remaining_IsWhatAdvanceNeeds()
    {
        for (var level = 1; level < XpRules.MaxLevel; level += 7)
            for (var goal = level + 1; goal <= XpRules.MaxLevel; goal += 5)
            {
                var xp = XpRules.Need(level) / 3;
                var left = XpRules.Remaining(level, xp, goal);
                Assert.Equal((goal, 0), XpRules.Advance(level, xp, left));
                Assert.Equal(goal - 1, XpRules.Advance(level, xp, left - 1).Level);
            }
        Assert.Equal(0, XpRules.Remaining(90, 100, 90));
        Assert.Equal(0, XpRules.Remaining(90, 100, 80));
    }

    [Theory]
    [InlineData(0, 100, 0)] [InlineData(1, 100, 1)] [InlineData(100, 100, 1)] [InlineData(101, 100, 2)] [InlineData(500, 0, 500)]
    public void Trials_RoundUp(int remaining, int each, int trials) => Assert.Equal(trials, XpRules.Trials(remaining, each));

    [Theory]
    [InlineData(0, 2500, 0, 5, 0, 0)]
    [InlineData(30000, 2500, 300, 5, 0, 3)]   // the tokens are there: no trial first
    [InlineData(25000, 2500, 200, 5, 2, 2)]   // two trials bring the rest under two Rebirths
    [InlineData(9000, 9000, 0, 5, 1, 0)]      // no tokens: one trial ends it
    [InlineData(12000, 1000, 90, 5, 2, 1)]    // the tokens of the two trials buy the Rebirth
    [InlineData(5000, 1000, 1000, 5, 0, 1)]   // never more Rebirths than the sum needs
    [InlineData(3000, 1000, 0, 0, 3, 0)]
    public void WithRebirths_IsTheShortestWay(int remaining, int each, int tokens, int tokensEach, int trials, int rebirths) =>
        Assert.Equal((trials, rebirths), XpRules.WithRebirths(remaining, each, tokens, tokensEach));
}
