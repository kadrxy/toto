using System.Text.RegularExpressions;

namespace TrialsOverlay.Core.Tests;

/// <summary>Where the app reads, keeps and saves the notes, read as text (the App assembly is not referenced by the tests).</summary>
public sealed class NoteWiringTests
{
    static readonly string Root = Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App");
    static string App(string file) => File.ReadAllText(Path.Combine(Root, file));

    [Fact] public void App_TheNotesOfAPreviewStayInMemory() =>
        Assert.Contains("var notes = preview ? new NoteBook(PreviewData.Notes, _ => null) : new NoteBook(DataFolder.LoadNotes(), DataFolder.SaveNotes);",
            App("App.xaml.cs"), StringComparison.Ordinal);

    // What is typed is saved before the app ends, before another page shows, and before the shell or the trial is replaced.
    [Fact] public void TheNoteIsSavedBeforeItsFieldGoes()
    {
        Assert.Contains("_window?.Shell.KeepNotes();", App("App.xaml.cs"), StringComparison.Ordinal);
        Assert.Contains("target.Bind(notes);", App("App.xaml.cs"), StringComparison.Ordinal);
        var shell = Regex.Replace(App("ShellView.xaml.cs"), @"\s+", " ");
        Assert.Contains("public void KeepNotes() { LiveHost.KeepNote(); NotebookHost.KeepNote(); }", shell, StringComparison.Ordinal);
        Assert.Contains("if (another) KeepNotes();", shell, StringComparison.Ordinal);
        Assert.Matches(@"locked = true; (// [^;]*)?KeepNotes\(\);", shell);
        var panel = Regex.Replace(App("NotePanel.xaml.cs"), @"\s+", " ");
        Assert.Contains("public void ApplyLanguage() { Save();", panel, StringComparison.Ordinal);
        Assert.Contains("public void Release() { Save();", panel, StringComparison.Ordinal);
        // NoteDraft.Open saves the note before (NoteDraftTests); what an input method still holds comes with the keyboard's leaving, so it
        // is given back first.
        Assert.Matches(@"public void Show\(string trialId\) \{ if \([^{}]*\) return; (// [^;]*)?if \(Box\.IsKeyboardFocusWithin\) LetGo\(\); else passOn = Box\.IsFocused; pause\.Stop\(\); Fill\(draft\.Open\(trialId\)\);", panel);
    }

    // Closing into the tray saves before the window goes: a hidden app may be ended without a word.
    [Fact] public void TheNoteIsSavedBeforeTheWindowHides()
    {
        var app = Regex.Replace(App("App.xaml.cs"), @"\s+", " ");
        Assert.Matches(@"!= CloseOutcome\.Hide\) return false; window\.Shell\.KeepNotes\(\);.{0,400}window\.Hide\(\);", app);
    }

    // Another program may have the file open: reading shares everything, and what the start decides is NoteStart's (NoteStartTests).
    [Fact] public void TheNotesAreReadSharingEverything()
    {
        var folder = Regex.Replace(App("DataFolder.cs"), @"\s+", " ");
        Assert.DoesNotContain("ReadAllBytes", folder, StringComparison.Ordinal);
        Assert.Contains("new FileStream(NotesPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)", folder, StringComparison.Ordinal);
        Assert.Contains("NoteStart.Load(ReadNotes, SetNotesAside, ", folder, StringComparison.Ordinal);
        Assert.Contains("_locked = start.Unread;", folder, StringComparison.Ordinal);
        Assert.Contains("if (_locked) return WindowText.DataLocked; var bytes = NoteFile.Serialize(notes);", folder, StringComparison.Ordinal);
    }

    // WPF tells a screen reader of a live region only when the app raises its event.
    [Fact] public void AFailedSaveIsAnnounced() =>
        Assert.Contains("RaiseAutomationEvent(AutomationEvents.LiveRegionChanged)", App("NotePanel.xaml.cs"), StringComparison.Ordinal);

    // The notes stay on this PC: the files that talk to the server know nothing of them.
    [Theory, InlineData("ServiceClient.cs"), InlineData("OnlineAccess.cs"), InlineData("AutoUpdater.cs"), InlineData("LinkOpener.cs")]
    public void TheNotesAreNeverSent(string file) =>
        Assert.DoesNotMatch(@"\b(NoteBook|NoteFile|TrialNote|NotePanel|LoadNotes|SaveNotes|NotesPath)\b", App(file));

    [Fact] public void TheFieldTakesNoMoreThanANoteHolds() =>
        Assert.Contains("Box.MaxLength = NoteBook.MaxLength;", App("NotePanel.xaml.cs"), StringComparison.Ordinal);
}
