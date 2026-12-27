using System.Buffers.Binary;

namespace TrialsOverlay.Core.Tests;

public class IcoContainerTests
{
    static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3, 4, 5 };

    [Fact] public void Wrap_WritesHeader()
    {
        var ico = IcoContainer.Wrap(Png, 32);
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(0)));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(2)));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4)));
    }

    [Fact] public void Wrap_WritesEntry()
    {
        var ico = IcoContainer.Wrap(Png, 32);
        Assert.Equal(32, ico[6]);
        Assert.Equal(32, ico[7]);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(10)));
        Assert.Equal(32, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(12)));
        Assert.Equal((uint)Png.Length, BinaryPrimitives.ReadUInt32LittleEndian(ico.AsSpan(14)));
        Assert.Equal(22u, BinaryPrimitives.ReadUInt32LittleEndian(ico.AsSpan(18)));
    }

    [Fact] public void Wrap_AppendsPngAtOffset22()
    {
        var ico = IcoContainer.Wrap(Png, 32);
        Assert.Equal(22 + Png.Length, ico.Length);
        Assert.Equal(Png, ico[22..]);
    }

    [Fact] public void Wrap_RejectsBadSize() => Assert.Throws<ArgumentOutOfRangeException>(() => IcoContainer.Wrap(Png, 256));

    [Fact] public void WrapMany_WritesDirectory()
    {
        var images = new List<(byte[] Png, int Size)> { (new byte[10], 16), (new byte[20], 32), (new byte[30], 256) };
        var ico = IcoContainer.Wrap(images);
        Assert.Equal(3, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4)));
        Assert.Equal(16, ico[6]);
        Assert.Equal(32, ico[6 + 16]);
        Assert.Equal(0, ico[6 + 32]);
        uint o0 = BinaryPrimitives.ReadUInt32LittleEndian(ico.AsSpan(6 + 12));
        uint o1 = BinaryPrimitives.ReadUInt32LittleEndian(ico.AsSpan(6 + 16 + 12));
        uint o2 = BinaryPrimitives.ReadUInt32LittleEndian(ico.AsSpan(6 + 32 + 12));
        Assert.Equal(6u + 3 * 16, o0);
        Assert.Equal(o0 + 10, o1);
        Assert.Equal(o1 + 20, o2);
        Assert.Equal(6 + 48 + 60, ico.Length);
    }

    [Fact] public void WrapMany_RejectsEmptyList() =>
        Assert.Throws<ArgumentException>(() => IcoContainer.Wrap(new List<(byte[] Png, int Size)>()));

    [Theory]
    [InlineData(0)]
    [InlineData(257)]
    public void WrapMany_RejectsBadSize(int size) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => IcoContainer.Wrap(new List<(byte[] Png, int Size)> { (new byte[4], size) }));
}
