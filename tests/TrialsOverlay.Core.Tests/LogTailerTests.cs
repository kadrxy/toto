using System.Text;

namespace TrialsOverlay.Core.Tests;

public sealed class LogTailerTests : TempLogTestBase
{
    const string HeaderA = "Log file open, 12/04/26 15:44:00\r\n";
    const string HeaderB = "Log file open, 12/04/26 15:59:59\r\n";

    void WriteBytes(byte[] b) => File.WriteAllBytes(path, b);
    void AppendBytes(byte[] b)
    {
        using var f = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        f.Write(b);
    }

    [Fact] public void Tailer_MissingFile_FileFoundFalse() { var t = new LogTailer(path); t.Poll(); Assert.False(t.FileFound); }

    [Fact] public void Tailer_ExistingFile_FileFoundTrue() { Write("Log file open\r\n"); var t = new LogTailer(path); t.Poll(); Assert.True(t.FileFound); }

    [Fact] public void Poll_MissingFile_ReturnsNothing() { var r = new LogTailer(path).Poll(); Assert.False(r.Rotated); Assert.Empty(r.Lines); }

    [Fact] public void Poll_ReadsCompleteLinesOnly()
    {
        Write("a\r\nb\r\npart"); var t = new LogTailer(path);
        Assert.Equal(new[] { "a", "b" }, t.Poll().Lines);
        Append("ial\r\n"); Assert.Equal(new[] { "partial" }, t.Poll().Lines);
    }

    [Fact] public void Poll_StripsBom() { WriteBytes([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(HeaderA + "x\r\n")]); Assert.Equal(new[] { HeaderA.TrimEnd(), "x" }, new LogTailer(path).Poll().Lines); }

    [Fact] public void Poll_NoNewData_ReturnsEmpty() { Write("a\r\n"); var t = new LogTailer(path); t.Poll(); var r = t.Poll(); Assert.False(r.Rotated); Assert.Empty(r.Lines); }

    [Fact] public void Poll_FileShrunk_ReportsRotationAndRereadsFromStart()
    {
        Write(HeaderA + "one\r\ntwo\r\nthree\r\n"); var t = new LogTailer(path); t.Poll();
        Write(HeaderB + "new\r\n");
        var r = t.Poll(); Assert.True(r.Rotated); Assert.Equal(new[] { HeaderB.TrimEnd(), "new" }, r.Lines);
    }

    [Fact] public void Poll_NewFileLongerThanOffset_DetectsRotationByHeader()
    {
        Write(HeaderA + "a\r\n"); var t = new LogTailer(path); t.Poll();
        File.Move(path, Path.Combine(dir, "OPP-backup.log"));
        Write(HeaderB + string.Concat(Enumerable.Range(0, 200).Select(i => $"line {i}\r\n")));
        var r = t.Poll(); Assert.True(r.Rotated); Assert.Equal(HeaderB.TrimEnd(), r.Lines[0]); Assert.Equal(201, r.Lines.Count);
    }

    [Fact] public void Poll_MultiByteCharSplitAcrossPolls_DecodesCorrectly()
    {
        var bytes = Encoding.UTF8.GetBytes("名字\r\n"); WriteBytes(bytes[..4]); var t = new LogTailer(path);
        Assert.Empty(t.Poll().Lines);
        AppendBytes(bytes[4..]); Assert.Equal(new[] { "名字" }, t.Poll().Lines);
    }

    [Fact] public void Poll_WhileWriterHoldsFile_ReadsAndNeverBlocksRename()
    {
        using (var w = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read | FileShare.Delete))
        {
            w.Write(Encoding.UTF8.GetBytes(HeaderA + "x\r\n")); w.Flush();
            Assert.Equal(2, new LogTailer(path).Poll().Lines.Count);
        }
        // No handle may remain open after Poll: an exclusive open must succeed.
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) { }
        File.Move(path, Path.Combine(dir, "OPP-backup.log"));
    }

    [Fact] public void OpenShared_WhileOpen_GameCanAppendAndRotate()
    {
        Write(HeaderA);
        using var reader = LogTailer.OpenShared(path);
        using (var w = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
            w.Write(Encoding.UTF8.GetBytes("more\r\n"));
        File.Move(path, Path.Combine(dir, "OPP-backup.log"));
    }

    [Fact] public void Poll_BomSplitAcrossPolls_StillStripped()
    {
        WriteBytes([0xEF, 0xBB]); var t = new LogTailer(path);
        Assert.Empty(t.Poll().Lines);
        AppendBytes([0xBF, .. Encoding.UTF8.GetBytes("first\r\n")]);
        Assert.Equal(new[] { "first" }, t.Poll().Lines);
    }

    [Fact] public void Poll_FileMissingThenRecreatedWithNewHeader_KeepsStateThenReportsRotation()
    {
        Write(HeaderA + "a\r\nb\r\n"); var t = new LogTailer(path); t.Poll();
        File.Move(path, Path.Combine(dir, "OPP-backup.log"));
        var missing = t.Poll(); Assert.False(missing.Rotated); Assert.Empty(missing.Lines);
        Write(HeaderB + "n\r\n");
        var r = t.Poll(); Assert.True(r.Rotated); Assert.Equal(new[] { HeaderB.TrimEnd(), "n" }, r.Lines);
    }

    [Fact] public void Poll_FileLargerThanReadCap_DeliversEverythingAcrossPolls()
    {
        const int count = 400_000; // about 5 MiB, above the 4 MiB per-poll cap
        using (var f = new StreamWriter(path, false, new UTF8Encoding(false)))
            for (int i = 0; i < count; i++) f.Write($"line {i}\r\n");
        var t = new LogTailer(path); var all = new List<string>(); int polls = 0;
        while (polls++ < 10) { var r = t.Poll(); if (r.Lines.Count == 0) break; all.AddRange(r.Lines); }
        Assert.True(polls > 2);
        Assert.Equal(count, all.Count);
        Assert.Equal(Enumerable.Range(0, count).Select(i => $"line {i}"), all);
    }

    [Fact] public void Poll_PartialLineThenRotation_DropsStalePartial()
    {
        Write(HeaderA + "abc"); var t = new LogTailer(path); t.Poll();
        Write(HeaderB + "z\r\n");
        Assert.Equal(new[] { HeaderB.TrimEnd(), "z" }, t.Poll().Lines);
    }

    [Fact] public void Poll_ShortHeaderThatGrows_IsNotRotation()
    {
        Write("Log\r\n"); var t = new LogTailer(path); t.Poll();
        Append(new string('x', 100) + "\r\n"); Assert.False(t.Poll().Rotated);
    }

    [Fact] public void Poll_CappedRead_NotCaughtUp_ShortReadCaughtUp()
    {
        var line = new string('x', 1022) + "\r\n";
        Write(string.Concat(Enumerable.Repeat(line, 4200))); // about 4.2 MiB
        var t = new LogTailer(path);
        Assert.False(t.Poll().CaughtUp);
        Assert.True(t.Poll().CaughtUp);
        Assert.True(t.Poll().CaughtUp);
    }
}
