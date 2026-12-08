using System.Text.RegularExpressions;

namespace TrialsOverlay.Core;

/// <summary>What update\&lt;version&gt;\ holds for this app folder.</summary>
public enum StagedState
{
    /// <summary>No staging of this version for this folder (none, cut short, or staged for another copy of the app).</summary>
    None,

    /// <summary>A complete staging whose exe has not been put in place yet.</summary>
    Ready,

    /// <summary>A complete staging whose exe is gone: put in place by an earlier run (or taken away, for example by an antivirus).</summary>
    Applied,
}

/// <summary>
/// The <c>staged</c> marker of a self-update staging (spec "A. Self-update", staging), written last: the version, the
/// zip's SHA-256 and the app folder (<c>AppContext.BaseDirectory</c>) it was staged for, one per line (LF). A staging
/// counts only for the folder it names (compared without case), so two copies of the app never take each other's files.
/// </summary>
public static class UpdateMarker
{
    /// <summary>The most bytes a marker is read with (a long app folder path included).</summary>
    public const int MaxBytes = 65536;

    static readonly Regex Sha256Pattern = new(@"^[0-9a-f]{64}\z", RegexOptions.CultureInvariant);

    /// <summary>The marker text: version, SHA-256 (64 lowercase hex), app folder.</summary>
    public static string Text(AppVersion version, string sha256, string appFolder) => version + "\n" + sha256 + "\n" + appFolder;

    /// <summary>True when <paramref name="text"/> is a marker of <paramref name="version"/> for <paramref name="appFolder"/>
    /// (exactly three lines, a lowercase SHA-256, the folder equal without case and never empty).</summary>
    public static bool IsFor(string? text, AppVersion version, string appFolder)
    {
        if (text is null || appFolder.Length == 0) return false;
        var lines = text.Split('\n');
        return lines.Length == 3 && lines[0] == version.ToString() && Sha256Pattern.IsMatch(lines[1])
            && string.Equals(lines[2], appFolder, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The staging's state from its marker and whether its exe is still there.</summary>
    public static StagedState State(string? markerText, bool exeStaged, AppVersion version, string appFolder) =>
        !IsFor(markerText, version, appFolder) ? StagedState.None : exeStaged ? StagedState.Ready : StagedState.Applied;
}
