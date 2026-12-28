namespace TrialsOverlay.Core;

/// <summary>
/// The player's trials in the older logs the game keeps next to the running one (<c>OPP-backup-….log</c>): all of them on the first start,
/// so İlerleme starts with averages, then those of the games played while the app was closed. Read-only and in small steps, so a big log
/// costs no memory; a file that cannot be read is skipped.
/// </summary>
public static class LogHistory
{
    const int StepBytes = 64 * 1024;

    /// <summary>The matches of every older log the game still wrote at <paramref name="since"/> (null: of all), oldest first. For a background thread.</summary>
    public static IReadOnlyList<ProgressMatch> Read(string runningLog, DateTime? since = null)
    {
        var found = new List<ProgressMatch>();
        string[] files;
        try { files = Directory.GetFiles(Path.GetDirectoryName(runningLog)!, Path.GetFileNameWithoutExtension(runningLog) + "-backup-*.log"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return found; }
        foreach (var file in files)
        {
            // A file that is gone meanwhile has a time long past.
            if (since is { } from && File.GetLastWriteTime(file) < from) continue;
            var monitor = new TrialMonitor(new LogTailer(file, StepBytes));
            // At most 256 MB of a file: a read that keeps failing ends too.
            for (var left = 4096; left > 0; left--)
            {
                monitor.Poll();
                if (!monitor.LogFound || monitor.CaughtUp) break;
            }
            monitor.EndOfLog();
            found.AddRange(monitor.TakeMatches());
        }
        return found.OrderBy(m => m.Run).ToArray();
    }
}
