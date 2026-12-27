using System.IO;
using System.Security;
using Microsoft.Win32;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Start with Windows: the one file under src/ that names the registry. It touches the current user's
/// Software\Microsoft\Windows\CurrentVersion\Run key, the value TrialsOverlay, and nothing else (the safety guard ties the five registry
/// members it uses to this type, each to its one overload). The value holds <see cref="StartupCommand.For"/> of the running exe, and only
/// an exe named TrialsOverlay.exe touches it (<see cref="StartupCommand.Refusal"/>: the name alone decides, a dev build's apphost too).
/// </summary>
internal static class StartupEntry
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "TrialsOverlay";

    /// <summary>
    /// Brings the value in line with the switch (<see cref="StartupCommand.Change"/>): on writes this exe's command unless the value already
    /// is it; off removes the value only when it is ours (it may name an older folder); anything else is left alone. An exe with another
    /// file name (dotnet running the dll, a renamed copy) opens nothing and gets its file name back. Null, or the reason: that file name, the
    /// Run key's path when the key is missing and the switch is on (off has nothing to remove then), or why the key could not be read or
    /// written.
    /// </summary>
    public static string? Apply(bool on, string exePath)
    {
        if (StartupCommand.Refusal(exePath) is { } refused) return refused;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (key is null) return on ? RunKey : null;
            var current = key.GetValue(ValueName) as string;
            switch (StartupCommand.Change(on, current, exePath))
            {
                case StartupChange.Write:
                    key.SetValue(ValueName, StartupCommand.For(exePath));
                    break;
                case StartupChange.Remove:
                    key.DeleteValue(ValueName, false);
                    break;
            }
            return null;
        }
        catch (IOException e)
        {
            return e.Message;
        }
        catch (UnauthorizedAccessException e)
        {
            return e.Message;
        }
        catch (SecurityException e)
        {
            return e.Message;
        }
    }
}
