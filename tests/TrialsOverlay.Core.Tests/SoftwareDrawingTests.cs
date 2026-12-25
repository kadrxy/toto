using System.Text.RegularExpressions;

namespace TrialsOverlay.Core.Tests;

// The app draws in software (the graphics driver alone costs more than the whole memory budget), read from the source as
// BackgroundWiringTests does: App sets the render mode before its first window, and nothing else in src sets it.
public class SoftwareDrawingTests
{
    static readonly string Src = Path.Combine(SafetyGuardTests.RepoRoot(), "src");

    [Fact]
    public void The_app_draws_in_software_before_its_first_window()
    {
        var text = File.ReadAllText(Path.Combine(Src, "TrialsOverlay.App", "App.xaml.cs"));
        var start = Regex.Match(text, @"protected override void OnStartup\(StartupEventArgs e\)\s*\{(?<body>.*?)\n    \}", RegexOptions.Singleline);
        Assert.True(start.Success, "no OnStartup");
        var body = start.Groups["body"].Value;
        var software = body.IndexOf("DrawInSoftware();", StringComparison.Ordinal);
        var window = body.IndexOf("StartWindow(", StringComparison.Ordinal);
        Assert.True(software >= 0 && software < window, "OnStartup does not call DrawInSoftware() before StartWindow(");
        // A second start only signals and exits: it never gets there.
        var single = body.IndexOf("if (!createdNew)", StringComparison.Ordinal);
        Assert.True(single >= 0, "OnStartup has no single-instance check \"if (!createdNew)\"");
        Assert.True(software > single, "DrawInSoftware() stands before the single-instance check");
        Assert.Single(Regex.Matches(body, @"DrawInSoftware\(\);"));
        Assert.Contains("RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_App_sets_the_render_mode()
    {
        var naming = Directory.EnumerateFiles(Src, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            .Where(f => !Path.GetRelativePath(Src, f).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(f => Regex.IsMatch(File.ReadAllText(f), @"\b(ProcessRenderMode|RenderMode)\b"))
            .Select(f => Path.GetRelativePath(Src, f).Replace('\\', '/'));
        Assert.Equal(new[] { "TrialsOverlay.App/App.xaml.cs" }, naming);
    }
}
