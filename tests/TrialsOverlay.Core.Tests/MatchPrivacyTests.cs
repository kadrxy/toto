using Xunit;

namespace TrialsOverlay.Core.Tests;

// Other players' names and ids stay in memory: the code that writes files, talks to the server or builds links never names the types
// that hold them.
public class MatchPrivacyTests
{
    static readonly string[] Types = { "MatchRoster", "MatchSummary", "MatchPlayerEvent", "SummaryPlayer", "RivalPanelModel" };

    [Theory]
    [InlineData("TrialsOverlay.App", "DataFolder.cs")]
    [InlineData("TrialsOverlay.App", "ServiceClient.cs")]
    [InlineData("TrialsOverlay.Core", "OnlineFlow.cs")]
    [InlineData("TrialsOverlay.Core", "ProfileLink.cs")]
    public void The_outgoing_code_names_no_match_type(string project, string file)
    {
        var text = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", project, file));
        foreach (var type in Types) Assert.DoesNotContain(type, text, StringComparison.Ordinal);
    }
}
