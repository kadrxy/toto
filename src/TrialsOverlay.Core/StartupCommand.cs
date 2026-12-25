namespace TrialsOverlay.Core;

/// <summary>What to do with the Run entry: nothing, write it or remove it.</summary>
public enum StartupChange
{
    None,
    Write,
    Remove,
}

/// <summary>The command line of the start-with-Windows entry: the quoted exe path and <see cref="Argument"/> (start hidden in the tray).</summary>
public static class StartupCommand
{
    public const string Argument = "--tray";

    /// <summary>The file name of the exe the entry starts: the release's, the name <see cref="IsOurs"/> finds in the value of the exe that wrote it.</summary>
    public const string ExeName = "TrialsOverlay.exe";

    const string Tail = "\" " + Argument;

    public static string For(string exePath) => "\"" + exePath + Tail;

    /// <summary>
    /// Whether an entry value is ours: a quoted, fully qualified path whose file name is our exe's (case ignored) followed by exactly <see cref="Argument"/>.
    /// A value written from an older folder is still ours, so the switch can remove it after the app moved.
    /// </summary>
    public static bool IsOurs(string? value, string exePath)
    {
        if (value is null || value.Length < Tail.Length + 2 || value[0] != '"' || !value.EndsWith(Tail, StringComparison.Ordinal)) return false;
        var path = value[1..^Tail.Length];
        if (path.Contains('"') || !Path.IsPathFullyQualified(path)) return false;
        return string.Equals(Path.GetFileName(path), Path.GetFileName(exePath), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Null when the running exe may own the entry: its file name is <see cref="ExeName"/> (case ignored). Otherwise the reason the switch
    /// shows, the exe's file name (its path when it has none): a start through another host (dotnet running the dll) would write that host.
    /// </summary>
    public static string? Refusal(string exePath)
    {
        var name = Path.GetFileName(exePath);
        if (string.Equals(name, ExeName, StringComparison.OrdinalIgnoreCase)) return null;
        return name.Length > 0 ? name : exePath;
    }

    /// <summary>On: write unless the value already is this command. Off: remove only an entry that is ours.</summary>
    public static StartupChange Change(bool on, string? value, string exePath) =>
        on ? string.Equals(value, For(exePath), StringComparison.Ordinal) ? StartupChange.None : StartupChange.Write
           : IsOurs(value, exePath) ? StartupChange.Remove : StartupChange.None;
}
