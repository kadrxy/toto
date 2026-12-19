using System.Security.Cryptography;
using System.Text;

namespace ReleaseKey;

/// <summary>
/// The release signing key of TOTO's self-update (spec 2026-12-07-auto-update-design.md, "Signing"): an ECDSA P-256 key
/// whose public half the app embeds (UpdateSignature.PublicKeyBase64) and whose private half tools/package.ps1 signs
/// every release zip with. It lives in two places: the key file package.ps1 reads (DPAPI, this Windows user only) and a
/// password-encrypted copy, one <c>TOTO_RELEASE_SIGNING_KEY=</c> line appended to an env file the owner names. The
/// owner runs it in a terminal: the password is typed (hidden), never an argument or an environment variable; the
/// private key goes nowhere but those two places, and no other line of the env file is ever shown.
/// </summary>
internal static class Program
{
    // package.ps1 reads exactly this: ProtectedData.Protect(D || X || Y, UTF-8 of this entropy, CurrentUser).
    const string KeyEntropy = "trials-overlay-release-signing";
    // P-256: D, X and Y are 32 bytes each.
    const int Coordinate = 32;
    const int MinPassword = 12;
    const string EnvName = "TOTO_RELEASE_SIGNING_KEY";
    const string EnvComment = "# TOTO release signing key (password-encrypted PKCS#8; restore with tools/ReleaseKey restore)";
    // A larger file is no env file this tool works on.
    const int MaxEnvBytes = 1024 * 1024;

    // A P-256 SubjectPublicKeyInfo: this 27-byte prefix (ending in 0x04, an uncompressed point), then X and Y
    // (91 bytes); package.ps1 checks the same prefix.
    static readonly byte[] SpkiPrefix = Convert.FromHexString("3059301306072a8648ce3d020106082a8648ce3d03010703420004");
    const int SpkiLength = 91;

    // The env line's value: the DER of a PKCS#8 EncryptedPrivateKeyInfo, PBES2 with AES-256-CBC under a
    // PBKDF2-HMAC-SHA256 key, 600000 iterations (OpenSSL reads it too), in base64 on one line.
    static readonly PbeParameters Encryption = new(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600_000);

    const string Usage = """
        Usage: dotnet run --project tools/ReleaseKey -- <command> --env <file> [--key-file <path>]
          new       make a new release key: append its encrypted TOTO_RELEASE_SIGNING_KEY line to the env file, then
                    write the key file (refuses if the key file exists or the env file already has the line)
          check     open the env file's line with its password and confirm it holds the key file's key (changes nothing)
          restore   write the key file from the env file's line (refuses if the key file exists)
          --key-file  default %LOCALAPPDATA%\TrialsOverlay-release\signing-key.bin
          --password-stdin  tests only: the passwords as UTF-8 lines on a redirected stdin
        Run it from PowerShell or Windows Terminal: the password is typed hidden there.
        """;

    // A redirected stdin echoes what is typed and decodes it with the console code page, so it is never read for a
    // password unless --password-stdin (the tests) asks for it.
    const string HiddenOnly =
        "The password cannot be typed hidden here: run this from PowerShell or Windows Terminal (not Git Bash or a pipe). Nothing was changed.";

    // --password-stdin: the passwords come as UTF-8 lines on a redirected stdin (tests only).
    static bool _passwordStdin;
    static TextReader? _stdin;

    static int Main(string[] args)
    {
        try
        {
            if (!TryParse(args, out var command, out var env, out var keyFile, out _passwordStdin))
            {
                Console.Error.WriteLine(Usage);
                return 2;
            }
            switch (command)
            {
                case "new": New(env, keyFile); break;
                case "check": Check(env, keyFile); break;
                default: Restore(env, keyFile); break;
            }
            return 0;
        }
        catch (Refusal refusal)
        {
            Console.Error.WriteLine(refusal.Message);
            return 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // These name a path, never key material or a line of the env file.
            Console.Error.WriteLine($"File error: {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            // Only the type: no other exception text reaches the console, so nothing of a key can.
            Console.Error.WriteLine($"Failed ({ex.GetType().Name}).");
            return 1;
        }
    }

    // new: a fresh key. Refuses, changing nothing, when the key file exists, the env file does not, or the env file
    // already has the line. Both copies are checked in memory before anything is written; the env line goes first (a key
    // file with no backup is how the last key was lost) and both are read back from the disk at the end.
    static void New(string env, string keyFile)
    {
        RefuseSame(env, keyFile);
        RefuseExisting(keyFile, "The key file");
        RequireFile(env, "The env file");
        var content = ReadEnv(env);
        try
        {
            RefuseKeyLine(content);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }

        var password = Array.Empty<char>();
        var again = Array.Empty<char>();
        try
        {
            password = ReadPassword($"Password for the key line (at least {MinPassword} characters; ASCII keeps it openable by OpenSSL too): ");
            again = ReadPassword("The same password again: ");
            if (password.Length < MinPassword)
                throw new Refusal($"The password must be at least {MinPassword} characters. Nothing was changed.");
            if (!password.AsSpan().SequenceEqual(again)) throw new Refusal("The two passwords differ. Nothing was changed.");

            byte[] encrypted;
            byte[] keyBlob;
            using (var key = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                encrypted = key.ExportEncryptedPkcs8PrivateKey(password, Encryption);
                keyBlob = ProtectKey(key);
            }
            var publicKey = Verify(encrypted, password, keyBlob);

            AppendKeyLine(env, Convert.ToBase64String(encrypted), keyFile);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(keyFile)!);
                WriteNew(keyFile, keyBlob);
            }
            catch (Exception)
            {
                Console.Error.WriteLine(File.Exists(keyFile)
                    ? $"The {EnvName} line is in the env file, but another key file appeared meanwhile: run check with that env file to see whether it holds this key."
                    : $"The {EnvName} line is in the env file, but the key file was not written: run restore with that env file.");
                throw;
            }
            Verify(ReadKeyLine(env), password, File.ReadAllBytes(keyFile));

            Console.WriteLine($"public key: {Convert.ToBase64String(publicKey)}");
            Console.WriteLine($"key file: {keyFile}");
            Console.WriteLine($"env file: {env}");
            Console.Error.WriteLine($"Keep the password somewhere other than the env file, and a second copy of the {EnvName} line off this PC.");
        }
        finally
        {
            Array.Clear(password);
            Array.Clear(again);
        }
    }

    // check: the env file's line opens with the password and holds the key file's key. Changes nothing.
    static void Check(string env, string keyFile)
    {
        RequireFile(keyFile, "The key file");
        var encrypted = ReadKeyLine(env);
        var keyBlob = File.ReadAllBytes(keyFile);
        var password = ReadPassword("Password of the key line: ");
        try
        {
            var publicKey = Verify(encrypted, password, keyBlob);
            Console.WriteLine($"ok: the {EnvName} line holds the key file's key");
            Console.WriteLine($"public key: {Convert.ToBase64String(publicKey)}");
        }
        finally
        {
            Array.Clear(password);
        }
    }

    // restore: the key file from the env file's line. Refuses, changing nothing, when the key file exists.
    static void Restore(string env, string keyFile)
    {
        RefuseSame(env, keyFile);
        RefuseExisting(keyFile, "The key file");
        var encrypted = ReadKeyLine(env);
        var password = ReadPassword("Password of the key line: ");
        try
        {
            byte[] keyBlob;
            using (var key = OpenEncrypted(encrypted, password))
            {
                PublicKey(key);
                keyBlob = ProtectKey(key);
            }
            var publicKey = Verify(encrypted, password, keyBlob);
            Directory.CreateDirectory(Path.GetDirectoryName(keyFile)!);
            WriteNew(keyFile, keyBlob);
            Verify(encrypted, password, File.ReadAllBytes(keyFile));

            Console.WriteLine($"public key: {Convert.ToBase64String(publicKey)}");
            Console.WriteLine($"key file: {keyFile}");
        }
        finally
        {
            Array.Clear(password);
        }
    }

    // The key file's bytes: D || X || Y under DPAPI (this Windows user, the release entropy), as package.ps1 reads them.
    static byte[] ProtectKey(ECDsa key)
    {
        var parameters = key.ExportParameters(includePrivateParameters: true);
        var plain = new byte[3 * Coordinate];
        try
        {
            if (parameters.D is not { Length: Coordinate } d
                || parameters.Q.X is not { Length: Coordinate } x
                || parameters.Q.Y is not { Length: Coordinate } y)
                throw new Refusal("The key is not a P-256 key.");
            d.CopyTo(plain, 0);
            x.CopyTo(plain, Coordinate);
            y.CopyTo(plain, 2 * Coordinate);
            return ProtectedData.Protect(plain, Entropy(), DataProtectionScope.CurrentUser);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            if (parameters.D is { } privateScalar) CryptographicOperations.ZeroMemory(privateScalar);
        }
    }

    // The encrypted copy opens with the password and holds the key file's key: the same public point, and each signs what
    // the other verifies. Returns the public key (the SubjectPublicKeyInfo the app embeds).
    static byte[] Verify(byte[] encrypted, ReadOnlySpan<char> password, byte[] keyBlob)
    {
        using var fromLine = OpenEncrypted(encrypted, password);
        var publicKey = PublicKey(fromLine);
        var plain = OpenKeyFile(keyBlob);
        var d = plain[..Coordinate];
        try
        {
            if (!plain.AsSpan(Coordinate).SequenceEqual(publicKey.AsSpan(SpkiPrefix.Length)))
                throw new Refusal($"The {EnvName} line and the key file hold different keys.");
            ECDsa fromFile;
            try
            {
                fromFile = ECDsa.Create(new ECParameters
                {
                    Curve = ECCurve.NamedCurves.nistP256,
                    D = d,
                    Q = new ECPoint { X = plain[Coordinate..(2 * Coordinate)], Y = plain[(2 * Coordinate)..] },
                });
            }
            catch (CryptographicException)
            {
                throw new Refusal("The key file does not hold a valid P-256 key.");
            }
            using (fromFile)
            {
                var probe = Encoding.UTF8.GetBytes("trials-overlay-release-key-check");
                if (!fromLine.VerifyData(probe, fromFile.SignData(probe, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256)
                    || !fromFile.VerifyData(probe, fromLine.SignData(probe, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256))
                    throw new Refusal($"The {EnvName} line and the key file hold different keys.");
            }
            return publicKey;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            CryptographicOperations.ZeroMemory(d);
        }
    }

    // The encrypted copy's key; a wrong password and bytes that are not an encrypted key alike give one fixed message.
    static ECDsa OpenEncrypted(byte[] encrypted, ReadOnlySpan<char> password)
    {
        var key = ECDsa.Create();
        try
        {
            key.ImportEncryptedPkcs8PrivateKey(password, encrypted, out var read);
            if (read == encrypted.Length) return key;
        }
        catch (CryptographicException)
        {
        }
        key.Dispose();
        throw new Refusal($"The {EnvName} line did not open: a wrong password, or not a release key.");
    }

    // The public key as the app embeds it: a P-256 SubjectPublicKeyInfo, 91 bytes with the fixed prefix.
    static byte[] PublicKey(ECDsa key)
    {
        var spki = key.ExportSubjectPublicKeyInfo();
        if (spki.Length != SpkiLength || !spki.AsSpan(0, SpkiPrefix.Length).SequenceEqual(SpkiPrefix))
            throw new Refusal($"The {EnvName} line's key is not a P-256 key.");
        return spki;
    }

    // D || X || Y from the key file; the caller zeroes it.
    static byte[] OpenKeyFile(byte[] keyBlob)
    {
        byte[] plain;
        try
        {
            plain = ProtectedData.Unprotect(keyBlob, Entropy(), DataProtectionScope.CurrentUser);
        }
        catch (CryptographicException)
        {
            throw new Refusal("The key file did not open: not a release key file of this Windows user.");
        }
        if (plain.Length == 3 * Coordinate) return plain;
        CryptographicOperations.ZeroMemory(plain);
        throw new Refusal($"The key file does not hold D || X || Y ({3 * Coordinate} bytes).");
    }

    static byte[] Entropy() => Encoding.UTF8.GetBytes(KeyEntropy);

    // The env file's bytes; the caller zeroes them (the file holds other secrets). Only an ASCII or UTF-8 file can take
    // the line: a UTF-16 one (a BOM or a NUL byte) is refused.
    static byte[] ReadEnv(string path)
    {
        if (new FileInfo(path).Length > MaxEnvBytes) throw new Refusal($"The env file is larger than {MaxEnvBytes} bytes. Nothing was changed.");
        var content = File.ReadAllBytes(path);
        RefuseUtf16(content);
        return content;
    }

    static void RefuseUtf16(byte[] content)
    {
        if (content.AsSpan().IndexOf((byte)0) >= 0 || content.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE }) || content.AsSpan().StartsWith(new byte[] { 0xFE, 0xFF }))
            throw new Refusal("The env file is not ASCII or UTF-8 text. Nothing was changed.");
    }

    static void RefuseKeyLine(byte[] content)
    {
        if (KeyValues(content).Count > 0) throw new Refusal($"The env file already has a {EnvName}= line. Nothing was changed.");
    }

    // The encrypted key of the env file's one TOTO_RELEASE_SIGNING_KEY= line. No other line is decoded or shown.
    static byte[] ReadKeyLine(string env)
    {
        RequireFile(env, "The env file");
        var content = ReadEnv(env);
        try
        {
            var values = KeyValues(content);
            if (values.Count == 0) throw new Refusal($"The env file has no {EnvName}= line.");
            if (values.Count > 1) throw new Refusal($"The env file has more than one {EnvName}= line.");
            var value = values[0];
            if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0]) value = value[1..^1];
            try
            {
                return Convert.FromBase64String(value);
            }
            catch (FormatException)
            {
                throw new Refusal($"The env file's {EnvName}= line is not base64.");
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    // The values of the TOTO_RELEASE_SIGNING_KEY lines, trimmed: the name at the start of a line, with spaces or tabs
    // before it, an optional "export ", and spaces or tabs around the "=" (a UTF-8 BOM before the first line skipped).
    // Only those lines are ever decoded.
    static List<string> KeyValues(byte[] content)
    {
        var values = new List<string>();
        var name = Encoding.ASCII.GetBytes(EnvName);
        var export = "export"u8;
        var start = content.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? 3 : 0;
        while (start < content.Length)
        {
            var end = Array.IndexOf(content, (byte)'\n', start);
            if (end < 0) end = content.Length;
            var line = content.AsSpan(start, end - start);
            start = end + 1;
            var at = SkipBlanks(line, 0);
            if (line[at..].StartsWith(export) && SkipBlanks(line, at + export.Length) is var afterExport && afterExport > at + export.Length)
                at = afterExport;
            if (!line[at..].StartsWith(name)) continue;
            at = SkipBlanks(line, at + name.Length);
            if (at < line.Length && line[at] == (byte)'=') values.Add(Encoding.ASCII.GetString(line[(at + 1)..]).Trim());
        }
        return values;
    }

    static int SkipBlanks(ReadOnlySpan<byte> line, int at)
    {
        while (at < line.Length && line[at] is (byte)' ' or (byte)'\t') at++;
        return at;
    }

    // Appends the comment line and the key line. Every byte already in the file stays as it is: the file is opened
    // without truncation and held exclusively, read again (refused if it now has the line, or if a key file appeared
    // since the first check), a missing final line break comes first, the file's own line ending (CRLF when it has any,
    // else LF) ends each line, and a failed write cuts the file back to its old length.
    static void AppendKeyLine(string env, string value, string keyFile)
    {
        using var stream = new FileStream(env, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var length = stream.Length;
        if (length > MaxEnvBytes) throw new Refusal($"The env file is larger than {MaxEnvBytes} bytes. Nothing was changed.");
        var content = new byte[length];
        try
        {
            stream.ReadExactly(content);
            RefuseUtf16(content);
            RefuseKeyLine(content);
            RefuseExisting(keyFile, "The key file");
            var eol = content.AsSpan().IndexOf("\r\n"u8) >= 0 ? "\r\n" : "\n";
            var lead = length > 0 && content[^1] != (byte)'\n' ? eol : "";
            var tail = Encoding.ASCII.GetBytes($"{lead}{EnvComment}{eol}{EnvName}={value}{eol}");
            try
            {
                stream.Seek(0, SeekOrigin.End);
                stream.Write(tail);
                stream.Flush(flushToDisk: true);
            }
            catch (Exception)
            {
                stream.SetLength(length);
                throw;
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    // A new file only (never over an existing one), flushed to the disk; a write that fails takes its own file away.
    static void WriteNew(string path, byte[] bytes)
    {
        var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
            stream.Dispose();
        }
        catch (Exception)
        {
            stream.Dispose();
            File.Delete(path);
            throw;
        }
    }

    // The password: typed with no echo on a console (Console.ReadKey only). A redirected stdin (Git Bash's mintty, a pipe)
    // would echo it and decode it with the console code page, so it is refused, and so is a process with no console;
    // only --password-stdin (the tests) reads stdin, as UTF-8 lines. Never an argument or an environment variable. The
    // caller zeroes the array.
    static char[] ReadPassword(string prompt)
    {
        if (_passwordStdin)
        {
            if (!Console.IsInputRedirected)
                throw new Refusal("--password-stdin reads a redirected stdin (tests only); leave it out to type the password hidden. Nothing was changed.");
            Console.Error.Write(prompt);
            _stdin ??= new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            var line = _stdin.ReadLine() ?? throw new Refusal("No password given. Nothing was changed.");
            Console.Error.WriteLine();
            return line.ToCharArray();
        }
        if (Console.IsInputRedirected) throw new Refusal(HiddenOnly);
        Console.Error.Write(prompt);
        var buffer = new char[128];
        var length = 0;
        try
        {
            while (true)
            {
                ConsoleKeyInfo key;
                try
                {
                    key = Console.ReadKey(intercept: true);
                }
                catch (InvalidOperationException)
                {
                    // No console to read keys from.
                    Console.Error.WriteLine();
                    throw new Refusal(HiddenOnly);
                }
                if (key.Key == ConsoleKey.Enter) break;
                if (key.Key == ConsoleKey.Backspace)
                {
                    if (length > 0) buffer[--length] = '\0';
                    continue;
                }
                if (char.IsControl(key.KeyChar)) continue;
                if (length == buffer.Length)
                {
                    var larger = new char[buffer.Length * 2];
                    buffer.CopyTo(larger, 0);
                    Array.Clear(buffer);
                    buffer = larger;
                }
                buffer[length++] = key.KeyChar;
            }
            Console.Error.WriteLine();
            return buffer[..length];
        }
        finally
        {
            Array.Clear(buffer);
        }
    }

    static bool TryParse(string[] args, out string command, out string env, out string keyFile, out bool passwordStdin)
    {
        command = env = keyFile = "";
        passwordStdin = false;
        if (args.Length == 0 || args[0] is not ("new" or "check" or "restore")) return false;
        string? envArg = null, keyFileArg = null;
        for (var i = 1; i < args.Length; i++)
        {
            var hasValue = i + 1 < args.Length && args[i + 1].Length > 0;
            switch (args[i])
            {
                case "--password-stdin" when !passwordStdin: passwordStdin = true; break;
                case "--env" when envArg is null && hasValue: envArg = args[++i]; break;
                case "--key-file" when keyFileArg is null && hasValue: keyFileArg = args[++i]; break;
                default: return false;
            }
        }
        if (envArg is null) return false;
        command = args[0];
        env = Path.GetFullPath(envArg);
        keyFile = Path.GetFullPath(keyFileArg ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrialsOverlay-release", "signing-key.bin"));
        return true;
    }

    static void RefuseSame(string env, string keyFile)
    {
        if (string.Equals(env, keyFile, StringComparison.OrdinalIgnoreCase))
            throw new Refusal("The env file and the key file must be two different files. Nothing was changed.");
    }

    static void RefuseExisting(string path, string what)
    {
        if (File.Exists(path) || Directory.Exists(path)) throw new Refusal($"{what} already exists: {path}. Nothing was changed.");
    }

    static void RequireFile(string path, string what)
    {
        if (!File.Exists(path)) throw new Refusal($"{what} does not exist: {path}. Nothing was changed.");
    }

    // An expected stop with a fixed message (never key material, never a line of the env file).
    sealed class Refusal(string message) : Exception(message);
}
