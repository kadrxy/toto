using System.Text;

namespace TrialsOverlay.Core.Tests;

/// <summary>Temp-folder fixture shared by tests that need a real log file. Writes only under the system temp path.</summary>
public abstract class TempLogTestBase : IDisposable
{
    protected readonly string dir = Path.Combine(Path.GetTempPath(), "TrialsOverlayTests-" + Guid.NewGuid().ToString("N"));
    protected readonly string path;

    protected TempLogTestBase()
    {
        Directory.CreateDirectory(dir);
        path = Path.Combine(dir, "OPP.log");
    }

    public void Dispose()
    {
        try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    protected void Write(string s) => File.WriteAllText(path, s, new UTF8Encoding(false));
    protected void Append(string s) => File.AppendAllText(path, s, new UTF8Encoding(false));
}
