using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace TrialsOverlay.Core.Tests;

/// <summary>Static guard: scans source text for APIs that could touch the game process or the network.</summary>
internal static class SafetyScanner
{
    public static IReadOnlyList<string> BannedTokens { get; } = new[]
    {
        // process / memory / injection / input
        "OpenProcess", "ReadProcessMemory", "WriteProcessMemory", "VirtualAllocEx", "VirtualProtectEx",
        "CreateRemoteThread", "NtReadVirtualMemory", "SetWindowsHookEx", "SetWinEventHook",
        "SetWindowDisplayAffinity", "LoadLibrary", "SendInput", "keybd_event", "mouse_event",
        "PostMessage", "SendMessage", "SendKeys",
        "System.Diagnostics.Process", "Process.Get", "Process.Start", "new Process", "ProcessStartInfo",
        // native loading / late binding
        "NativeLibrary", "GetDelegateForFunctionPointer", "GetProcAddress",
        "GetTypeFromProgID", "GetTypeFromCLSID", "ComImport", "BindToMoniker",
        // network
        "HttpClient", "WebClient", "WebRequest", "System.Net", "TcpClient", "UdpClient",
        "HttpMessageInvoker", "SocketsHttpHandler", "WebSocket", "SmtpClient", "new Ping", "Dns.",
        // file system writes
        "File.Write", "File.Delete", "File.Move", "File.Copy", "FileAccess.Write", "FileAccess.ReadWrite",
        "FileMode.Create", "FileMode.Append", "Directory.Create", "Directory.Delete",
        "File.Create", "File.Append", "File.OpenWrite", "File.Replace", "File.Set", "StreamWriter",
        "Directory.Move", "FileMode.OpenOrCreate", "FileMode.Truncate",
        ".MoveTo(", ".Delete(", ".CreateText(", ".AppendText(", ".OpenWrite(",
        // data protection (DPAPI): DataFolder.cs only
        "ProtectedData",
        // the registry: StartupEntry.cs only (the current user's Run value, start with Windows)
        "Registry",
        // a picture of the screen: no file at all
        "CopyFromScreen",
    };

    public static IReadOnlyList<string> AllowedUser32 { get; } = new[]
    {
        "GetForegroundWindow", "GetClassNameW", "GetWindowRect", "GetWindowLongPtrW",
        "SetWindowLongPtrW", "RegisterHotKey", "UnregisterHotKey",
    };

    // Any import attribute, however it is spelled (used to make sure none escapes the strict pattern below).
    static readonly Regex AnyImport = new(@"\b(?:DllImport|LibraryImport)(?:Attribute)?\b", RegexOptions.CultureInvariant);

    static readonly Regex PackageRef = new(@"<(?:Global)?PackageReference", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    // [DllImport("lib", ...any named args...)] followed by optional extra attributes, modifiers, return type and name.
    static readonly Regex Import = new(
        @"\[\s*(?:DllImport|LibraryImport)\s*\(\s*""(?<lib>[^""]*)""(?<args>[^\]]*?)\)\s*\]" +
        @"\s*(?:\[[^\]]*\]\s*)*" +
        @"(?:(?:public|private|internal|protected|static|extern|unsafe|partial|new)\s+)*" +
        @"[\w<>\.\?\*\[\]]+\s+(?<name>\w+)\s*\(",
        RegexOptions.CultureInvariant);

    static readonly Regex EntryPoint = new(@"\bEntryPoint\s*=\s*""(?<ep>[^""]*)""", RegexOptions.CultureInvariant);

    static readonly Regex UnicodeEscape = new(@"\\[uU][0-9A-Fa-f]{4}", RegexOptions.CultureInvariant);
    static readonly Regex FunctionPointer = new(@"\bdelegate(?:\s|/\*[\s\S]*?\*/|//[^\n]*\n)*\*", RegexOptions.CultureInvariant);

    static readonly Regex GlobalUsing = new(@"\bglobal\b", RegexOptions.CultureInvariant);

    static bool HasFormatCharacter(string content)
    {
        foreach (var rune in content.EnumerateRunes())
            if (Rune.GetUnicodeCategory(rune) == System.Globalization.UnicodeCategory.Format) return true;
        return false;
    }

    // ---- MSBuild project files: parse + allowlist (fail closed) ----
    // Extending any of these lists is a deliberate, reviewed change: every new property or item is a new way
    // for a project file to run code, pull in files from outside src/, or reach the network or the game.
    static readonly HashSet<string> AllowedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "TargetFramework", "OutputType", "UseWPF", "UseWindowsForms",
        "AssemblyName", "RootNamespace", "ApplicationManifest", "NoWarn",
        "Nullable", "ImplicitUsings", "TreatWarningsAsErrors", "LangVersion",
    };

    const string AppProject = "src/TrialsOverlay.App/TrialsOverlay.App.csproj";
    const string AppIconPath = @"..\..\assets\app.ico";

    static readonly Regex PropertyValue = new(@"^[A-Za-z0-9._;-]*$", RegexOptions.CultureInvariant);
    static readonly Regex NoWarnValue = new(@"^(?:\$\(NoWarn\);)?[A-Za-z0-9._;-]*$", RegexOptions.CultureInvariant);
    static readonly Regex ProjectReferenceValue = new(@"^[A-Za-z0-9._\\/-]+$", RegexOptions.CultureInvariant);
    static readonly Regex NamespaceValue = new(@"^[A-Za-z0-9.]+$", RegexOptions.CultureInvariant);

    static bool IsProjectFile(string name) =>
        name.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".props", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(".targets", StringComparison.OrdinalIgnoreCase);

    static void ProjectViolations(string fileName, string content, List<string> result)
    {
        void Bad(string why) => result.Add($"{fileName}: {why}");

        XDocument doc;
        try
        {
            using var reader = XmlReader.Create(new StringReader(content), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            doc = XDocument.Load(reader);
        }
        catch (XmlException e)
        {
            Bad($"project file is not well-formed XML or uses a DTD ({e.Message})");
            return;
        }

        void OnlyAttributes(XElement e, params string[] allowed)
        {
            foreach (var a in e.Attributes())
                if (!allowed.Contains(a.Name.ToString(), StringComparer.Ordinal))
                    Bad($"attribute '{a.Name}' on <{e.Name.LocalName}> is not allowed");
        }

        var root = doc.Root!;
        if (root.Name.NamespaceName.Length != 0 || root.Name.LocalName != "Project") { Bad("root element must be a plain <Project>"); return; }
        OnlyAttributes(root, "Sdk");
        var sdk = root.Attribute("Sdk")?.Value;
        if (fileName.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
        {
            if (sdk != "Microsoft.NET.Sdk") Bad($"Sdk must be exactly 'Microsoft.NET.Sdk' (found '{sdk}')");
        }
        else if (sdk != null) Bad("Sdk attribute is only allowed on .csproj files");

        foreach (var group in root.Elements())
        {
            var gname = group.Name.LocalName;
            if (group.Name.NamespaceName.Length != 0) { Bad($"namespaced element <{gname}>"); continue; }

            if (gname == "PropertyGroup")
            {
                OnlyAttributes(group);
                foreach (var p in group.Elements())
                {
                    var pname = p.Name.LocalName;
                    OnlyAttributes(p);
                    // Reviewed allowlist extension of 2026-12-07 (stats-and-logo spec): ApplicationIcon only embeds an icon
                    // resource in the exe. It is allowed in the App project alone and only with this exact value.
                    if (pname == "ApplicationIcon" && p.Name.NamespaceName.Length == 0 && !p.HasElements)
                    {
                        if (fileName.Replace('\\', '/') != AppProject || !string.Equals(p.Value, AppIconPath, StringComparison.Ordinal))
                            Bad($"property <ApplicationIcon> is only allowed in {AppProject} with the exact value {AppIconPath}");
                        continue;
                    }
                    if (p.Name.NamespaceName.Length != 0 || p.HasElements || !AllowedProperties.Contains(pname))
                    {
                        Bad($"property <{pname}> is not on the allowlist");
                        continue;
                    }
                    var rx = pname.Equals("NoWarn", StringComparison.OrdinalIgnoreCase) ? NoWarnValue : PropertyValue;
                    if (!rx.IsMatch(p.Value))
                        Bad($"property <{pname}> has a value outside the allowed character set");
                }
            }
            else if (gname == "ItemGroup")
            {
                OnlyAttributes(group);
                foreach (var item in group.Elements())
                {
                    var iname = item.Name.LocalName;
                    if (item.Name.NamespaceName.Length != 0 || item.HasElements) { Bad($"item <{iname}> is not allowed"); continue; }

                    if (iname == "ProjectReference")
                    {
                        OnlyAttributes(item, "Include");
                        var include = item.Attribute("Include")?.Value ?? "";
                        var resolved = ResolveRepoRelative(fileName, include);
                        if (!ProjectReferenceValue.IsMatch(include) || Path.IsPathRooted(include) || include[0] is '/' or '\\')
                            Bad($"ProjectReference '{include}' must be a plain relative path");
                        else if (!string.Equals(resolved, CoreProject, StringComparison.OrdinalIgnoreCase))
                            Bad($"ProjectReference '{include}' must resolve to exactly {CoreProject}");
                    }
                    else if (iname == "Using")
                    {
                        OnlyAttributes(item, "Include", "Remove");
                        var attrs = item.Attributes().ToList();
                        if (attrs.Count != 1 || !NamespaceValue.IsMatch(attrs[0].Value))
                            Bad("<Using> needs exactly one Include or Remove with a plain namespace name");
                    }
                    else if (iname == "InternalsVisibleTo")
                    {
                        OnlyAttributes(item, "Include");
                        if (!NamespaceValue.IsMatch(item.Attribute("Include")?.Value ?? ""))
                            Bad("<InternalsVisibleTo> needs an Include with a plain assembly name");
                    }
                    else Bad($"item <{iname}> is not on the allowlist");
                }
            }
            else Bad($"element <{gname}> is not allowed (only PropertyGroup and ItemGroup)");
        }
    }

    // Pure path arithmetic (no file system): resolves include relative to the project's repo-relative folder.
    static string? ResolveRepoRelative(string projectFile, string include)
    {
        if (include.Contains("$(") || include.Contains("@(") || include.Contains("%(") || include.Contains(';') || include.Contains('*'))
            return null;
        var dir = (Path.GetDirectoryName(projectFile) ?? "").Replace('\\', '/');
        var parts = new List<string>();
        foreach (var seg in (dir + "/" + include.Replace('\\', '/')).Split('/'))
        {
            if (seg.Length == 0 || seg == ".") continue;
            if (seg == "..") { if (parts.Count == 0) return null; parts.RemoveAt(parts.Count - 1); }
            else parts.Add(seg);
        }
        return string.Join('/', parts);
    }

    // The only project any scanned project may reference: it is the one other assembly AssemblyGuard reads.
    const string CoreProject = "src/TrialsOverlay.Core/TrialsOverlay.Core.csproj";

    static readonly string[] AllowedSourceExtensions = { ".cs", ".xaml", ".csproj", ".manifest" };

    /// <summary>Under src/ (outside bin/obj) only these file types may exist, so nothing escapes both guard layers.</summary>
    public static bool IsAllowedSourceFile(string path) =>
        AllowedSourceExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    static readonly Regex XmlnsAttribute = new(@"\bxmlns(?::[\w.\-]+)?\s*=\s*(?:""[^""]*""|'[^']*')", RegexOptions.CultureInvariant);
    static readonly Regex UncValue = new(@"(?:=\s*[""']|>)\s*\\\\", RegexOptions.CultureInvariant);

    static readonly string[] XamlBans = { "x:Code", "ObjectDataProvider", "XamlReader", "x:FactoryMethod", "MethodName=" };

    /// <summary>Files the source-tree guard reads.</summary>
    public static bool IsScannedFile(string path) =>
        path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || IsProjectFile(path);

    static readonly string[] BuildConfigNamesUnderSrc =
    {
        "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props",
        "Directory.Solution.props", "Directory.Solution.targets", "NuGet.config", "global.json",
    };

    static readonly string[] BuildConfigNamesAtRoot =
        { "Directory.Build.targets", "Directory.Packages.props", "Directory.Build.rsp", "global.json", "Directory.Solution.props", "Directory.Solution.targets" };

    static readonly Regex SolutionHooks = new(@"^(?:before|after)\..+\.sln\.targets$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>Files that change how the build behaves and are not allowed to exist (repo-relative path); null when fine.</summary>
    public static string? ForbiddenFile(string repoRelativePath)
    {
        var path = repoRelativePath.Replace('\\', '/');
        var name = path[(path.LastIndexOf('/') + 1)..];
        var underSrc = path.StartsWith("src/", StringComparison.Ordinal);
        if (underSrc && (name.EndsWith(".user", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".rsp", StringComparison.OrdinalIgnoreCase)
                         || BuildConfigNamesUnderSrc.Contains(name, StringComparer.OrdinalIgnoreCase)))
            return $"{path}: build configuration file is not allowed under src/";
        if (!path.Contains('/') && (BuildConfigNamesAtRoot.Contains(name, StringComparer.OrdinalIgnoreCase) || SolutionHooks.IsMatch(name)))
            return $"{path}: build configuration file is not allowed at the repository root";
        return null;
    }

    // Each reviewed exemption is tied to exactly one App file and exactly these tokens (spec "Safety guard changes"):
    // the app's own server is the one network path, the default browser for a server link and the restart after an
    // update the two process starts, the app's own data folder (with DPAPI) the one write path (spec "Rule 7,
    // reworded"; release 1.2.0 adds Relauncher.cs, spec "Guard changes") and the current user's Run value the one
    // registry use (plan 2026-12-23 keys and background, Task 5).
    const string ServiceClientPath = "src/TrialsOverlay.App/ServiceClient.cs";
    const string LinkOpenerPath = "src/TrialsOverlay.App/LinkOpener.cs";
    const string RelauncherPath = "src/TrialsOverlay.App/Relauncher.cs";
    const string DataFolderPath = "src/TrialsOverlay.App/DataFolder.cs";
    const string AutoUpdaterPath = "src/TrialsOverlay.App/AutoUpdater.cs";
    const string StartupEntryPath = "src/TrialsOverlay.App/StartupEntry.cs";

    static readonly IReadOnlyDictionary<string, string[]> ExemptTokens = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [ServiceClientPath] = new[] { "HttpClient", "System.Net" },
        [LinkOpenerPath] = new[] { "Process.Start", "ProcessStartInfo" },
        [RelauncherPath] = new[] { "Process.Start", "ProcessStartInfo" },
        [DataFolderPath] = new[] { "FileMode.Create", "FileAccess.Write", "File.Move", "Directory.Create", "ProtectedData" },
        [StartupEntryPath] = new[] { "Registry" },
    };

    // The type of each file the AssemblyGuard ties name (AutoUpdater holds the one SHA-256 call; no text exemption; StartupEntry the
    // registry members).
    static readonly (string Path, string Type)[] ExemptTypes =
    {
        (DataFolderPath, "DataFolder"), (ServiceClientPath, "ServiceClient"), (LinkOpenerPath, "LinkOpener"),
        (RelauncherPath, "Relauncher"), (AutoUpdaterPath, "AutoUpdater"), (StartupEntryPath, "StartupEntry"),
    };

    // The word Process (whole word, comments and strings included) is allowed only in the two process files.
    static readonly string[] ProcessFiles = { LinkOpenerPath, RelauncherPath };
    static readonly Regex ProcessWord = new(@"\bProcess\b", RegexOptions.CultureInvariant);

    // System.Windows.Forms.Help.ShowHelp runs a file or opens an address: no file may name the type or call its Show members.
    static readonly Regex WinFormsHelp = new(
        @"\bForms" + Trivia + @"\." + Trivia + @"Help\b|\bHelp" + Trivia + @"\." + Trivia + "Show", RegexOptions.CultureInvariant);

    // Trivia-tolerant spellings (whitespace and comments between the parts) of the exempt tokens; checked everywhere except DataFolder.cs.
    const string Trivia = @"(?:\s|/\*[\s\S]*?\*/|//[^\n]*\n)*";
    static readonly (Regex Pattern, string Name)[] SpacedWriteTokens =
    {
        (new Regex(@"\bFile" + Trivia + @"\." + Trivia + @"Move\b", RegexOptions.CultureInvariant), "File.Move"),
        (new Regex(@"\bDirectory" + Trivia + @"\." + Trivia + "Create", RegexOptions.CultureInvariant), "Directory.Create"),
        (new Regex(@"\bFileMode" + Trivia + @"\." + Trivia + "Create", RegexOptions.CultureInvariant), "FileMode.Create"),
        (new Regex(@"\bFileAccess" + Trivia + @"\." + Trivia + "Write", RegexOptions.CultureInvariant), "FileAccess.Write"),
    };

    // using static System.IO.File; and using F = System.IO.File; hide the type name from the text tokens; banned everywhere under src/.
    const string IoTypeName = @"System" + Trivia + @"\." + Trivia + "IO" + Trivia + @"\." + Trivia + @"(?:File|Directory|FileMode|FileAccess)\b";
    static readonly Regex UsingStaticIo = new(@"\busing" + Trivia + @"static" + Trivia + IoTypeName, RegexOptions.CultureInvariant);
    static readonly Regex UsingAliasIo = new(@"\busing" + Trivia + @"(?!static\b)\w+" + Trivia + "=" + Trivia + IoTypeName, RegexOptions.CultureInvariant);

    // Each exempt type stays in its one file: the exempt file may not be partial, and no other file may declare a type
    // with that name.
    static readonly Regex PartialKeyword = new(@"\bpartial\b", RegexOptions.CultureInvariant);
    // Zero trivia is fine before a verbatim name (class@DataFolder); a plain name needs at least one separator.
    const string Kw = @"(?:class|struct|record|interface|enum)";
    static Regex TypeDeclaration(string name) => new(
        @"\b" + Kw + "(?:" + Trivia + @"(?:class|struct))?" + Trivia + "@" + name + @"\b|\b" + Kw + @"(?:(?:\s|/\*[\s\S]*?\*/|//[^\n]*\n)+(?:class|struct))?(?:\s|/\*[\s\S]*?\*/|//[^\n]*\n)+" + name + @"\b",
        RegexOptions.CultureInvariant);
    static readonly Dictionary<string, Regex> ExemptTypeDeclarations = ExemptTypes.ToDictionary(t => t.Type, t => TypeDeclaration(t.Type));

    // A stream handed out by a file dialog can be written to: OpenFile( is tied to DataFolder.cs like the write tokens.
    static readonly Regex OpenFileCall = new(@"(?<!\w)@?OpenFile" + Trivia + @"\(", RegexOptions.CultureInvariant);

    // WPF's new Cursor(Stream) copies the stream to %TEMP% (AssemblyGuard bans those overloads everywhere). No .cs file may
    // construct a Cursor, CursorFactory.cs included: the game cursor is built only through CursorInteropHelper.Create.
    static readonly Regex CursorConstructor = new(
        @"\bnew\b" + Trivia + "(?:System" + Trivia + @"\." + Trivia + "Windows" + Trivia + @"\." + Trivia + "Input" + Trivia + @"\." + Trivia + @")?Cursor" + Trivia + @"\(",
        RegexOptions.CultureInvariant);

    // using X = System.IO; (or = System;) hides File/Directory from the text tokens; banned everywhere under src/.
    static readonly Regex UsingAliasNamespace = new(
        @"\busing" + Trivia + @"(?!static\b)\w+" + Trivia + "=" + Trivia + "System" + Trivia + @"(?:\." + Trivia + "IO" + Trivia + ")?;",
        RegexOptions.CultureInvariant);

    public static IReadOnlyList<string> Violations(string fileName, string content)
    {
        // Verbatim identifiers (@File, @Move) bind to the same members: every token check reads the text with '@' removed.
        // An '@' right after a word character (else@File) becomes a space first, so the keyword and the name stay two words.
        var plain = Regex.Replace(content, @"(?<=\w)@", " ").Replace("@", "", StringComparison.Ordinal);
        var result = new List<string>();
        var normalized = fileName.Replace((char)92, '/');

        // An exempt file is exempt from exactly its own tokens; the path is matched exactly (case-sensitive, App only).
        var exempt = ExemptTokens.TryGetValue(normalized, out var own) ? own : Array.Empty<string>();
        foreach (var token in BannedTokens)
            if (!exempt.Contains(token, StringComparer.Ordinal) && plain.Contains(token, StringComparison.Ordinal))
                result.Add($"{fileName}: banned token '{token}'");

        if (normalized != DataFolderPath)
            foreach (var (pattern, name) in SpacedWriteTokens)
                if (pattern.IsMatch(plain))
                    result.Add($"{fileName}: banned token '{name}' (written with whitespace or comments inside)");

        foreach (var (path, type) in ExemptTypes)
        {
            if (normalized == path)
            {
                if (PartialKeyword.IsMatch(content))
                    result.Add($"{fileName}: 'partial' is not allowed in {type}.cs (the exempt type must stay in this one file)");
            }
            else if (fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && ExemptTypeDeclarations[type].IsMatch(content))
                result.Add($"{fileName}: a type named {type} may only be declared in {type}.cs");
        }
        if (normalized != DataFolderPath && OpenFileCall.IsMatch(content))
            result.Add($"{fileName}: 'OpenFile(' is only allowed in DataFolder.cs");

        if (UsingStaticIo.IsMatch(plain) || UsingAliasIo.IsMatch(plain))
            result.Add($"{fileName}: using static or alias for System.IO.File/Directory/FileMode/FileAccess is not allowed");
        if (UsingAliasNamespace.IsMatch(plain))
            result.Add($"{fileName}: an alias of System or System.IO is not allowed");
        if (WinFormsHelp.IsMatch(plain))
            result.Add($"{fileName}: System.Windows.Forms.Help is not allowed (ShowHelp runs a file or opens an address)");

        if (PackageRef.IsMatch(content))
            result.Add($"{fileName}: package reference (src must not use NuGet packages)");

        if (fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
        {
            if (UnicodeEscape.IsMatch(content))
                result.Add($"{fileName}: unicode escape sequence (writes of identifiers/strings must use literal characters)");
            if (HasFormatCharacter(content))
                result.Add($"{fileName}: invisible Unicode format character (category Cf) is not allowed");
            if (content.Contains("://", StringComparison.Ordinal))
                result.Add($"{fileName}: C# URI source ('://') is not allowed");
            if (GlobalUsing.IsMatch(content))
                result.Add($"{fileName}: the word global is banned in src (a global using alias could hide a banned type)");
            if (FunctionPointer.IsMatch(content))
                result.Add($"{fileName}: function pointer type (delegate*) is not allowed");
            if (CursorConstructor.IsMatch(plain))
                result.Add($"{fileName}: 'new Cursor(' is not allowed (WPF's Cursor(Stream) copies the stream to %TEMP%; use CursorInteropHelper.Create)");
            if (!ProcessFiles.Contains(normalized, StringComparer.Ordinal) && ProcessWord.IsMatch(plain))
                result.Add($"{fileName}: the word Process is only allowed in LinkOpener.cs and Relauncher.cs (the two process files)");
        }

        if (fileName.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
        {
            // XAML types compile into BAML, which the metadata guard cannot see: ban the ways XAML can run code or call methods.
            if (UnicodeEscape.IsMatch(content))
                result.Add($"{fileName}: unicode escape sequence");
            if (HasFormatCharacter(content))
                result.Add($"{fileName}: invisible Unicode format character (category Cf) is not allowed");
            foreach (var ban in XamlBans)
                if (content.Contains(ban, StringComparison.OrdinalIgnoreCase))
                    result.Add($"{fileName}: XAML construct '{ban}' is not allowed");

            // Network/SMB sources: URIs in values or text. Namespace URIs (xmlns) and pack://application: are fine.
            var withoutNamespaces = XmlnsAttribute.Replace(content, "").Replace("pack://application:", "", StringComparison.OrdinalIgnoreCase);
            if (withoutNamespaces.Contains("://", StringComparison.Ordinal))
                result.Add($"{fileName}: XAML URI source ('://') is not allowed");
            if (UncValue.IsMatch(withoutNamespaces))
                result.Add($"{fileName}: XAML UNC path is not allowed");
        }

        if (IsProjectFile(fileName))
            ProjectViolations(fileName, content, result);

        var matches = Import.Matches(content);
        foreach (Match m in matches)
        {
            var lib = m.Groups["lib"].Value;
            if (!string.Equals(lib, "user32.dll", StringComparison.OrdinalIgnoreCase))
            {
                result.Add($"{fileName}: import from '{lib}' (only user32.dll is allowed)");
                continue;
            }
            var args = m.Groups["args"].Value;
            var ep = EntryPoint.Match(args);
            if (!ep.Success && args.Contains("EntryPoint", StringComparison.Ordinal))
            {
                result.Add($"{fileName}: EntryPoint is not a string literal and cannot be verified");
                continue;
            }
            var name = ep.Success ? ep.Groups["ep"].Value : m.Groups["name"].Value;
            if (!AllowedUser32.Contains(name, StringComparer.Ordinal))
                result.Add($"{fileName}: user32 function '{name}' is not on the allowlist");
        }

        // Fail closed: every import attribute must have been understood by the strict pattern.
        var total = AnyImport.Matches(content).Count;
        if (total != matches.Count)
            result.Add($"{fileName}: {total - matches.Count} native import(s) could not be verified (non-literal library, alias or unusual form)");

        return result;
    }
}
