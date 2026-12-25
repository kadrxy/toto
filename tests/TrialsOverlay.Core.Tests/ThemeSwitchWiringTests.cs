using System.Text.RegularExpressions;

namespace TrialsOverlay.Core.Tests;

/// <summary>The app's theme switch wiring in <c>App.xaml.cs</c>, read as text (the App assembly is not referenced by the tests).</summary>
public sealed class ThemeSwitchWiringTests
{
    static string Compact(string text) => Regex.Replace(text, @"\s+", "");

    // Final fix wave M2: after a theme switch the window, the online part and the island take the new shell each on its own
    // (Steps.RunEach): a throw in one neither skips the others nor reaches the dispatcher's handler, which would shut the app down,
    // and the reason shows on the theme row of the shell the window shows.
    [Fact]
    public void SwitchTheme_HandsTheShellOverStepByStep()
    {
        var app = Compact(File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "App.xaml.cs")));
        Assert.Contains(Compact("var failed = Steps.RunEach(() => window.UseShell(next), () => _online?.UseShell(next), () => _island?.UseLive(next.Live));"), app, StringComparison.Ordinal);
        Assert.Contains(Compact("window.Shell.Settings.Design.ShowThemeError(failed ?? _themeError);"), app, StringComparison.Ordinal);
        Assert.DoesNotContain(Compact("window.UseShell(next);"), app, StringComparison.Ordinal);
        Assert.DoesNotContain(Compact("_island?.UseLive(next.Live);"), app, StringComparison.Ordinal);
    }

    // Final fix wave T8F-m1: a shell lets go of each of its four hosts on its own (Steps.RunEach, whose order and catch StepsTests pins), so
    // a throw in the first release skips none of the others and no subscription to the shared store, drafts or keys stays behind; Rebuild
    // still ignores a release that failed (for the old shell the switch already happened).
    [Fact]
    public void Release_LetsGoOfEachHostOnItsOwn()
    {
        var shell = Compact(File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "ShellView.xaml.cs")));
        Assert.Contains(Compact("public string? Release() => Steps.RunEach(LiveHost.Release, StatsHost.Release, SettingsHost.Release, AccessHost.StopMotion);"),
            shell, StringComparison.Ordinal);
        var setup = Compact(File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "ShellSetup.cs")));
        Assert.Contains(Compact("next.Release();"), setup, StringComparison.Ordinal);
        Assert.Contains(Compact("old.Release();"), setup, StringComparison.Ordinal);
    }
}
