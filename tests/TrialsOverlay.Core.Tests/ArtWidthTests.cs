using System.Text.RegularExpressions;

namespace TrialsOverlay.Core.Tests;

// What the app's memory rests on beside the harness's readings (RenderPreview --memory art and window), read from the source as
// SoftwareDrawingTests does: an art drawn small has one decode width, named wherever it is asked for (a caller that leaves it out loads the
// art a second time, at its full size, and nobody sees it), and the app collects its garbage in one place, wired to its window.
public class ArtWidthTests
{
    static readonly string App = Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App");

    static IEnumerable<(string File, string Text)> Sources() => Directory.EnumerateFiles(App, "*.cs", SearchOption.AllDirectories)
        .Where(f => !Path.GetRelativePath(App, f).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
        .Select(f => (Path.GetRelativePath(App, f).Replace('\\', '/'), File.ReadAllText(f)));

    [Theory]
    [InlineData("ListBackgroundDouble", "Plate")]
    [InlineData("LevekupStamp", "Stamp")]
    public void An_art_drawn_small_is_always_asked_for_at_its_width(string art, string width)
    {
        var asks = Sources().SelectMany(s => s.Text.Split('\n')
            .Where(line => Regex.IsMatch(line, @"\bArtNames\." + art + @"\b"))
            .Select(line => (s.File, Line: line.Trim()))).ToList();
        Assert.NotEmpty(asks);
        Assert.Empty(asks.Where(ask => !Regex.IsMatch(ask.Line, @"\bArtNames\." + art + @", ArtWidths\." + width + @"\)")));
    }

    [Fact]
    public void Only_the_idle_collector_collects() =>
        Assert.Equal(new[] { "IdleCollector.cs" }, Sources().Where(s => Regex.IsMatch(s.Text, @"\bGC\.Collect\(")).Select(s => s.File));

    // The collector watches the window the app shows, follows every shell it binds (a theme switch binds another) and asks the log's trial.
    [Fact]
    public void App_wires_the_idle_collector()
    {
        var text = File.ReadAllText(Path.Combine(App, "App.xaml.cs"));
        Assert.Contains("new IdleCollector(window, () => inTrial());", text, StringComparison.Ordinal);
        Assert.Contains("inTrial = () => monitor.State.Active;", text, StringComparison.Ordinal);
        var bind = Regex.Match(text, @"void BindData\(ShellView target\)\s*\{(?<body>.*?)\n        \}", RegexOptions.Singleline);
        Assert.True(bind.Success, "no BindData(ShellView target)");
        Assert.Contains("collector.Follow(target);", bind.Groups["body"].Value, StringComparison.Ordinal);
    }
}
