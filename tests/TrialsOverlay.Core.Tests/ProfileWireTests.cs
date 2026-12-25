using System.Text;

namespace TrialsOverlay.Core.Tests;

// The profile link on the wire (spec goal 7, G3): POST /api/session {"profile": link | ""} and its answer.
public class ProfileWireTests
{
    static byte[] U(string s) => Encoding.UTF8.GetBytes(s);

    [Fact] public void ProfileBody_WritesOneField()
    {
        Assert.Equal("{\"profile\":\"https://outlasttrialsstats.com/@a\"}", Encoding.UTF8.GetString(OnlineJson.ProfileBody("https://outlasttrialsstats.com/@a")));
        Assert.Equal("{\"profile\":\"\"}", Encoding.UTF8.GetString(OnlineJson.ProfileBody("")));
    }

    [Theory]
    [InlineData(200, "{\"ok\":true,\"profile\":\"https://outlasttrialsstats.com/@a\"}", ProfileSaveStatus.Saved, "https://outlasttrialsstats.com/@a")]
    [InlineData(200, "{\"ok\":true,\"profile\":\"https://outlasttrialsstats.com/profile/0F8FAD5B-D9CB-469F-A165-70867728950E\"}", ProfileSaveStatus.Saved,
        "https://outlasttrialsstats.com/profile/0f8fad5b-d9cb-469f-a165-70867728950e")]
    [InlineData(200, "{\"ok\":true,\"profile\":null}", ProfileSaveStatus.Saved, null)]
    [InlineData(400, "{\"ok\":false,\"reason\":\"invalid\"}", ProfileSaveStatus.Invalid, null)]
    [InlineData(401, "{\"ok\":false,\"reason\":\"signed-out\"}", ProfileSaveStatus.SignedOut, null)]
    // Only the server's own answers count; anything else (a bad link, a proxy page, the network) is Offline.
    [InlineData(200, "{\"ok\":true,\"profile\":\"https://evil.test/@a\"}", ProfileSaveStatus.Offline, null)]
    [InlineData(200, "{\"ok\":true,\"profile\":\"\"}", ProfileSaveStatus.Offline, null)]
    [InlineData(200, "{\"ok\":true,\"profile\":5}", ProfileSaveStatus.Offline, null)]
    [InlineData(200, "{\"ok\":true}", ProfileSaveStatus.Offline, null)]
    [InlineData(200, "{\"ok\":false,\"profile\":null}", ProfileSaveStatus.Offline, null)]
    [InlineData(200, "[]", ProfileSaveStatus.Offline, null)]
    [InlineData(400, "{\"ok\":false,\"reason\":\"other\"}", ProfileSaveStatus.Offline, null)]
    [InlineData(400, "<html>Bad Request</html>", ProfileSaveStatus.Offline, null)]
    [InlineData(401, "{\"ok\":false,\"reason\":\"invalid\"}", ProfileSaveStatus.Offline, null)]
    [InlineData(401, "<html>Authentication Required</html>", ProfileSaveStatus.Offline, null)]
    [InlineData(403, "{\"ok\":false,\"reason\":\"not-contributor\"}", ProfileSaveStatus.Offline, null)]
    [InlineData(500, "{\"ok\":true,\"profile\":null}", ProfileSaveStatus.Offline, null)]
    [InlineData(0, "", ProfileSaveStatus.Offline, null)]
    public void ProfileSave_MapsTheAnswers(int status, string body, ProfileSaveStatus expected, string? profile) =>
        Assert.Equal(new ProfileSave(expected, profile), OnlineJson.ProfileSave(status, U(body)));
}
