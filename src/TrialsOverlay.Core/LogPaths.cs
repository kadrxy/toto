namespace TrialsOverlay.Core;

public static class LogPaths
{
    /// <summary>%LOCALAPPDATA%\OPP\Saved\Logs\OPP.log, the game's own log file.</summary>
    public static string Default() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OPP", "Saved", "Logs", "OPP.log");
}
