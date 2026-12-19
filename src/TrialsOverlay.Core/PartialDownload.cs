namespace TrialsOverlay.Core;

/// <summary>
/// The release zip as its chunks arrive (spec "A. Self-update"; review I2, 2026-12-19): a network failure never gives a
/// version up, so the chunks already received are kept in memory for the run and the next attempt fetches the first
/// missing one instead of starting over. A slow or flaky link then makes progress chunk by chunk across session checks,
/// and a release costs about one zip of transfer per run. Kept per release: the version, the size, the chunk layout and
/// the SHA-256 (another of any starts over). Pure: no I/O; the digest and the signature are still checked over the whole
/// zip before staging.
/// </summary>
public sealed class PartialDownload
{
    readonly byte[] _zip;
    long _filled;

    PartialDownload(UpdateInfo info)
    {
        Info = info;
        _zip = new byte[info.Size];
    }

    /// <summary>The release these chunks belong to (the info that started them).</summary>
    public UpdateInfo Info { get; }

    /// <summary>The chunk to fetch next: the first missing one (chunks arrive in order); null once every chunk is in.</summary>
    public int? Next => Received < Info.Chunks ? Received : null;

    /// <summary>True once every chunk is in and they fill the zip exactly.</summary>
    public bool Complete => Received == Info.Chunks && _filled == Info.Size;

    /// <summary>The zip's bytes (whole once <see cref="Complete"/>): the kept buffer itself, not a copy.</summary>
    public byte[] Zip => _zip;

    int Received { get; set; }

    /// <summary>The download to continue for <paramref name="info"/>: <paramref name="kept"/> when it is the same release
    /// (resumed at its <see cref="Next"/> chunk), else a new one from chunk 0.</summary>
    public static PartialDownload For(PartialDownload? kept, UpdateInfo info) =>
        kept is not null && kept.IsFor(info) ? kept : new PartialDownload(info);

    /// <summary>True when <paramref name="info"/> names the release these chunks belong to: the same version, size, chunk
    /// layout and SHA-256 (any case). The signature may be read again; the zip's own checks use the latest info.</summary>
    public bool IsFor(UpdateInfo info) =>
        info.Version == Info.Version && info.Size == Info.Size && info.ChunkSize == Info.ChunkSize && info.Chunks == Info.Chunks
        && string.Equals(info.Sha256, Info.Sha256, StringComparison.OrdinalIgnoreCase);

    /// <summary>Puts <paramref name="chunk"/> in as chunk <see cref="Next"/>. False, and nothing changes, once every chunk
    /// is in or when its length is not that chunk's exact length.</summary>
    public bool Add(byte[] chunk)
    {
        if (Next is not { } index || chunk.Length != Info.ChunkLength(index)) return false;
        Array.Copy(chunk, 0, _zip, _filled, chunk.Length);
        _filled += chunk.Length;
        Received++;
        return true;
    }
}
