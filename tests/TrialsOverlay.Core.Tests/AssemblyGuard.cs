using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace TrialsOverlay.Core.Tests;

/// <summary>Metadata-level guard: aliases, consts, attribute spelling, escapes and whitespace cannot fool it.</summary>
internal static class AssemblyGuard
{
    // Allowed assemblies still hold escape hatches (keystrokes, embedded browsers, code-running XAML helpers).
    internal static readonly string[] BannedTypes =
    {
        "System.Windows.Forms.SendKeys",
        "System.Windows.Forms.WebBrowser",
        "System.Windows.Controls.WebBrowser",
        "System.Windows.Data.ObjectDataProvider",
        "System.Windows.Markup.XamlReader",
        "System.Diagnostics.Process",
        "System.Diagnostics.ProcessStartInfo",
        "System.Runtime.InteropServices.NativeLibrary",
        "System.IO.StreamWriter",
        "System.IO.BinaryWriter",
        "System.IO.RandomAccess",
        "System.Windows.Forms.Help", // ShowHelp runs a file or opens an address
        // Fix round 1.2.0 (M6): WinForms types that reach Help.ShowHelp or start a process themselves.
        "System.Windows.Forms.HelpProvider", // F1 calls Help.ShowHelp
        "System.Windows.Forms.MessageBox", // the Help button of Show(..., helpFilePath, ...) calls Help.ShowHelp
        "System.Windows.Forms.Application", // Restart() starts a process
    };

    static readonly string[] BannedMembers =
    {
        "GetDelegateForFunctionPointer", "GetTypeFromProgID", "GetTypeFromCLSID", "BindToMoniker",
    };

    static readonly string[] FileSystemTypes =
    {
        "System.IO.File", "System.IO.Directory", "System.IO.FileInfo", "System.IO.DirectoryInfo", "System.IO.FileSystemInfo",
    };

    static readonly string[] WritePrefixes =
    {
        "Write", "Append", "Create", "Delete", "Move", "Copy", "Replace", "Set", "Encrypt", "Decrypt", "OpenWrite", "set_",
    };

    // Fail-closed reference allowlists: a built assembly may reference only these assemblies. Extending them is a
    // reviewed change, just like the project-file allowlist; nothing outside the BCL/WPF/WinForms framework is acceptable.
    internal static readonly string[] AppAllowedReferences =
    {
        "System.Runtime", "PresentationFramework", "WindowsBase", "System.Threading", "TrialsOverlay.Core", "PresentationCore",
        "System.Xaml", "System.Windows.Forms", "System.Drawing.Common", "System.Linq", "System.Collections.Immutable",
        "System.ComponentModel.Primitives", "System.Drawing.Primitives", "System.Collections",
        // Online access (spec "Safety guard changes"), each used by one tied file only:
        "System.Net.Http", "System.Net.Primitives", // ServiceClient: the app's own server (HttpStatusCode lives in Primitives)
        "System.Diagnostics.Process", // LinkOpener: the default browser for a server link; Relauncher: the restart after an update
        "System.Security.Cryptography.ProtectedData", // DataFolder: DPAPI for the app's encrypted files
        // Self-update (release 1.2.0, spec "Guard changes"), each limited to AppScopedTypes and tied to one type:
        "System.IO.Compression", // DataFolder: the release zip, read in memory (System.IO.Compression.ZipFile stays out)
        "System.Security.Cryptography", // AutoUpdater: the SHA-256 of the downloaded zip and its release signature
        // Start with Windows (plan 2026-12-23 keys and background, Task 5), limited to AppScopedTypes and tied to one type:
        "Microsoft.Win32.Registry", // StartupEntry: the current user's Run value
    };

    // The types the App may use from the scoped references above, self-update's and the registry's (anything else from those assemblies
    // is reported).
    internal static readonly IReadOnlyDictionary<string, string[]> AppScopedTypes = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["System.IO.Compression"] = new[]
        {
            "System.IO.Compression.ZipArchive", "System.IO.Compression.ZipArchiveEntry", "System.IO.Compression.ZipArchiveMode",
        },
        // AutoUpdater: SHA256.HashData, and the release signature (fix round 1.2.0, I3): ECDsa.Create, VerifyData and
        // ImportSubjectPublicKeyInfo (the compiler binds that call to AsymmetricAlgorithm, the type that declares it).
        ["System.Security.Cryptography"] = new[]
        {
            "System.Security.Cryptography.SHA256", "System.Security.Cryptography.ECDsa", "System.Security.Cryptography.AsymmetricAlgorithm",
            "System.Security.Cryptography.HashAlgorithmName",
        },
        // StartupEntry: Registry.CurrentUser and the RegistryKey it opens (the Run key and its one value).
        ["Microsoft.Win32.Registry"] = new[] { "Microsoft.Win32.Registry", "Microsoft.Win32.RegistryKey" },
    };

    // Types whose members are usable only when tied exactly (an "Owner.Member" entry, no wildcard): any other member of
    // them is reported wherever it is referenced. The tied ones are pinned to the overloads in PinnedOverloads.
    internal static readonly string[] ExactlyTiedTypes =
    {
        "System.Security.Cryptography.SHA256", "System.Security.Cryptography.ECDsa", "System.Security.Cryptography.AsymmetricAlgorithm",
        "Microsoft.Win32.Registry", "Microsoft.Win32.RegistryKey",
    };

    // The only overload (parameter types as the signature reader spells them) a reference to these members may use.
    // ECDsa.Create(string) would create a type by name (CryptoConfig), so only the parameterless Create. Each registry method is pinned to the
    // overload StartupEntry uses (OpenSubKey(string) opens read-only, SetValue with a kind can write another value type, GetValue with a default
    // hides a missing value; none of them is needed).
    internal static readonly IReadOnlyDictionary<string, string[]> PinnedOverloads = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["System.Security.Cryptography.SHA256.HashData"] = new[] { "System.Byte[]" },
        ["System.Security.Cryptography.ECDsa.Create"] = Array.Empty<string>(),
        ["System.Security.Cryptography.ECDsa.VerifyData"] = new[] { "System.Byte[]", "System.Byte[]", "System.Security.Cryptography.HashAlgorithmName" },
        ["Microsoft.Win32.RegistryKey.OpenSubKey"] = new[] { "System.String", "System.Boolean" },
        ["Microsoft.Win32.RegistryKey.GetValue"] = new[] { "System.String" },
        ["Microsoft.Win32.RegistryKey.SetValue"] = new[] { "System.String", "System.Object" },
        ["Microsoft.Win32.RegistryKey.DeleteValue"] = new[] { "System.String", "System.Boolean" },
        // A picture goes to a stream in memory only: the overloads that take a file name are reported everywhere.
        ["System.Drawing.Image.Save"] = new[] { "System.IO.Stream", "System.Drawing.Imaging.ImageFormat" },
    };

    internal static readonly string[] CoreAllowedReferences =
    {
        "System.Runtime", "System.Text.RegularExpressions", "System.Text.Encoding.Extensions", "System.Collections",
        "System.Collections.Immutable", "System.Memory", "System.Linq",
        "System.Text.Json", // the app's data files, the settings and the online JSON
    };

    // Types the App may reference although they are banned (System.Net*, Process, ProcessStartInfo). Every member of
    // them is tied to one App type below; Process and ProcessStartInfo members must be tied exactly (no wildcard).
    internal static readonly string[] AppAllowedTypes =
    {
        // ServiceClient: the five types the reviewed network path always had, plus the request types it strictly needs.
        "System.Net.Http.HttpClient", "System.Net.Http.HttpContent", "System.Net.Http.StringContent",
        "System.Net.Http.HttpResponseMessage", "System.Net.Http.HttpRequestException",
        "System.Net.Http.HttpRequestMessage", "System.Net.Http.HttpMethod",
        "System.Net.Http.Headers.HttpRequestHeaders", "System.Net.Http.Headers.HttpHeaders", "System.Net.HttpStatusCode",
        // LinkOpener
        "System.Diagnostics.Process", "System.Diagnostics.ProcessStartInfo",
    };

    // The App's tied members (caller type -> "Owner.Member", "Owner.*" for every member of Owner, or "Namespace.**" for
    // every member of every type in Namespace): a tied member may only be called from the types that list it; any other
    // App type is reported (IL level, see CallerViolations).
    // DataFolder is the one reviewed write path (spec "Rule 7, reworded"): besides the two write APIs, every FileStream
    // constructor (all overloads share the name ..ctor) and OpenFile on the file-dialog family (a dialog hands out a
    // writable stream), DPAPI and the zip reader. ServiceClient is the one network path, LinkOpener and Relauncher the
    // two process starts (Arguments for Relauncher only), AutoUpdater the one SHA-256 and signature user (exact members), StartupEntry the one
    // registry user (exact members: the field Registry.CurrentUser and the four RegistryKey methods on the Run key).
    // A picture of the screen (Graphics.CopyFromScreen) and Image.Save are tied to no type at all: every use is reported.
    internal const string NoType = "(no type)";
    internal static readonly IReadOnlyDictionary<string, string[]> AppTiedMembers = new Dictionary<string, string[]>
    {
        ["TrialsOverlay.App.DataFolder"] = new[]
        {
            "System.IO.File.Move", "System.IO.Directory.CreateDirectory", "System.IO.FileStream..ctor",
            "Microsoft.Win32.SaveFileDialog.OpenFile", "Microsoft.Win32.OpenFileDialog.OpenFile", "Microsoft.Win32.FileDialog.OpenFile",
            "System.Windows.Forms.SaveFileDialog.OpenFile", "System.Windows.Forms.OpenFileDialog.OpenFile",
            "System.Security.Cryptography.ProtectedData.Protect", "System.Security.Cryptography.ProtectedData.Unprotect",
            "System.IO.Compression.**",
        },
        ["TrialsOverlay.App.AutoUpdater"] = new[]
        {
            "System.Security.Cryptography.SHA256.HashData",
            "System.Security.Cryptography.ECDsa.Create", "System.Security.Cryptography.ECDsa.VerifyData",
            "System.Security.Cryptography.AsymmetricAlgorithm.ImportSubjectPublicKeyInfo",
        },
        ["TrialsOverlay.App.Relauncher"] = new[]
        {
            "System.Diagnostics.Process.Start", "System.Diagnostics.ProcessStartInfo..ctor",
            "System.Diagnostics.ProcessStartInfo.set_FileName", "System.Diagnostics.ProcessStartInfo.set_UseShellExecute",
            "System.Diagnostics.ProcessStartInfo.set_Arguments",
        },
        ["TrialsOverlay.App.ServiceClient"] = new[]
        {
            "System.Net.Http.HttpClient.*", "System.Net.Http.HttpContent.*", "System.Net.Http.StringContent.*",
            "System.Net.Http.HttpResponseMessage.*", "System.Net.Http.HttpRequestException.*",
            "System.Net.Http.HttpRequestMessage.*", "System.Net.Http.HttpMethod.*",
            "System.Net.Http.Headers.HttpRequestHeaders.*", "System.Net.Http.Headers.HttpHeaders.*",
        },
        ["TrialsOverlay.App.LinkOpener"] = new[]
        {
            "System.Diagnostics.Process.Start", "System.Diagnostics.ProcessStartInfo..ctor",
            "System.Diagnostics.ProcessStartInfo.set_FileName", "System.Diagnostics.ProcessStartInfo.set_UseShellExecute",
        },
        ["TrialsOverlay.App.StartupEntry"] = new[]
        {
            "Microsoft.Win32.Registry.CurrentUser", "Microsoft.Win32.RegistryKey.OpenSubKey", "Microsoft.Win32.RegistryKey.GetValue",
            "Microsoft.Win32.RegistryKey.SetValue", "Microsoft.Win32.RegistryKey.DeleteValue",
        },
        [NoType] = new[]
        {
            "System.Drawing.Graphics.CopyFromScreen", "System.Drawing.Image.Save",
        },
    };

    // The one Process.Start overload LinkOpener may use (the string overloads start a program, not the shell).
    const string ProcessType = "System.Diagnostics.Process";
    const string ProcessStartInfoType = "System.Diagnostics.ProcessStartInfo";

    /// <summary>True when <paramref name="target"/> ("Owner.Member") is one of <paramref name="entries"/>, exactly, through
    /// an "Owner.*" entry (the member name after "Owner." has no dot, except a constructor's leading one) or through a
    /// "Namespace.**" entry (one type name without a dot, then such a member name).</summary>
    internal static bool TieMatches(IEnumerable<string> entries, string target) => entries.Any(e =>
    {
        if (string.Equals(e, target, StringComparison.Ordinal)) return true;
        if (e.EndsWith(".**", StringComparison.Ordinal))
        {
            var ns = e[..^2];
            if (!target.StartsWith(ns, StringComparison.Ordinal)) return false;
            var rest = target[ns.Length..];
            var dot = rest.IndexOf('.');
            return dot > 0 && IsMemberName(rest[(dot + 1)..]);
        }
        if (!e.EndsWith(".*", StringComparison.Ordinal)) return false;
        var prefix = e[..^1];
        return target.StartsWith(prefix, StringComparison.Ordinal) && IsMemberName(target[prefix.Length..]);
    });

    static bool IsMemberName(string member) => member.Length > 0 && (member is ".ctor" or ".cctor" || !member.Contains('.'));

    // WPF's Cursor(Stream) and Cursor(Stream, bool) copy the stream to a file in %TEMP% (PresentationCore LoadFromStream),
    // which rule 7 forbids. Banned in every assembly with no allowlist; Cursor(string) stays legal.
    const string CursorType = "System.Windows.Input.Cursor";

    /// <summary>True for a reference to a <c>System.Windows.Input.Cursor</c> constructor that takes a <c>System.IO.Stream</c>.</summary>
    internal static bool IsCursorStreamCtor(string owner, string member, IReadOnlyList<string> parameterTypes) =>
        owner == CursorType && member == ".ctor" && parameterTypes.Contains("System.IO.Stream", StringComparer.Ordinal);

    /// <summary>The parameter types of a method member reference as full names, the spelling <see cref="IsCursorStreamCtor"/>
    /// reads; the one path the guard uses. Throws <see cref="BadImageFormatException"/> for a signature it cannot read.</summary>
    internal static IReadOnlyList<string> MethodParameterTypes(MemberReference member) =>
        member.DecodeMethodSignature(SignatureTypeNames.Instance, null).ParameterTypes;

    // Spells every signature type as a full name ("System.IO.Stream", "System.Boolean"); never throws for a valid signature.
    sealed class SignatureTypeNames : ISignatureTypeProvider<string, object?>
    {
        public static readonly SignatureTypeNames Instance = new();

        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => "System." + typeCode;
        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
        {
            var type = reader.GetTypeDefinition(handle);
            var ns = reader.GetString(type.Namespace);
            var name = reader.GetString(type.Name);
            return ns.Length == 0 ? name : ns + "." + name;
        }
        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) =>
            FullName(reader, reader.GetTypeReference(handle));
        public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
            reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
        public string GetSZArrayType(string elementType) => elementType + "[]";
        public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[" + new string(',', Math.Max(0, shape.Rank - 1)) + "]";
        public string GetByReferenceType(string elementType) => elementType + "&";
        public string GetPointerType(string elementType) => elementType + "*";
        public string GetPinnedType(string elementType) => elementType;
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
        public string GetFunctionPointerType(MethodSignature<string> signature) => "method*";
        public string GetGenericInstantiation(string genericType, System.Collections.Immutable.ImmutableArray<string> typeArguments) =>
            genericType + "<" + string.Join(",", typeArguments) + ">";
        public string GetGenericMethodParameter(object? genericContext, int index) => "!!" + index;
        public string GetGenericTypeParameter(object? genericContext, int index) => "!" + index;
    }

    public static IReadOnlyList<string> ReferenceViolations(string assemblyPath, IReadOnlyCollection<string> allowedReferences)
    {
        var asm = Path.GetFileName(assemblyPath);
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();
        var result = new List<string>();
        foreach (var handle in reader.AssemblyReferences)
        {
            var name = reader.GetString(reader.GetAssemblyReference(handle).Name);
            if (!allowedReferences.Contains(name, StringComparer.Ordinal))
                result.Add($"{asm}: references assembly '{name}' outside the allowlist");
        }
        return result;
    }

    static string FullName(MetadataReader reader, TypeReference type)
    {
        var ns = reader.GetString(type.Namespace);
        var name = reader.GetString(type.Name);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    // The assembly a type reference resolves through (walking out of nested types) and its full name ("Outer/Nested"
    // for a nested one, which no scope list names). False when it does not resolve through an assembly reference.
    static bool ScopeAssembly(MetadataReader reader, TypeReference type, out string assembly, out string fullName)
    {
        fullName = FullName(reader, type);
        var scope = type.ResolutionScope;
        for (var depth = 0; scope.Kind == HandleKind.TypeReference && depth < 64; depth++)
        {
            var outer = reader.GetTypeReference((TypeReferenceHandle)scope);
            fullName = FullName(reader, outer) + "/" + fullName;
            scope = outer.ResolutionScope;
        }
        assembly = scope.Kind == HandleKind.AssemblyReference ? reader.GetString(reader.GetAssemblyReference((AssemblyReferenceHandle)scope).Name) : "";
        return assembly.Length != 0;
    }

    /// <param name="allowedTypes">Exact full type names exempt from the System.Net* ban and from <see cref="BannedTypes"/>
    /// (the App's <see cref="AppAllowedTypes"/>). A member of an allowed banned type must be tied exactly in <paramref name="allowedFileWriteMembers"/>.</param>
    /// <param name="allowedFileWriteMembers">Allowed caller type (full name) to the "Owner.Member" names (or "Owner.*", "Namespace.**") it may call, e.g. DataFolder to "System.IO.File.Move".
    /// The member-reference ban skips these names, and the IL of every method body is checked: a call from any other type (outermost enclosing type for closures and state machines) is reported.</param>
    /// <param name="scopedTypes">Assembly name to the only types the assembly may use from it (the App's <see cref="AppScopedTypes"/>):
    /// any other type referenced through that assembly (nested types included) is reported.</param>
    public static IReadOnlyList<string> Violations(string assemblyPath, IReadOnlyCollection<string>? allowedTypes = null,
        IReadOnlyDictionary<string, string[]>? allowedFileWriteMembers = null, IReadOnlyDictionary<string, string[]>? scopedTypes = null)
    {
        var result = new List<string>();
        var asm = Path.GetFileName(assemblyPath);

        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();

        foreach (var handle in reader.MethodDefinitions)
        {
            var method = reader.GetMethodDefinition(handle);
            if ((method.Attributes & MethodAttributes.PinvokeImpl) == 0) continue;

            var import = method.GetImport();
            var module = import.Module.IsNil ? "" : reader.GetString(reader.GetModuleReference(import.Module).Name);
            var name = reader.GetString(import.Name);
            var owner = reader.GetString(reader.GetTypeDefinition(method.GetDeclaringType()).Name);

            var isUser32 = module.Equals("user32.dll", StringComparison.OrdinalIgnoreCase)
                        || module.Equals("user32", StringComparison.OrdinalIgnoreCase);
            if (!isUser32)
                result.Add($"{asm}: P/Invoke {owner}.{name} imports from '{module}' (only user32 is allowed)");
            else if (!SafetyScanner.AllowedUser32.Contains(name, StringComparer.Ordinal))
                result.Add($"{asm}: P/Invoke user32 function '{name}' is not on the allowlist");
        }

        foreach (var handle in reader.TypeDefinitions)
        {
            var type = reader.GetTypeDefinition(handle);
            if ((type.Attributes & TypeAttributes.Import) != 0)
                result.Add($"{asm}: COM import type {reader.GetString(type.Name)}");
        }

        foreach (var handle in reader.TypeReferences)
        {
            var type = reader.GetTypeReference(handle);
            var ns = reader.GetString(type.Namespace);
            var full = FullName(reader, type);
            var isNet = ns == "System.Net" || ns.StartsWith("System.Net.", StringComparison.Ordinal);
            if (scopedTypes != null && ScopeAssembly(reader, type, out var scopeName, out var scopedFull)
                && scopedTypes.TryGetValue(scopeName, out var reviewed) && !reviewed.Contains(scopedFull, StringComparer.Ordinal))
                result.Add($"{asm}: type {scopedFull} from assembly {scopeName} is not one of its reviewed types");
            if (allowedTypes != null && allowedTypes.Contains(full, StringComparer.Ordinal)) continue;
            if (BannedTypes.Contains(full, StringComparer.Ordinal) || isNet)
                result.Add($"{asm}: reference to forbidden type {full}");
        }

        foreach (var handle in reader.MemberReferences)
        {
            var member = reader.GetMemberReference(handle);
            var name = reader.GetString(member.Name);

            if (BannedMembers.Contains(name, StringComparer.Ordinal))
                result.Add($"{asm}: reference to forbidden member {name}");

            if (member.Parent.Kind == HandleKind.TypeReference)
            {
                var owner = FullName(reader, reader.GetTypeReference((TypeReferenceHandle)member.Parent));
                if (FileSystemTypes.Contains(owner, StringComparer.Ordinal)
                    && (name is "Open" or "OpenHandle" || WritePrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)))
                    && !(allowedFileWriteMembers != null && allowedFileWriteMembers.Values.Any(v => v.Contains(owner + "." + name, StringComparer.Ordinal))))
                    result.Add($"{asm}: file-system write API {owner}.{name}");

                // A banned type that is allowed (Process, ProcessStartInfo) and an exactly tied type (SHA256, ECDsa,
                // AsymmetricAlgorithm, Registry, RegistryKey) are usable only through exactly tied members (a field such as Registry.LocalMachine
                // is a member reference too).
                if ((BannedTypes.Contains(owner, StringComparer.Ordinal) || ExactlyTiedTypes.Contains(owner, StringComparer.Ordinal))
                    && !(allowedFileWriteMembers != null && allowedFileWriteMembers.Values.Any(v => v.Contains(owner + "." + name, StringComparer.Ordinal))))
                    result.Add($"{asm}: reference to forbidden member {owner}.{name}");

                if (member.GetKind() == MemberReferenceKind.Method)
                {
                    IReadOnlyList<string> parameters;
                    try
                    {
                        parameters = MethodParameterTypes(member);
                    }
                    catch (BadImageFormatException)
                    {
                        // Fail closed: a signature the guard cannot read cannot be vouched for.
                        result.Add($"{asm}: cannot decode the signature of {owner}.{name}");
                        continue;
                    }
                    if (IsCursorStreamCtor(owner, name, parameters))
                        result.Add($"{asm}: forbidden cursor constructor (copies the stream to %TEMP%)");
                    if (owner == ProcessType && name == "Start" && !(parameters.Count == 1 && parameters[0] == ProcessStartInfoType))
                        result.Add($"{asm}: forbidden Process.Start overload (only Start(ProcessStartInfo))");
                    // The other constructors take a file name (and arguments) in one go: only new() with named setters.
                    if (owner == ProcessStartInfoType && name == ".ctor" && parameters.Count != 0)
                        result.Add($"{asm}: forbidden ProcessStartInfo constructor (only the parameterless one)");
                    if (PinnedOverloads.TryGetValue(owner + "." + name, out var only) && !parameters.SequenceEqual(only, StringComparer.Ordinal))
                        result.Add($"{asm}: forbidden {owner}.{name} overload ({string.Join(", ", parameters)}; only ({string.Join(", ", only)}))");
                }
            }
        }

        if (allowedFileWriteMembers != null)
            CallerViolations(pe, reader, asm, allowedFileWriteMembers, result);

        return result;
    }

    static readonly Dictionary<short, OperandType> OpCodeOperands = BuildOpCodeTable();

    static Dictionary<short, OperandType> BuildOpCodeTable()
    {
        var table = new Dictionary<short, OperandType>();
        foreach (var f in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            if (f.GetValue(null) is OpCode op) table[op.Value] = op.OperandType;
        return table;
    }

    static int OperandSize(OperandType t) => t switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        _ => 4,
    };

    static string OutermostTypeName(MetadataReader reader, TypeDefinition type)
    {
        while (!type.GetDeclaringType().IsNil) type = reader.GetTypeDefinition(type.GetDeclaringType());
        var ns = reader.GetString(type.Namespace);
        var name = reader.GetString(type.Name);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    // Decodes every method body and reports each call/callvirt/newobj/ldftn/ldvirtftn to a tied member, and each field load or store
    // (ldsfld, ldfld, ...) of a tied field (Registry.CurrentUser), whose caller (outermost enclosing type) is not the allowed one. using static,
    // aliases and comments cannot hide a call here.
    static void CallerViolations(PEReader pe, MetadataReader reader, string asm, IReadOnlyDictionary<string, string[]> allowed, List<string> result)
    {
        var members = allowed.Values.SelectMany(v => v).ToArray();
        foreach (var handle in reader.MethodDefinitions)
        {
            var method = reader.GetMethodDefinition(handle);
            if (method.RelativeVirtualAddress == 0) continue;
            var caller = OutermostTypeName(reader, reader.GetTypeDefinition(method.GetDeclaringType()));
            var il = pe.GetMethodBody(method.RelativeVirtualAddress).GetILBytes();
            if (il == null) continue;

            var errors = new List<string>();
            foreach (var token in MethodTokens(il, caller, errors))
            {
                var target = MemberFullName(reader, MetadataTokens.EntityHandle(token));
                if (target != null && TieMatches(members, target)
                    && !(allowed.TryGetValue(caller, out var ok) && TieMatches(ok, target)))
                    result.Add($"{asm}: tied API {target} called from {caller}");
            }
            result.AddRange(errors.Select(e => $"{asm}: {e}"));
        }
    }

    /// <summary>Decodes an IL body and returns the metadata token of every method operand (call, callvirt, newobj, ldftn, ...) and every field
    /// operand (ldsfld, ldfld, ldsflda, stsfld, ...).
    /// Fails closed: a reserved opcode, a negative or oversized switch count or a truncated operand is added to <paramref name="errors"/>
    /// and decoding of that body stops there (the file-write guard cannot vouch for the rest of it).</summary>
    internal static List<int> MethodTokens(byte[] il, string where, List<string> errors)
    {
        var tokens = new List<int>();
        for (var i = 0; i < il.Length;)
        {
            short code = il[i++];
            if (code == 0xFE)
            {
                if (i >= il.Length) { errors.Add($"truncated IL (dangling 0xFE prefix) in {where} (cannot verify file-write calls)"); break; }
                code = (short)(0xFE00 | il[i++]);
            }
            else if (code is >= 0xF8 and <= 0xFD or 0xFF)
            {
                errors.Add($"unknown IL opcode 0x{code:X} (reserved) in {where} (cannot verify file-write calls)");
                break;
            }
            if (!OpCodeOperands.TryGetValue(code, out var operandType))
            {
                errors.Add($"unknown IL opcode 0x{code:X} in {where} (cannot verify file-write calls)");
                break;
            }
            if (operandType == OperandType.InlineSwitch)
            {
                if (i + 4 > il.Length) { errors.Add($"truncated IL (switch operand) in {where} (cannot verify file-write calls)"); break; }
                var count = BitConverter.ToInt32(il, i);
                if (count < 0 || (long)count * 4 > il.Length - (i + 4))
                {
                    errors.Add($"malformed IL switch target count {count} in {where} (cannot verify file-write calls)");
                    break;
                }
                i += 4 + 4 * count;
                continue;
            }
            var size = OperandSize(operandType);
            if (i + size > il.Length) { errors.Add($"truncated IL operand in {where} (cannot verify file-write calls)"); break; }
            if (operandType is OperandType.InlineMethod or OperandType.InlineField) tokens.Add(BitConverter.ToInt32(il, i));
            i += size;
        }
        return tokens;
    }

    static string? MemberFullName(MetadataReader reader, EntityHandle handle)
    {
        if (handle.Kind == HandleKind.MethodSpecification)
            handle = reader.GetMethodSpecification((MethodSpecificationHandle)handle).Method;
        if (handle.Kind != HandleKind.MemberReference) return null;
        var member = reader.GetMemberReference((MemberReferenceHandle)handle);
        if (member.Parent.Kind != HandleKind.TypeReference) return null;
        return FullName(reader, reader.GetTypeReference((TypeReferenceHandle)member.Parent)) + "." + reader.GetString(member.Name);
    }
}
