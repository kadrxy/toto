// This file exists only to prove the assembly guard fires. It must never be called.
using System.Runtime.InteropServices;
using static System.IO.File;

namespace TrialsOverlay.Core.Tests;

public static class ForbiddenSamples
{
    [DllImport("kernel32.dll")]
    public static extern uint GetTickCount();

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [ComImport, Guid("00000000-0000-0000-C000-000000000046")]
    public interface IFakeCom { }

    public static Type ProcessType() => typeof(System.Diagnostics.Process);
    public static Type ProcessStartInfoType() => typeof(System.Diagnostics.ProcessStartInfo);
    public static Type NativeLibraryType() => typeof(NativeLibrary);
    public static Type HttpClientType() => typeof(System.Net.Http.HttpClient);
    public static Type HttpClientHandlerType() => typeof(System.Net.Http.HttpClientHandler);
    public static Type NetType() => typeof(System.Net.Dns);
    public static object? DelegateFromPointer() => Marshal.GetDelegateForFunctionPointer<Action>(IntPtr.Zero);
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static Type? ProgIdType() => Type.GetTypeFromProgID("x");
    public static void FileWrite() => File.WriteAllText("x", "y");
    public static void FileMove() => File.Move("x", "y");
    public static void FileInfoDelete() => new FileInfo("x").Delete();
    public static Type StreamWriterType() => typeof(StreamWriter);
    public static Type BinaryWriterType() => typeof(BinaryWriter);
    public static Type RandomAccessType() => typeof(RandomAccess);
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static Type? ClsidType() => Type.GetTypeFromCLSID(Guid.Empty);
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static object? Moniker() => Marshal.BindToMoniker("x");
    public static void DirectoryCreate() => Directory.CreateDirectory("x");
    public static void DirectoryInfoCreate() => new DirectoryInfo("x").Create();
    public static void FileInfoCopy() => new FileInfo("x").CopyTo("y");
    public static void FileInfoSetter() => new FileInfo("x").IsReadOnly = true;
    public static object OpenHandleSample() => File.OpenHandle("x");
    public static object TraceListenerSample() => new System.Diagnostics.TextWriterTraceListener("x");
    public static Type IsolatedStorageSample() => typeof(System.IO.IsolatedStorage.IsolatedStorageFile);
}

// Stand-ins for the allowed caller (DataFolder in the App) and for a caller that is not allowed.
public static class DataFolderLike
{
    public static void Move() => File.Move("a", "b");
    public static void Create() => Directory.CreateDirectory("d");
    public static Action InLambda() => () => File.Move("x", "y");
    public static async Task InAsync() { await Task.Yield(); File.Move("x", "y"); }
    public static void InLocalFunction() { void Local() => Directory.CreateDirectory("x"); Local(); }
    public static FileStream Open(string p) => new FileStream(p, FileMode.Open);
    // The release zip is read in memory (System.IO.Compression is tied to DataFolder).
    public static int Zip(byte[] b)
    {
        using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(b), System.IO.Compression.ZipArchiveMode.Read);
        return zip.Entries.Count;
    }
}

public static class OtherCaller
{
    public static Action InLambda() => () => Directory.CreateDirectory("x");
    public static void ViaUsingStatic() => Move("p", "q");
    public static FileStream Open(string p) => new FileStream(p, FileMode.Open);
    public static int Zip(byte[] b)
    {
        using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(b), System.IO.Compression.ZipArchiveMode.Read);
        return zip.Entries.Count;
    }
    public static Stream Gzip(Stream s) => new System.IO.Compression.GZipStream(s, System.IO.Compression.CompressionMode.Decompress);
    public static byte[] Hash(byte[] b) => System.Security.Cryptography.SHA256.HashData(b);
    public static byte[] Md5(byte[] b) => System.Security.Cryptography.MD5.HashData(b);
    // The release signature check is AutoUpdater's alone.
    public static bool Verify(byte[] spki, byte[] data, byte[] sig)
    {
        using var key = System.Security.Cryptography.ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(spki, out _);
        return key.VerifyData(data, sig, System.Security.Cryptography.HashAlgorithmName.SHA256);
    }
    // The Run value is StartupEntry's alone (the field Registry.CurrentUser included).
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static void RunValue()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("x", true);
        if (key is null) return;
        if (key.GetValue("y") is string) key.DeleteValue("y", false);
        key.SetValue("y", "z");
    }
}

// Stand-in for the App's StartupEntry, the one type that may touch the registry: the current user's Run key and its one value, through the
// five tied members (Registry.CurrentUser, OpenSubKey, GetValue, SetValue, DeleteValue), each in the one overload StartupEntry uses.
public static class StartupEntryLike
{
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static void Apply(bool on, string command)
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
        if (key is null || key.GetValue("TrialsOverlay") as string == command) return;
        if (on) key.SetValue("TrialsOverlay", command);
        else key.DeleteValue("TrialsOverlay", false);
    }
}

// Registry members StartupEntry may never use, even though it may use the two types (called from the allowed caller on purpose).
public static class StartupEntryMisuse
{
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static object Machine() => Microsoft.Win32.Registry.LocalMachine;
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static object? Create(Microsoft.Win32.RegistryKey key) => key.CreateSubKey("x");
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static void SetByPath() => Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\x", "y", "z");
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static object? OpenReadOnly(Microsoft.Win32.RegistryKey key) => key.OpenSubKey("x");
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static void SetWithKind(Microsoft.Win32.RegistryKey key) => key.SetValue("x", "y", Microsoft.Win32.RegistryValueKind.String);
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static object? GetWithDefault(Microsoft.Win32.RegistryKey key) => key.GetValue("x", "y");
}

// Stand-in for the App's AutoUpdater, the one type that may hash and verify the release signature (SHA256.HashData,
// ECDsa.Create, ECDsa.VerifyData and ImportSubjectPublicKeyInfo are tied to it, each to one overload).
public static class AutoUpdaterLike
{
    public static Func<byte[]> InLambda(byte[] b) => () => System.Security.Cryptography.SHA256.HashData(b);
    public static bool Verify(byte[] spki, byte[] data, byte[] sig)
    {
        using var key = System.Security.Cryptography.ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(spki, out var read);
        return read == spki.Length && key.VerifyData(data, sig, System.Security.Cryptography.HashAlgorithmName.SHA256);
    }
}

// Crypto members AutoUpdater may never use, even though it may use the types (called from the allowed caller on purpose).
public static class AutoUpdaterMisuse
{
    public static object Sha256Instance() => System.Security.Cryptography.SHA256.Create();
    public static byte[] HashStream(Stream s) => System.Security.Cryptography.SHA256.HashData(s);
    public static object CreateOnACurve() => System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
    public static byte[] Sign(System.Security.Cryptography.ECDsa key, byte[] data) => key.SignData(data, System.Security.Cryptography.HashAlgorithmName.SHA256);
    public static byte[] ExportPrivate(System.Security.Cryptography.ECDsa key) => key.ExportPkcs8PrivateKey();
    public static bool VerifyStream(System.Security.Cryptography.ECDsa key, Stream data, byte[] sig) =>
        key.VerifyData(data, sig, System.Security.Cryptography.HashAlgorithmName.SHA256);
}

// A nested type that merely shares the simple name of the allowed caller is not the allowed caller.
public static class NestingCaller
{
    public static class DataFolderLike
    {
        public static void Move() => File.Move("a", "b");
    }
}

// Stand-ins for the App's ServiceClient (the one network path) and LinkOpener (the one process start), and a caller
// that is neither. Never called.
public static class ServiceClientLike
{
    public static object Client() => new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(1) };
    public static async Task<int> Status(System.Net.Http.HttpClient c, Uri u)
    {
        using var request = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, u);
        request.Headers.TryAddWithoutValidation("X-Device", "d");
        using var response = await c.SendAsync(request);
        return (int)response.StatusCode;
    }
}

public static class LinkOpenerLike
{
    public static void Open(string u)
    {
        using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = u, UseShellExecute = true }))
        {
        }
    }
}

// Stand-in for the App's Relauncher, the second process start (the one type that may set Arguments).
public static class RelauncherLike
{
    public static void Start(string exe)
    {
        using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = exe, UseShellExecute = false, Arguments = "--after-update" }))
        {
        }
    }
}

public static class NetworkOtherCaller
{
    public static object Client() => new System.Net.Http.HttpClient();
    public static void Open(string u)
    {
        using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = u, UseShellExecute = true }))
        {
        }
    }
}

// Process members LinkOpener may never use, even when Process is allowed (called from the allowed caller on purpose).
public static class LinkOpenerMisuse
{
    public static void StartByName(string u) { using (System.Diagnostics.Process.Start(u)) { } }
    public static object Processes() => System.Diagnostics.Process.GetProcesses();
    public static void Arguments(System.Diagnostics.ProcessStartInfo p) => p.Arguments = "x";
    // Only the parameterless ProcessStartInfo constructor is allowed (the others take a file name and arguments).
    public static object WithFileName(string u) => new System.Diagnostics.ProcessStartInfo(u);
    public static object WithArguments(string u) => new System.Diagnostics.ProcessStartInfo(u, "x");
}
