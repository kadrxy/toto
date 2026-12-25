using System.Text;

namespace TrialsOverlay.Core.Tests;

// Release 1.3.0 on the wire (spec B, D): the vote body and answer of POST /api/contribute and the session check's
// X-Profile header value.
public class VoteWireTests
{
    static byte[] U(string s) => Encoding.UTF8.GetBytes(s);

    [Theory]
    [InlineData(CodeVote.Up, "up")]
    [InlineData(CodeVote.Down, "down")]
    [InlineData(CodeVote.None, "none")]
    public void VoteBody_IsTheContributionWithAVote(CodeVote vote, string wire) =>
        Assert.Equal("{\"trial\":\"PF_Trial\",\"seed\":\"999999\",\"code\":\"a\\u0022b\",\"vote\":\"" + wire + "\"}",
            Encoding.UTF8.GetString(OnlineJson.VoteBody("PF_Trial", "999999", "a\"b", vote)));

    [Fact] public void Vote_Voted_GivesTheCounts() =>
        Assert.Equal(new VoteResult(VoteStatus.Voted, 3, 1), OnlineJson.Vote(200, U("{\"status\":\"voted\",\"up\":3,\"down\":1}")));

    [Fact] public void Vote_Stale() =>
        Assert.Equal(new VoteResult(VoteStatus.Stale), OnlineJson.Vote(409, U("{\"ok\":false,\"reason\":\"stale\"}")));

    [Fact] public void Vote_NoCode() =>
        Assert.Equal(new VoteResult(VoteStatus.NoCode), OnlineJson.Vote(404, U("{\"ok\":false,\"reason\":\"none\"}")));

    [Theory]
    [InlineData(200, "{\"status\":\"voted\",\"up\":3}")]
    [InlineData(200, "{\"status\":\"voted\",\"up\":-1,\"down\":0}")]
    [InlineData(200, "{\"status\":\"voted\",\"up\":1.5,\"down\":0}")]
    [InlineData(200, "{\"status\":\"same\"}")]
    [InlineData(200, "{\"status\":\"added\",\"up\":1,\"down\":0}")]
    [InlineData(200, "garbage")]
    [InlineData(409, "{\"ok\":false,\"reason\":\"other\"}")]
    [InlineData(409, "{\"ok\":true,\"reason\":\"stale\"}")]
    [InlineData(409, "<html>conflict</html>")]
    [InlineData(404, "{\"ok\":false,\"reason\":\"stale\"}")]
    [InlineData(404, "<html>not found</html>")]
    [InlineData(400, "{\"ok\":false,\"reason\":\"invalid\"}")]
    [InlineData(401, "{\"ok\":false,\"reason\":\"signed-out\"}")]
    [InlineData(403, "{\"ok\":false,\"reason\":\"not-contributor\"}")]
    [InlineData(429, "{\"error\":\"limit\"}")]
    [InlineData(500, "{\"status\":\"voted\",\"up\":1,\"down\":0}")]
    [InlineData(0, "")]
    public void Vote_EverythingElseFailed(int status, string body) =>
        Assert.Equal(VoteResult.Failed, OnlineJson.Vote(status, U(body)));

    [Fact] public void Vote_FailedValue() => Assert.Equal(new VoteResult(VoteStatus.Failed, 0, 0), VoteResult.Failed);

    [Theory]
    [InlineData("1b2c3d4e-57f1-64a9-d5d3-7da70df6d424", "1b2c3d4e-57f1-64a9-d5d3-7da70df6d424")]
    [InlineData("1B2C3D4E-57F1-64A9-D5D3-7DA70DF6D424", null)]
    [InlineData("00000000-0000-0000-0000-000000000000", null)]
    [InlineData("1b2c3d4e-57f1-64a9-d5d3-7da70df6d424\r\nX-Evil: 1", null)]
    [InlineData("1b2c3d4e57f164a9d5d37da70df6d424", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ProfileHeader_OnlyAValidProfileId(string? id, string? expected) => Assert.Equal(expected, OnlineJson.ProfileHeader(id));

    [Theory]
    [InlineData("999999", true)]
    [InlineData("1001", true)]
    [InlineData("0", false)]
    [InlineData("1000", false)]
    [InlineData("1000999", false)]
    [InlineData("", false)]
    [InlineData("run:2026-12-07T10:00:00", false)]
    public void MayVote_OnlyARealSeed(string seed, bool expected)
    {
        Assert.Equal(expected, OnlineFlow.MayVote(seed));
        Assert.Equal(expected || seed == "", OnlineFlow.Contributes(new AnswerEntry("RES_MT01", seed, "266", null, DateTimeOffset.UnixEpoch)));
    }
}
