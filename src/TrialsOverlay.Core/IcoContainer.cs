using System.Buffers.Binary;

namespace TrialsOverlay.Core;

/// <summary>Builds an in-memory single-image ICO file around PNG bytes. No files are involved.</summary>
public static class IcoContainer
{
    const int HeaderSize = 6;
    const int EntrySize = 16;

    public static byte[] Wrap(byte[] png, int size)
    {
        ArgumentNullException.ThrowIfNull(png);
        if (size is < 1 or > 255) throw new ArgumentOutOfRangeException(nameof(size));

        var data = new byte[HeaderSize + EntrySize + png.Length];
        var span = data.AsSpan();
        BinaryPrimitives.WriteUInt16LittleEndian(span[0..], 0);   // reserved
        BinaryPrimitives.WriteUInt16LittleEndian(span[2..], 1);   // type: icon
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], 1);   // image count
        data[6] = (byte)size;                                      // width
        data[7] = (byte)size;                                      // height
        BinaryPrimitives.WriteUInt16LittleEndian(span[10..], 1);  // color planes
        BinaryPrimitives.WriteUInt16LittleEndian(span[12..], 32); // bits per pixel
        BinaryPrimitives.WriteUInt32LittleEndian(span[14..], (uint)png.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(span[18..], HeaderSize + EntrySize);
        png.CopyTo(span[(HeaderSize + EntrySize)..]);
        return data;
    }

    /// <summary>Several PNG images in one ICO: sizes 1..256 (256 is written as 0), in the given order.</summary>
    public static byte[] Wrap(IReadOnlyList<(byte[] Png, int Size)> images)
    {
        ArgumentNullException.ThrowIfNull(images);
        if (images.Count == 0) throw new ArgumentException("At least one image is needed.", nameof(images));
        int total = HeaderSize + EntrySize * images.Count;
        foreach (var (png, size) in images)
        {
            ArgumentNullException.ThrowIfNull(png);
            if (size is < 1 or > 256) throw new ArgumentOutOfRangeException(nameof(images));
            total += png.Length;
        }

        var data = new byte[total];
        var span = data.AsSpan();
        BinaryPrimitives.WriteUInt16LittleEndian(span[2..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], (ushort)images.Count);
        int offset = HeaderSize + EntrySize * images.Count;
        for (int i = 0; i < images.Count; i++)
        {
            var (png, size) = images[i];
            int e = HeaderSize + EntrySize * i;
            data[e] = (byte)(size == 256 ? 0 : size);
            data[e + 1] = data[e];
            BinaryPrimitives.WriteUInt16LittleEndian(span[(e + 4)..], 1);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(e + 6)..], 32);
            BinaryPrimitives.WriteUInt32LittleEndian(span[(e + 8)..], (uint)png.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(span[(e + 12)..], (uint)offset);
            png.CopyTo(span[offset..]);
            offset += png.Length;
        }
        return data;
    }
}
