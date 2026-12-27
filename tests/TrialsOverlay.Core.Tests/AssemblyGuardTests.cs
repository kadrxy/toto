using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace TrialsOverlay.Core.Tests;

public class AssemblyGuardTests
{
    static readonly IReadOnlyList<string> Samples = AssemblyGuard.Violations(typeof(ForbiddenSamples).Assembly.Location);

    [Fact] public void CoreAssembly_HasNoViolations() =>
        Assert.Empty(AssemblyGuard.Violations(typeof(LogParser).Assembly.Location));

    // Never skips: a missing App DLL fails the test (the test project builds the App first via a build-order-only reference).
    [Fact] public void AppAssembly_HasNoViolations() =>
        Assert.Empty(AssemblyGuard.Violations(AppDll(), AssemblyGuard.AppAllowedTypes, AssemblyGuard.AppTiedMembers, AssemblyGuard.AppScopedTypes));

    // No type of the App takes a picture of the screen or saves an image. The tie bites: a member the App does call (the tray icon's
    // bitmap), tied to no type in the same way, is reported.
    [Fact] public void Tie_ScreenPictureIsForNoType()
    {
        Assert.Equal(new[] { "System.Drawing.Graphics.CopyFromScreen", "System.Drawing.Image.Save" }, AssemblyGuard.AppTiedMembers[AssemblyGuard.NoType]);
        Assert.Equal(new[] { "System.IO.Stream", "System.Drawing.Imaging.ImageFormat" }, AssemblyGuard.PinnedOverloads["System.Drawing.Image.Save"]);
        var wider = AssemblyGuard.AppTiedMembers.ToDictionary(kv => kv.Key, kv => kv.Key == AssemblyGuard.NoType ? kv.Value.Append("System.Drawing.Icon..ctor").ToArray() : kv.Value);
        var v = AssemblyGuard.Violations(AppDll(), AssemblyGuard.AppAllowedTypes, wider, AssemblyGuard.AppScopedTypes);
        Assert.NotEmpty(v);
        Assert.All(v, s => Assert.Contains("tied API System.Drawing.Icon..ctor called from TrialsOverlay.App.", s, StringComparison.Ordinal));
    }

    // The app's own server is the one reviewed network path (spec "Safety guard changes"): the App's allowed types.
    static readonly string[] AppNetworkTypes = AssemblyGuard.AppAllowedTypes;

    [Fact] public void Guard_FlagsHttpClientByDefault() =>
        Assert.Contains(Samples, s => s.EndsWith("forbidden type System.Net.Http.HttpClient", StringComparison.Ordinal));
    [Fact] public void Guard_AllowsListedNetworkTypes() =>
        Assert.DoesNotContain(AssemblyGuard.Violations(typeof(ForbiddenSamples).Assembly.Location, AppNetworkTypes),
            s => s.EndsWith("forbidden type System.Net.Http.HttpClient", StringComparison.Ordinal));
    [Fact] public void Guard_AllowedNetworkTypesStillFlagHttpClientHandler() =>
        Assert.Contains(AssemblyGuard.Violations(typeof(ForbiddenSamples).Assembly.Location, AppNetworkTypes),
            s => s.EndsWith("forbidden type System.Net.Http.HttpClientHandler", StringComparison.Ordinal));
    [Fact] public void Guard_AllowedNetworkTypesStillFlagDns() =>
        Assert.Contains(AssemblyGuard.Violations(typeof(ForbiddenSamples).Assembly.Location, AppNetworkTypes),
            s => s.EndsWith("forbidden type System.Net.Dns", StringComparison.Ordinal));

    // The data folder is the one reviewed write path (spec "Rule 7, reworded"): exactly these two members, App only.
    static readonly string[] WriteMembers = { "System.IO.File.Move", "System.IO.Directory.CreateDirectory", "System.IO.FileStream..ctor" };
    static readonly IReadOnlyDictionary<string, string[]> AppFileWriteMembers = AssemblyGuard.AppTiedMembers;
    static readonly Dictionary<string, string[]> SampleFileWriteMembers = new() { ["TrialsOverlay.Core.Tests.DataFolderLike"] = WriteMembers };

    [Fact] public void Guard_FlagsFileMoveByDefault() => Assert.Contains(Samples, s => s.EndsWith("file-system write API System.IO.File.Move", StringComparison.Ordinal));
    static IReadOnlyList<string> SampleViolations() =>
        AssemblyGuard.Violations(typeof(ForbiddenSamples).Assembly.Location, null, SampleFileWriteMembers);

    [Fact] public void Guard_ListedCallerMayCallListedMembers()
    {
        var v = SampleViolations();
        Assert.DoesNotContain(v, s => s.EndsWith("called from TrialsOverlay.Core.Tests.DataFolderLike", StringComparison.Ordinal));
    }
    [Fact] public void Guard_ClosureInsideListedCallerIsAllowed() =>
        Assert.DoesNotContain(SampleViolations(), s => s.Contains("DataFolderLike", StringComparison.Ordinal));
    [Fact] public void Guard_UnlistedCallerIsReportedEvenWithAllowlist() =>
        Assert.Contains(SampleViolations(), s => s.EndsWith("tied API System.IO.File.Move called from TrialsOverlay.Core.Tests.ForbiddenSamples", StringComparison.Ordinal));
    [Fact] public void Guard_LambdaInOtherTypeIsReported() =>
        Assert.Contains(SampleViolations(), s => s.EndsWith("System.IO.Directory.CreateDirectory called from TrialsOverlay.Core.Tests.OtherCaller", StringComparison.Ordinal));
    [Fact] public void Guard_UsingStaticCallIsReported() =>
        Assert.Contains(SampleViolations(), s => s.EndsWith("System.IO.File.Move called from TrialsOverlay.Core.Tests.OtherCaller", StringComparison.Ordinal));
    [Fact] public void Guard_AsyncStateMachineInListedCallerIsAllowed() =>
        Assert.DoesNotContain(SampleViolations(), s => s.Contains("System.IO.File.Move called from TrialsOverlay.Core.Tests.DataFolderLike", StringComparison.Ordinal));
    [Fact] public void Guard_LocalFunctionInListedCallerIsAllowed() =>
        Assert.DoesNotContain(SampleViolations(), s => s.Contains("CreateDirectory called from TrialsOverlay.Core.Tests.DataFolderLike", StringComparison.Ordinal));
    [Fact] public void Guard_NestedTypeWithAllowedSimpleNameIsReported() =>
        Assert.Contains(SampleViolations(), s => s.EndsWith("System.IO.File.Move called from TrialsOverlay.Core.Tests.NestingCaller", StringComparison.Ordinal));

    // FileStream constructors (every overload) are tied to the allowed caller; so is OpenFile on the dialog family.
    [Fact] public void Guard_FileStreamOutsideListedCallerIsReported()
    {
        var v = SampleViolations();
        Assert.Contains(v, s => s.EndsWith("System.IO.FileStream..ctor called from TrialsOverlay.Core.Tests.OtherCaller", StringComparison.Ordinal));
        Assert.Contains(v, s => s.EndsWith("System.IO.FileStream..ctor called from TrialsOverlay.Core.Tests.LogTailerTests", StringComparison.Ordinal));
    }
    [Fact] public void Guard_FileStreamInListedCallerIsAllowed() =>
        Assert.DoesNotContain(SampleViolations(), s => s.EndsWith("System.IO.FileStream..ctor called from TrialsOverlay.Core.Tests.DataFolderLike", StringComparison.Ordinal));
    [Fact] public void Guard_AppTieCoversDataFolderStreamsAndDialogOpenFile()
    {
        var tied = AssemblyGuard.AppTiedMembers["TrialsOverlay.App.DataFolder"];
        foreach (var m in new[]
        {
            "System.IO.File.Move", "System.IO.Directory.CreateDirectory", "System.IO.FileStream..ctor",
            "Microsoft.Win32.SaveFileDialog.OpenFile", "Microsoft.Win32.OpenFileDialog.OpenFile", "Microsoft.Win32.FileDialog.OpenFile",
            "System.Windows.Forms.SaveFileDialog.OpenFile", "System.Windows.Forms.OpenFileDialog.OpenFile",
        })
            Assert.Contains(m, tied);
        Assert.Equal(new[]
            {
                AssemblyGuard.NoType, "TrialsOverlay.App.AutoUpdater", "TrialsOverlay.App.DataFolder", "TrialsOverlay.App.LinkOpener", "TrialsOverlay.App.Relauncher",
                "TrialsOverlay.App.ServiceClient", "TrialsOverlay.App.StartupEntry",
            },
            AssemblyGuard.AppTiedMembers.Keys.OrderBy(k => k, StringComparer.Ordinal));
    }

    // WPF's Cursor(Stream) and Cursor(Stream, bool) copy the stream to %TEMP%: banned in every assembly, no allowlist.
    [Fact] public void AssemblyGuard_CursorStreamCtor_Predicate()
    {
        const string cursor = "System.Windows.Input.Cursor";
        Assert.True(AssemblyGuard.IsCursorStreamCtor(cursor, ".ctor", new[] { "System.IO.Stream" }));
        Assert.True(AssemblyGuard.IsCursorStreamCtor(cursor, ".ctor", new[] { "System.IO.Stream", "System.Boolean" }));
        Assert.False(AssemblyGuard.IsCursorStreamCtor(cursor, ".ctor", new[] { "System.String" }));
        Assert.False(AssemblyGuard.IsCursorStreamCtor(cursor, ".ctor", new[] { "System.String", "System.Boolean" }));
        Assert.False(AssemblyGuard.IsCursorStreamCtor("Other.Cursor", ".ctor", new[] { "System.IO.Stream" }));
        Assert.False(AssemblyGuard.IsCursorStreamCtor(cursor, "Create", new[] { "System.IO.Stream" }));
    }

    // End to end: a real Stream-taking member reference in a built assembly (the two StreamReader constructors below, in
    // this test assembly), read by the guard's own signature reader, spells System.IO.Stream, so the ban above reads
    // real metadata the way the predicate expects. A regression there would otherwise make the ban fail open silently.
    [Fact] public void AssemblyGuard_DecodesARealStreamParameter()
    {
        using var file = File.OpenRead(typeof(AssemblyGuardTests).Assembly.Location);
        using var pe = new PEReader(file);
        var reader = pe.GetMetadataReader();
        var decoded = new List<IReadOnlyList<string>>();
        foreach (var handle in reader.MemberReferences)
        {
            var member = reader.GetMemberReference(handle);
            if (member.Parent.Kind != HandleKind.TypeReference || reader.GetString(member.Name) != ".ctor") continue;
            var owner = reader.GetTypeReference((TypeReferenceHandle)member.Parent);
            if (reader.GetString(owner.Namespace) == "System.IO" && reader.GetString(owner.Name) == "StreamReader")
                decoded.Add(AssemblyGuard.MethodParameterTypes(member));
        }

        const string cursor = "System.Windows.Input.Cursor";
        var stream = Assert.Single(decoded, p => p.Count == 1);
        Assert.Equal(new[] { "System.IO.Stream" }, stream);
        Assert.True(AssemblyGuard.IsCursorStreamCtor(cursor, ".ctor", stream));
        var streamAndFlag = Assert.Single(decoded, p => p.Count == 2);
        Assert.Equal(new[] { "System.IO.Stream", "System.Boolean" }, streamAndFlag);
        Assert.True(AssemblyGuard.IsCursorStreamCtor(cursor, ".ctor", streamAndFlag));
    }

    // Never called: they put StreamReader(Stream) and StreamReader(Stream, bool), the shapes of WPF's Cursor(Stream) and
    // Cursor(Stream, bool), into this assembly's metadata for the test above.
    internal static StreamReader[] StreamReaderSamples(Stream s) => new[] { new StreamReader(s), new StreamReader(s, true) };

    [Fact] public void Guard_AllowedFileWriteMembersStillFlagWriteAllText() =>
        Assert.Contains(SampleViolations(), s => s.EndsWith("file-system write API System.IO.File.WriteAllText", StringComparison.Ordinal));

    // The IL reader fails closed: an opcode it cannot size or a malformed switch is an error, never a silent skip.
    static (List<int> Tokens, List<string> Errors) Decode(params byte[] il)
    {
        var errors = new List<string>();
        var tokens = AssemblyGuard.MethodTokens(il, "X", errors);
        return (tokens, errors);
    }

    [Theory]
    [InlineData(0xF8)] [InlineData(0xF9)] [InlineData(0xFA)] [InlineData(0xFB)] [InlineData(0xFC)] [InlineData(0xFD)] [InlineData(0xFF)]
    public void IlReader_ReportsReservedOneByteOpcodes(int opcode)
    {
        // A call to a token follows the reserved byte: it must not be skipped over silently.
        var (_, errors) = Decode(0x00, (byte)opcode, 0x28, 0x01, 0x00, 0x00, 0x0A);
        Assert.Contains(errors, e => e.Contains("unknown IL opcode", StringComparison.Ordinal));
    }

    [Fact] public void IlReader_ReportsUnknownTwoByteOpcode() =>
        Assert.Contains(Decode(0xFE, 0x7F).Errors, e => e.Contains("unknown IL opcode", StringComparison.Ordinal));

    [Fact] public void IlReader_ReportsNegativeSwitchCount() =>
        Assert.Contains(Decode(0x45, 0xFF, 0xFF, 0xFF, 0xFF, 0x2A).Errors, e => e.Contains("switch", StringComparison.Ordinal));

    [Fact] public void IlReader_ReportsSwitchLongerThanTheBody() =>
        Assert.Contains(Decode(0x45, 0xFF, 0xFF, 0xFF, 0x7F, 0x2A).Errors, e => e.Contains("switch", StringComparison.Ordinal));

    [Fact] public void IlReader_ReportsTruncatedOperand() =>
        Assert.Contains(Decode(0x28, 0x01, 0x00).Errors, e => e.Contains("truncated", StringComparison.Ordinal));

    [Fact] public void IlReader_ReadsMethodTokensIncludingPrefixedAndSwitch()
    {
        // nop; switch (2 targets); call 0x0A000001; ldftn 0x0A000002 (two-byte opcode); ret
        var (tokens, errors) = Decode(0x00, 0x45, 0x02, 0x00, 0x00, 0x00, 0x10, 0x00, 0x00, 0x00, 0x20, 0x00, 0x00, 0x00,
            0x28, 0x01, 0x00, 0x00, 0x0A, 0xFE, 0x06, 0x02, 0x00, 0x00, 0x0A, 0x2A);
        Assert.Empty(errors);
        Assert.Equal(new[] { 0x0A000001, 0x0A000002 }, tokens);
    }

    // A field operand is a tied member too (Registry.CurrentUser is a field): ldsfld 0x0A000003; ret.
    [Fact] public void IlReader_ReadsFieldTokens()
    {
        var (tokens, errors) = Decode(0x7E, 0x03, 0x00, 0x00, 0x0A, 0x2A);
        Assert.Empty(errors);
        Assert.Equal(new[] { 0x0A000003 }, tokens);
    }

    static string AppDll()
    {
        var configuration = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)).Parent!.Name;
        return Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "bin", configuration, "net8.0-windows", "TrialsOverlay.dll");
    }

    [Fact] public void CoreAssembly_ReferencesOnlyAllowlistedAssemblies() =>
        Assert.Empty(AssemblyGuard.ReferenceViolations(typeof(LogParser).Assembly.Location, AssemblyGuard.CoreAllowedReferences));

    [Fact] public void AppAssembly_ReferencesOnlyAllowlistedAssemblies()
    {
        var dll = AppDll();
        Assert.True(File.Exists(dll), "App assembly not found (build the solution first): " + dll);
        Assert.Empty(AssemblyGuard.ReferenceViolations(dll, AssemblyGuard.AppAllowedReferences));
    }

    [Fact] public void Guard_FlagsReferencesOutsideTheAllowlist()
    {
        var v = AssemblyGuard.ReferenceViolations(typeof(ForbiddenSamples).Assembly.Location, AssemblyGuard.CoreAllowedReferences);
        Assert.Contains(v, s => s.Contains("'System.Diagnostics.TextWriterTraceListener' outside the allowlist", StringComparison.Ordinal));
        Assert.Contains(v, s => s.Contains("'System.IO.IsolatedStorage' outside the allowlist", StringComparison.Ordinal));
    }

    [Fact] public void Guard_BansWpfAndWinFormsEscapeTypes()
    {
        foreach (var name in new[]
        {
            "System.Windows.Forms.SendKeys", "System.Windows.Forms.WebBrowser", "System.Windows.Controls.WebBrowser",
            "System.Windows.Data.ObjectDataProvider", "System.Windows.Markup.XamlReader",
            "System.Windows.Forms.Help", // ShowHelp runs a file or opens an address (release 1.2.0 guard changes)
            // Fix round 1.2.0 (M6): HelpProvider (F1) and MessageBox (its Help button) reach Help.ShowHelp,
            // Application.Restart starts a process.
            "System.Windows.Forms.HelpProvider", "System.Windows.Forms.MessageBox", "System.Windows.Forms.Application",
        })
        {
            Assert.Contains(name, AssemblyGuard.BannedTypes);
            Assert.DoesNotContain(name, AssemblyGuard.AppAllowedTypes);
        }
    }

    [Fact] public void AppManifest_PinsAsInvokerWithoutUiAccessOrExtraParts()
    {
        var path = Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "app.manifest");
        using var reader = System.Xml.XmlReader.Create(path, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit });
        var doc = System.Xml.Linq.XDocument.Load(reader);
        var levels = doc.Descendants().Where(e => e.Name.LocalName == "requestedExecutionLevel").ToList();
        Assert.Single(levels);
        Assert.Equal("asInvoker", levels[0].Attribute("level")?.Value);
        Assert.Equal("false", levels[0].Attribute("uiAccess")?.Value);
        Assert.DoesNotContain(doc.Descendants(), e => e.Name.LocalName is "file" or "dependency");
    }

    [Fact] public void AppOutput_ContainsExactlyTheTwoScannedAssemblies()
    {
        var configuration = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)).Parent!.Name;
        var dir = Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "bin", configuration, "net8.0-windows");
        var dlls = Directory.GetFiles(dir, "*.dll").Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(new[] { "TrialsOverlay.Core.dll", "TrialsOverlay.dll" }, dlls);
    }

    [Fact] public void AppNativeCs_DeclaresExactlyTheAllowlistedImports()
    {
        var text = File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", "Native.cs"));
        var names = System.Text.RegularExpressions.Regex.Matches(text, @"\[DllImport\(""user32\.dll""[^\]]*\]\s*(?:\[[^\]]*\]\s*)*public static extern \S+ (\w+)\(")
            .Select(m => m.Groups[1].Value).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Assert.Equal(SafetyScanner.AllowedUser32.OrderBy(n => n, StringComparer.Ordinal), names);
        Assert.Equal(names.Count, System.Text.RegularExpressions.Regex.Matches(text, "DllImport").Count);
    }

    [Fact] public void Guard_FlagsNonUser32Import() => Assert.Contains(Samples, s => s.Contains("imports from 'kernel32.dll'", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsUser32FunctionNotOnAllowlist() => Assert.Contains(Samples, s => s.Contains("'ShowWindow'", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsProcessType() => Assert.Contains(Samples, s => s.EndsWith("forbidden type System.Diagnostics.Process", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsProcessStartInfoType() => Assert.Contains(Samples, s => s.EndsWith("forbidden type System.Diagnostics.ProcessStartInfo", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsNativeLibraryType() => Assert.Contains(Samples, s => s.EndsWith("forbidden type System.Runtime.InteropServices.NativeLibrary", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsSystemNetType() => Assert.Contains(Samples, s => s.EndsWith("forbidden type System.Net.Dns", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsGetDelegateForFunctionPointer() => Assert.Contains(Samples, s => s.EndsWith("forbidden member GetDelegateForFunctionPointer", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsComImportType() => Assert.Contains(Samples, s => s.Contains("COM import type IFakeCom", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsGetTypeFromProgId() => Assert.Contains(Samples, s => s.EndsWith("forbidden member GetTypeFromProgID", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsFileWriteApi() => Assert.Contains(Samples, s => s.EndsWith("System.IO.File.WriteAllText", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsFileInfoDelete() => Assert.Contains(Samples, s => s.EndsWith("System.IO.FileSystemInfo.Delete", StringComparison.Ordinal)); // compiler binds new FileInfo(..).Delete() to the declaring type
    [Fact] public void Guard_FlagsGetTypeFromClsid() => Assert.Contains(Samples, s => s.EndsWith("forbidden member GetTypeFromCLSID", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsBindToMoniker() => Assert.Contains(Samples, s => s.EndsWith("forbidden member BindToMoniker", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsBinaryWriterType() => Assert.Contains(Samples, s => s.EndsWith("forbidden type System.IO.BinaryWriter", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsRandomAccessType() => Assert.Contains(Samples, s => s.EndsWith("forbidden type System.IO.RandomAccess", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsDirectoryWriteApi() => Assert.Contains(Samples, s => s.EndsWith("System.IO.Directory.CreateDirectory", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsDirectoryInfoWriteApi() => Assert.Contains(Samples, s => s.EndsWith("System.IO.DirectoryInfo.Create", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsFileInfoCopyTo() => Assert.Contains(Samples, s => s.EndsWith("System.IO.FileInfo.CopyTo", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsPropertySetter() => Assert.Contains(Samples, s => s.EndsWith("System.IO.FileInfo.set_IsReadOnly", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsOpenHandle() => Assert.Contains(Samples, s => s.EndsWith("System.IO.File.OpenHandle", StringComparison.Ordinal));
    [Fact] public void Guard_FlagsStreamWriterType() => Assert.Contains(Samples, s => s.EndsWith("forbidden type System.IO.StreamWriter", StringComparison.Ordinal));

    // ---- Online access ties (spec "Safety guard changes") ----
    // The samples run with the App's allowed types, its ties moved onto stand-ins and its scoped types.
    static readonly Lazy<IReadOnlyList<string>> TieResult = new(() => AssemblyGuard.Violations(typeof(ForbiddenSamples).Assembly.Location,
        AssemblyGuard.AppAllowedTypes,
        new Dictionary<string, string[]>
        {
            ["TrialsOverlay.Core.Tests.ServiceClientLike"] = AssemblyGuard.AppTiedMembers["TrialsOverlay.App.ServiceClient"],
            ["TrialsOverlay.Core.Tests.LinkOpenerLike"] = AssemblyGuard.AppTiedMembers["TrialsOverlay.App.LinkOpener"],
            ["TrialsOverlay.Core.Tests.LinkOpenerMisuse"] = AssemblyGuard.AppTiedMembers["TrialsOverlay.App.LinkOpener"],
            ["TrialsOverlay.Core.Tests.RelauncherLike"] = AssemblyGuard.AppTiedMembers["TrialsOverlay.App.Relauncher"],
            ["TrialsOverlay.Core.Tests.AutoUpdaterLike"] = AssemblyGuard.AppTiedMembers["TrialsOverlay.App.AutoUpdater"],
            ["TrialsOverlay.Core.Tests.AutoUpdaterMisuse"] = AssemblyGuard.AppTiedMembers["TrialsOverlay.App.AutoUpdater"],
            ["TrialsOverlay.Core.Tests.DataFolderLike"] = AssemblyGuard.AppTiedMembers["TrialsOverlay.App.DataFolder"],
            ["TrialsOverlay.Core.Tests.StartupEntryLike"] = AssemblyGuard.AppTiedMembers["TrialsOverlay.App.StartupEntry"],
            ["TrialsOverlay.Core.Tests.StartupEntryMisuse"] = AssemblyGuard.AppTiedMembers["TrialsOverlay.App.StartupEntry"],
        },
        AssemblyGuard.AppScopedTypes));
    static IReadOnlyList<string> TieViolations() => TieResult.Value;

    [Fact] public void Tie_NetworkAndProcessInTheirOwnTypeAreAllowed()
    {
        var v = TieViolations();
        Assert.DoesNotContain(v, s => s.Contains("ServiceClientLike", StringComparison.Ordinal));
        Assert.DoesNotContain(v, s => s.Contains("called from TrialsOverlay.Core.Tests.LinkOpenerLike", StringComparison.Ordinal));
        Assert.DoesNotContain(v, s => s.Contains("forbidden type System.Net.Http.HttpRequestMessage", StringComparison.Ordinal));
        Assert.DoesNotContain(v, s => s.Contains("forbidden type System.Net.HttpStatusCode", StringComparison.Ordinal));
        Assert.DoesNotContain(v, s => s.Contains("forbidden type System.Diagnostics.ProcessStartInfo", StringComparison.Ordinal));
    }

    [Fact] public void Tie_NetworkFromAnotherTypeIsReported() =>
        Assert.Contains(TieViolations(), s => s.EndsWith("tied API System.Net.Http.HttpClient..ctor called from TrialsOverlay.Core.Tests.NetworkOtherCaller", StringComparison.Ordinal));

    [Fact] public void Tie_ProcessStartFromAnotherTypeIsReported()
    {
        var v = TieViolations();
        Assert.Contains(v, s => s.EndsWith("tied API System.Diagnostics.Process.Start called from TrialsOverlay.Core.Tests.NetworkOtherCaller", StringComparison.Ordinal));
        Assert.Contains(v, s => s.EndsWith("tied API System.Diagnostics.ProcessStartInfo..ctor called from TrialsOverlay.Core.Tests.NetworkOtherCaller", StringComparison.Ordinal));
    }

    [Fact] public void Tie_ProcessStartByNameIsReportedEvenInTheTiedType() =>
        Assert.Contains(TieViolations(), s => s.EndsWith("forbidden Process.Start overload (only Start(ProcessStartInfo))", StringComparison.Ordinal));

    [Fact] public void Tie_UntiedProcessMembersAreReportedEvenWhenProcessIsAllowed() =>
        Assert.Contains(TieViolations(), s => s.EndsWith("forbidden member System.Diagnostics.Process.GetProcesses", StringComparison.Ordinal));

    [Theory]
    [InlineData("System.Diagnostics.Process.GetProcesses")]
    [InlineData("System.Diagnostics.Process.GetCurrentProcess")]
    [InlineData("System.Diagnostics.ProcessStartInfo.set_WorkingDirectory")]
    [InlineData("System.Diagnostics.ProcessStartInfo.set_Verb")]
    [InlineData("System.Diagnostics.ProcessStartInfo.get_ArgumentList")]
    public void Tie_OtherProcessMembersAreTiedNowhere(string member) =>
        Assert.DoesNotContain(AssemblyGuard.AppTiedMembers.Values, v => AssemblyGuard.TieMatches(v, member));

    // ---- Release 1.2.0 guard changes (spec "A. Self-update", "Guard changes") ----

    // Relauncher is the second process start: Start(ProcessStartInfo) and the start info's file name and shell switch are
    // tied to LinkOpener and Relauncher; Arguments to Relauncher alone.
    [Fact] public void Tie_RelauncherMayStartWithArguments() =>
        Assert.DoesNotContain(TieViolations(), s => s.Contains("RelauncherLike", StringComparison.Ordinal));

    [Fact] public void Tie_ArgumentsFromLinkOpenerIsReported() =>
        Assert.Contains(TieViolations(), s => s.EndsWith("tied API System.Diagnostics.ProcessStartInfo.set_Arguments called from TrialsOverlay.Core.Tests.LinkOpenerMisuse", StringComparison.Ordinal));

    [Fact] public void Tie_ProcessMembersAreTiedToLinkOpenerAndRelauncherOnly()
    {
        foreach (var m in new[]
        {
            "System.Diagnostics.Process.Start", "System.Diagnostics.ProcessStartInfo..ctor", "System.Diagnostics.ProcessStartInfo.set_FileName",
            "System.Diagnostics.ProcessStartInfo.set_UseShellExecute",
        })
            Assert.Equal(new[] { "TrialsOverlay.App.LinkOpener", "TrialsOverlay.App.Relauncher" },
                AssemblyGuard.AppTiedMembers.Where(kv => AssemblyGuard.TieMatches(kv.Value, m)).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(new[] { "TrialsOverlay.App.Relauncher" },
            AssemblyGuard.AppTiedMembers.Where(kv => AssemblyGuard.TieMatches(kv.Value, "System.Diagnostics.ProcessStartInfo.set_Arguments")).Select(kv => kv.Key));
        // Exact entries only: no wildcard over Process or ProcessStartInfo.
        Assert.DoesNotContain(AssemblyGuard.AppTiedMembers.Values.SelectMany(v => v), e => e.StartsWith("System.Diagnostics.", StringComparison.Ordinal) && e.EndsWith("*", StringComparison.Ordinal));
    }

    // Only the parameterless ProcessStartInfo constructor (the others take a file name and arguments in one go).
    [Fact] public void Guard_PinsTheParameterlessProcessStartInfoConstructor()
    {
        var v = TieViolations();
        Assert.Equal(2, v.Count(s => s.EndsWith("forbidden ProcessStartInfo constructor (only the parameterless one)", StringComparison.Ordinal)));
        Assert.Equal(2, Samples.Count(s => s.EndsWith("forbidden ProcessStartInfo constructor (only the parameterless one)", StringComparison.Ordinal)));
    }

    // System.IO.Compression (read the release zip in memory) is tied to DataFolder, every member of every type in it.
    [Fact] public void Tie_CompressionInDataFolderIsAllowed() =>
        Assert.DoesNotContain(TieViolations(), s => s.Contains("called from TrialsOverlay.Core.Tests.DataFolderLike", StringComparison.Ordinal));

    [Theory]
    [InlineData("System.IO.Compression.ZipArchive..ctor")]
    [InlineData("System.IO.Compression.ZipArchive.get_Entries")]
    [InlineData("System.IO.Compression.GZipStream..ctor")]
    public void Tie_CompressionFromAnotherTypeIsReported(string member) =>
        Assert.Contains(TieViolations(), s => s.EndsWith("tied API " + member + " called from TrialsOverlay.Core.Tests.OtherCaller", StringComparison.Ordinal));

    [Theory]
    [InlineData("System.IO.Compression.ZipArchive..ctor")]
    [InlineData("System.IO.Compression.ZipArchiveEntry.Open")]
    [InlineData("System.IO.Compression.ZipArchiveEntry.get_FullName")]
    [InlineData("System.IO.Compression.DeflateStream..ctor")]
    [InlineData("System.IO.Compression.ZipArchive..cctor")]
    public void Tie_CompressionIsTiedToDataFolderOnly(string member) =>
        Assert.Equal("TrialsOverlay.App.DataFolder", Assert.Single(AssemblyGuard.AppTiedMembers, kv => AssemblyGuard.TieMatches(kv.Value, member)).Key);

    // SHA-256 and the release signature are tied to AutoUpdater, member by member (fix round 1.2.0: M6, I3).
    static readonly string[] CryptoMembers =
    {
        "System.Security.Cryptography.SHA256.HashData", "System.Security.Cryptography.ECDsa.Create", "System.Security.Cryptography.ECDsa.VerifyData",
        "System.Security.Cryptography.AsymmetricAlgorithm.ImportSubjectPublicKeyInfo",
    };

    [Fact] public void Tie_Sha256InAutoUpdaterIsAllowed() =>
        Assert.DoesNotContain(TieViolations(), s => s.Contains("AutoUpdaterLike", StringComparison.Ordinal));

    [Fact] public void Tie_SignatureCheckInAutoUpdaterIsAllowed()
    {
        var v = TieViolations();
        foreach (var m in CryptoMembers)
        {
            Assert.DoesNotContain(v, s => s.EndsWith("forbidden member " + m, StringComparison.Ordinal));
            Assert.DoesNotContain(v, s => s.EndsWith("tied API " + m + " called from TrialsOverlay.Core.Tests.AutoUpdaterLike", StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("System.Security.Cryptography.ECDsa.Create")]
    [InlineData("System.Security.Cryptography.ECDsa.VerifyData")]
    [InlineData("System.Security.Cryptography.AsymmetricAlgorithm.ImportSubjectPublicKeyInfo")]
    public void Tie_SignatureCheckFromAnotherTypeIsReported(string member) =>
        Assert.Contains(TieViolations(), s => s.EndsWith("tied API " + member + " called from TrialsOverlay.Core.Tests.OtherCaller", StringComparison.Ordinal));

    [Fact] public void Tie_CryptoIsTiedToAutoUpdaterOnly_Exactly()
    {
        Assert.Equal(CryptoMembers, AssemblyGuard.AppTiedMembers["TrialsOverlay.App.AutoUpdater"]);
        foreach (var m in CryptoMembers)
            Assert.Equal("TrialsOverlay.App.AutoUpdater", Assert.Single(AssemblyGuard.AppTiedMembers, kv => AssemblyGuard.TieMatches(kv.Value, m)).Key);
        // Exact entries only: no wildcard over a crypto type.
        Assert.DoesNotContain(AssemblyGuard.AppTiedMembers.Values.SelectMany(v => v),
            e => e.StartsWith("System.Security.Cryptography.", StringComparison.Ordinal) && e.EndsWith("*", StringComparison.Ordinal));
        Assert.Equal(new[]
            {
                "Microsoft.Win32.Registry", "Microsoft.Win32.RegistryKey", "System.Security.Cryptography.AsymmetricAlgorithm",
                "System.Security.Cryptography.ECDsa", "System.Security.Cryptography.SHA256",
            },
            AssemblyGuard.ExactlyTiedTypes.OrderBy(t => t, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("System.Security.Cryptography.SHA256.Create")]
    [InlineData("System.Security.Cryptography.SHA256.HashDataAsync")]
    [InlineData("System.Security.Cryptography.SHA256.TryHashData")]
    [InlineData("System.Security.Cryptography.ECDsa.SignData")]
    [InlineData("System.Security.Cryptography.ECDsa.SignHash")]
    [InlineData("System.Security.Cryptography.ECDsa.ImportParameters")]
    [InlineData("System.Security.Cryptography.AsymmetricAlgorithm.ExportPkcs8PrivateKey")]
    [InlineData("System.Security.Cryptography.AsymmetricAlgorithm.ImportFromPem")]
    public void Tie_OtherCryptoMembersAreTiedNowhere(string member) =>
        Assert.DoesNotContain(AssemblyGuard.AppTiedMembers.Values, v => AssemblyGuard.TieMatches(v, member));

    // An untied member of an exactly tied type is reported wherever it is referenced, AutoUpdater included.
    [Theory]
    [InlineData("System.Security.Cryptography.SHA256.Create")]
    [InlineData("System.Security.Cryptography.ECDsa.SignData")]
    [InlineData("System.Security.Cryptography.AsymmetricAlgorithm.ExportPkcs8PrivateKey")]
    public void Exact_UntiedCryptoMembersAreReported(string member)
    {
        Assert.Contains(TieViolations(), s => s.EndsWith("forbidden member " + member, StringComparison.Ordinal));
        Assert.Contains(Samples, s => s.EndsWith("forbidden member " + member, StringComparison.Ordinal));
    }

    // Each tied crypto member is pinned to the one overload AutoUpdater uses; the others are reported even in AutoUpdater.
    [Theory]
    [InlineData("System.Security.Cryptography.SHA256.HashData", "System.IO.Stream")]
    [InlineData("System.Security.Cryptography.ECDsa.Create", "System.Security.Cryptography.ECCurve")]
    [InlineData("System.Security.Cryptography.ECDsa.VerifyData", "System.IO.Stream, System.Byte[], System.Security.Cryptography.HashAlgorithmName")]
    public void Pinned_OtherOverloadsAreReported(string member, string parameters)
    {
        var expected = "forbidden " + member + " overload (" + parameters + "; only (" + string.Join(", ", AssemblyGuard.PinnedOverloads[member]) + "))";
        Assert.Single(TieViolations(), s => s.EndsWith(expected, StringComparison.Ordinal));
        Assert.Single(Samples, s => s.EndsWith(expected, StringComparison.Ordinal));
    }

    // The overloads AutoUpdater and StartupEntry use are never reported.
    [Fact] public void Pinned_TheUsedOverloadsAreAllowed()
    {
        Assert.Equal(new[]
            {
                "Microsoft.Win32.RegistryKey.DeleteValue", "Microsoft.Win32.RegistryKey.GetValue", "Microsoft.Win32.RegistryKey.OpenSubKey",
                "Microsoft.Win32.RegistryKey.SetValue", "System.Drawing.Image.Save", "System.Security.Cryptography.ECDsa.Create", "System.Security.Cryptography.ECDsa.VerifyData",
                "System.Security.Cryptography.SHA256.HashData",
            },
            AssemblyGuard.PinnedOverloads.Keys.OrderBy(k => k, StringComparer.Ordinal));
        foreach (var (member, parameters) in RegistryOverloads)
        {
            Assert.Equal(parameters, AssemblyGuard.PinnedOverloads[member]);
            Assert.DoesNotContain(TieViolations(), s => s.Contains("forbidden " + member + " overload (" + string.Join(", ", parameters) + ";", StringComparison.Ordinal));
        }
        Assert.Equal(new[] { "System.Byte[]" }, AssemblyGuard.PinnedOverloads["System.Security.Cryptography.SHA256.HashData"]);
        Assert.Empty(AssemblyGuard.PinnedOverloads["System.Security.Cryptography.ECDsa.Create"]);
        Assert.Equal(new[] { "System.Byte[]", "System.Byte[]", "System.Security.Cryptography.HashAlgorithmName" },
            AssemblyGuard.PinnedOverloads["System.Security.Cryptography.ECDsa.VerifyData"]);
        var v = TieViolations();
        Assert.DoesNotContain(v, s => s.Contains("overload (System.Byte[]; only", StringComparison.Ordinal));
        Assert.DoesNotContain(v, s => s.Contains("overload (; only", StringComparison.Ordinal));
        Assert.DoesNotContain(v, s => s.Contains("overload (System.Byte[], System.Byte[], System.Security.Cryptography.HashAlgorithmName; only", StringComparison.Ordinal));
    }

    [Fact] public void Tie_Sha256FromAnotherTypeIsReported()
    {
        Assert.Contains(TieViolations(), s => s.EndsWith("tied API System.Security.Cryptography.SHA256.HashData called from TrialsOverlay.Core.Tests.OtherCaller", StringComparison.Ordinal));
        Assert.Equal("TrialsOverlay.App.AutoUpdater",
            Assert.Single(AssemblyGuard.AppTiedMembers, kv => AssemblyGuard.TieMatches(kv.Value, "System.Security.Cryptography.SHA256.HashData")).Key);
    }

    // The two new references bring in only the types the update needs.
    [Theory]
    [InlineData("System.IO.Compression.GZipStream", "System.IO.Compression")]
    [InlineData("System.IO.Compression.CompressionMode", "System.IO.Compression")]
    [InlineData("System.Security.Cryptography.MD5", "System.Security.Cryptography")]
    [InlineData("System.Security.Cryptography.ECCurve", "System.Security.Cryptography")]
    [InlineData("System.Security.Cryptography.ECCurve/NamedCurves", "System.Security.Cryptography")]
    public void Scope_OtherTypesOfTheNewAssembliesAreReported(string type, string assembly) =>
        Assert.Contains(TieViolations(), s => s.EndsWith($"type {type} from assembly {assembly} is not one of its reviewed types", StringComparison.Ordinal));

    [Theory]
    [InlineData("System.IO.Compression.ZipArchive")]
    [InlineData("System.IO.Compression.ZipArchiveMode")]
    [InlineData("System.IO.Compression.ZipArchiveEntry")]
    [InlineData("System.Security.Cryptography.SHA256")]
    [InlineData("System.Security.Cryptography.ECDsa")]
    [InlineData("System.Security.Cryptography.AsymmetricAlgorithm")]
    [InlineData("System.Security.Cryptography.HashAlgorithmName")]
    [InlineData("Microsoft.Win32.Registry")]
    [InlineData("Microsoft.Win32.RegistryKey")]
    public void Scope_ReviewedTypesAreAllowed(string type) =>
        Assert.DoesNotContain(TieViolations(), s => s.Contains("type " + type + " from assembly", StringComparison.Ordinal));

    [Fact] public void Scope_IsOnlyForTheReviewedAssemblies()
    {
        Assert.Equal(new[] { "Microsoft.Win32.Registry", "System.IO.Compression", "System.Security.Cryptography" },
            AssemblyGuard.AppScopedTypes.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(new[]
            {
                "System.Security.Cryptography.AsymmetricAlgorithm", "System.Security.Cryptography.ECDsa", "System.Security.Cryptography.HashAlgorithmName",
                "System.Security.Cryptography.SHA256",
            },
            AssemblyGuard.AppScopedTypes["System.Security.Cryptography"].OrderBy(t => t, StringComparer.Ordinal));
        Assert.Equal(new[] { "Microsoft.Win32.Registry", "Microsoft.Win32.RegistryKey" },
            AssemblyGuard.AppScopedTypes["Microsoft.Win32.Registry"].OrderBy(t => t, StringComparer.Ordinal));
        foreach (var key in AssemblyGuard.AppScopedTypes.Keys) Assert.Contains(key, AssemblyGuard.AppAllowedReferences);
        // ZipFile (ExtractToDirectory, ExtractToFile) and the stream-only compressors stay out of reach; so do the registry's ACLs.
        Assert.DoesNotContain("System.IO.Compression.ZipFile", AssemblyGuard.AppAllowedReferences);
        Assert.DoesNotContain("System.IO.Compression.Brotli", AssemblyGuard.AppAllowedReferences);
        Assert.DoesNotContain("Microsoft.Win32.Registry.AccessControl", AssemblyGuard.AppAllowedReferences);
        // Without the scope argument the guard reports nothing of the kind.
        Assert.DoesNotContain(Samples, s => s.Contains("is not one of its reviewed types", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("System.IO.Compression.ZipArchive..ctor", true)]
    [InlineData("System.IO.Compression.ZipArchive..cctor", true)]
    [InlineData("System.IO.Compression.ZipArchiveEntry.Open", true)]
    [InlineData("System.IO.Compression.Sub.Type.Member", false)]
    [InlineData("System.IO.Compression.ZipArchive", false)]
    [InlineData("System.IO.Compression.ZipArchive.", false)]
    [InlineData("System.IO.Compression..ctor", false)]
    [InlineData("System.IO.CompressionX.ZipArchive.Open", false)]
    [InlineData("System.IO.ZipArchive.Open", false)]
    public void TieMatches_NamespaceWildcard(string target, bool expected) =>
        Assert.Equal(expected, AssemblyGuard.TieMatches(new[] { "System.IO.Compression.**" }, target));

    [Fact] public void Tie_AllowedTypesStillFlagOtherNetworkAndBannedTypes()
    {
        var v = TieViolations();
        Assert.Contains(v, s => s.EndsWith("forbidden type System.Net.Http.HttpClientHandler", StringComparison.Ordinal));
        Assert.Contains(v, s => s.EndsWith("forbidden type System.Net.Dns", StringComparison.Ordinal));
        Assert.Contains(v, s => s.EndsWith("forbidden type System.Runtime.InteropServices.NativeLibrary", StringComparison.Ordinal));
    }

    [Fact] public void Tie_ProcessIsBannedWithoutTheAllowlist()
    {
        Assert.Contains(Samples, s => s.EndsWith("forbidden member System.Diagnostics.Process.Start", StringComparison.Ordinal));
        Assert.Contains(Samples, s => s.EndsWith("forbidden type System.Net.HttpStatusCode", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("System.Net.Http.HttpClient..ctor", true)]
    [InlineData("System.Net.Http.HttpClient.get_Timeout", true)]
    [InlineData("System.Net.Http.HttpClientHandler..ctor", false)]
    [InlineData("System.Net.Http.HttpClient.Nested.Member", false)]
    [InlineData("System.Net.Http.HttpClient.", false)]
    public void TieMatches_Wildcard(string target, bool expected) =>
        Assert.Equal(expected, AssemblyGuard.TieMatches(new[] { "System.Net.Http.HttpClient.*" }, target));

    [Fact] public void Tie_DpapiIsTiedToDataFolderOnly()
    {
        foreach (var m in new[] { "System.Security.Cryptography.ProtectedData.Protect", "System.Security.Cryptography.ProtectedData.Unprotect" })
        {
            Assert.Contains(m, AssemblyGuard.AppTiedMembers["TrialsOverlay.App.DataFolder"]);
            Assert.Single(AssemblyGuard.AppTiedMembers, kv => AssemblyGuard.TieMatches(kv.Value, m));
        }
    }

    [Fact] public void Tie_EveryNetworkTypeIsTiedToServiceClientOnly()
    {
        foreach (var type in AssemblyGuard.AppAllowedTypes.Where(t => t.StartsWith("System.Net.Http.", StringComparison.Ordinal)))
        {
            var target = type + ".SomeMember";
            Assert.True(AssemblyGuard.TieMatches(AssemblyGuard.AppTiedMembers["TrialsOverlay.App.ServiceClient"], target), type);
            Assert.Single(AssemblyGuard.AppTiedMembers, kv => AssemblyGuard.TieMatches(kv.Value, target));
        }
    }

    // ---- Start with Windows (plan 2026-12-23 keys and background, Task 5: the one reviewed registry use) ----
    // StartupEntry is the one type that may touch the registry: the current user's Run key and its TrialsOverlay value, through exactly
    // five members (the field Registry.CurrentUser included), each method in the one overload StartupEntry uses.
    static readonly string[] RegistryMembers =
    {
        "Microsoft.Win32.Registry.CurrentUser", "Microsoft.Win32.RegistryKey.OpenSubKey", "Microsoft.Win32.RegistryKey.GetValue",
        "Microsoft.Win32.RegistryKey.SetValue", "Microsoft.Win32.RegistryKey.DeleteValue",
    };

    static readonly (string Member, string[] Parameters)[] RegistryOverloads =
    {
        ("Microsoft.Win32.RegistryKey.OpenSubKey", new[] { "System.String", "System.Boolean" }),
        ("Microsoft.Win32.RegistryKey.GetValue", new[] { "System.String" }),
        ("Microsoft.Win32.RegistryKey.SetValue", new[] { "System.String", "System.Object" }),
        ("Microsoft.Win32.RegistryKey.DeleteValue", new[] { "System.String", "System.Boolean" }),
    };

    [Fact] public void Tie_RegistryInStartupEntryIsAllowed()
    {
        var v = TieViolations();
        Assert.DoesNotContain(v, s => s.Contains("StartupEntryLike", StringComparison.Ordinal));
        foreach (var m in RegistryMembers)
            Assert.DoesNotContain(v, s => s.EndsWith("forbidden member " + m, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Microsoft.Win32.Registry.CurrentUser")]
    [InlineData("Microsoft.Win32.RegistryKey.OpenSubKey")]
    [InlineData("Microsoft.Win32.RegistryKey.GetValue")]
    [InlineData("Microsoft.Win32.RegistryKey.SetValue")]
    [InlineData("Microsoft.Win32.RegistryKey.DeleteValue")]
    public void Tie_RegistryFromAnotherTypeIsReported(string member) =>
        Assert.Contains(TieViolations(), s => s.EndsWith("tied API " + member + " called from TrialsOverlay.Core.Tests.OtherCaller", StringComparison.Ordinal));

    [Fact] public void Tie_RegistryIsTiedToStartupEntryOnly_Exactly()
    {
        Assert.Equal(RegistryMembers, AssemblyGuard.AppTiedMembers["TrialsOverlay.App.StartupEntry"]);
        foreach (var m in RegistryMembers)
            Assert.Equal("TrialsOverlay.App.StartupEntry", Assert.Single(AssemblyGuard.AppTiedMembers, kv => AssemblyGuard.TieMatches(kv.Value, m)).Key);
        // Exact entries only: no wildcard over a registry type.
        Assert.DoesNotContain(AssemblyGuard.AppTiedMembers.Values.SelectMany(v => v),
            e => e.StartsWith("Microsoft.Win32.Registry", StringComparison.Ordinal) && e.EndsWith("*", StringComparison.Ordinal));
    }

    // An untied member of the two registry types is reported wherever it is referenced, StartupEntry included.
    [Theory]
    [InlineData("Microsoft.Win32.Registry.LocalMachine")]
    [InlineData("Microsoft.Win32.RegistryKey.CreateSubKey")]
    [InlineData("Microsoft.Win32.Registry.SetValue")]
    public void Exact_UntiedRegistryMembersAreReported(string member)
    {
        Assert.Contains(TieViolations(), s => s.EndsWith("forbidden member " + member, StringComparison.Ordinal));
        Assert.Contains(Samples, s => s.EndsWith("forbidden member " + member, StringComparison.Ordinal));
    }

    // Each tied registry method is pinned to the one overload StartupEntry uses; the others are reported even in StartupEntry.
    [Theory]
    [InlineData("Microsoft.Win32.RegistryKey.OpenSubKey", "System.String")]
    [InlineData("Microsoft.Win32.RegistryKey.SetValue", "System.String, System.Object, Microsoft.Win32.RegistryValueKind")]
    [InlineData("Microsoft.Win32.RegistryKey.GetValue", "System.String, System.Object")]
    public void Pinned_OtherRegistryOverloadsAreReported(string member, string parameters)
    {
        var expected = "forbidden " + member + " overload (" + parameters + "; only (" + string.Join(", ", AssemblyGuard.PinnedOverloads[member]) + "))";
        Assert.Single(TieViolations(), s => s.EndsWith(expected, StringComparison.Ordinal));
        Assert.Single(Samples, s => s.EndsWith(expected, StringComparison.Ordinal));
    }

    // The registry reference brings in only the two types StartupEntry needs.
    [Fact] public void Scope_OtherRegistryTypesAreReported() =>
        Assert.Contains(TieViolations(),
            s => s.EndsWith("type Microsoft.Win32.RegistryValueKind from assembly Microsoft.Win32.Registry is not one of its reviewed types", StringComparison.Ordinal));
}
