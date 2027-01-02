namespace TrialsOverlay.Core.Tests;

// The local player line (spec D): "[local] Player Init Replicated. Player Id = <name> [<tag>] [<profile id>]". The names
// and ids below are made up; the shape is the game's own (2026-12-07 log).
public class LocalPlayerTests
{
    const string Ts = "[2026.12.07-10.43.46:334][101]";
    const string Id = "1b2c3d4e-57f1-64a9-d5d3-7da70df6d424";

    static string Local(string name, string id = Id, string tag = "0TJbT") =>
        Ts + "RB:  [local] Player Init Replicated. Player Id = " + name + " [" + tag + "] [" + id + "],  Player Slot = 11, IsLocallyControlled = Yes ";

    static string Other(string shown, string name, string id = "a905ebdf-0000-4000-8000-000000000001") =>
        Ts + "RB:  [" + shown + "] Player Init Replicated. Player Id = " + name + " [a1B2c] [" + id + "],  Player Slot = 14, IsLocallyControlled = No ";

    [Fact] public void Parse_LocalLine_GivesProfileIdAndName()
    {
        var e = Assert.IsType<LocalPlayerEvent>(LogParser.Parse(Local("Moth 99km/h")));
        Assert.Equal(new LocalPlayer(Id, "Moth 99km/h"), e.Player);
        Assert.Equal(new DateTime(2026, 12, 7, 10, 43, 46, 334), e.Time);
    }

    [Fact] public void Parse_LocalLine_UppercaseIdIsLowercased() =>
        Assert.Equal(Id, Assert.IsType<LocalPlayerEvent>(LogParser.Parse(Local("Moth", Id.ToUpperInvariant()))).Player.ProfileId);

    [Theory]
    [InlineData("童童")]
    [InlineData("A [B] C")]
    [InlineData("x] [y")]
    public void Parse_LocalLine_KeepsUnusualNames(string name) =>
        Assert.Equal(name, Assert.IsType<LocalPlayerEvent>(LogParser.Parse(Local(name))).Player.Name);

    [Fact] public void Parse_LocalLine_NameIsCleanedAndCut()
    {
        Assert.Equal("ab", Assert.IsType<LocalPlayerEvent>(LogParser.Parse(Local("a\u0007b"))).Player.Name);
        Assert.Equal(LocalPlayer.MaxName, Assert.IsType<LocalPlayerEvent>(LogParser.Parse(Local(new string('n', 300)))).Player.Name.Length);
    }

    [Fact] public void Parse_LocalLine_WithTrailingCarriageReturn() =>
        Assert.IsType<LocalPlayerEvent>(LogParser.Parse(Local("Moth") + "\r"));

    [Fact] public void Parse_LocalLine_WithoutTimestamp() =>
        Assert.Null(Assert.IsType<LocalPlayerEvent>(LogParser.Parse(Local("Moth")[Ts.Length..])).Time);

    // Other players' lines never count, a player who calls themself "local" included.
    [Theory]
    [InlineData("Lantern_Wisp42", "Lantern_Wisp42")]
    [InlineData("雾灯行者", "雾灯行者")]
    [InlineData("local", "local")]
    [InlineData("x] [local", "x] [local")]
    [InlineData("a, IsLocallyControlled = Yes", "a, IsLocallyControlled = Yes")]
    public void A_remote_line_is_never_a_local_player(string shown, string name) => Assert.IsNotType<LocalPlayerEvent>(LogParser.Parse(Other(shown, name)));

    [Fact] public void Parse_OtherPlayer_NamedToLookLikeTheLocalLine_IsNotLocal() =>
        Assert.IsNotType<LocalPlayerEvent>(LogParser.Parse(Other("x", "y] Player Init Replicated. Player Id = z [abcde] [" + Id + "],  Player Slot = 1, IsLocallyControlled = Yes")));

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("1b2c3d4e-57f1-64a9-d5d3-7da70df6d42")]
    [InlineData("1b2c3d4e57f164a9d5d37da70df6d424")]
    [InlineData("1b2c3d4e-57f1-64a9-d5d3-7da70df6d42g")]
    [InlineData("{1b2c3d4e-57f1-64a9-d5d3-7da70df6d424}")]
    public void Parse_LocalLine_BadIdIgnored(string id) => Assert.Null(LogParser.Parse(Local("Moth", id)));

    [Theory]
    [InlineData(Ts + "RB:  [local] Player Init Replicated. Player Id = Moth [0TJbT] [" + Id + "],  Player Slot = 11")]
    [InlineData(Ts + "RB:  [local] Player Init Replicated. Player Id =  [0TJbT] [" + Id + "],  Player Slot = 11, IsLocallyControlled = Yes ")]
    [InlineData(Ts + "RB:  [local] Player Init Replicated. Player Id = Moth [" + Id + "],  Player Slot = 11, IsLocallyControlled = Yes ")]
    [InlineData(Ts + "RB:  Player Init Replicated. Player Id = Moth [0TJbT] [" + Id + "],  Player Slot = 11, IsLocallyControlled = Yes ")]
    [InlineData(Ts + "LogTemp: [local] Player Init Replicated. Player Id = Moth [0TJbT] [" + Id + "],  Player Slot = 11, IsLocallyControlled = Yes ")]
    public void Parse_LocalLine_OtherShapesIgnored(string line) => Assert.Null(LogParser.Parse(line));

    [Fact] public void A_local_tagged_line_that_says_No_is_not_the_local_player() =>
        Assert.IsNotType<LocalPlayerEvent>(LogParser.Parse(Ts + "RB:  [local] Player Init Replicated. Player Id = Moth [0TJbT] [" + Id + "],  Player Slot = 11, IsLocallyControlled = No "));

    // A name is text from a stranger: it may hold any other line's marker, the game's own included.
    [Theory]
    [InlineData("LogExit: Exiting.")]
    [InlineData("Variator Active: MirrorWorld")]
    [InlineData("GamePhase changed to RoundCompleting")]
    [InlineData("Server GamePhase changed to StageStarted but forcing populating state")]
    [InlineData("LogLoad: LoadMap: /Game/Maps/Lobby/Lobby_Persistent")]
    [InlineData("GameStageInfo changed. Program ID: p, Trial ID: t, Program difficulty: d")]
    [InlineData("StageReady. Trial ID: t")]
    [InlineData("LogQos: Display: Current: eu-west")]
    [InlineData("RB:  Scoring: End of trial programHunt SMC_Hunt, mode Hunt")]
    public void A_name_holding_another_lines_text_is_no_other_event(string name)
    {
        foreach (var shown in new[] { "x", name })
            Assert.Null(LogParser.Parse(Other(shown, name)));
        Assert.IsType<LocalPlayerEvent>(LogParser.Parse(Local(name)));
    }

    // A player line that gives nothing (an empty id, a very long name) is not read as anything else.
    [Theory]
    [InlineData("LogExit: Exiting.")]
    [InlineData("Variator Active: MirrorWorld")]
    public void A_player_line_that_is_dropped_is_no_other_event_either(string name)
    {
        Assert.Null(LogParser.Parse(Local(name, "00000000-0000-0000-0000-000000000000")));
        // A long name of another player is cut, as everywhere.
        Assert.IsNotType<LocalPlayerEvent>(LogParser.Parse(Other("x", name + new string('n', 600))));
    }

    [Fact] public void A_long_hostile_line_is_read_in_bounded_time()
    {
        var name = string.Concat(Enumerable.Repeat("] Player Init Replicated. Player Id = a [b] [", 20_000));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        LogParser.Parse(Other("x", name));
        LogParser.Parse(Local(name));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), watch.Elapsed.ToString());
    }

    [Theory]
    [InlineData(Id, true)]
    [InlineData("00000000-0000-0000-0000-000000000000", false)]
    [InlineData("1B2C3D4E-57F1-64A9-D5D3-7DA70DF6D424", false)]
    [InlineData("1b2c3d4e-57f1-64a9-d5d3-7da70df6d424\n", false)]
    [InlineData("1b2c3d4e-57f1-64a9-d5d3-7da70df6d424\r\nX-Evil: 1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsProfileId_LowercaseGuidWithDashesOnly(string? text, bool expected) => Assert.Equal(expected, LocalPlayer.IsProfileId(text));
}
