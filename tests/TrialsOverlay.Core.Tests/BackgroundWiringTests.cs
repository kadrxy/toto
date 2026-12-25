using System.Text.RegularExpressions;

namespace TrialsOverlay.Core.Tests;

// Background mode's wiring, read from the source (the App needs a desktop and a real close, which no test may start; plan 2026-12-23
// keys and background, Task 4): the close rule's three inputs, the WM_CLOSE intercept and its visible-window guard, a second start that
// signals only when it is a plain one, the one show event name, and a tray icon that never moves the focus and ends the app only after
// its menu's click; and the start with Windows switch's Run value (Task 5), written only outside --preview.
public class BackgroundWiringTests
{
    static string App(string file) => File.ReadAllText(Path.Combine(SafetyGuardTests.RepoRoot(), "src", "TrialsOverlay.App", file));

    // A Windows sign-out ends the app whatever the switch says: the close asks the rule with the session flag, and the SessionEnding
    // handler raises that flag before its Cleanup (which shuts the app down and closes the window).
    [Fact]
    public void App_SessionEndingAlwaysExits()
    {
        var text = App("App.xaml.cs");
        Assert.Contains("CloseAction.For(_settings.Background, _sessionEnding, _quitting || _exiting)", text, StringComparison.Ordinal);
        var handler = Regex.Match(text, @"SessionEnding \+= \(_, _\) =>\s*\{(?<body>[^}]*)\}");
        Assert.True(handler.Success, "no SessionEnding += (_, _) => { ... } handler");
        var body = handler.Groups["body"].Value;
        var flag = body.IndexOf("_sessionEnding = true;", StringComparison.Ordinal);
        var cleanup = body.IndexOf("Cleanup();", StringComparison.Ordinal);
        Assert.True(flag >= 0 && cleanup > flag, "the SessionEnding handler does not set _sessionEnding before Cleanup(): " + body.Trim());
    }

    // A second start that is a plain one (the user started the app again) shows the running window; a sign-in start (--tray), a restart
    // (--after-update) and --preview exit without signalling.
    [Fact]
    public void App_SecondStartSignalsOnlyAPlainStart()
    {
        var text = App("App.xaml.cs");
        Assert.Contains("var preview = e.Args.Contains(\"--preview\");", text, StringComparison.Ordinal);
        var branch = Regex.Match(text, @"if \(!createdNew\)\s*\{(?<body>[^}]*)\}");
        Assert.True(branch.Success, "no if (!createdNew) { ... } branch");
        var line = branch.Groups["body"].Value.Split('\n').SingleOrDefault(l => l.Contains("ShowSignal.Send()", StringComparison.Ordinal));
        Assert.True(line is not null, "the second-start branch does not call ShowSignal.Send()");
        foreach (var guard in new[] { "!preview", "!e.Args.Contains(\"--after-update\")", "!e.Args.Contains(StartupCommand.Argument)" })
            Assert.True(line!.Contains(guard, StringComparison.Ordinal), "ShowSignal.Send() is not guarded by " + guard + ": " + line.Trim());
        Assert.Single(Regex.Matches(text, @"ShowSignal\.Send\(\)"));
    }

    // Every close of the window while it has a handle reaches MainWindow's hook as WM_CLOSE: the hook drops it only when the app's
    // intercept says it kept the window, and the app sets that intercept. Without both the switch would silently turn back into
    // "close exits".
    [Fact]
    public void MainWindow_DropsACloseOnlyWhenTheAppKeptTheWindow()
    {
        Assert.Matches(@"msg == WM_CLOSE && CloseIntercept\?\.Invoke\(\) == true\)\s*\{\s*handled = true;", App("MainWindow.xaml.cs"));
        Assert.Contains("window.CloseIntercept = () =>", App("App.xaml.cs"), StringComparison.Ordinal);
    }

    // Only a visible window is hidden: the user cannot close a hidden window, so a close that reaches one comes from the app's own
    // shutdown (Application.Shutdown closes every window until none is left), taskkill or the Restart Manager, and it must close it.
    [Fact]
    public void App_HidesOnlyAVisibleWindow() =>
        Assert.Contains(
            "if (!window.IsVisible || CloseAction.For(_settings.Background, _sessionEnding, _quitting || _exiting) != CloseOutcome.Hide) return false;",
            App("App.xaml.cs"), StringComparison.Ordinal);

    // Çık and Şimdi yeniden başlat end the app, which disposes the tray's menu: they run after the menu's own click code has returned.
    [Fact]
    public void Tray_DefersExitAndRestart()
    {
        var text = App("TrayIcon.cs");
        Assert.Contains("exitItem.Click += (_, _) => System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(exit);", text,
            StringComparison.Ordinal);
        Assert.Contains("restartItem.Click += (_, _) => System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(restart);", text,
            StringComparison.Ordinal);
    }

    // Çık runs after the menu's click returned, so it can come after the app already began to end (a double click, a click as a sign-out
    // starts): Cleanup has run, and Quit must not close the closing window again.
    [Fact]
    public void App_QuitAfterCleanupDoesNothing() =>
        Assert.Matches(@"void Quit\(\)\s*\{\s*if \(_exiting\) return;\s*_quitting = true;\s*_window\?\.Close\(\);\s*\}", App("App.xaml.cs"));

    // A --tray start hides the window only while the online gate is not closed (final fix wave I2): signed out, or the 3-day grace run
    // out while the PC was off, the window opens on its access view, since the island stays hidden behind a closed gate and would show
    // nothing in game. _online is null only in --preview (no gate: hidden as before) and decides its gate from the disk in its
    // constructor, which runs before StartWindow.
    [Fact]
    public void App_TrayStartShowsTheWindowWhileTheGateIsClosed()
    {
        var text = App("App.xaml.cs");
        Assert.Contains("if (!(tray && _settings.Background && _online is not { IsOpen: false })) window.Show();", text, StringComparison.Ordinal);
        var online = text.IndexOf("_online = preview ? null : new OnlineAccess();", StringComparison.Ordinal);
        var start = text.IndexOf("StartWindow(preview, e.Args.Contains(StartupCommand.Argument));", StringComparison.Ordinal);
        Assert.True(online > 0 && start > online, "the online gate is not built before StartWindow");
        var access = App("OnlineAccess.cs");
        var constructor = Regex.Match(access, @"public OnlineAccess\(\)\s*\{(?<body>.*?)\n    \}", RegexOptions.Singleline);
        Assert.True(constructor.Success, "no OnlineAccess() constructor");
        Assert.Contains("SetGate(OnlineGate.Decide(_session, null, DateTime.UtcNow));", constructor.Groups["body"].Value, StringComparison.Ordinal);
    }

    // The Run value is touched in exactly two places, both outside --preview: the switch's pick, through SwitchPick.Startup, which writes it
    // only after a save that worked and never in --preview (final fix wave K5-m1a: a failed save leaves the Run value alone, so the two
    // cannot drift apart; STARTUP-CHECK run-value-only-after-save drives it), and the start's refresh while the switch is on, in the branch
    // that runs without --preview, before the island.
    [Fact]
    public void App_TouchesTheRunValueOnlyOutsidePreview()
    {
        var text = App("App.xaml.cs");
        Assert.Equal(2, Regex.Matches(text, @"StartupEntry\.Apply\(").Count);
        Assert.Contains(
            "var (next, error) = SwitchPick.Startup(_settings, on, preview, DataFolder.SaveSettings, value => Environment.ProcessPath is { } exe ? StartupEntry.Apply(value, exe) : null);",
            text, StringComparison.Ordinal);
        const string refresh = "if (_settings.StartWithWindows && Environment.ProcessPath is { } exe) StartupEntry.Apply(true, exe);";
        var at = text.IndexOf(refresh, StringComparison.Ordinal);
        var monitor = text.IndexOf("var monitor = new TrialMonitor(", StringComparison.Ordinal);
        var tick = text.IndexOf("_timer.Tick += (_, _) => WindowTick(monitor, window.Shell.Live);", StringComparison.Ordinal);
        Assert.True(monitor > 0 && tick > monitor, "the branch without --preview was not found");
        Assert.True(at > monitor && at < text.LastIndexOf("_island = MakeIsland();", tick, StringComparison.Ordinal),
            "the start's refresh is not in the branch without --preview, before the island");
    }

    // Final fix wave K5-m5 and M2: StartupEntry asks StartupCommand.Refusal before it opens anything (another host, dotnet running the dll,
    // touches no registry value and gets its file name back), and a missing Run key is the key's path as the reason when the switch is on
    // (off has nothing to remove).
    [Fact]
    public void StartupEntry_RefusesAnotherHostBeforeTheRegistry()
    {
        var text = App("StartupEntry.cs");
        var refusal = text.IndexOf("if (StartupCommand.Refusal(exePath) is { } refused) return refused;", StringComparison.Ordinal);
        var open = text.IndexOf("Registry.CurrentUser.OpenSubKey(RunKey, true);", StringComparison.Ordinal);
        Assert.True(refusal > 0 && open > refusal, "StartupEntry does not ask StartupCommand.Refusal before it opens the Run key");
        Assert.Contains("if (key is null) return on ? RunKey : null;", text, StringComparison.Ordinal);
    }

    // Final fix wave M1: the show event is made where a failure leaves it null (the app runs on without it), never in the open.
    [Fact]
    public void App_ShowSignalFailureLeavesItNull()
    {
        Assert.Contains("_showSignal = ShowSignal.TryCreate();", App("App.xaml.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("new ShowSignal(", App("App.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void ShowSignal_UsesTheOneName() =>
        Assert.Single(Regex.Matches(App("ShowSignal.cs"), Regex.Escape("@\"Local\\TrialsOverlay.Show\"")));

    // The tray's Aç shows the window as Windows does; the tray icon itself never focuses or brings anything to the front.
    [Fact]
    public void Tray_HasNoWindowFocusCall()
    {
        var text = App("TrayIcon.cs");
        Assert.DoesNotContain("Focus(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("SetForeground", text, StringComparison.Ordinal);
    }
}
