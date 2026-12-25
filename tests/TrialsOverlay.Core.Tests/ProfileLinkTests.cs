namespace TrialsOverlay.Core.Tests;

// The outlasttrialsstats profile link (spec goal 7, G5): the app and the server read it by the same rule and normalise it
// the same way; the server's test suite uses these very vectors.
public class ProfileLinkTests
{
    const string Site = "https://outlasttrialsstats.com/";

    static readonly (string Input, string Expected)[] Valid =
    {
        (Site + "@Kadrxy", Site + "@Kadrxy"),
        ("  " + Site + "@a.b_c-d/  ", Site + "@a.b_c-d"),
        (Site + "profile/0F8FAD5B-D9CB-469F-A165-70867728950E", Site + "profile/0f8fad5b-d9cb-469f-a165-70867728950e"),
        (Site + "@" + new string('a', 64), Site + "@" + new string('a', 64)),
    };

    static readonly string[] Invalid =
    {
        "",
        "   ",
        "http://outlasttrialsstats.com/@a",
        "https://www.outlasttrialsstats.com/@a",
        "https://OUTLASTTRIALSSTATS.com/@a",
        Site + "@",
        Site + "@" + new string('a', 65),
        Site + "@a?x=1",
        Site + "@a#x",
        Site + "@a/b",
        "https://outlasttrialsstats.com//@a",
        Site + "@ğ",
        Site + "@a\nb",
        Site + "profile/0f8fad5b-d9cb-469f-a165-70867728950",
        Site + "profile/{0f8fad5b-d9cb-469f-a165-70867728950e}",
    };

    [Fact] public void ProfileLink_SharedVectors()
    {
        foreach (var (input, expected) in Valid) Assert.Equal(expected, ProfileLink.Normalize(input));
        foreach (var input in Invalid) Assert.Null(ProfileLink.Normalize(input));
    }

    [Fact] public void Normalize_NullOrOver256IsNull()
    {
        Assert.Null(ProfileLink.Normalize(null));
        Assert.Equal(256, ProfileLink.MaxInput);
        // A valid link padded with spaces: 256 characters still read, 257 do not (the cap is on the input as given).
        var link = Site + "@a";
        Assert.Equal(link, ProfileLink.Normalize(link.PadRight(256)));
        Assert.Null(ProfileLink.Normalize(link.PadRight(257)));
        Assert.Null(ProfileLink.Normalize(new string('a', 257)));
    }

    [Fact] public void Normalize_KeepsTheSlugsCase() =>
        Assert.Equal(Site + "@KaDrXy", ProfileLink.Normalize(Site + "@KaDrXy/"));

    // The server trims like JavaScript, which counts U+FEFF as white space; a pasted link may start with it.
    [Fact] public void Normalize_TrimsLikeJavaScript_ByteOrderMarkIncluded()
    {
        var bom = ((char)0xFEFF).ToString();
        Assert.Equal(Site + "@Kadrxy", ProfileLink.Normalize(bom + Site + "@Kadrxy"));
        Assert.Equal(Site + "@Kadrxy", ProfileLink.Normalize(bom + " " + Site + "@Kadrxy/ " + bom));
    }
}
