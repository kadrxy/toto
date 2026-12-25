using System.Text.RegularExpressions;

namespace TrialsOverlay.Core.Tests;

/// <summary>
/// The window's own title bar, read from <c>MainWindow.xaml.cs</c> as text (the App assembly is not referenced by the tests): the live
/// feedback of 2026-12-24 ("bu titlebar ne"): Windows painted its classic caption strip and buttons over the app's title bar of the
/// maximized window. The default window procedure draws them straight onto a WindowChrome window on the two undocumented "UAH" messages,
/// so the hook swallows both; and the caption height is set only when it changes, since each new value makes WindowChrome send a frame
/// change, which Windows answers with those messages. No test can see a real window: the owner's live test proves it.
/// </summary>
public sealed class WindowCaptionWiringTests
{
    static string Window() => File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "MainWindow.xaml.cs"));

    static string Compact(string text) => Regex.Replace(text, @"\s+", "");

    [Theory]
    [InlineData("const int WM_NCUAHDRAWCAPTION = 0x00AE;")]
    [InlineData("const int WM_NCUAHDRAWFRAME = 0x00AF;")]
    [InlineData("else if (msg == WM_NCUAHDRAWCAPTION || msg == WM_NCUAHDRAWFRAME) handled = true;")]
    public void MainWindow_SwallowsTheClassicCaptionPaint(string code) =>
        Assert.Contains(Compact(code), Compact(Window()), StringComparison.Ordinal);

    // The swallowing branch comes after the existing ones, which keep their order (a double-click, a close, the move loop).
    [Fact]
    public void MainWindow_HookKeepsItsBranchOrder()
    {
        var window = Compact(Window());
        var order = new[] { "if(msg==WM_NCLBUTTONDBLCLK", "elseif(msg==WM_CLOSE", "elseif(msg==WM_ENTERSIZEMOVE", "elseif(msg==WM_EXITSIZEMOVE", "elseif(msg==WM_NCUAHDRAWCAPTION" }
            .Select(branch => window.IndexOf(branch, StringComparison.Ordinal)).ToArray();
        Assert.All(order, at => Assert.True(at >= 0, "a branch of the hook is missing"));
        Assert.Equal(order.OrderBy(at => at), order);
    }

    // One assignment of the caption height, guarded: an unchanged value sends no frame change.
    [Fact]
    public void MainWindow_SetsTheCaptionHeightOnlyWhenItChanges()
    {
        var window = Window();
        Assert.Single(Regex.Matches(window, @"Chrome\.CaptionHeight\s*=(?!=)"));
        Assert.Contains("if(Chrome.CaptionHeight!=height)Chrome.CaptionHeight=height;", Compact(window), StringComparison.Ordinal);
    }
}
