using System.Text;
using TrialsOverlay.Core;
using Xunit;

namespace TrialsOverlay.Core.Tests;

// Release 1.2.0 self-update (spec "A. Self-update"): the GET /api/update answer and the zip entry check.
public class UpdateInfoJsonTests
{
    static byte[] U(string s) => Encoding.UTF8.GetBytes(s);
    const string Hash = "0123456789abcdef0123456789ABCDEF0123456789abcdef0123456789abcdef";

    // 64 bytes 0..63 in base64 (the shape of an IEEE P1363 P-256 signature).
    static readonly string Sig = Convert.ToBase64String(Enumerable.Range(0, 64).Select(i => (byte)i).ToArray());

    static string Body(string version = "\"1.2.1\"", string size = "8885336", string sha = "\"" + Hash + "\"", string chunkSize = "4194304", string chunks = "3",
        string? sig = null) =>
        "{\"version\":" + version + ",\"size\":" + size + ",\"sha256\":" + sha + ",\"sig\":" + (sig ?? "\"" + Sig + "\"") + ",\"chunkSize\":" + chunkSize +
        ",\"chunks\":" + chunks + "}";

    [Fact] public void Ok()
    {
        var info = OnlineJson.UpdateInfo(200, U(Body()));
        Assert.NotNull(info);
        Assert.Equal(new AppVersion(1, 2, 1), info!.Version);
        Assert.Equal(8885336, info.Size);
        Assert.Equal(Hash.ToLowerInvariant(), info.Sha256);
        Assert.Equal(4194304, info.ChunkSize);
        Assert.Equal(3, info.Chunks);
        Assert.Equal(Sig, info.Signature);
        Assert.Equal(Enumerable.Range(0, 64).Select(i => (byte)i), info.SignatureBytes());
    }

    // M5: at most 1000 chunks (the server serves i up to 999), so a 1-byte chunk size cannot ask for millions of requests.
    [Fact] public void Chunks_AtMostAThousand()
    {
        Assert.Equal(1000, Core.UpdateInfo.MaxChunks);
        Assert.NotNull(OnlineJson.UpdateInfo(200, U(Body(size: "1000", chunkSize: "1", chunks: "1000"))));
        Assert.Null(OnlineJson.UpdateInfo(200, U(Body(size: "1001", chunkSize: "1", chunks: "1001"))));
        Assert.Null(OnlineJson.UpdateInfo(200, U(Body(size: "67108864", chunkSize: "1", chunks: "67108864"))));
    }

    // I3: the release signature is required: base64 of exactly 64 bytes, else the whole info is rejected.
    public static TheoryData<string> BadSigs() => new()
    {
        "null",
        "\"\"",
        "64",
        "\"" + Convert.ToBase64String(new byte[63]) + "\"",
        "\"" + Convert.ToBase64String(new byte[65]) + "\"",
        "\"" + Convert.ToBase64String(new byte[72]) + "\"",
        "\"" + Sig[..^2] + "\"",
        "\"" + Sig + "=\"",
        "\" " + Sig + "\"",
        "\"" + Sig + "\\n\"",
        "\"" + Sig[..40] + " " + Sig[40..] + "\"",
        "\"" + Sig.Replace('A', '-') + "\"",
        "\"" + Sig[..^3] + "*==\"",
        "[\"" + Sig + "\"]",
    };

    [Theory, MemberData(nameof(BadSigs))]
    public void Failures_Sig(string sig) => Assert.Null(OnlineJson.UpdateInfo(200, U(Body(sig: sig))));

    [Fact] public void Failures_NoSig() =>
        Assert.Null(OnlineJson.UpdateInfo(200, U("{\"version\":\"1.2.1\",\"size\":8885336,\"sha256\":\"" + Hash + "\",\"chunkSize\":4194304,\"chunks\":3}")));

    [Theory]
    [InlineData("1", "1", "1")]
    [InlineData("67108864", "8388608", "8")]
    [InlineData("8388608", "8388608", "1")]
    [InlineData("8388609", "8388608", "2")]
    [InlineData("5", "2", "3")]
    public void Ok_Bounds(string size, string chunkSize, string chunks) =>
        Assert.NotNull(OnlineJson.UpdateInfo(200, U(Body(size: size, chunkSize: chunkSize, chunks: chunks))));

    [Theory]
    [InlineData(404, "{\"ok\":false,\"reason\":\"none\"}")]
    [InlineData(500, null)]
    [InlineData(0, null)]
    [InlineData(201, null)]
    public void Failures_Status(int status, string? body) => Assert.Null(OnlineJson.UpdateInfo(status, U(body ?? Body())));

    public static TheoryData<string> BadBodies() => new()
    {
        Body(version: "\"1.2\""),
        Body(version: "\"x.y.z\""),
        Body(version: "121"),
        Body(version: "null"),
        Body(size: "0"),
        Body(size: "-1"),
        Body(size: "67108865", chunkSize: "8388608", chunks: "9"),
        Body(size: "1.5"),
        Body(size: "\"8885336\""),
        Body(sha: "\"" + Hash[..63] + "\""),
        Body(sha: "\"" + Hash + "0\""),
        Body(sha: "\"" + Hash[..63] + "g\""),
        Body(sha: "\"sha256:" + Hash[..57] + "\""),
        Body(sha: "null"),
        Body(chunkSize: "0", chunks: "0"),
        Body(chunkSize: "8388609", chunks: "2"),
        Body(chunkSize: "-4194304"),
        Body(chunks: "2"),
        Body(chunks: "4"),
        Body(chunks: "0"),
        Body(chunks: "3.0"),
        "{\"size\":8885336,\"sha256\":\"" + Hash + "\",\"chunkSize\":4194304,\"chunks\":3}",
        "{\"version\":\"1.2.1\",\"sha256\":\"" + Hash + "\",\"chunkSize\":4194304,\"chunks\":3}",
        "{\"version\":\"1.2.1\",\"size\":8885336,\"chunkSize\":4194304,\"chunks\":3}",
        "{\"version\":\"1.2.1\",\"size\":8885336,\"sha256\":\"" + Hash + "\",\"chunks\":3}",
        "{\"version\":\"1.2.1\",\"size\":8885336,\"sha256\":\"" + Hash + "\",\"chunkSize\":4194304}",
        "[]",
        "garbage",
        "",
    };

    [Theory, MemberData(nameof(BadBodies))]
    public void Failures_Body(string body) => Assert.Null(OnlineJson.UpdateInfo(200, U(body)));

    // The server's throttle (429 {"ok":false,"reason":"limit"} with Retry-After) on /api/update and /api/download is a plain
    // failure: no info, which the self-update takes as a network failure (never given up; the next session check resumes at
    // the first missing chunk), and no download address for İndir (nothing opens, the bar stays).
    [Fact] public void Throttled_IsAPlainFailure()
    {
        var limit = U("{\"ok\":false,\"reason\":\"limit\"}");
        Assert.Null(OnlineJson.UpdateInfo(429, limit));
        Assert.Null(OnlineJson.UpdateInfo(429, U(Body())));
        Assert.False(OnlineFlow.GivesUp(UpdateFailure.Network));
        Assert.Null(OnlineJson.Download(429, limit));
        Assert.Null(OnlineJson.Download(429, U("{\"url\":\"https://trials.example.app/api/dl/t1\"}")));
    }

    [Fact] public void ChunkLength_LastChunkIsTheRest()
    {
        var info = OnlineJson.UpdateInfo(200, U(Body()))!;
        Assert.Equal(4194304, info.ChunkLength(0));
        Assert.Equal(4194304, info.ChunkLength(1));
        Assert.Equal(8885336 - 2 * 4194304, info.ChunkLength(2));
        Assert.Equal(0, info.ChunkLength(3));
        Assert.Equal(0, info.ChunkLength(-1));
    }

    [Fact] public void MatchesDigest_ComparesTheWholeHash()
    {
        var info = OnlineJson.UpdateInfo(200, U(Body()))!;
        var digest = Convert.FromHexString(Hash);
        Assert.True(info.MatchesDigest(digest));
        digest[31] ^= 1;
        Assert.False(info.MatchesDigest(digest));
        Assert.False(info.MatchesDigest(digest.AsSpan(0, 31)));
        Assert.False(info.MatchesDigest(ReadOnlySpan<byte>.Empty));
    }
}

// I3 (fix round 1.2.0): every update is signed offline with the release key (ECDSA P-256, IEEE P1363, SHA-256 over
// UpdateSignature.Message); the app embeds the public key and verifies before staging (AutoUpdater).
public class UpdateSignatureTests
{
    const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    // The release key's public half (SubjectPublicKeyInfo), pinned exactly: the controller signs with its private half.
    [Fact] public void PublicKey_IsTheReleaseKey()
    {
        Assert.Equal("MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEkQxJRY3CZoCHGPo+isyhknWk6MWxZa0PGNhgvv4CM+WcFzz4QqQfQMiiTP+ftg4A/lbsxkv0WRL5sueaW5/2Kw==",
            UpdateSignature.PublicKeyBase64);
        Assert.Equal(Convert.FromBase64String(UpdateSignature.PublicKeyBase64), UpdateSignature.PublicKey());
        using var key = System.Security.Cryptography.ECDsa.Create();
        var spki = UpdateSignature.PublicKey();
        key.ImportSubjectPublicKeyInfo(spki, out var read);
        Assert.Equal(spki.Length, read);
        Assert.Equal(256, key.KeySize);
        Assert.Equal("1.2.840.10045.3.1.7", key.ExportParameters(false).Curve.Oid.Value); // nistP256
    }

    [Fact] public void PublicKey_IsAFreshCopy()
    {
        var a = UpdateSignature.PublicKey();
        a[0] ^= 0xFF;
        Assert.NotEqual(a, UpdateSignature.PublicKey());
    }

    // Byte for byte: "trials-overlay-update" LF version LF sha256 (64 lowercase hex), UTF-8, no BOM, no trailing newline.
    [Fact] public void Message_ByteForByte()
    {
        var m = UpdateSignature.Message(new AppVersion(1, 2, 0), Sha);
        var expected = new List<byte>();
        expected.AddRange(new byte[] { 0x74, 0x72, 0x69, 0x61, 0x6C, 0x73, 0x2D, 0x6F, 0x76, 0x65, 0x72, 0x6C, 0x61, 0x79, 0x2D, 0x75, 0x70, 0x64, 0x61, 0x74, 0x65 });
        expected.Add(0x0A);
        expected.AddRange(new byte[] { 0x31, 0x2E, 0x32, 0x2E, 0x30 });
        expected.Add(0x0A);
        expected.AddRange(Encoding.ASCII.GetBytes(Sha));
        Assert.Equal(expected, m);
        Assert.Equal(92, m.Length);
        Assert.Equal(Encoding.UTF8.GetBytes("trials-overlay-update\n1.2.0\n" + Sha), m);
    }

    [Fact] public void Message_VersionAsAppVersionGivesIt_AndTheHashLowercase()
    {
        Assert.Equal(Encoding.UTF8.GetBytes("trials-overlay-update\n10.0.21\n" + Sha), UpdateSignature.Message(new AppVersion(10, 0, 21), Sha));
        Assert.Equal(UpdateSignature.Message(new AppVersion(1, 2, 0), Sha), UpdateSignature.Message(new AppVersion(1, 2, 0), Sha.ToUpperInvariant()));
    }

    // Verifies exactly as AutoUpdater does (ECDsa.Create(), ImportSubjectPublicKeyInfo, VerifyData with SHA-256).
    static bool Verify(byte[] spki, AppVersion version, string sha256, byte[] signature)
    {
        using var key = System.Security.Cryptography.ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(spki, out var read);
        return read == spki.Length
            && key.VerifyData(UpdateSignature.Message(version, sha256), signature, System.Security.Cryptography.HashAlgorithmName.SHA256);
    }

    [Fact] public void TestKeyPair_GoodSignatureVerifies_AnyChangeFails()
    {
        using var signer = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        var spki = signer.ExportSubjectPublicKeyInfo();
        var version = new AppVersion(1, 2, 1);
        var sig = signer.SignData(UpdateSignature.Message(version, Sha), System.Security.Cryptography.HashAlgorithmName.SHA256);
        Assert.Equal(UpdateSignature.Length, sig.Length);

        // Through the /api/update answer, as the app receives it.
        var body = "{\"version\":\"1.2.1\",\"size\":10,\"sha256\":\"" + Sha + "\",\"sig\":\"" + Convert.ToBase64String(sig) + "\",\"chunkSize\":10,\"chunks\":1}";
        var info = OnlineJson.UpdateInfo(200, Encoding.UTF8.GetBytes(body))!;
        Assert.True(Verify(spki, info.Version, info.Sha256, info.SignatureBytes()));

        for (var i = 0; i < sig.Length; i += 7)
        {
            var flipped = (byte[])sig.Clone();
            flipped[i] ^= 0x01;
            Assert.False(Verify(spki, version, Sha, flipped));
        }
        Assert.False(Verify(spki, new AppVersion(1, 2, 2), Sha, sig));
        Assert.False(Verify(spki, new AppVersion(1, 2, 0), Sha, sig));
        Assert.False(Verify(spki, version, "1" + Sha[1..], sig));
        Assert.False(Verify(spki, version, Sha[..63] + "e", sig));

        using var other = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        Assert.False(Verify(other.ExportSubjectPublicKeyInfo(), version, Sha, sig));
        // The embedded release key never accepts a test key's signature.
        Assert.False(Verify(UpdateSignature.PublicKey(), version, Sha, sig));
    }

    // A DER (ASN.1) signature is not the agreed format: it is never 64 bytes, so the info parser already drops it.
    [Fact] public void DerSignature_IsNotAccepted()
    {
        using var signer = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        var der = signer.SignData(UpdateSignature.Message(new AppVersion(1, 2, 1), Sha), System.Security.Cryptography.HashAlgorithmName.SHA256,
            System.Security.Cryptography.DSASignatureFormat.Rfc3279DerSequence);
        Assert.NotEqual(UpdateSignature.Length, der.Length);
        Assert.Null(UpdateSignature.Decode(Convert.ToBase64String(der)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AAAA")]
    [InlineData(" ")]
    public void Decode_RejectsAnythingButSixtyFourBytes(string? text) => Assert.Null(UpdateSignature.Decode(text));

    [Fact] public void Decode_SixtyFourBytes()
    {
        var bytes = Enumerable.Range(0, 64).Select(i => (byte)(255 - i)).ToArray();
        Assert.Equal(bytes, UpdateSignature.Decode(Convert.ToBase64String(bytes)));
        Assert.Equal(64, UpdateSignature.Length);
    }
}

public class UpdatePackageTests
{
    static (string, long)[] E(params (string Name, long Length)[] entries) => entries.Select(e => (e.Name, e.Length)).ToArray();

    // The 1.1.0 zip's shape: a directory entry, the exe, server.txt and assets of every shipped file type.
    static readonly (string, long)[] Release = E(
        ("TrialsOverlay/assets/", 0),
        ("TrialsOverlay/server.txt", 40),
        ("TrialsOverlay/TrialsOverlay.exe", 750161),
        ("TrialsOverlay/assets/art/base_button.webp", 4720),
        ("TrialsOverlay/assets/art/trial_photo.png", 100),
        ("TrialsOverlay/assets/fonts/Inter-Bold.ttf", 300),
        ("TrialsOverlay/assets/fonts/Inter-LICENSE.txt", 4),
        ("TrialsOverlay/assets/locales/tr-TR.json", 20000));

    [Fact] public void Release_GivesTheFilesWithoutTheRoot() =>
        Assert.Equal(new[]
        {
            "server.txt", "TrialsOverlay.exe", "assets/art/base_button.webp", "assets/art/trial_photo.png", "assets/fonts/Inter-Bold.ttf",
            "assets/fonts/Inter-LICENSE.txt", "assets/locales/tr-TR.json",
        }, UpdatePackage.Files(Release));

    [Fact] public void ExeAlone_IsEnough() =>
        Assert.Equal(new[] { "TrialsOverlay.exe" }, UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", 10))));

    [Fact] public void Backslashes_AreNormalised() =>
        Assert.Equal(new[] { "TrialsOverlay.exe", "assets/art/a.webp" },
            UpdatePackage.Files(E(("TrialsOverlay\\TrialsOverlay.exe", 10), ("TrialsOverlay\\assets\\art\\a.webp", 5), ("TrialsOverlay\\assets\\", 0))));

    [Fact] public void RootDirectoryEntry_IsSkipped() =>
        Assert.Equal(new[] { "TrialsOverlay.exe" }, UpdatePackage.Files(E(("TrialsOverlay/", 0), ("TrialsOverlay/TrialsOverlay.exe", 10))));

    [Fact] public void EmptyFile_IsAllowed() =>
        Assert.Equal(new[] { "TrialsOverlay.exe", "assets/locales/x.json" },
            UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", 10), ("TrialsOverlay/assets/locales/x.json", 0))));

    [Theory]
    [InlineData("TrialsOverlay/other.exe")]
    [InlineData("TrialsOverlay/TrialsOverlay.dll")]
    [InlineData("TrialsOverlay/webhook.txt")]
    [InlineData("TrialsOverlay/trialsoverlay.exe")]
    [InlineData("TrialsOverlay/Server.txt")]
    [InlineData("TrialsOverlay/assets/run.exe")]
    [InlineData("TrialsOverlay/assets/a.dll")]
    [InlineData("TrialsOverlay/assets/a.WEBP")]
    [InlineData("TrialsOverlay/assets/a.webp.lnk")]
    [InlineData("TrialsOverlay/assets/.webp")]
    [InlineData("TrialsOverlay/assets/noextension")]
    [InlineData("TrialsOverlay/assets.webp")]
    [InlineData("TrialsOverlay/Assets/a.webp")]
    [InlineData("TrialsOverlay/assets/../TrialsOverlay.exe")]
    [InlineData("TrialsOverlay/assets/../../evil.json")]
    [InlineData("TrialsOverlay/../evil.json")]
    [InlineData("TrialsOverlay/assets/./a.webp")]
    [InlineData("TrialsOverlay/assets//a.webp")]
    [InlineData("TrialsOverlay//TrialsOverlay.exe")]
    [InlineData("TrialsOverlay/assets/a.webp:evil")]
    [InlineData("TrialsOverlay/assets/C:/a.webp")]
    [InlineData("C:/TrialsOverlay/assets/a.webp")]
    [InlineData("/TrialsOverlay/assets/a.webp")]
    [InlineData("\\\\server\\share\\TrialsOverlay\\assets\\a.webp")]
    [InlineData("Other/assets/a.webp")]
    [InlineData("assets/a.webp")]
    [InlineData("TrialsOverlay")]
    [InlineData("TrialsOverlayX/assets/a.webp")]
    [InlineData("TrialsOverlay/assets/a.webp.")]
    [InlineData("TrialsOverlay/assets/a /b.webp")]
    [InlineData("TrialsOverlay/assets/a?.webp")]
    [InlineData("TrialsOverlay/assets/a*.webp")]
    [InlineData("TrialsOverlay/assets/a<b.webp")]
    [InlineData("TrialsOverlay/assets/a|b.webp")]
    [InlineData("TrialsOverlay/assets/a\"b.webp")]
    [InlineData("TrialsOverlay/assets/a\tb.webp")]
    [InlineData("TrialsOverlay/assets/CON.webp")]
    [InlineData("TrialsOverlay/assets/nul/a.webp")]
    [InlineData("TrialsOverlay/assets/com1.json")]
    [InlineData("TrialsOverlay/assets/Lpt9.png")]
    [InlineData("TrialsOverlay/assets/AUX.txt")]
    [InlineData("TrialsOverlay/assets/prn.ttf")]
    [InlineData("TrialsOverlay/assets/COM¹.json")]
    [InlineData("TrialsOverlay/assets/com².png")]
    [InlineData("TrialsOverlay/assets/COM³/a.webp")]
    [InlineData("TrialsOverlay/assets/LPT¹.txt")]
    [InlineData("TrialsOverlay/assets/lpt².ttf")]
    [InlineData("TrialsOverlay/assets/LPT³.webp")]
    public void AnyOtherFile_RejectsThePackage(string name)
    {
        Assert.Null(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", 10), (name, 5))));
        Assert.NotNull(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", 10))));
    }

    [Theory]
    [InlineData("TrialsOverlay/../")]
    [InlineData("TrialsOverlay/assets/../")]
    [InlineData("Other/")]
    [InlineData("/")]
    [InlineData("TrialsOverlay//")]
    [InlineData("TrialsOverlay/a:b/")]
    public void BadDirectoryEntry_RejectsThePackage(string name) =>
        Assert.Null(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", 10), (name, 0))));

    [Fact] public void DirectoryEntryWithData_RejectsThePackage() =>
        Assert.Null(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", 10), ("TrialsOverlay/assets/", 1))));

    [Fact] public void NoExe_RejectsThePackage() =>
        Assert.Null(UpdatePackage.Files(E(("TrialsOverlay/server.txt", 10), ("TrialsOverlay/assets/a.webp", 1))));

    [Fact] public void NothingAtAll_RejectsThePackage() => Assert.Null(UpdatePackage.Files(E()));

    [Theory]
    [InlineData("TrialsOverlay/TrialsOverlay.exe")]
    [InlineData("TrialsOverlay\\TrialsOverlay.exe")]
    public void SecondExe_RejectsThePackage(string second) =>
        Assert.Null(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", 10), (second, 10))));

    [Fact] public void SameFileTwice_InAnyCase_RejectsThePackage()
    {
        Assert.Null(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", 10), ("TrialsOverlay/assets/a.webp", 1), ("TrialsOverlay/assets/a.webp", 1))));
        Assert.Null(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", 10), ("TrialsOverlay/assets/art/a.webp", 1), ("TrialsOverlay/assets/ART/a.webp", 1))));
    }

    [Fact] public void NegativeLength_RejectsThePackage() =>
        Assert.Null(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", -1))));

    [Fact] public void EntryCount_AtMostAThousand()
    {
        var entries = new List<(string, long)> { ("TrialsOverlay/TrialsOverlay.exe", 10) };
        for (var i = 1; i < UpdatePackage.MaxEntries; i++) entries.Add(($"TrialsOverlay/assets/art/a{i}.webp", 1));
        Assert.Equal(UpdatePackage.MaxEntries, UpdatePackage.Files(entries)!.Count);
        entries.Add(("TrialsOverlay/assets/", 0));
        Assert.Null(UpdatePackage.Files(entries));
        Assert.Equal(1000, UpdatePackage.MaxEntries);
    }

    [Fact] public void TotalSize_AtMost64MiB()
    {
        Assert.Equal(64L * 1024 * 1024, UpdatePackage.MaxTotalBytes);
        Assert.NotNull(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", UpdatePackage.MaxTotalBytes - 1), ("TrialsOverlay/assets/a.webp", 1))));
        Assert.Null(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", UpdatePackage.MaxTotalBytes), ("TrialsOverlay/assets/a.webp", 1))));
        Assert.Null(UpdatePackage.Files(E(("TrialsOverlay/TrialsOverlay.exe", long.MaxValue), ("TrialsOverlay/assets/a.webp", long.MaxValue))));
    }

    [Theory]
    [InlineData("TrialsOverlay.exe", true)]
    [InlineData("server.txt", true)]
    [InlineData("assets/art/a.webp", true)]
    [InlineData("assets/a.png", true)]
    [InlineData("assets/fonts/x/y/z.ttf", true)]
    [InlineData("assets/l.json", true)]
    [InlineData("assets/l.txt", true)]
    [InlineData("assets/a.exe", false)]
    [InlineData("assets", false)]
    [InlineData("assets/", false)]
    [InlineData("TrialsOverlay.exe.old", false)]
    [InlineData("other.txt", false)]
    [InlineData("assets/../server.txt", false)]
    [InlineData("assets\\a.webp", false)]
    [InlineData("/assets/a.webp", false)]
    [InlineData("C:/assets/a.webp", false)]
    [InlineData("", false)]
    public void IsAllowedFile(string relative, bool expected) => Assert.Equal(expected, UpdatePackage.IsAllowedFile(relative));
}

// M5: the zip's declared entry count is read before ZipArchive turns every central-directory record into an object.
public class ZipDeclaredEntriesTests
{
    static byte[] RealZip(int files, string? comment = null)
    {
        using var ms = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
        {
            for (var i = 0; i < files; i++)
            {
                using var s = zip.CreateEntry($"TrialsOverlay/assets/a{i}.json").Open();
                s.WriteByte((byte)i);
            }
            if (comment is not null) zip.Comment = comment;
        }
        return ms.ToArray();
    }

    static void Put16(List<byte> b, int v) { b.Add((byte)v); b.Add((byte)(v >> 8)); }
    static void Put32(List<byte> b, long v) { for (var i = 0; i < 4; i++) b.Add((byte)(v >> (8 * i))); }
    static void Put64(List<byte> b, long v) { for (var i = 0; i < 8; i++) b.Add((byte)(v >> (8 * i))); }

    // A central-directory header with a name only (no local data: DeclaredEntries never reads it).
    static void CentralHeader(List<byte> b, string name)
    {
        Put32(b, 0x02014B50);
        for (var i = 0; i < 24; i++) b.Add(0); // versions, flags, method, time, date, crc, sizes
        Put16(b, name.Length); Put16(b, 0); Put16(b, 0); // name, extra, comment lengths
        for (var i = 0; i < 12; i++) b.Add(0); // disk, attributes, local header offset
        b.AddRange(Encoding.ASCII.GetBytes(name));
    }

    static void Eocd(List<byte> b, int disk, int entries, long cdSize, long cdOffset, string comment = "")
    {
        Put32(b, 0x06054B50);
        Put16(b, disk); Put16(b, disk);
        Put16(b, entries); Put16(b, entries);
        Put32(b, cdSize); Put32(b, cdOffset);
        Put16(b, comment.Length);
        b.AddRange(Encoding.ASCII.GetBytes(comment));
    }

    // headers central records at offset 0, then (zip64) the Zip64 end record and its locator, then the classic end record.
    static byte[] Crafted(int headers, int declared16, long? declared64 = null, bool locator = true, uint zip64Signature = 0x06064B50, long? cdOffset32 = null)
    {
        var b = new List<byte>();
        for (var i = 0; i < headers; i++) CentralHeader(b, $"f{i}");
        var cdSize = b.Count;
        if (declared64 is { } n)
        {
            var recordAt = b.Count;
            Put32(b, zip64Signature);
            Put64(b, 44);
            Put16(b, 45); Put16(b, 45);
            Put32(b, 0); Put32(b, 0);
            Put64(b, n); Put64(b, n);
            Put64(b, cdSize); Put64(b, 0);
            if (locator)
            {
                Put32(b, 0x07064B50);
                Put32(b, 0);
                Put64(b, recordAt);
                Put32(b, 1);
            }
        }
        Eocd(b, 0, declared16, cdSize, cdOffset32 ?? 0);
        return b.ToArray();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(137)]
    public void RealZip_GivesItsEntryCount(int files) => Assert.Equal(files, UpdatePackage.DeclaredEntries(RealZip(files)));

    [Fact] public void RealZipWithAComment_GivesItsEntryCount() =>
        Assert.Equal(5, UpdatePackage.DeclaredEntries(RealZip(5, new string('c', 300))));

    [Fact] public void MoreThanTheLimit_IsDeclaredAsIs()
    {
        var count = UpdatePackage.DeclaredEntries(RealZip(UpdatePackage.MaxEntries + 1));
        Assert.Equal(UpdatePackage.MaxEntries + 1, count);
    }

    [Fact] public void Crafted_ClassicCount() => Assert.Equal(4, UpdatePackage.DeclaredEntries(Crafted(4, 4)));

    // ZipArchive reads every central header before it compares the count: more headers than declared is no answer.
    [Fact] public void MoreHeadersThanDeclared_IsNull()
    {
        Assert.Null(UpdatePackage.DeclaredEntries(Crafted(5, 4)));
        Assert.Null(UpdatePackage.DeclaredEntries(Crafted(2000, 1)));
    }

    [Fact] public void FewerHeadersThanDeclared_GivesTheDeclaredCount() => Assert.Equal(9, UpdatePackage.DeclaredEntries(Crafted(3, 9)));

    [Fact] public void Zip64_TheZip64RecordCounts()
    {
        Assert.Equal(3, UpdatePackage.DeclaredEntries(Crafted(3, 0xFFFF, 3)));
        Assert.Equal(1_400_000, UpdatePackage.DeclaredEntries(Crafted(3, 0xFFFF, 1_400_000)));
        // The offset (or disk) marker also points to the Zip64 record, even with a small classic count.
        Assert.Equal(5000, UpdatePackage.DeclaredEntries(Crafted(2, 2, 5000, cdOffset32: 0xFFFFFFFF)));
    }

    [Fact] public void Zip64_MoreHeadersThanItsRecordDeclares_IsNull() => Assert.Null(UpdatePackage.DeclaredEntries(Crafted(4, 0xFFFF, 3)));

    [Fact] public void Zip64Marker_WithoutALocator_TheClassicCount() => Assert.Equal(0xFFFF, UpdatePackage.DeclaredEntries(Crafted(3, 0xFFFF, 3, locator: false)));

    [Fact] public void Zip64Locator_ToABadRecord_IsNull() => Assert.Null(UpdatePackage.DeclaredEntries(Crafted(3, 0xFFFF, 3, zip64Signature: 0x01020304)));

    [Fact] public void CentralDirectoryOutsideTheZip_IsNull() => Assert.Null(UpdatePackage.DeclaredEntries(Crafted(1, 1, cdOffset32: 1_000_000)));

    [Fact] public void NoEndRecord_IsNull()
    {
        Assert.Null(UpdatePackage.DeclaredEntries(ReadOnlySpan<byte>.Empty));
        Assert.Null(UpdatePackage.DeclaredEntries(new byte[21]));
        Assert.Null(UpdatePackage.DeclaredEntries(new byte[5000]));
        var zip = RealZip(2);
        Assert.Null(UpdatePackage.DeclaredEntries(zip.AsSpan(0, zip.Length - 1)));
    }

    // The end record lies within the last 22 + 65535 bytes (the longest comment); one further back is not found.
    [Fact] public void EndRecordTooFarFromTheEnd_IsNull()
    {
        var b = Crafted(1, 1).ToList();
        b.AddRange(new byte[0xFFFF + 1]);
        Assert.Null(UpdatePackage.DeclaredEntries(b.ToArray()));
    }
}

// M3: the staging marker names the version, the zip's SHA-256 and the app folder it was staged for.
public class UpdateMarkerTests
{
    const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    const string Folder = @"C:\Users\Kadir\Desktop\TrialsOverlay\";
    static readonly AppVersion V = new(1, 2, 1);

    [Fact] public void Text_IsVersionShaFolder() => Assert.Equal("1.2.1\n" + Sha + "\n" + Folder, UpdateMarker.Text(V, Sha, Folder));

    [Fact] public void IsFor_TheSameVersionAndFolder_AnyCase()
    {
        Assert.True(UpdateMarker.IsFor(UpdateMarker.Text(V, Sha, Folder), V, Folder));
        Assert.True(UpdateMarker.IsFor(UpdateMarker.Text(V, Sha, Folder), V, Folder.ToUpperInvariant()));
    }

    public static TheoryData<string?> NotForUs() => new()
    {
        null,
        "",
        "1.2.1",
        "staged",
        "1.2.1\n" + Sha,
        "1.2.0\n" + Sha + "\n" + Folder,
        "1.2.1\n" + Sha + "\n" + @"D:\Downloads\TrialsOverlay\",
        "1.2.1\n" + Sha + "\n" + Folder + "\n",
        "1.2.1\n" + Sha + "\n" + Folder + "x",
        "1.2.1\n" + Sha + "\n",
        "1.2.1\n" + Sha.ToUpperInvariant() + "\n" + Folder,
        "1.2.1\n" + Sha[..63] + "\n" + Folder,
        "1.2.1\r\n" + Sha + "\r\n" + Folder,
        "v1.2.1\n" + Sha + "\n" + Folder,
    };

    [Theory, MemberData(nameof(NotForUs))]
    public void IsFor_AnythingElse_No(string? text) => Assert.False(UpdateMarker.IsFor(text, V, Folder));

    [Fact] public void IsFor_NeverAnEmptyFolder() => Assert.False(UpdateMarker.IsFor("1.2.1\n" + Sha + "\n", V, ""));

    [Fact] public void State_ReadyAppliedNone()
    {
        var text = UpdateMarker.Text(V, Sha, Folder);
        Assert.Equal(StagedState.Ready, UpdateMarker.State(text, exeStaged: true, V, Folder));
        Assert.Equal(StagedState.Applied, UpdateMarker.State(text, exeStaged: false, V, Folder));
        Assert.Equal(StagedState.None, UpdateMarker.State(text, exeStaged: true, V, @"D:\Other\"));
        Assert.Equal(StagedState.None, UpdateMarker.State(null, exeStaged: true, V, Folder));
        Assert.Equal(StagedState.None, UpdateMarker.State("1.2.1", exeStaged: true, V, Folder));
    }
}

// D (hardening): a display name the client would have rejected must not waste the one-time login token.
public class OnlineUserNameTests
{
    static byte[] U(string s) => Encoding.UTF8.GetBytes(s);
    const string Token = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ";

    static LoginPoll? Poll(string nameJson) =>
        OnlineJson.LoginPoll(200, U("{\"status\":\"ok\",\"token\":\"" + Token + "\",\"user\":{\"id\":\"123456789012345678\",\"name\":" + nameJson + "}}"));

    [Fact] public void ControlCharacters_AreRemovedAndTheLoginSignsIn()
    {
        var poll = Poll("\"Ka\\u0007dir\\r\\n\"");
        Assert.NotNull(poll);
        Assert.Equal(PollStatus.Ok, poll!.Status);
        Assert.Equal(new OnlineUser("123456789012345678", "Kadir"), poll.User);
        Assert.Equal(LoginStep.SignedIn, OnlineFlow.Step(poll, TimeSpan.Zero));
    }

    [Theory]
    [InlineData("\"   \"")]
    [InlineData("\"\"")]
    [InlineData("\"\\u0000\\t\\u001f \"")]
    public void EmptyName_BecomesTheId(string nameJson) =>
        Assert.Equal(new OnlineUser("123456789012345678", "123456789012345678"), Poll(nameJson)!.User);

    [Fact] public void Name_IsTrimmedAndCutSurrogateSafe()
    {
        Assert.Equal("Kadir", OnlineUser.Create("1", "  Kadir \t")!.Name);
        Assert.Equal(OnlineUser.MaxName, OnlineUser.Create("1", new string('n', 300))!.Name.Length);
        var emoji = char.ConvertFromUtf32(0x1F600);
        var cut = OnlineUser.Create("1", new string('a', OnlineUser.MaxName - 1) + emoji)!.Name;
        Assert.Equal(OnlineUser.MaxName - 1, cut.Length);
        Assert.False(char.IsHighSurrogate(cut[^1]));
    }

    [Fact] public void ControlCharactersBeforeTheCut_DoNotCount() =>
        Assert.Equal(new string('a', OnlineUser.MaxName), OnlineUser.Create("1", new string((char)7, 50) + new string('a', OnlineUser.MaxName + 5))!.Name);

    [Theory]
    [InlineData(null, "Kadir")]
    [InlineData("", "Kadir")]
    [InlineData("a b", "Kadir")]
    [InlineData("1", null)]
    public void IdRuleStays_AndAMissingNameIsStillNoUser(string? id, string? name) => Assert.Null(OnlineUser.Create(id, name));

    // M7: the server types the name as string | null; a null, missing or non-string name must not waste the token either.
    [Theory]
    [InlineData("null")]
    [InlineData("12")]
    [InlineData("{}")]
    public void NullOrNonStringName_BecomesTheId(string nameJson)
    {
        var poll = Poll(nameJson);
        Assert.NotNull(poll);
        Assert.Equal(new OnlineUser("123456789012345678", "123456789012345678"), poll!.User);
        Assert.Equal(LoginStep.SignedIn, OnlineFlow.Step(poll, TimeSpan.Zero));
    }

    [Fact] public void MissingName_BecomesTheId()
    {
        var poll = OnlineJson.LoginPoll(200, U("{\"status\":\"ok\",\"token\":\"" + Token + "\",\"user\":{\"id\":\"42\"}}"));
        Assert.Equal(new OnlineUser("42", "42"), poll!.User);
        var session = OnlineJson.Session(200, U("{\"ok\":true,\"user\":{\"id\":\"42\",\"name\":null}}"));
        Assert.Equal(SessionStatus.Ok, session.Status);
        Assert.Equal(new OnlineUser("42", "42"), session.User);
    }
}
