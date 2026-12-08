using System.Diagnostics;

namespace TrialsOverlay.App;

/// <summary>
/// The second file that may start a process (anti-goal 1's exceptions; the other is <see cref="LinkOpener"/>): after
/// Şimdi yeniden başlat has put a staged update in place, it starts the app's own exe again (<see cref="Environment.ProcessPath"/>)
/// with the fixed argument <c>--after-update</c>, without the shell. Nothing else is ever started, and no other process
/// is ever looked at.
/// </summary>
internal static class Relauncher
{
    /// <summary>True when the app's own exe was started again; false when there is no exe path or the start failed.</summary>
    public static bool Start()
    {
        if (Environment.ProcessPath is not { Length: > 0 } exe) return false;
        try
        {
            // The parameterless constructor with named setters (the guard pins it and ties Arguments to this file).
            ProcessStartInfo info = new() { FileName = exe, UseShellExecute = false, Arguments = "--after-update" };
            using (Process.Start(info))
            {
            }
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
