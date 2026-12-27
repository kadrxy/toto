using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class StartupCommandTests
{
    const string Exe = @"C:\Games\TOTO\TrialsOverlay.exe";

    [Fact] public void For_QuotesThePathAndAddsTray() => Assert.Equal("\"C:\\Games\\TOTO\\TrialsOverlay.exe\" --tray", StartupCommand.For(Exe));

    [Fact] public void For_PathWithSpaces() =>
        Assert.Equal("\"C:\\Program Files\\TOTO\\TrialsOverlay.exe\" --tray", StartupCommand.For(@"C:\Program Files\TOTO\TrialsOverlay.exe"));

    [Fact] public void IsOurs_SamePath() => Assert.True(StartupCommand.IsOurs(StartupCommand.For(Exe), Exe));

    [Fact] public void IsOurs_MovedExe_IsOurs() => Assert.True(StartupCommand.IsOurs("\"D:\\Old\\TrialsOverlay.exe\" --tray", Exe));

    [Fact] public void IsOurs_CaseIgnored() => Assert.True(StartupCommand.IsOurs("\"d:\\old\\trialsoverlay.EXE\" --tray", Exe));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\"C:\\Games\\Other.exe\" --tray")]
    [InlineData("\"C:\\Games\\TOTO\\TrialsOverlay.exe\"")]
    [InlineData("C:\\Games\\TOTO\\TrialsOverlay.exe --tray")]
    [InlineData("\"C:\\Games\\TOTO\\TrialsOverlay.exe\" --tray --x")]
    [InlineData("\"C:\\Games\\TOTO\\TrialsOverlay.exe\"  --tray")]
    [InlineData("\"TOTO\\TrialsOverlay.exe\" --tray")]
    [InlineData("\"C:\\x\\TrialsOverlay.exe\"")]
    [InlineData("\"C:\\a\" \"C:\\b\\TrialsOverlay.exe\" --tray")]
    public void IsOurs_Rejects(string? value) => Assert.False(StartupCommand.IsOurs(value, Exe));

    // Final fix wave K5-m5: only an exe named TrialsOverlay.exe writes the entry (the name IsOurs then finds in it); another host, dotnet
    // running the dll, is refused with its file name as the reason, so the switch shows an error instead of a silent "on".
    [Theory]
    [InlineData(@"C:\Games\TOTO\TrialsOverlay.exe")]
    [InlineData(@"D:\x\trialsoverlay.EXE")]
    public void Refusal_TheReleaseExe_IsNull(string exePath) => Assert.Null(StartupCommand.Refusal(exePath));

    [Theory]
    [InlineData(@"C:\Program Files\dotnet\dotnet.exe", "dotnet.exe")]
    [InlineData(@"C:\Games\TOTO\TrialsOverlay.dll", "TrialsOverlay.dll")]
    [InlineData(@"C:\Games\TOTO\TrialsOverlay2.exe", "TrialsOverlay2.exe")]
    [InlineData(@"C:\Games\TOTO\", @"C:\Games\TOTO\")]
    public void Refusal_AnotherHost_IsItsFileName(string exePath, string reason) => Assert.Equal(reason, StartupCommand.Refusal(exePath));

    [Fact] public void ExeName_IsTheOneIsOursFindsInTheValue() => Assert.True(StartupCommand.IsOurs("\"C:\\x\\" + StartupCommand.ExeName + "\" --tray", Exe));

    [Fact]
    public void Change_Table()
    {
        var ours = StartupCommand.For(Exe);
        Assert.Equal(StartupChange.None, StartupCommand.Change(true, ours, Exe));
        Assert.Equal(StartupChange.Write, StartupCommand.Change(true, "\"D:\\Old\\TrialsOverlay.exe\" --tray", Exe));
        Assert.Equal(StartupChange.Write, StartupCommand.Change(true, null, Exe));
        Assert.Equal(StartupChange.Remove, StartupCommand.Change(false, ours, Exe));
        Assert.Equal(StartupChange.Remove, StartupCommand.Change(false, "\"D:\\Old\\TrialsOverlay.exe\" --tray", Exe));
        Assert.Equal(StartupChange.None, StartupCommand.Change(false, "\"C:\\Games\\Other.exe\" --tray", Exe));
        Assert.Equal(StartupChange.None, StartupCommand.Change(false, null, Exe));
        // A foreign value whose quoted part holds another quote (another program's command naming our exe as an argument) is never removed;
        // the switch on replaces it with ours.
        const string quotedForeign = "\"C:\\a\" \"C:\\b\\TrialsOverlay.exe\" --tray";
        Assert.Equal(StartupChange.None, StartupCommand.Change(false, quotedForeign, Exe));
        Assert.Equal(StartupChange.Write, StartupCommand.Change(true, quotedForeign, Exe));
    }
}
