using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

// Review I2 (2026-12-19): a network failure never gives a version up, so the next session check resumes the download at
// the first missing chunk instead of starting over; the chunks are kept per release (version, size, chunk layout, SHA-256).
public class PartialDownloadTests
{
    const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    const string OtherHash = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    // 10 bytes in chunks of 4: lengths 4, 4, 2.
    static UpdateInfo Info(int major = 2, long size = 10, string sha = Hash, int chunkSize = 4, string sig = "sig-a") =>
        new(new AppVersion(major, 0, 0), size, sha, sig, chunkSize, (int)((size + chunkSize - 1) / chunkSize));

    static byte[] Bytes(int from, int count) => Enumerable.Range(from, count).Select(i => (byte)i).ToArray();

    [Fact] public void New_StartsAtChunkZero()
    {
        var download = PartialDownload.For(null, Info());
        Assert.Equal(0, download.Next);
        Assert.False(download.Complete);
    }

    [Fact] public void SameRelease_ResumesAtTheFirstMissingChunk()
    {
        var download = PartialDownload.For(null, Info());
        Assert.True(download.Add(Bytes(0, 4)));
        Assert.True(download.Add(Bytes(4, 4)));
        // A network failure on chunk 2, then the next session check: a fresh info of the same release (the signature
        // read again) resumes at chunk 2.
        var resumed = PartialDownload.For(download, Info(sig: "sig-b"));
        Assert.Same(download, resumed);
        Assert.Equal(2, resumed.Next);
        Assert.True(resumed.Add(Bytes(8, 2)));
        Assert.Null(resumed.Next);
        Assert.True(resumed.Complete);
        Assert.Equal(Bytes(0, 10), resumed.Zip);
    }

    [Fact] public void SameDigestInUpperCase_Resumes()
    {
        var download = PartialDownload.For(null, Info());
        Assert.True(download.Add(Bytes(0, 4)));
        Assert.Same(download, PartialDownload.For(download, Info(sha: Hash.ToUpperInvariant())));
    }

    // Another version, digest, size or chunk layout is another release: its chunks start over.
    [Theory]
    [InlineData(3, 10L, Hash, 4)]
    [InlineData(2, 10L, OtherHash, 4)]
    [InlineData(2, 11L, Hash, 4)]
    [InlineData(2, 10L, Hash, 5)]
    public void OtherRelease_StartsOver(int major, long size, string sha, int chunkSize)
    {
        var download = PartialDownload.For(null, Info());
        Assert.True(download.Add(Bytes(0, 4)));
        var other = Info(major, size, sha, chunkSize);
        var next = PartialDownload.For(download, other);
        Assert.NotSame(download, next);
        Assert.Equal(0, next.Next);
        Assert.Same(other, next.Info);
    }

    [Fact] public void Add_RefusesAWrongLength_AndAChunkTooMany()
    {
        var download = PartialDownload.For(null, Info());
        Assert.False(download.Add(Bytes(0, 3)));
        Assert.False(download.Add(Bytes(0, 5)));
        Assert.Equal(0, download.Next);
        Assert.True(download.Add(Bytes(0, 4)));
        // The last chunk holds the rest: 2 bytes, not 4.
        Assert.True(download.Add(Bytes(4, 4)));
        Assert.False(download.Add(Bytes(8, 4)));
        Assert.True(download.Add(Bytes(8, 2)));
        Assert.False(download.Add(Bytes(0, 2)));
        Assert.True(download.Complete);
    }
}
