namespace TrialsOverlay.Core.Tests;

public class SafetyGuardTests
{
    [Fact] public void Scanner_FlagsBannedToken() =>
        Assert.NotEmpty(SafetyScanner.Violations("X.cs", "var p = Process.GetProcessesByName(\"x\");"));

    [Theory]
    [InlineData("[DllImport(\"kernel32.dll\")] static extern IntPtr Thing();")]
    [InlineData("[LibraryImport(\"ntdll.dll\")] private static partial int Thing();")]
    public void Scanner_FlagsNonUser32Import(string code) => Assert.NotEmpty(SafetyScanner.Violations("N.cs", code));

    [Fact] public void Scanner_FlagsUser32FunctionNotOnAllowlist() =>
        Assert.NotEmpty(SafetyScanner.Violations("N.cs", "[DllImport(\"user32.dll\")] static extern bool ShowWindow(IntPtr h, int c);"));

    [Fact] public void Scanner_AllowsAllowlistedUser32Function() =>
        Assert.Empty(SafetyScanner.Violations("N.cs", "[DllImport(\"user32.dll\")] static extern IntPtr GetForegroundWindow();"));

    [Fact] public void Scanner_ChecksEntryPointWhenPresent() =>
        Assert.Empty(SafetyScanner.Violations("N.cs", "[DllImport(\"user32.dll\", EntryPoint = \"GetClassNameW\", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);"));

    [Fact] public void Scanner_AllowsMultiArgumentLibraryImport() =>
        Assert.Empty(SafetyScanner.Violations("N.cs", "[LibraryImport(\"user32.dll\", EntryPoint = \"GetWindowLongPtrW\", SetLastError = true)] internal static partial nint GetWindowLongPtr(nint h, int i);"));

    [Fact] public void Scanner_FlagsEntryPointNotOnAllowlist() =>
        Assert.NotEmpty(SafetyScanner.Violations("N.cs", "[DllImport(\"user32.dll\", EntryPoint = \"ShowWindow\")] static extern bool GetForegroundWindow(IntPtr h, int c);"));

    [Fact] public void Scanner_FlagsImportWithNonLiteralLibrary() =>
        Assert.NotEmpty(SafetyScanner.Violations("N.cs", "[DllImport(Lib)] static extern IntPtr GetForegroundWindow();"));

    // The app's own server is the one reviewed network path (spec "Safety guard changes"): only ServiceClient.cs in the App is exempt, and only from two tokens.
    const string SenderPath = "src/TrialsOverlay.App/ServiceClient.cs";
    [Fact] public void Scanner_FlagsHttpClientOutsideSender() =>
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", "using System.Net.Http; var c = new HttpClient();"));
    [Theory]
    [InlineData("src/TrialsOverlay.App/DiscordSender.cs")]
    [InlineData("src/TrialsOverlay.App/LinkOpener.cs")]
    [InlineData("src/TrialsOverlay.App/DataFolder.cs")]
    [InlineData("src/TrialsOverlay.App/serviceclient.cs")]
    [InlineData("src/TrialsOverlay.App/Sub/ServiceClient.cs")]
    public void Scanner_NetworkExemptionIsServiceClientOnly(string path) =>
        Assert.NotEmpty(SafetyScanner.Violations(path, "using System.Net.Http; var c = new HttpClient();"));

    // The one process start (spec "Safety guard changes"): only LinkOpener.cs, and only Process.Start and ProcessStartInfo.
    const string OpenerPath = "src/TrialsOverlay.App/LinkOpener.cs";
    const string OpenerCode = "using System.Diagnostics;\nProcessStartInfo info = new(u) { UseShellExecute = true };\nusing (Process.Start(info)) { }";
    // "new Process" stays banned in LinkOpener.cs too, so the plain constructor spelling is flagged there.
    [Fact] public void Scanner_LinkOpenerStillFlagsNewProcessSpelling() =>
        Assert.NotEmpty(SafetyScanner.Violations(OpenerPath, "using (Process.Start(new ProcessStartInfo(u) { UseShellExecute = true })) { }"));
    [Fact] public void Scanner_AllowsProcessStartInLinkOpener() => Assert.Empty(SafetyScanner.Violations(OpenerPath, OpenerCode));
    [Fact] public void Scanner_AllowsProcessStartInLinkOpener_BackslashPath() => Assert.Empty(SafetyScanner.Violations(OpenerPath.Replace('/', (char)92), OpenerCode));
    [Theory]
    [InlineData("src/TrialsOverlay.App/Other.cs")]
    [InlineData("src/TrialsOverlay.App/ServiceClient.cs")]
    [InlineData("src/TrialsOverlay.App/DataFolder.cs")]
    [InlineData("src/TrialsOverlay.Core/LinkOpener.cs")]
    [InlineData("src/TrialsOverlay.App/linkopener.cs")]
    public void Scanner_FlagsProcessStartOutsideLinkOpener(string path) => Assert.NotEmpty(SafetyScanner.Violations(path, OpenerCode));
    [Theory]
    [InlineData("var p = Process.GetProcesses();")]
    [InlineData("var p = Process.GetProcessesByName(\"OPP\");")]
    [InlineData("var p = new Process();")]
    [InlineData("var t = typeof(System.Diagnostics.Process);")]
    [InlineData("var c = new HttpClient();")]
    [InlineData("File.Move(a, b);")]
    [InlineData("var d = ProtectedData.Unprotect(b, e, s);")]
    public void Scanner_LinkOpenerStillFlagsEverythingElse(string code) => Assert.NotEmpty(SafetyScanner.Violations(OpenerPath, code));

    // Release 1.2.0 (spec "Guard changes"): Relauncher.cs is the second process file, exempt from exactly the same two tokens.
    const string RelauncherPath = "src/TrialsOverlay.App/Relauncher.cs";
    const string RelauncherCode = "using System.Diagnostics;\nProcessStartInfo info = new() { FileName = p, UseShellExecute = false, Arguments = \"--after-update\" };\nusing (Process.Start(info)) { }";
    [Fact] public void Scanner_AllowsProcessStartInRelauncher() => Assert.Empty(SafetyScanner.Violations(RelauncherPath, RelauncherCode));
    [Fact] public void Scanner_AllowsProcessStartInRelauncher_BackslashPath() => Assert.Empty(SafetyScanner.Violations(RelauncherPath.Replace('/', (char)92), RelauncherCode));
    [Theory]
    [InlineData("src/TrialsOverlay.App/Other.cs")]
    [InlineData("src/TrialsOverlay.App/AutoUpdater.cs")]
    [InlineData("src/TrialsOverlay.App/DataFolder.cs")]
    [InlineData("src/TrialsOverlay.Core/Relauncher.cs")]
    [InlineData("src/TrialsOverlay.App/relauncher.cs")]
    public void Scanner_FlagsRelauncherCodeElsewhere(string path) => Assert.NotEmpty(SafetyScanner.Violations(path, RelauncherCode));
    [Theory]
    [InlineData("var p = Process.GetProcesses();")]
    [InlineData("var p = new Process();")]
    [InlineData("var t = typeof(System.Diagnostics.Process);")]
    [InlineData("var c = new HttpClient();")]
    [InlineData("File.Move(a, b);")]
    [InlineData("var d = ProtectedData.Unprotect(b, e, s);")]
    [InlineData("using (Process.Start(new ProcessStartInfo(p) { UseShellExecute = false })) { }")]
    public void Scanner_RelauncherStillFlagsEverythingElse(string code) => Assert.NotEmpty(SafetyScanner.Violations(RelauncherPath, code));

    // The word Process (whole word, comments included) appears only in the two process files.
    static bool IsProcessWord(string v) => v.Contains("the word Process", StringComparison.Ordinal);
    [Theory]
    [InlineData("var t = typeof(Process);")]
    [InlineData("// starts a Process")]
    [InlineData("/* Process */ var a = 1;")]
    [InlineData("Process p = null!;")]
    [InlineData("var x = @Process.GetCurrentProcess();")]
    [InlineData("var x = System.Diagnostics . Process . GetCurrentProcess();")]
    [InlineData("using P = System.Diagnostics.Process;")]
    [InlineData("using static System.Diagnostics.Process;")]
    [InlineData("var n = nameof(Process);")]
    [InlineData("var s = \"Process\";")]
    public void Scanner_FlagsTheWordProcessOutsideTheProcessFiles(string code)
    {
        foreach (var path in new[]
        {
            "src/TrialsOverlay.App/Other.cs", DataPath, SenderPath, "src/TrialsOverlay.App/AutoUpdater.cs", "src/TrialsOverlay.Core/LinkOpener.cs",
            "src/TrialsOverlay.App/linkopener.cs", "src/TrialsOverlay.Core/Relauncher.cs", "N.cs",
        })
            Assert.Contains(SafetyScanner.Violations(path, code), IsProcessWord);
        Assert.DoesNotContain(SafetyScanner.Violations(OpenerPath, code), IsProcessWord);
        Assert.DoesNotContain(SafetyScanner.Violations(RelauncherPath, code), IsProcessWord);
    }
    [Theory]
    [InlineData("var p = Environment.ProcessPath;")]
    [InlineData("var id = Environment.ProcessId;")]
    [InlineData("// the game process is never opened")]
    [InlineData("void Processed() { }")]
    [InlineData("var x = MyProcess + Processes;")]
    public void Scanner_AllowsWordsThatOnlyContainProcess(string code) => Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", code));
    [Fact] public void Scanner_ProcessWordRuleIsForCsFiles() =>
        Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/W.xaml", "<Window><TextBlock Text=\"Process\"/></Window>"));

    // System.Windows.Forms.Help runs a file or opens an address (ShowHelp): banned in every file, the exempt ones included.
    [Theory]
    [InlineData("System.Windows.Forms.Help.ShowHelp(null, \"x.chm\");")]
    [InlineData("Help.ShowHelp(c, u);")]
    [InlineData("Help . ShowPopup(c, t, p);")]
    [InlineData("Help/**/.ShowHelpIndex(c, u);")]
    [InlineData("using static System.Windows.Forms.Help;")]
    [InlineData("using H = System.Windows.Forms . Help;")]
    [InlineData("var t = typeof(System.Windows.Forms.@Help);")]
    [InlineData("@Help.@ShowHelp(c, u);")]
    public void Scanner_FlagsWinFormsHelp(string code)
    {
        foreach (var path in new[] { "src/TrialsOverlay.App/Other.cs", DataPath, OpenerPath, RelauncherPath, SenderPath })
            Assert.Contains(SafetyScanner.Violations(path, code), v => v.Contains("System.Windows.Forms.Help", StringComparison.Ordinal));
    }
    [Theory]
    [InlineData("var d = VisualTreeHelper.GetDpi(v);")]
    [InlineData("var h = new WindowInteropHelper(w).Handle;")]
    [InlineData("var helpText = \"Help\"; // Help")]
    [InlineData("var p = new System.Windows.Forms.HelpProviderLike();")]
    public void Scanner_AllowsOtherHelpWords(string code) => Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", code));

    // DPAPI is used only in DataFolder.cs.
    const string DpapiCode = "var p = System.Security.Cryptography.ProtectedData.Protect(b, e, System.Security.Cryptography.DataProtectionScope.CurrentUser);";
    [Fact] public void Scanner_AllowsDpapiInDataFolder() => Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/DataFolder.cs", DpapiCode));
    [Theory]
    [InlineData("src/TrialsOverlay.App/Other.cs", "var p = ProtectedData.Protect(b, e, s);")]
    [InlineData("src/TrialsOverlay.App/ServiceClient.cs", "var p = ProtectedData.Protect(b, e, s);")]
    [InlineData("src/TrialsOverlay.App/LinkOpener.cs", "var p = ProtectedData.Protect(b, e, s);")]
    [InlineData("src/TrialsOverlay.Core/DataFolder.cs", "var p = ProtectedData.Protect(b, e, s);")]
    [InlineData("src/TrialsOverlay.App/Other.cs", "using static System.Security.Cryptography.ProtectedData;")]
    [InlineData("src/TrialsOverlay.App/Other.cs", "using P = System.Security.Cryptography.ProtectedData;")]
    public void Scanner_FlagsDpapiOutsideDataFolder(string path, string code) => Assert.NotEmpty(SafetyScanner.Violations(path, code));

    // Start with Windows (plan 2026-12-23 keys and background, Task 5): StartupEntry.cs is the one file that may name the registry, exempt
    // from exactly the token Registry.
    const string StartupEntryPath = "src/TrialsOverlay.App/StartupEntry.cs";
    const string StartupEntryCode = "using Microsoft.Win32;\nusing var key = Registry.CurrentUser.OpenSubKey(RunKey, true);\n" +
        "if (key is null) return null;\nvar current = key.GetValue(ValueName) as string;\nkey.SetValue(ValueName, StartupCommand.For(exePath));\n" +
        "key.DeleteValue(ValueName, false);";
    [Fact] public void Scanner_AllowsRegistryInStartupEntry() => Assert.Empty(SafetyScanner.Violations(StartupEntryPath, StartupEntryCode));
    [Fact] public void Scanner_AllowsRegistryInStartupEntry_BackslashPath() =>
        Assert.Empty(SafetyScanner.Violations(StartupEntryPath.Replace('/', (char)92), StartupEntryCode));
    [Theory]
    [InlineData("src/TrialsOverlay.App/App.xaml.cs")]
    [InlineData("src/TrialsOverlay.App/Relauncher.cs")]
    [InlineData("src/TrialsOverlay.Core/StartupCommand.cs")]
    [InlineData("src/TrialsOverlay.App/startupentry.cs")]
    [InlineData("src/TrialsOverlay.App/GeneralPage.xaml")]
    public void Scanner_FlagsRegistryElsewhere(string path) =>
        Assert.Contains(SafetyScanner.Violations(path, StartupEntryCode), v => v.EndsWith("banned token 'Registry'", StringComparison.Ordinal));
    [Theory]
    [InlineData("using (Process.Start(info)) { }")]
    [InlineData("File.Delete(p);")]
    [InlineData("var c = new HttpClient();")]
    public void Scanner_StartupEntryStillFlagsEverythingElse(string code) => Assert.NotEmpty(SafetyScanner.Violations(StartupEntryPath, code));

    // Each exempt type stays in its one file.
    [Theory]
    [InlineData("ServiceClient")]
    [InlineData("LinkOpener")]
    [InlineData("Relauncher")]
    [InlineData("AutoUpdater")]
    [InlineData("StartupEntry")]
    public void Scanner_ExemptTypeStaysInItsFile(string type)
    {
        var own = "src/TrialsOverlay.App/" + type + ".cs";
        Assert.Empty(SafetyScanner.Violations(own, "internal static class " + type + " { }"));
        Assert.NotEmpty(SafetyScanner.Violations(own, "internal static partial class " + type + " { }"));
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", "partial class " + type + " { }"));
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", "class Outer { class @" + type + " { } }"));
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.Core/" + type + ".cs", "record " + type + "(int X);"));
        Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", "var c = new " + type + "(b);"));
    }
    [Fact] public void Scanner_AllowsHttpClientInSender() =>
        Assert.Empty(SafetyScanner.Violations(SenderPath, "using System.Net.Http; var c = new HttpClient();"));
    [Fact] public void Scanner_AllowsHttpClientInSender_BackslashPath() =>
        Assert.Empty(SafetyScanner.Violations(SenderPath.Replace('/', (char)92), "using System.Net.Http; var c = new HttpClient();"));
    [Theory]
    [InlineData("var c = new TcpClient();")]
    [InlineData("var c = new WebClient();")]
    [InlineData("var u = \"x://y\";")]
    public void Scanner_StillFlagsOtherNetworkInSender(string code) => Assert.NotEmpty(SafetyScanner.Violations(SenderPath, code));
    [Theory]
    [InlineData("global using Client = System.Object;")]
    [InlineData("global  using System.IO;")]
    [InlineData("namespace X;\nglobal\tusing Y = Z;")]
    [InlineData("global using System;")]
    [InlineData("global/**/using X = System.String;")]
    [InlineData("global\n#region r\nusing X = System.String;")]
    [InlineData("var s = global::System.String.Empty;")]
    public void Scanner_FlagsGlobalUsing(string code) => Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/G.cs", code));
    [Fact] public void Scanner_AllowsPlainUsingAndWordGlobal() =>
        Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/G.cs", "using System.IO;\nvar globalusing = 1;"));
    [Fact] public void Scanner_SenderExemptionIsNotForCore() =>
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.Core/ServiceClient.cs", "var c = new HttpClient();"));

    // The one reviewed write path: only DataFolder.cs in the App is exempt, and only from four tokens.
    const string DataPath = "src/TrialsOverlay.App/DataFolder.cs";
    const string WriteCode = "var s = new FileStream(p, FileMode.Create, FileAccess.Write, FileShare.None); File.Move(a, b, true); Directory.CreateDirectory(d);";
    [Fact] public void Scanner_AllowsWriteTokensInDataFolder() => Assert.Empty(SafetyScanner.Violations(DataPath, WriteCode));
    [Fact] public void Scanner_AllowsWriteTokensInDataFolder_BackslashPath() => Assert.Empty(SafetyScanner.Violations(DataPath.Replace('/', (char)92), WriteCode));
    [Fact] public void Scanner_FlagsWriteTokensOutsideDataFolder() => Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", WriteCode));
    [Fact] public void Scanner_DataFolderExemptionIsNotForCore() => Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.Core/DataFolder.cs", WriteCode));
    [Theory]
    [InlineData("File.Delete(p);")]
    [InlineData("new StreamWriter(p);")]
    [InlineData("File.WriteAllBytes(p, b);")]
    [InlineData("var c = new HttpClient();")]
    [InlineData("File.Copy(a, b);")]
    [InlineData("var m = FileAccess.ReadWrite;")]
    [InlineData("var m = FileMode.OpenOrCreate;")]
    [InlineData("var m = FileMode.Truncate;")]
    [InlineData("var m = FileMode.Append;")]
    [InlineData("Directory.Move(a, b);")]
    [InlineData("new FileInfo(p).MoveTo(q);")]
    public void Scanner_DataFolderStillFlagsOtherWrites(string code) => Assert.NotEmpty(SafetyScanner.Violations(DataPath, code));

    [Fact] public void Scanner_DataFolderPathIsCaseSensitive() => Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/datafolder.cs", WriteCode));
    [Theory]
    [InlineData("File . Move(a, b);")]
    [InlineData("File./**/Move(a, b);")]
    [InlineData("File // c\n.Move(a, b);")]
    [InlineData("Directory . CreateDirectory(d);")]
    [InlineData("Directory./* x */CreateDirectory(d);")]
    [InlineData("var m = FileMode . Create;")]
    [InlineData("var m = FileAccess/**/.Write;")]
    public void Scanner_FlagsSpacedWriteTokensOutsideDataFolder(string code) => Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", code));
    [Theory]
    [InlineData("using static System.IO.File;")]
    [InlineData("using static System.IO.Directory;")]
    [InlineData("using  static  System . IO . File ;")]
    [InlineData("using static System.IO./**/File;")]
    [InlineData("using F = System.IO.File;")]
    [InlineData("using D=System.IO.Directory;")]
    public void Scanner_FlagsUsingStaticAndAliasEverywhere(string code)
    {
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", code));
        Assert.NotEmpty(SafetyScanner.Violations(DataPath, code));
    }
    // The exempt type stays in one file: no partial in DataFolder.cs, no other type called DataFolder under src/.
    [Fact] public void Scanner_FlagsPartialInDataFolder() =>
        Assert.NotEmpty(SafetyScanner.Violations(DataPath, "internal static partial class DataFolder { }"));
    [Fact] public void Scanner_AllowsPlainDataFolderDeclaration() =>
        Assert.Empty(SafetyScanner.Violations(DataPath, "internal static class DataFolder { }"));
    [Theory]
    [InlineData("internal static class DataFolder { }")]
    [InlineData("partial class DataFolder { }")]
    [InlineData("struct DataFolder { }")]
    [InlineData("record DataFolder(int X);")]
    [InlineData("record struct DataFolder(int X);")]
    [InlineData("interface DataFolder { }")]
    [InlineData("enum DataFolder { A }")]
    [InlineData("class /**/ DataFolder { }")]
    [InlineData("class @DataFolder { }")]
    [InlineData("static class\n  DataFolder { }")]
    [InlineData("class Outer { class DataFolder { } }")]
    [InlineData("class@DataFolder { }")]
    [InlineData("record@DataFolder(int X);")]
    [InlineData("struct/**/@DataFolder { }")]
    public void Scanner_FlagsDataFolderTypeOutsideItsFile(string code) =>
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", code));
    [Fact] public void Scanner_AllowsUsingDataFolderElsewhere() =>
        Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", "var e = DataFolder.Save(t); // see the DataFolder class"));

    // Streams opened through a dialog are tied to DataFolder as well: OpenFile( is banned elsewhere.
    [Theory]
    [InlineData("using var s = dialog.OpenFile();")]
    [InlineData("var s = d.OpenFile /**/ ();")]
    [InlineData("var s = d.OpenFile\n();")]
    [InlineData("var s = d.@OpenFile();")]
    public void Scanner_FlagsOpenFileOutsideDataFolder(string code)
    {
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", code));
        Assert.Empty(SafetyScanner.Violations(DataPath, code));
    }
    [Fact] public void Scanner_AllowsOpenFileDialogTypeName() =>
        Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", "var d = new OpenFileDialog();"));

    // WPF's new Cursor(Stream) copies the stream to %TEMP%: no file under src/ may construct a Cursor, CursorFactory.cs
    // included (it builds the cursors through CursorInteropHelper.Create). AssemblyGuard bans the Stream overloads everywhere.
    [Theory]
    [InlineData("var c = new Cursor(stream);")]
    [InlineData("var c = new  System.Windows.Input.Cursor (s, true);")]
    [InlineData("var c = new Cursor/**/(x);")]
    public void Scanner_FlagsWpfCursorConstructor(string code) =>
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", code));
    [Theory]
    [InlineData("var c = new Cursor(path);")]
    [InlineData("var c = new System . Windows . Input . Cursor /* x */ (path, true);")]
    [InlineData("var c = new @Cursor(path);")]
    public void Scanner_BansCursorConstructorInCursorFactory(string code) =>
        Assert.Contains(SafetyScanner.Violations("src/TrialsOverlay.App/CursorFactory.cs", code), v => v.Contains("'new Cursor('", StringComparison.Ordinal));
    [Fact] public void Scanner_IgnoresCursorSetAndCanvas()
    {
        Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", "var s = new CursorSet(a, b);"));
        Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", "var c = new CursorCanvas(1, 2, 3, 4);"));
    }

    // Verbatim identifiers (@File, @Move, ...) are spelled differently but bind to the same members.
    [Theory]
    [InlineData("@File.@Move(a, b);")]
    [InlineData("File.@Move(a, b);")]
    [InlineData("@File.Move(a, b);")]
    [InlineData("@Directory.@CreateDirectory(d);")]
    [InlineData("Directory.@CreateDirectory(d);")]
    [InlineData("var m = @FileMode.@Create;")]
    [InlineData("var a = @FileAccess.@Write;")]
    [InlineData("@File . /**/ @Move(a, b);")]
    [InlineData("File.@Delete(p);")]
    [InlineData("else@File . Move(a, b);")]
    [InlineData("return@Directory . CreateDirectory(d);")]
    [InlineData("return@FileMode . Create;")]
    [InlineData("return@FileAccess /**/ . Write;")]
    public void Scanner_FlagsVerbatimSpellingsOutsideDataFolder(string code) =>
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", code));
    [Fact] public void Scanner_AllowsVerbatimSpellingsOfTheExemptTokensInDataFolder() =>
        Assert.Empty(SafetyScanner.Violations(DataPath, "@File.@Move(a, b); @Directory.@CreateDirectory(d); var m = @FileMode.@Create; var a = @FileAccess.@Write;"));
    [Fact] public void Scanner_StillFlagsVerbatimDeleteInDataFolder() =>
        Assert.NotEmpty(SafetyScanner.Violations(DataPath, "File.@Delete(p);"));

    // A namespace alias of System.IO (or of System) hides File/Directory from the text tokens.
    [Theory]
    [InlineData("using X = System.IO;")]
    [InlineData("using X=System.IO;")]
    [InlineData("using X /**/ = System . IO ;")]
    [InlineData("using @X = System.IO;")]
    [InlineData("using IO = System.IO\n;")]
    [InlineData("using S = System;")]
    [InlineData("using S/**/=/**/System/**/;")]
    public void Scanner_FlagsNamespaceAliasEverywhere(string code)
    {
        Assert.NotEmpty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", code));
        Assert.NotEmpty(SafetyScanner.Violations(DataPath, code));
    }
    [Theory]
    [InlineData("using System;")]
    [InlineData("using System.IO;")]
    [InlineData("using T = System.Text;")]
    [InlineData("using L = System.Collections.Generic.List<int>;")]
    public void Scanner_AllowsOtherUsings(string code) =>
        Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", code));

    [Fact] public void Scanner_AllowsPlainSystemIoUsing() => Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/Other.cs", "using System.IO;"));

    // Nothing under src/ may take focus, flash or sit on top of the game, except the overlay (topmost by design).
    static readonly System.Text.RegularExpressions.Regex ActivateCall = new(@"\bActivate(?:\s|/\*[\s\S]*?\*/)*\(", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    [Fact] public void SourceTree_NothingActivatesOrFlashes()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var files = Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .ToList();
        Assert.NotEmpty(files);
        var overlay = new[] { "OverlayWindow.xaml", "OverlayWindow.xaml.cs" };
        var bad = new List<string>();
        foreach (var f in files)
        {
            var text = File.ReadAllText(f);
            // The overlay is topmost and shows without activation by design: exempt from those two words only.
            var isOverlay = overlay.Contains(Path.GetFileName(f), StringComparer.Ordinal);
            if (ActivateCall.IsMatch(text) || text.Contains("FlashWindow", StringComparison.Ordinal)
                || (!isOverlay && (text.Contains("ShowActivated", StringComparison.Ordinal) || text.Contains("Topmost", StringComparison.OrdinalIgnoreCase))))
                bad.Add(Path.GetRelativePath(RepoRoot(), f));
        }
        Assert.True(bad.Count == 0, "Activate(, FlashWindow, ShowActivated or Topmost outside the overlay: " + string.Join(", ", bad));
        Assert.Contains(files, f => Path.GetFileName(f) == "OverlayWindow.xaml");
    }

    [Theory]
    [InlineData("w.Activate();")]
    [InlineData("Activate ();")]
    [InlineData("w.Activate/**/();")]
    public void ActivateRegex_MatchesBareAndQualifiedCalls(string code) => Assert.Matches(ActivateCall, code);
    [Theory]
    [InlineData("new Activator()")]
    [InlineData("Deactivate();")]
    [InlineData("OnActivated(e);")]
    public void ActivateRegex_IgnoresOtherNames(string code) => Assert.DoesNotMatch(ActivateCall, code);

    // tools/prepare-assets.ps1 copies only the art the app can request, as an explicit list (spec "prepare-assets").
    static string ArtListInScript(out string fullScript)
    {
        fullScript = File.ReadAllText(Path.Combine(RepoRoot(), "tools", "prepare-assets.ps1"));
        var start = fullScript.IndexOf("$artNames = @(", StringComparison.Ordinal);
        Assert.True(start >= 0, "prepare-assets.ps1 has no explicit $artNames list");
        var end = fullScript.IndexOf("\n)", start, StringComparison.Ordinal);
        Assert.True(end > start);
        return fullScript[start..end];
    }

    static IEnumerable<string> RequestableArtNames()
    {
        foreach (var f in typeof(ArtNames).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            if (f.IsLiteral && f.GetRawConstantValue() is string constant) yield return constant;
        var entries = (string[])typeof(TrialCatalog).GetField("Entries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        foreach (var entry in entries)
            if (ArtNames.Photo(entry[..entry.IndexOf(' ')]) is { } photo) yield return photo;
        // Release 1.3.0, a reviewed extension (spec D): every avatar the stats site serves, player_icon_00 to player_icon_76.
        for (var icon = ArtNames.PlayerIconFirst; icon <= ArtNames.PlayerIconLast; icon++) yield return ArtNames.PlayerIcon(icon);
    }

    // PowerShell rejects a trailing comma before the closing parenthesis (MissingExpressionAfterToken).
    [Fact] public void PrepareAssets_ListHasNoTrailingComma() =>
        Assert.False(ArtListInScript(out _).TrimEnd().EndsWith(",", StringComparison.Ordinal), "trailing comma before the closing ) of $artNames");

    [Fact] public void PrepareAssets_ListsEveryRequestableArtName()
    {
        var list = ArtListInScript(out _);
        var names = RequestableArtNames().Distinct().ToList();
        Assert.True(names.Count > 60, "expected the constants plus the trial photos");
        var missing = names.Where(n => !list.Contains("'" + n + "'", StringComparison.Ordinal)).ToList();
        Assert.True(missing.Count == 0, "missing from prepare-assets.ps1: " + string.Join(", ", missing));
    }

    [Fact] public void PrepareAssets_PlayerIconsAreExactlyTheTwoDigitRange()
    {
        var listed = System.Text.RegularExpressions.Regex.Matches(ArtListInScript(out _), "'(player_icon_[^']*)'").Select(m => m.Groups[1].Value).ToList();
        var expected = Enumerable.Range(0, 77).Select(i => "player_icon_" + i.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(expected, listed);
        Assert.Equal((0, 76), (ArtNames.PlayerIconFirst, ArtNames.PlayerIconLast));
        Assert.Equal("avatar_generic", ArtNames.PlayerIcon(ArtNames.PlayerIconLast + 1));
    }

    [Fact] public void PrepareAssets_ListsEachNameOnce()
    {
        var listed = System.Text.RegularExpressions.Regex.Matches(ArtListInScript(out _), "'([^']+)'").Select(m => m.Groups[1].Value).ToList();
        Assert.Empty(listed.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    [Fact] public void PrepareAssets_ListsNothingTheAppCannotRequestAndNoMurkoffLogo()
    {
        var list = ArtListInScript(out var script);
        var listed = System.Text.RegularExpressions.Regex.Matches(list, "'([^']+)'").Select(m => m.Groups[1].Value).ToList();
        Assert.Empty(listed.Except(RequestableArtNames()));
        foreach (var logo in new[] { "paper_note", "item_stamp", "murkoff_stamp" })
        {
            Assert.DoesNotContain("'" + logo + "'", list);
            Assert.Contains("'" + logo + "'", script); // the second safety net stays
        }
        Assert.Contains("assets/art", script);
        Assert.DoesNotContain("Remove-Item", script); // the script only copies into assets/; the exe and server.txt are never touched
    }

    // The bundled release notes (spec goal 8): exactly notes/updates.json goes to assets/notes, after the locale files; nothing
    // else from notes/ (no listing, no wildcard), and the script says how many it copied.
    [Fact] public void PrepareAssets_CopiesTheReleaseNotes()
    {
        ArtListInScript(out var script);
        Assert.Contains("$notesSrc = Join-Path $root 'notes/updates.json'", script);
        Assert.Contains("$notesDst = Join-Path $Publish 'assets/notes'", script);
        Assert.Contains("Copy-Item -LiteralPath $notesSrc -Destination $notesDst -Force", script);
        Assert.Contains("Write-Host \"notes: 1 -> $notesDst\"", script);
        Assert.Matches(@"New-Item -ItemType Directory -Force -Path [^\r\n]*\$notesDst", script);
        var mentions = System.Text.RegularExpressions.Regex.Matches(script, "'[^'\\r\\n]*notes[^'\\r\\n]*'", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            .Select(m => m.Value).Distinct().OrderBy(m => m, StringComparer.Ordinal);
        Assert.Equal(new[] { "'assets/notes'", "'notes/updates.json'" }, mentions);
        Assert.DoesNotMatch(new System.Text.RegularExpressions.Regex(@"(Get-ChildItem|Copy-Item)[^\r\n]*\$notes(Src|Dst)?[^\r\n]*(\*|-Recurse|-Filter)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase), script);
        Assert.True(script.IndexOf("$notesSrc -Destination", StringComparison.Ordinal) > script.IndexOf("-Destination $localeDst", StringComparison.Ordinal),
            "the notes are copied after the locale files");
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "notes", "updates.json")));
    }

    [Fact] public void SourceTree_HasNoViolations()
    {
        var root = RepoRoot();
        var src = Path.Combine(root, "src");
        // bin/obj are skipped only directly under a project folder (src/<project>/bin), not at any depth.
        bool IsBuildOutput(string f)
        {
            var parts = Path.GetRelativePath(src, f).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return parts.Length > 2 && parts[1] is "bin" or "obj";
        }
        var allSrc = Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories).Where(f => !IsBuildOutput(f)).ToList();
        var files = allSrc.Where(SafetyScanner.IsScannedFile).ToList();
        var disallowedTypes = allSrc.Where(f => !SafetyScanner.IsAllowedSourceFile(f))
            .Select(f => $"{Path.GetRelativePath(root, f)}: file type is not allowed under src/").ToList();
        // The root Directory.Build.props is allowed (and scanned); other build-config files must not exist.
        var rootFiles = Directory.EnumerateFiles(root).Select(f => Path.GetRelativePath(root, f)).ToList();
        files.Add(Path.Combine(root, "Directory.Build.props"));
        var csFiles = files.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).ToList();
        var violations = files.SelectMany(f => SafetyScanner.Violations(Path.GetRelativePath(root, f), File.ReadAllText(f))).ToList();
        violations.AddRange(allSrc.Concat(rootFiles.Select(f => Path.Combine(root, f)))
            .Select(f => SafetyScanner.ForbiddenFile(Path.GetRelativePath(root, f))).OfType<string>());
        violations.AddRange(disallowedTypes);
        Assert.NotEmpty(csFiles);
        Assert.Contains(csFiles, f => Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/') == "src/TrialsOverlay.App/Native.cs");
        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Theory]
    [InlineData("[DllImportAttribute(\"kernel32.dll\")] static extern IntPtr Thing();")]
    [InlineData("using DI = System.Runtime.InteropServices.DllImportAttribute;\n[DI(\"kernel32.dll\")] static extern IntPtr Thing();")]
    [InlineData("[System.Runtime.InteropServices.DllImport(\"kernel32.dll\")] static extern IntPtr Thing();")]
    public void Scanner_FlagsImportSpellingBypasses(string code) => Assert.NotEmpty(SafetyScanner.Violations("N.cs", code));

    [Theory]
    [InlineData("const string E = \"ShowWindow\"; [DllImport(\"user32.dll\", EntryPoint = E)] static extern bool GetForegroundWindow(nint h, int c);")]
    [InlineData("[DllImport(\"user32.dll\", EntryPoint = nameof(ShowWindow))] static extern bool GetForegroundWindow(nint h, int c);")]
    [InlineData("[DllImport(\"user32.dll\", EntryPoint = \"Show\" + \"Window\")] static extern bool GetForegroundWindow(nint h, int c);")]
    public void Scanner_FlagsNonLiteralEntryPoint(string code) => Assert.NotEmpty(SafetyScanner.Violations("N.cs", code));

    [Theory]
    [InlineData("new HttpMessageInvoker(h)")]
    [InlineData("using var s = new SocketsHttpHandler();")]
    [InlineData("var w = new ClientWebSocket();")]
    [InlineData("new SmtpClient()")]
    [InlineData("new Ping().Send(a)")]
    [InlineData("Dns.GetHostEntry(h)")]
    [InlineData("using System.Net;")]
    public void Scanner_FlagsNetworkApis(string code) => Assert.NotEmpty(SafetyScanner.Violations("N.cs", code));

    [Theory]
    [InlineData("File.Create(p)")]
    [InlineData("File.AppendAllText(p, t)")]
    [InlineData("File.OpenWrite(p)")]
    [InlineData("File.Replace(a, b, c)")]
    [InlineData("File.SetAttributes(p, a)")]
    [InlineData("new StreamWriter(p)")]
    [InlineData("Directory.Move(a, b)")]
    [InlineData("new FileStream(p, FileMode.OpenOrCreate)")]
    [InlineData("new FileStream(p, FileMode.Truncate)")]
    [InlineData("info.MoveTo(p)")]
    [InlineData("info.Delete()")]
    [InlineData("info.CreateText()")]
    [InlineData("info.AppendText()")]
    [InlineData("info.OpenWrite()")]
    public void Scanner_FlagsFileWrites(string code) => Assert.NotEmpty(SafetyScanner.Violations("N.cs", code));

    [Theory]
    [InlineData("var p = new Process();")]
    [InlineData("var i = new ProcessStartInfo(\"x\");")]
    [InlineData("NativeLibrary.Load(\"x\");")]
    [InlineData("Marshal.GetDelegateForFunctionPointer<T>(p);")]
    [InlineData("delegate* unmanaged<int> f;")]
    [InlineData("GetProcAddress(m, n)")]
    [InlineData("SendKeys.Send(\"a\");")]
    [InlineData("Type.GetTypeFromProgID(\"x\")")]
    [InlineData("Type.GetTypeFromCLSID(g)")]
    [InlineData("[ComImport] interface I {}")]
    public void Scanner_FlagsProcessAndNativeApis(string code) => Assert.NotEmpty(SafetyScanner.Violations("N.cs", code));

    [Fact] public void Scanner_AllowsFileStreamRead() =>
        Assert.Empty(SafetyScanner.Violations("N.cs", "using var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);"));

    [Theory]
    [InlineData("<PackageReference Include=\"X\" />")]
    [InlineData("<packagereference Include=\"X\" />")]
    [InlineData("<GlobalPackageReference Include=\"X\" />")]
    public void Scanner_FlagsPackageReferences(string code) => Assert.NotEmpty(SafetyScanner.Violations("A.csproj", code));

    [Theory]
    [InlineData("[DllImport(\"user32.dll\")] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool GetWindowRect(nint h, out Rect r);")]
    [InlineData("[DllImport(\"user32.dll\")] public static unsafe extern bool GetWindowRect(nint h, Rect* r);")]
    public void Scanner_AllowsRealisticAllowlistedImports(string code) => Assert.Empty(SafetyScanner.Violations("N.cs", code));

    [Theory]
    [InlineData("N.cs", "[\\u0044llImport(\"kernel32.dll\")] static extern IntPtr Thing();")]
    [InlineData("N.cs", "File.\\u0057riteAllText(p, t);")]
    [InlineData("N.cs", "var s = \"\\u0041\";")]
    [InlineData("N.cs", "var s = \"\\U0001F600\";")]
    [InlineData("N.cs", "if (text[0] == '\\uFEFF') text = text[1..];")]
    public void Scanner_FlagsUnicodeEscapesInCs(string file, string code) => Assert.NotEmpty(SafetyScanner.Violations(file, code));

    [Fact] public void Scanner_AllowsLiteralNonAsciiCharacters() =>
        Assert.Empty(SafetyScanner.Violations("N.cs", "var a = \"Süre: \"; var b = \" · \"; var c = \"Çıkış\";"));

    [Fact] public void Scanner_FlagsBindToMoniker() =>
        Assert.NotEmpty(SafetyScanner.Violations("N.cs", "Marshal.BindToMoniker(\"x\");"));

    [Theory]
    [InlineData("delegate*unmanaged<int> f;")]
    [InlineData("delegate * unmanaged[Stdcall]<int, void> f;")]
    [InlineData("delegate*<int, void> f;")]
    public void Scanner_FlagsFunctionPointers(string code) => Assert.NotEmpty(SafetyScanner.Violations("N.cs", code));

    [Fact] public void Scanner_AllowsPlainDelegateKeyword() =>
        Assert.Empty(SafetyScanner.Violations("N.cs", "Func<int> f = delegate { return 1; };"));

    static string P(string body) => "<Project Sdk=\"Microsoft.NET.Sdk\">" + body + "</Project>";
    const string AppCsproj = "src/TrialsOverlay.App/TrialsOverlay.App.csproj";

    const string AppIconProperty = @"<ApplicationIcon>..\..\assets\app.ico</ApplicationIcon>";
    const string CoreCsprojPath = "src/TrialsOverlay.Core/TrialsOverlay.Core.csproj";

    [Fact]
    public void Scanner_AllowsAppIcon()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "src", "TrialsOverlay.App", "TrialsOverlay.App.csproj"));
        Assert.Empty(SafetyScanner.Violations(AppCsproj, text));
        Assert.Empty(SafetyScanner.Violations(AppCsproj, P("<PropertyGroup>" + AppIconProperty + "</PropertyGroup>")));
    }

    [Theory]
    [InlineData(@"..\..\assets\other.ico")]
    [InlineData(@"..\..\..\app.ico")]
    [InlineData(@"$(Icon)")]
    [InlineData(@"C:\app.ico")]
    [InlineData(@"app.ico")]
    [InlineData(@"..\..\assets\app.ico;x")]
    [InlineData(@"..\..\assets\APP.ico")]
    [InlineData(@"..\..\assets\app.ico ")]
    public void Scanner_FlagsOtherIcons(string value)
    {
        var body = P("<PropertyGroup><ApplicationIcon>" + value + "</ApplicationIcon></PropertyGroup>");
        Assert.NotEmpty(SafetyScanner.Violations(AppCsproj, body));
    }

    [Fact]
    public void Scanner_FlagsAppIconOutsideTheApp() =>
        Assert.NotEmpty(SafetyScanner.Violations(CoreCsprojPath, P("<PropertyGroup>" + AppIconProperty + "</PropertyGroup>")));

    [Theory]
    [InlineData("<ItemGroup><Reference Include=\"x.dll\" /></ItemGroup>")]
    [InlineData("<ItemGroup><REFERENCE Include=\"x.dll\" /></ItemGroup>")]
    [InlineData("<Import Project=\"../x.targets\" />")]
    [InlineData("<ImportGroup Condition=\"true\" />")]
    [InlineData("<Sdk Name=\"Evil.Sdk\" />")]
    [InlineData("<Target Name=\"X\"><Exec Command=\"calc\" /></Target>")]
    [InlineData("<UsingTask TaskName=\"X\" AssemblyFile=\"x.dll\" />")]
    [InlineData("<PropertyGroup><PostBuildEvent>calc</PostBuildEvent></PropertyGroup>")]
    [InlineData("<PropertyGroup><CustomBeforeMicrosoftCommonTargets>x.targets</CustomBeforeMicrosoftCommonTargets></PropertyGroup>")]
    [InlineData("<PropertyGroup Condition=\"true\"><TargetFramework>net8.0</TargetFramework></PropertyGroup>")]
    [InlineData("<PropertyGroup><TargetFramework Condition=\"true\">net8.0</TargetFramework></PropertyGroup>")]
    [InlineData("<PropertyGroup><AssemblyName>$(Evil)</AssemblyName></PropertyGroup>")]
    [InlineData("<ItemGroup><Compile Include=\"..\\..\\tests\\X.cs\" /></ItemGroup>")]
    [InlineData("<ItemGroup><None Include=\"x\" /></ItemGroup>")]
    [InlineData("<ItemGroup><Using Include=\"X\" Condition=\"true\" /></ItemGroup>")]
    public void Scanner_FlagsMsBuildConstructs(string body) => Assert.NotEmpty(SafetyScanner.Violations(AppCsproj, P(body)));

    [Theory]
    [InlineData("<Project Sdk=\"Evil.Sdk/1.0\"></Project>")]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk\" xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\"></Project>")]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk\" Foo=\"1\"></Project>")]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk\">")]
    [InlineData("<Import Project=\"x.targets\" />")]
    [InlineData("<!DOCTYPE Project [<!ENTITY x \"y\">]><Project Sdk=\"Microsoft.NET.Sdk\"></Project>")]
    public void Scanner_FlagsBadProjectRoots(string xml) => Assert.NotEmpty(SafetyScanner.Violations(AppCsproj, xml));

    [Fact] public void Scanner_FlagsMsBuildConstructsInTargets() =>
        Assert.NotEmpty(SafetyScanner.Violations("Directory.Build.targets", "<Project><Import Project=\"x.targets\" /></Project>"));

    [Fact] public void Scanner_AllowsDirectoryBuildProps() =>
        Assert.Empty(SafetyScanner.Violations("Directory.Build.props",
            "<Project><PropertyGroup><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings><TreatWarningsAsErrors>true</TreatWarningsAsErrors><LangVersion>latest</LangVersion></PropertyGroup></Project>"));

    [Fact] public void Scanner_AllowsTask5AppProject() =>
        Assert.Empty(SafetyScanner.Violations(AppCsproj, """
            <Project Sdk="Microsoft.NET.Sdk">

              <PropertyGroup>
                <OutputType>WinExe</OutputType>
                <TargetFramework>net8.0-windows</TargetFramework>
                <UseWPF>true</UseWPF>
                <UseWindowsForms>true</UseWindowsForms>
                <AssemblyName>TrialsOverlay</AssemblyName>
                <RootNamespace>TrialsOverlay.App</RootNamespace>
                <ApplicationManifest>app.manifest</ApplicationManifest>
                <NoWarn>$(NoWarn);WFAC010</NoWarn>
              </PropertyGroup>

              <ItemGroup>
                <Using Remove="System.Windows.Forms" />
                <Using Remove="System.Drawing" />
              </ItemGroup>

              <ItemGroup>
                <ProjectReference Include="..\TrialsOverlay.Core\TrialsOverlay.Core.csproj" />
              </ItemGroup>

            </Project>
            """));

    [Fact] public void Scanner_AllowsCoreProjectWithInternalsVisibleTo() =>
        Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.Core/TrialsOverlay.Core.csproj",
            P("<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup><ItemGroup><InternalsVisibleTo Include=\"TrialsOverlay.Core.Tests\" /></ItemGroup>")));

    [Fact] public void Scanner_AllowsProjectReferenceInsideSrc() =>
        Assert.Empty(SafetyScanner.Violations(AppCsproj, P("<ItemGroup><ProjectReference Include=\"..\\TrialsOverlay.Core\\TrialsOverlay.Core.csproj\" /></ItemGroup>")));

    [Theory]
    [InlineData("..\\..\\tests\\X\\X.csproj")]
    [InlineData("../../../outside/X.csproj")]
    [InlineData("$(Elsewhere)/X.csproj")]
    public void Scanner_FlagsProjectReferenceOutsideSrc(string include) =>
        Assert.NotEmpty(SafetyScanner.Violations(AppCsproj, P($"<ItemGroup><ProjectReference Include=\"{include}\" /></ItemGroup>")));

    [Theory]
    [InlineData("""<ItemGroup><ProjectReference Include="C:\evil\Rooted.csproj" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><ProjectReference Include="/evil/X.csproj" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><ProjectReference Include="\\server\share\X.csproj" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><ProjectReference Include='..\..\tests\X\X.csproj' /></ItemGroup>""")]
    [InlineData("""<ItemGroup><ProjectReference Label=">" Include="..\..\tests\X\X.csproj" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><ProjectReference Include="%2E%2E\%2E%2E\tests\X\X.csproj" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><ProjectReference Include="..\X.csproj" Condition="true" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><Compile Include="..\..\x.cs" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><Analyzer Include="x.dll" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><PackageReference Include="X" /></ItemGroup>""")]
    [InlineData("""<Target Name="X"><Exec Command="x" /></Target>""")]
    [InlineData("""<PropertyGroup Condition="true"><TargetFramework>net8.0</TargetFramework></PropertyGroup>""")]
    [InlineData("""<PropertyGroup Label="x"><TargetFramework>net8.0</TargetFramework></PropertyGroup>""")]
    [InlineData("""<ItemGroup Condition="true"><Using Remove="System.Drawing" /></ItemGroup>""")]
    [InlineData("""<PropertyGroup><PreBuildEvent>x</PreBuildEvent></PropertyGroup>""")]
    [InlineData("""<PropertyGroup><ApplicationManifest>..\..\x.manifest</ApplicationManifest></PropertyGroup>""")]
    [InlineData("""<PropertyGroup><NoWarn>$(Evil);X</NoWarn></PropertyGroup>""")]
    [InlineData("""<PropertyGroup><AssemblyName>a b</AssemblyName></PropertyGroup>""")]
    [InlineData("""<ItemGroup><Using Include="A" Remove="B" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><Using /></ItemGroup>""")]
    [InlineData("""<ItemGroup><Using Remove="A;B" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><InternalsVisibleTo Include="A" Condition="true" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><InternalsVisibleTo Include="$(X)" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><InternalsVisibleTo Include="A, PublicKey=00" /></ItemGroup>""")]
    public void Scanner_FlagsProjectFileProbes(string body) => Assert.NotEmpty(SafetyScanner.Violations(AppCsproj, P(body)));

    [Theory]
    [InlineData("""<Project Sdk='Evil.Sdk/1.0.0'></Project>""")]
    [InlineData("""<Project></Project>""")]
    [InlineData("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework></Project>""")]
    [InlineData("""<!DOCTYPE Project [<!ENTITY x "y">]><Project Sdk="Microsoft.NET.Sdk"></Project>""")]
    [InlineData("not xml at all")]
    [InlineData("")]
    public void Scanner_FlagsBadCsprojDocuments(string xml) => Assert.NotEmpty(SafetyScanner.Violations(AppCsproj, xml));

    [Fact] public void Scanner_FlagsSdkAttributeOnProps() =>
        Assert.NotEmpty(SafetyScanner.Violations("Directory.Build.props", """<Project Sdk="Microsoft.NET.Sdk"></Project>"""));

    [Fact] public void Scanner_AllowsRealCoreProjectAndRootProps()
    {
        var root = RepoRoot();
        Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.Core/TrialsOverlay.Core.csproj",
            File.ReadAllText(Path.Combine(root, "src", "TrialsOverlay.Core", "TrialsOverlay.Core.csproj"))));
        Assert.Empty(SafetyScanner.Violations("Directory.Build.props", File.ReadAllText(Path.Combine(root, "Directory.Build.props"))));
    }

    [Theory]
    [InlineData("src/App/App.csproj.user")]
    [InlineData("src/App/x.rsp")]
    [InlineData("src/Directory.Build.props")]
    [InlineData("src/App/Directory.Build.targets")]
    [InlineData("src/Directory.Packages.props")]
    [InlineData("src/Directory.Solution.props")]
    [InlineData("src/Directory.Solution.targets")]
    [InlineData("src/NuGet.config")]
    [InlineData("src/global.json")]
    [InlineData("Directory.Solution.props")]
    [InlineData("Directory.Solution.targets")]
    [InlineData("before.TrialsOverlay.sln.targets")]
    [InlineData("AFTER.TrialsOverlay.SLN.TARGETS")]
    [InlineData("Directory.Build.targets")]
    [InlineData("Directory.Packages.props")]
    [InlineData("Directory.Build.rsp")]
    [InlineData("global.json")]
    public void ForbiddenFile_FlagsBuildConfigFiles(string path) => Assert.NotNull(SafetyScanner.ForbiddenFile(path));

    [Theory]
    [InlineData("Directory.Build.props")]
    [InlineData("src/TrialsOverlay.Core/LogParser.cs")]
    [InlineData("tests/X/global.json")]
    public void ForbiddenFile_AllowsOrdinaryFiles(string path) => Assert.Null(SafetyScanner.ForbiddenFile(path));

    [Theory]
    [InlineData("delegate/**/*unmanaged<int> f;")]
    [InlineData("delegate // c\n * unmanaged<int> f;")]
    [InlineData("delegate/* a */ /* b */*<int, void> f;")]
    public void Scanner_FlagsFunctionPointersHiddenByComments(string code) => Assert.NotEmpty(SafetyScanner.Violations("N.cs", code));

    [Fact] public void Scanner_FlagsZeroWidthJoinerInIdentifier() =>
        Assert.NotEmpty(SafetyScanner.Violations("N.cs", "File.Wri\u200DteAllText(p, t);"));

    [Fact] public void Scanner_FlagsZeroWidthSpace() =>
        Assert.NotEmpty(SafetyScanner.Violations("N.cs", "var a\u200B = 1;"));

    [Fact] public void Scanner_FlagsBidiOverrideInComment() =>
        Assert.NotEmpty(SafetyScanner.Violations("N.cs", "// harmless \u202E comment\nvar a = 1;"));
    [Theory]
    [InlineData("""<Window xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"><x:Code>void F() {}</x:Code></Window>""")]
    [InlineData("""<Window xmlns:x="a"><X:CODE/></Window>""")]
    [InlineData("""<Window><Window.Resources><ObjectDataProvider ObjectType="{x:Type sys:Environment}" /></Window.Resources></Window>""")]
    [InlineData("""<Window><objectdataprovider/></Window>""")]
    [InlineData("""<Window><Border Tag="{x:Static local:XamlReader.Parse}"/></Window>""")]
    [InlineData("""<Window><ObjectDataProvider x:FactoryMethod="Get"/></Window>""")]
    [InlineData("""<Window><Border methodname="Start"/></Window>""")]
    [InlineData("""<Window><Border Tag="System.Diagnostics.Process.Start"/></Window>""")]
    [InlineData("<Window><Border Tag=\"" + "\u005Cu0041" + "\"/></Window>")]
    [InlineData("<Window><Border Tag=\"a\u200Db\"/></Window>")]
    public void Scanner_FlagsXamlRisks(string xaml) => Assert.NotEmpty(SafetyScanner.Violations("src/App/W.xaml", xaml));

    [Fact] public void Scanner_AllowsPlainXaml() =>
        Assert.Empty(SafetyScanner.Violations("src/App/W.xaml", """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Border><StackPanel/></Border></Window>"""));

    [Theory]
    [InlineData("src/TrialsOverlay.App/App.xaml")]
    [InlineData("src/TrialsOverlay.App/OverlayWindow.XAML")]
    [InlineData("src/TrialsOverlay.Core/LogParser.cs")]
    [InlineData("src/A/A.csproj")]
    public void SourceTreeScan_IncludesFile(string path) => Assert.True(SafetyScanner.IsScannedFile(path));

    [Fact] public void SourceTreeScan_ExcludesOtherFiles() => Assert.False(SafetyScanner.IsScannedFile("src/A/readme.txt"));

    static bool Has(IReadOnlyList<string> v, string text) => v.Any(s => s.Contains(text, StringComparison.Ordinal));

    [Theory]
    [InlineData("""..\TrialsOverlay.Helpers\TrialsOverlay.Helpers.fsproj""")]
    [InlineData("""..\Tools\Build.proj""")]
    [InlineData("""obj\Evil\Evil.csproj""")]
    [InlineData("""..\TrialsOverlay.Third\TrialsOverlay.Third.csproj""")]
    [InlineData("""..\TrialsOverlay.App\TrialsOverlay.App.csproj""")]
    public void Scanner_FlagsProjectReferenceThatIsNotCore(string include)
    {
        var v = SafetyScanner.Violations(AppCsproj, P($"""<ItemGroup><ProjectReference Include="{include}" /></ItemGroup>"""));
        Assert.Single(v);
        Assert.True(Has(v, "must resolve to exactly src/TrialsOverlay.Core/TrialsOverlay.Core.csproj"), string.Join("|", v));
    }

    [Fact] public void Scanner_AllowsProjectReferenceToCoreOnly() =>
        Assert.Empty(SafetyScanner.Violations(AppCsproj, P("""<ItemGroup><ProjectReference Include="..\TrialsOverlay.Core\TrialsOverlay.Core.csproj" /></ItemGroup>""")));

    [Theory]
    [InlineData("src/App/Lib.fs")]
    [InlineData("src/App/Lib.fsproj")]
    [InlineData("src/App/Lib.vb")]
    [InlineData("src/App/Build.proj")]
    [InlineData("src/App/x.dll")]
    [InlineData("src/App/Strings.resx")]
    [InlineData("src/App/runtimeconfig.template.json")]
    [InlineData("src/App/Extra.props")]
    [InlineData("src/App/noextension")]
    public void SourceFileRule_FlagsOtherFileTypes(string path) => Assert.False(SafetyScanner.IsAllowedSourceFile(path));

    [Theory]
    [InlineData("src/App/A.cs")]
    [InlineData("src/App/A.CS")]
    [InlineData("src/App/W.xaml")]
    [InlineData("src/App/App.csproj")]
    [InlineData("src/App/app.manifest")]
    public void SourceFileRule_AllowsExpectedFileTypes(string path) => Assert.True(SafetyScanner.IsAllowedSourceFile(path));

    [Theory]
    [InlineData("""<Image Source="https://example.invalid/a.png"/>""", "('://')")]
    [InlineData("""<XmlDataProvider Source="http://example.invalid/x"/>""", "('://')")]
    [InlineData("""<Frame Source="ftp://example.invalid/"/>""", "('://')")]
    [InlineData("""<Image.Source>https://example.invalid/a.png</Image.Source>""", "('://')")]
    [InlineData("""<Image Source="\\203.0.113.5\share\x.png"/>""", "UNC path")]
    [InlineData("""<Image Source='  \\203.0.113.5\share\x.png'/>""", "UNC path")]
    [InlineData("""<Image.Source>\\203.0.113.5\share\x.png</Image.Source>""", "UNC path")]
    public void Scanner_FlagsXamlNetworkSources(string element, string rule)
    {
        var v = SafetyScanner.Violations("src/App/W.xaml", $"""<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">{element}</Window>""");
        Assert.Single(v);
        Assert.True(Has(v, rule), string.Join("|", v));
    }

    [Fact] public void Scanner_AllowsXamlNamespaceUrisOnly() =>
        Assert.Empty(SafetyScanner.Violations("src/App/W.xaml",
            """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"><Border/></Window>"""));

    [Fact] public void Scanner_AllowsXamlPackApplicationUri() =>
        Assert.Empty(SafetyScanner.Violations("src/App/W.xaml",
            """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><Image Source="pack://application:,,,/a.png"/></Window>"""));

    [Fact] public void Scanner_AllowsRealXamlFiles()
    {
        var dir = Path.Combine(RepoRoot(), "src", "TrialsOverlay.App");
        foreach (var name in new[] { "App.xaml", "OverlayWindow.xaml" })
            Assert.Empty(SafetyScanner.Violations("src/TrialsOverlay.App/" + name, File.ReadAllText(Path.Combine(dir, name))));
    }


    [Fact] public void Scanner_FlagsFormatCharactersInCs() =>
        Assert.NotEmpty(SafetyScanner.Violations("N.cs", "Dll\u200BImport\uFEFFx \u202E"));

    [Fact] public void Scanner_FlagsLiteralBomInsideCs() =>
        Assert.NotEmpty(SafetyScanner.Violations("N.cs", "var s = \"\uFEFF\";"));

    [Fact] public void Scanner_FlagsUriSchemeInCs()
    {
        var v = SafetyScanner.Violations("N.cs", "var u = new Uri(\"https://example.invalid/a.png\");");
        Assert.Single(v);
        Assert.True(Has(v, "C# URI source ('://')"), string.Join("|", v));
    }

    [Fact] public void Scanner_FlagsNonBmpFormatCharacterInComment()
    {
        var tag = char.ConvertFromUtf32(0xE0001);
        Assert.Contains(SafetyScanner.Violations("N.cs", "// hidden " + tag + " marker"), s => s.Contains("format character", StringComparison.Ordinal));
    }

    // Open access (G2, G6): RouteAsync is the one ServiceClient call whose relative path comes from its caller, so it must
    // check the route (ServiceRoute.IsValid: api/<word> with an optional ?op=) before anything is sent.
    [Fact] public void ServiceClient_RouteAsyncChecksTheRouteFirst()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "src", "TrialsOverlay.App", "ServiceClient.cs"));
        var declaration = text.IndexOf("Task<(int Status, byte[] Body)> RouteAsync(SessionData session, string route, byte[]? json)", StringComparison.Ordinal);
        Assert.True(declaration >= 0, "RouteAsync is declared with the contract's signature");
        // One RouteAsync only: no second overload without the check.
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, @"\bRouteAsync\s*\("));
        var firstSend = text.IndexOf("SendAsync(", declaration, StringComparison.Ordinal);
        var guard = text.IndexOf("if (!ServiceRoute.IsValid(route))", declaration, StringComparison.Ordinal);
        Assert.True(firstSend > declaration, "RouteAsync sends through SendAsync");
        Assert.True(guard > declaration && guard < firstSend, "the route check comes before the first SendAsync in RouteAsync");
        // The check returns at once: nothing between it and its return.
        Assert.StartsWith("if (!ServiceRoute.IsValid(route)) return (0, Array.Empty<byte>());", text[guard..], StringComparison.Ordinal);
    }

    // Open access (G3): every request with a session carries X-Version (the app's own version), next to the token and the
    // device id; the profile id stays the session check's alone.
    [Fact] public void ServiceClient_SendsTheVersionWithEverySession()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "src", "TrialsOverlay.App", "ServiceClient.cs"));
        Assert.Contains("readonly string _version = App.OwnVersion.ToString();", text, StringComparison.Ordinal);
        var block = text.IndexOf("if (auth is not null)", StringComparison.Ordinal);
        Assert.True(block >= 0);
        Assert.Equal(block, text.LastIndexOf("if (auth is not null)", StringComparison.Ordinal));
        var open = text.IndexOf('{', block);
        var close = text.IndexOf('}', open);
        var body = text[open..close];
        Assert.Contains("\"X-Device\", auth.DeviceId", body, StringComparison.Ordinal);
        Assert.Contains("request.Headers.TryAddWithoutValidation(\"X-Version\", _version);", body, StringComparison.Ordinal);
        Assert.True(body.IndexOf("\"X-Device\"", StringComparison.Ordinal) < body.IndexOf("\"X-Version\"", StringComparison.Ordinal), "X-Version follows X-Device");
        // Named once: no other path sends or changes it.
        Assert.Equal(text.IndexOf("\"X-Version\"", StringComparison.Ordinal), text.LastIndexOf("\"X-Version\"", StringComparison.Ordinal));
    }

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TrialsOverlay.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("TrialsOverlay.sln not found above " + AppContext.BaseDirectory);
    }
}
