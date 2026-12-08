using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

public class DeviceFileTests
{
    [Fact] public void Parse_NewDeviceId_RoundTrips()
    {
        var id = SessionData.NewDeviceId();
        Assert.Equal(id, DeviceFile.Parse(DeviceFile.Serialize(id)));
    }

    [Fact] public void Parse_TrimsWhitespace() =>
        Assert.Equal("0b5b7f4e-6a4e-4f0a-9d3e-1a2b3c4d5e6f", DeviceFile.Parse("  0b5b7f4e-6a4e-4f0a-9d3e-1a2b3c4d5e6f\r\n"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-guid")]
    [InlineData("0B5B7F4E-6A4E-4F0A-9D3E-1A2B3C4D5E6F")]
    [InlineData("0b5b7f4e6a4e4f0a9d3e1a2b3c4d5e6f")]
    [InlineData("{0b5b7f4e-6a4e-4f0a-9d3e-1a2b3c4d5e6f}")]
    [InlineData("0b5b7f4e-6a4e-4f0a-9d3e-1a2b3c4d5e6f extra")]
    public void Parse_Invalid_IsNull(string? text) => Assert.Null(DeviceFile.Parse(text));
}
