using System.IO;
using System.Windows;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The one reviewed write path (spec "Rule 7, reworded"): the app's own folder %LOCALAPPDATA%\TrialsOverlay and the
/// export file the user picks in a save dialog. Every path comes from <see cref="Folder"/> or from a dialog; none is
/// ever built from file content. Release 1.2.0 adds the self-update (end of the class): the app folder itself, only
/// for TrialsOverlay.exe, TrialsOverlay.exe.new, TrialsOverlay.exe.old, server.txt and assets/**, whose names a checked
/// release zip gives.
/// </summary>
internal static class DataFolder
{
    const string AnswersName = "answers.json";

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrialsOverlay");

    public static string AnswersPath { get; } = Path.Combine(Folder, AnswersName);

    public static string SettingsPath { get; } = Path.Combine(Folder, "settings.json");

    public static string DraftsPath { get; } = Path.Combine(Folder, "drafts.json");

    // Fail closed: locked until Load has decided what to do with an existing answers.json (read it, or moved it aside, or found none).
    // A failed read or move-aside keeps it locked, so Save never replaces a file that was not read (spec: data is never silently overwritten).
    static bool _locked = true;

    /// <summary>True while an existing answers.json could not be read or moved aside, so nothing is saved.</summary>
    public static bool IsLocked => _locked;

    /// <summary>Loads the saved codes. A file that is too big or does not parse is moved aside, never overwritten.</summary>
    public static (AnswerTable Table, string? BrokenName) Load()
    {
        if (!Path.IsPathFullyQualified(Folder)) return (AnswerTable.Empty, null); // stays locked
        byte[]? bytes = null; // null: the file is longer than the limit
        try
        {
            if (new FileInfo(AnswersPath).Length <= AnswerFile.MaxBytes)
                bytes = File.ReadAllBytes(AnswersPath);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            _locked = false; // no file: nothing to protect
            return (AnswerTable.Empty, null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _locked = true;
            return (AnswerTable.Empty, null);
        }

        if (bytes != null)
        {
            AnswerTable? table = null;
            try { table = AnswerFile.Parse(bytes).Table; }
            catch (Exception) { } // Parse is meant to be total; if it is not, the file counts as rejected
            if (table != null) { _locked = false; return (table, null); }
        }

        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            var name = $"answers.broken-{stamp}.json";
            for (var n = 2; File.Exists(Path.Combine(Folder, name)); n++)
                name = $"answers.broken-{stamp}-{n}.json";
            File.Move(AnswersPath, Path.Combine(Folder, name));
            _locked = false;
            return (AnswerTable.Empty, name);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _locked = true;
            return (AnswerTable.Empty, null);
        }
    }

    /// <summary>Writes answers.json through a temp file. Null on success, otherwise the user-visible error.</summary>
    public static string? Save(AnswerTable t)
    {
        if (_locked) return WindowText.DataLocked;
        var bytes = AnswerFile.Serialize(t);
        if (bytes.Length > AnswerFile.MaxBytes) return WindowText.TooManyToSave;
        try
        {
            Directory.CreateDirectory(Folder);
            var tmp = AnswersPath + ".tmp";
            using (var s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                s.Write(bytes, 0, bytes.Length);
                s.Flush(true);
            }
            File.Move(tmp, AnswersPath, true);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// Reads settings.json. Never throws: a missing, unreadable or invalid file gives the defaults. Reads at most
    /// <see cref="SettingsFile.MaxBytes"/> + 1 bytes. A broken file is never moved aside or touched.
    /// </summary>
    public static AppSettings LoadSettings() =>
        ReadAtMost(SettingsPath, SettingsFile.MaxBytes, AppSettings.Default,
            (buffer, read) => SettingsFile.Parse(new ReadOnlySpan<byte>(buffer, 0, read)));

    /// <summary>
    /// Writes settings.json through a temp file, independent of the answers lock. Null on success, otherwise the
    /// user-visible error.
    /// </summary>
    public static string? SaveSettings(AppSettings settings) =>
        ReplaceFile(SettingsPath, () => SettingsFile.Serialize(settings), flush: true);

    /// <summary>
    /// Reads drafts.json. Never throws: a missing, unreadable, too big or invalid file gives no drafts. Reads at most
    /// <see cref="DraftFile.MaxBytes"/> + 1 bytes. A broken file is never moved aside or touched (the next draft
    /// replaces it).
    /// </summary>
    public static DraftTable LoadDrafts() =>
        ReadAtMost(DraftsPath, DraftFile.MaxBytes, DraftTable.Empty,
            (buffer, read) => read > DraftFile.MaxBytes ? DraftTable.Empty : DraftFile.Parse(System.Text.Encoding.UTF8.GetString(buffer, 0, read)));

    /// <summary>
    /// Writes drafts.json through drafts.json.tmp and a move, independent of the answers lock. Null on success,
    /// otherwise the error (the caller ignores it: the drafts stay in memory for the session). No flush to the disk on
    /// every key: a power cut can lose the newest draft, never a saved code.
    /// </summary>
    public static string? SaveDrafts(DraftTable drafts) =>
        ReplaceFile(DraftsPath, () => System.Text.Encoding.UTF8.GetBytes(DraftFile.Serialize(drafts)), flush: false);

    // Reads at most maxBytes + 1 bytes of a file in the data folder (opened read-only, sharing read, write and delete)
    // and hands them to parse. Never throws: an unqualified folder, a missing or unreadable file, or anything parse
    // throws gives fallback. The caller names the path (one of the data folder's own files).
    static T ReadAtMost<T>(string path, int maxBytes, T fallback, Func<byte[], int, T> parse)
    {
        if (!Path.IsPathFullyQualified(Folder)) return fallback;
        try
        {
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[maxBytes + 1];
            var read = 0;
            while (read < buffer.Length)
            {
                var n = s.Read(buffer, read, buffer.Length - read);
                if (n == 0) break;
                read += n;
            }
            return parse(buffer, read);
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    // Replaces a file in the data folder: content() is written to path + ".tmp" (flushed to the disk when flush is
    // true), then moved over path. content() runs only once the folder is known to be qualified. Null on success, else
    // the IO or access error's message; an unqualified folder gives the folder. The caller names the path (one of the
    // data folder's own files).
    static string? ReplaceFile(string path, Func<byte[]> content, bool flush)
    {
        if (!Path.IsPathFullyQualified(Folder)) return Folder;
        var bytes = content();
        try
        {
            Directory.CreateDirectory(Folder);
            var tmp = path + ".tmp";
            using (var s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                s.Write(bytes, 0, bytes.Length);
                if (flush) s.Flush(true);
            }
            File.Move(tmp, path, true);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.Message;
        }
    }

    // ---- Online access (spec "App behaviour"): session.bin and community.bin, protected with DPAPI for the current
    // Windows user, and server.txt next to the exe (read only). DPAPI is used in this file only.

    public static string SessionPath { get; } = Path.Combine(Folder, "session.bin");

    public static string CommunityPath { get; } = Path.Combine(Folder, "community.bin");

    // App-specific entropy: keeps these blobs apart from other programs' DPAPI data of the same Windows user.
    static readonly byte[] Entropy = System.Text.Encoding.UTF8.GetBytes("TrialsOverlay/online/v1");

    // DPAPI adds a header (a few hundred bytes) around the content.
    const int ProtectionOverhead = 4096;

    /// <summary>The signed-in session, or null: a missing, unreadable, too big, foreign (another machine or account)
    /// or invalid session.bin reads as no session. Never throws.</summary>
    public static SessionData? LoadSession() =>
        ReadProtected(SessionPath, SessionFile.MaxBytes) is { } bytes ? SessionFile.Parse(bytes) : null;

    /// <summary>
    /// Writes session.bin (protected, through session.bin.tmp). Null signs out: session.bin is emptied (0 bytes, which
    /// reads as no session), so the token is gone from the disk without a delete. Null on success, else the error.
    /// </summary>
    public static string? SaveSession(SessionData? session) =>
        session is null ? ReplaceFile(SessionPath, Array.Empty<byte>, flush: true) : WriteProtected(SessionPath, SessionFile.Serialize(session));

    /// <summary>The cached community codes, or null (missing, unreadable, foreign or invalid community.bin). Never throws.</summary>
    public static CommunityCodes? LoadCommunity() =>
        ReadProtected(CommunityPath, (int)CommunityFile.MaxBytes) is { } bytes ? CommunityFile.Parse(bytes) : null;

    /// <summary>Writes community.bin (protected, through community.bin.tmp). Null on success, else the error.</summary>
    public static string? SaveCommunity(CommunityCodes codes)
    {
        var bytes = CommunityFile.Serialize(codes);
        return bytes.Length > CommunityFile.MaxBytes ? WindowText.TooManyToSave : WriteProtected(CommunityPath, bytes);
    }

    /// <summary>The server base address from server.txt next to the exe (read only, at most
    /// <see cref="ServerConfig.MaxBytes"/> bytes), or null: no file, unreadable or not a valid address. Never throws.</summary>
    public static Uri? LoadServer()
    {
        var bytes = ReadSmall(Path.Combine(AppContext.BaseDirectory, ServerConfig.FileName), ServerConfig.MaxBytes);
        if (bytes is null || !System.Text.Unicode.Utf8.IsValid(bytes)) return null;
        return ServerConfig.Parse(System.Text.Encoding.UTF8.GetString(bytes));
    }

    /// <summary>device.txt in the data folder: the stable device id.</summary>
    public static string DevicePath { get; } = Path.Combine(Folder, "device.txt");

    /// <summary>The stored device id, or null (missing, unreadable or invalid device.txt). Never throws.</summary>
    public static string? LoadDeviceId() =>
        ReadAtMost<string?>(DevicePath, DeviceFile.MaxBytes, null,
            (buffer, read) => read > DeviceFile.MaxBytes ? null : DeviceFile.Parse(System.Text.Encoding.UTF8.GetString(buffer, 0, read)));

    /// <summary>Writes device.txt through device.txt.tmp and a move. Null on success, else the error.</summary>
    public static string? SaveDeviceId(string id) =>
        ReplaceFile(DevicePath, () => System.Text.Encoding.UTF8.GetBytes(DeviceFile.Serialize(id)), flush: true);

    static byte[]? ReadProtected(string path, int maxBytes)
    {
        if (!Path.IsPathFullyQualified(Folder)) return null;
        var data = ReadSmall(path, maxBytes + ProtectionOverhead);
        if (data is null || data.Length == 0) return null;
        try
        {
            var plain = System.Security.Cryptography.ProtectedData.Unprotect(data, Entropy, System.Security.Cryptography.DataProtectionScope.CurrentUser);
            return plain.Length > maxBytes ? null : plain;
        }
        catch (Exception)
        {
            return null; // another machine or account, or a damaged file: no data
        }
    }

    static string? WriteProtected(string path, byte[] plain)
    {
        byte[] data;
        try
        {
            data = System.Security.Cryptography.ProtectedData.Protect(plain, Entropy, System.Security.Cryptography.DataProtectionScope.CurrentUser);
        }
        catch (Exception e)
        {
            return e.Message;
        }
        return ReplaceFile(path, () => data, flush: true);
    }

    // Reads a whole file of at most maxBytes (opened read-only, sharing read, write and delete). Null when it is missing,
    // unreadable or longer. The caller names the path (a data folder file, or server.txt next to the exe).
    static byte[]? ReadSmall(string path, int maxBytes)
    {
        try
        {
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[maxBytes + 1];
            var read = 0;
            while (read < buffer.Length)
            {
                var n = s.Read(buffer, read, buffer.Length - read);
                if (n == 0) break;
                read += n;
            }
            if (read > maxBytes) return null;
            var result = new byte[read];
            Array.Copy(buffer, result, read);
            return result;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Writes the table to the one path the user picks in the save dialog.</summary>
    public static (bool Cancelled, string? Error, int Count) Export(Window owner, AnswerTable t)
    {
        var bytes = AnswerFile.Serialize(t);
        if (bytes.Length > AnswerFile.MaxBytes) return (false, WindowText.TooManyToSave, 0);

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = WindowText.ExportFileName,
            Filter = WindowText.FileFilter,
        };
        if (dialog.ShowDialog(owner) != true) return (true, null, 0);

        try
        {
            using var s = new FileStream(dialog.FileName, FileMode.Create, FileAccess.Write);
            s.Write(bytes, 0, bytes.Length);
            s.Flush(true);
            return (false, null, t.Count);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (false, e.Message, 0);
        }
    }

    /// <summary>Reads a file the user picks in the open dialog. Nothing is written.</summary>
    public static (bool Cancelled, AnswerFileResult? Result, string? Error) Import(Window owner)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = WindowText.FileFilter };
        if (dialog.ShowDialog(owner) != true) return (true, null, null);

        try
        {
            if (new FileInfo(dialog.FileName).Length > AnswerFile.MaxBytes) return (false, new AnswerFileResult(null, 0), null);
            return (false, AnswerFile.Parse(File.ReadAllBytes(dialog.FileName)), null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (false, null, e.Message);
        }
    }

    // ---- Self-update (release 1.2.0, spec "A. Self-update"). A release zip is staged in update\<version>\ inside the
    // data folder, the "staged" marker written last (UpdateMarker: the version, the zip's SHA-256 and the app folder it
    // was staged for; a marker for another folder, or an empty or missing one, is no staging here). The one write outside
    // the data folder is the app's own folder (AppContext.BaseDirectory), only while the running exe is that folder's
    // TrialsOverlay.exe, and only the paths TrialsOverlay.exe, TrialsOverlay.exe.new, TrialsOverlay.exe.old, server.txt
    // and assets/** (UpdatePackage.IsAllowedFile). Nothing here deletes, and nothing throws.

    const string StagedMarker = "staged";

    static string UpdateFolder(AppVersion version) => Path.Combine(Folder, "update", version.ToString());

    // The app folder's TrialsOverlay.exe when that is the running exe (not a dotnet host, not a copy elsewhere); else null.
    static string? AppExe()
    {
        var exe = Path.Combine(AppContext.BaseDirectory, UpdatePackage.ExeName);
        return Path.IsPathFullyQualified(exe) && string.Equals(Environment.ProcessPath, exe, StringComparison.OrdinalIgnoreCase) ? exe : null;
    }

    /// <summary>True when an update can be put in place: the running exe is its folder's TrialsOverlay.exe (not renamed,
    /// not a dotnet host). Otherwise nothing is downloaded or staged for this run.</summary>
    public static bool CanApply() => AppExe() is not null;

    // The marker text of a staging folder, or null (missing, unreadable, too long or not UTF-8).
    static string? ReadMarker(string folder) =>
        ReadSmall(Path.Combine(folder, StagedMarker), UpdateMarker.MaxBytes) is { } bytes && System.Text.Unicode.Utf8.IsValid(bytes)
            ? System.Text.Encoding.UTF8.GetString(bytes)
            : null;

    /// <summary>
    /// Stages a downloaded release zip (its SHA-256 and signature already checked): its declared entry count checked
    /// (<see cref="UpdatePackage.DeclaredEntries"/>) before the zip is opened, then read in memory and checked with
    /// <see cref="UpdatePackage.Files"/> before anything is written, its files written to update\&lt;version&gt;\ with the
    /// same layout, then the marker (<see cref="UpdateMarker.Text"/> for this app folder). A marker left from an earlier
    /// staging is emptied first, so a staging cut short never counts. False for any problem. Never throws.
    /// </summary>
    public static bool StageUpdate(AppVersion version, string sha256, byte[] zip)
    {
        if (!Path.IsPathFullyQualified(Folder)) return false;
        try
        {
            if (UpdatePackage.DeclaredEntries(zip) is not { } declared || declared > UpdatePackage.MaxEntries) return false;
            using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(zip, false), System.IO.Compression.ZipArchiveMode.Read);
            var entries = archive.Entries;
            if (UpdatePackage.Files(entries.Select(e => (e.FullName, e.Length))) is not { } files) return false;
            // The file entries in zip order, the order Files gives their relative paths in.
            var fileEntries = entries.Where(e => !e.FullName.Replace((char)92, '/').EndsWith('/')).ToList();
            if (fileEntries.Count != files.Count) return false;

            var folder = UpdateFolder(version);
            Directory.CreateDirectory(folder);
            var marker = Path.Combine(folder, StagedMarker);
            if (File.Exists(marker))
                using (new FileStream(marker, FileMode.Create, FileAccess.Write, FileShare.None)) { }
            for (var i = 0; i < files.Count; i++)
            {
                var target = Path.Combine(folder, files[i].Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using var input = fileEntries[i].Open();
                using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None);
                if (!CopyExactly(input, output, fileEntries[i].Length)) return false;
                output.Flush(true);
            }
            var stamp = System.Text.Encoding.UTF8.GetBytes(UpdateMarker.Text(version, sha256, AppContext.BaseDirectory));
            using (var s = new FileStream(marker, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                s.Write(stamp, 0, stamp.Length);
                s.Flush(true);
            }
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // Copies exactly length bytes; false when the entry holds fewer or more (a zip whose sizes do not match its data).
    static bool CopyExactly(Stream input, Stream output, long length)
    {
        var buffer = new byte[81920];
        long copied = 0;
        while (true)
        {
            var n = input.Read(buffer, 0, buffer.Length);
            if (n == 0) return copied == length;
            copied += n;
            if (copied > length) return false;
            output.Write(buffer, 0, n);
        }
    }

    /// <summary>What update\&lt;version&gt;\ holds for this app folder (<see cref="UpdateMarker.State"/>). Never throws.</summary>
    public static StagedState Staging(AppVersion version)
    {
        if (!Path.IsPathFullyQualified(Folder)) return StagedState.None;
        try
        {
            var folder = UpdateFolder(version);
            return UpdateMarker.State(ReadMarker(folder), File.Exists(Path.Combine(folder, UpdatePackage.ExeName)), version, AppContext.BaseDirectory);
        }
        catch (Exception)
        {
            return StagedState.None;
        }
    }

    /// <summary>True when update\&lt;version&gt;\ is a complete staging for this app folder whose exe has not been applied
    /// yet. Never throws.</summary>
    public static bool IsStaged(AppVersion version) => Staging(version) == StagedState.Ready;

    /// <summary>
    /// Puts the staged exe of <paramref name="version"/> in place, only when the running exe is the app folder's
    /// TrialsOverlay.exe: first the staged exe moves into the app folder as TrialsOverlay.exe.new (where any copy between
    /// drives happens; a failure there changes nothing), then two renames in the app folder: the running exe becomes
    /// TrialsOverlay.exe.old (replacing an older one) and TrialsOverlay.exe.new becomes TrialsOverlay.exe. When a rename
    /// fails, the .old file moves back and the new exe goes back to the staging folder, so the next try finds it. False
    /// when nothing is staged or anything fails (the running version stays in place). Idempotent: once applied, nothing
    /// is staged. Never throws.
    /// </summary>
    public static bool ApplyStagedExe(AppVersion version)
    {
        if (AppExe() is not { } exe || !IsStaged(version)) return false;
        var staged = Path.Combine(UpdateFolder(version), UpdatePackage.ExeName);
        var incoming = exe + ".new";
        var old = exe + ".old";
        try
        {
            File.Move(staged, incoming, true);
        }
        catch (Exception)
        {
            return false;
        }
        try
        {
            File.Move(exe, old, true);
        }
        catch (Exception)
        {
            Restage(incoming, staged);
            return false;
        }
        try
        {
            File.Move(incoming, exe);
            return true;
        }
        catch (Exception)
        {
            try { File.Move(old, exe, true); } catch (Exception) { }
            Restage(incoming, staged);
            return false;
        }
    }

    // Moves TrialsOverlay.exe.new back into the staging folder after a failed apply (best effort).
    static void Restage(string incoming, string staged)
    {
        try { File.Move(incoming, staged); } catch (Exception) { }
    }

    /// <summary>
    /// The first thing at start-up: when update\&lt;own&gt;\ is a complete staging for this app folder (the marker) and the
    /// running exe is the app folder's TrialsOverlay.exe, every file still staged there that an update may place besides
    /// the exe (server.txt, assets/**) moves into the app folder, overwriting. The staging folder stays (nothing is
    /// deleted), older ones and other folders' are ignored, a file that cannot move waits for the next start. Never throws.
    /// </summary>
    public static void FinishUpdate(AppVersion own)
    {
        if (!Path.IsPathFullyQualified(Folder) || AppExe() is null) return;
        try
        {
            var folder = UpdateFolder(own);
            if (!UpdateMarker.IsFor(ReadMarker(folder), own, AppContext.BaseDirectory)) return;
            var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var file in Directory.GetFiles(folder, "*", options))
            {
                var relative = Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '/');
                if (relative == UpdatePackage.ExeName || !UpdatePackage.IsAllowedFile(relative)) continue;
                try
                {
                    var target = Path.Combine(AppContext.BaseDirectory, relative.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Move(file, target, true);
                }
                catch (Exception)
                {
                    // Left in the staging folder: the next start tries again.
                }
            }
        }
        catch (Exception)
        {
            // Nothing staged that can be read: the app starts as it is.
        }
    }
}
