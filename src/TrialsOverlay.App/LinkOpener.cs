using System.Diagnostics;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// One of the two files that may start a process (anti-goal 1's exceptions; the other is Relauncher.cs): the
/// default browser, through the shell, for an https address on the app's own server (<see cref="ServerConfig.MayOpen"/>
/// against the server.txt address it reads itself). Nothing else is ever started, and no other process is ever looked at.
/// </summary>
internal static class LinkOpener
{
    /// <summary>True when the browser was asked to open <paramref name="url"/>; false when it is not allowed or failed.</summary>
    public static bool Open(Uri url)
    {
        if (!ServerConfig.MayOpen(url, DataFolder.LoadServer())) return false;
        try
        {
            // The parameterless constructor with named setters (the guard pins it); target-typed, because the text guard
            // bans the plain constructor spelling everywhere, this file included.
            ProcessStartInfo info = new() { FileName = url.AbsoluteUri, UseShellExecute = true };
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
