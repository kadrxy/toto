namespace TrialsOverlay.Core.Tests;

public class AppIconTests
{
    [Fact]
    public void AppIcon_HasEverySize()
    {
        var bytes = File.ReadAllBytes(Path.Combine(SafetyGuardTests.RepoRoot(), "assets", "app.ico"));
        Assert.Equal(0, BitConverter.ToUInt16(bytes, 0));
        Assert.Equal(1, BitConverter.ToUInt16(bytes, 2));
        Assert.Equal(6, BitConverter.ToUInt16(bytes, 4));

        byte[] widths = { 16, 20, 24, 32, 48, 0 };
        byte[] png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        for (var i = 0; i < 6; i++)
        {
            var entry = 6 + i * 16;
            Assert.Equal(widths[i], bytes[entry]);
            var size = BitConverter.ToInt32(bytes, entry + 8);
            var offset = BitConverter.ToInt32(bytes, entry + 12);
            Assert.True(size >= png.Length && offset + size <= bytes.Length);
            Assert.Equal(png, bytes.Skip(offset).Take(png.Length).ToArray());
        }
    }
}
