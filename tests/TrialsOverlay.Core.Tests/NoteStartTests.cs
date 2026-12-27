using System.Text;

namespace TrialsOverlay.Core.Tests;

// What the app's start makes of notes.json: read it, set a broken one aside, and never take one that could not be read for none.
public sealed class NoteStartTests
{
    static readonly DateTimeOffset T = new(2026, 12, 28, 18, 0, 0, TimeSpan.Zero);
    static readonly byte[] File = NoteFile.Serialize([new TrialNote("RES_MT01", "a", T)]);

    readonly List<string> did = [];

    // Each try reads the next of <reads> (the last one again and again): the bytes, or what the read throws.
    NoteStart Load(Exception? aside, params object[] reads)
    {
        var at = 0;
        return NoteStart.Load(
            () =>
            {
                did.Add("read");
                var next = reads[Math.Min(at++, reads.Length - 1)];
                return next is Exception e ? throw e : (byte[])next;
            },
            () =>
            {
                did.Add("aside");
                return aside is null ? "notes.broken-1.json" : throw aside;
            },
            () => did.Add("wait"), T);
    }

    [Fact] public void AGoodFile_IsReadOnce()
    {
        var start = Load(null, File);
        Assert.Equal("a", Assert.Single(start.Notes).Text);
        Assert.Equal((false, null), (start.Unread, start.Aside));
        Assert.Equal(new[] { "read" }, did);
    }

    [Fact] public void NoFile_IsNoNotes()
    {
        foreach (var none in new Exception[] { new FileNotFoundException(), new DirectoryNotFoundException() })
        {
            did.Clear();
            var start = Load(null, none);
            Assert.Empty(start.Notes);
            Assert.Equal((false, null), (start.Unread, start.Aside));
            Assert.Equal(new[] { "read" }, did);
        }
    }

    // Another program has it open for a moment.
    [Fact] public void AFileThatIsHeld_IsTriedAgain()
    {
        var start = Load(null, new IOException("held"), new UnauthorizedAccessException(), File);
        Assert.Equal("a", Assert.Single(start.Notes).Text);
        Assert.False(start.Unread);
        Assert.Equal(new[] { "read", "wait", "read", "wait", "read" }, did);
    }

    // Read while another program writes it: half a file is no broken one.
    [Fact] public void HalfAFile_IsTriedAgain()
    {
        var start = Load(null, File[..40], File);
        Assert.Equal("a", Assert.Single(start.Notes).Text);
        Assert.Null(start.Aside);
        Assert.DoesNotContain("aside", did);
    }

    [Fact] public void AFileThatStaysHeld_IsUnread_AndStaysWhereItIs()
    {
        var start = Load(null, new IOException("held"));
        Assert.Empty(start.Notes);
        Assert.Equal((true, null), (start.Unread, start.Aside));
        Assert.Equal(NoteStart.Tries, did.Count(d => d == "read"));
        Assert.DoesNotContain("aside", did);
    }

    [Fact] public void ABrokenFile_IsSetAside_AndTheNameIsTold()
    {
        var start = Load(null, Encoding.UTF8.GetBytes("garbage"));
        Assert.Empty(start.Notes);
        Assert.Equal((false, "notes.broken-1.json"), (start.Unread, start.Aside));
        Assert.Equal(1, did.Count(d => d == "aside"));
    }

    [Fact] public void ABrokenFileThatCannotBeMoved_IsUnread()
    {
        var start = Load(new IOException("held"), Encoding.UTF8.GetBytes("garbage"));
        Assert.Equal((true, null), (start.Unread, start.Aside));
    }

    // The window waits for it: the tries take less than half a second in all.
    [Fact] public void TheTriesAreShort() => Assert.True(NoteStart.Wait * NoteStart.Tries < TimeSpan.FromMilliseconds(500));
}
