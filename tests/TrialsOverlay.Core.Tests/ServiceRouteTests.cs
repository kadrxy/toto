namespace TrialsOverlay.Core.Tests;

// The one route a caller may name (G2, G6): ServiceClient.RouteAsync sends nothing unless the route is api/<word> with an
// optional ?op=<word>[-<word>], lower-case ASCII letters only, relative to the server.txt base.
public class ServiceRouteTests
{
    [Theory, InlineData("api/codes"), InlineData("api/session"), InlineData("api/codes?op=notes"), InlineData("api/abcd?op=ab-cd")]
    [InlineData("api/ab"), InlineData("api/aaaaaaaaaaaaaaaaaaaaaaaa"), InlineData("api/ab?op=aaaaaaaaaaaaaaaaaaaaaaaa-aaaaaaaaaaaaaaaaaaaaaaaa")]
    public void IsValid_AcceptsTheFixedShapes(string route) => Assert.True(ServiceRoute.IsValid(route));

    [Theory, InlineData(null), InlineData(""), InlineData("api/"), InlineData("/api/codes"), InlineData("api/Codes"), InlineData("api/codes/x"),
     InlineData("api/codes?op="), InlineData("api/codes?x=1"), InlineData("api/codes?op=a"), InlineData("api/codes?op=notes&x=1"),
     InlineData("api/codes#x"), InlineData("https://evil.test/api/codes"), InlineData("api/codes\n"), InlineData("api/../x"),
     InlineData("api/codes?op=a-b-c"), InlineData("api/aaaaaaaaaaaaaaaaaaaaaaaaa"), InlineData("api/ćodes"), InlineData("api/codes?op=notes-")]
    [InlineData("api/a"), InlineData(" api/codes"), InlineData("api/codes "), InlineData("api/codes?op=ab-cd-ef"), InlineData("//evil.test/api/codes"),
     InlineData("api/codes?op=NOTES"), InlineData("api/co des"), InlineData("api/codes?op=notes\n"), InlineData("api/codes%2f")]
    public void IsValid_RejectsEverythingElse(string? route) => Assert.False(ServiceRoute.IsValid(route));
}
