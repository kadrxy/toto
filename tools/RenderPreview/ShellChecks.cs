using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// THEME-KEYS: the two theme dictionaries (AppThemes) hold the same keys, each the same type (a style for the same type), and
// AppThemes.Install keeps one theme dictionary. EXTRA-TAB: the shell's extra item (ShellView.SetExtraTab, ShellTab.Extra).
// RAIL-CHECK, once per theme (<check>-outlast, <check>-modern): the rail: the items' order
// from the app mark down to Ayarlar at the bottom, the extra item right after Notlar, the items' labels as tooltips and accessible
// names in the ten languages, their hit size and keyboard focus, the lock, Enter and Space on an item (ShellView.HandleRailKey),
// the window's key path leaving Enter and Space to a focused rail item (LiveView.LeavesKey), the keyboard going back to the
// window after a mouse press on a button of the shell's chrome (never on one inside the pages) and after a keyboard open of Canlı durum
// (ShellView.ReturnsKeyboardAfterPress, ShellView.KeyboardReturns) and the rail's symbols (RailGlyphs, at the theme's stroke).
// SHELL-SETUP: the one shell build (ShellSetup.Build) shows the settings it is given, each pick does the shell's own part before the
// app's pick runs, and an app pick's null (a save that worked) hides every save-error line while an error stays on its own row.
// The shell is driven through its public members; the items and the pages are found by name (FindName), as the other checks do.
// Writes only into the <outDir> it is given: shell-extra-tr-TR.png and shell-extra-ar-SA.png (the extra item shown and picked
// with a sample label and icon), shell-rail-outlast.png and shell-rail-modern.png (the rail over the lobby in each theme).

/// <summary>The rail's and its extra item's checks.</summary>
static class ShellChecks
{
    const string SampleLabel = "Ekstra";

    // The rail's items from the top down.
    static readonly string[] ItemNames = { "TabLive", "TabStats", "TabNotes", "TabExtra", "TabSettings" };

    // The keys the redesign added to both theme dictionaries (the shell's chrome and the later pages' tokens).
    static readonly string[] ShellKeys =
    {
        "RailBack", "RailEdge", "RailItem", "CaptionBack", "CaptionLine", "ShellPageArt", "Accent", "Good", "Warning", "Glass", "GlassBorder",
        "GlassTopLine", "GlassRadius",
        // The pages' parts (stage 3).
        "Inks", "PageCard", "NoteCard", "NewestRim", "NodeBack", "CardShade", "NoteShade", "CardLine", "SegBar", "SegFill", "SegGlow", "SegRowBar",
        "SegRowFill", "PageScrollBar", "FieldBox", "SceneBack", "SceneEdge", "CursorTile", "ChoiceLook", "CursorLook", "DesignLook",
        "PickRing", "PickDisc", "LiftShade", "KeysFlow", "KeysErrorGap", "DangerRow", "ProfileGap", "ProfileSplit", "CheckOn", "CheckOnEdge",
        "CheckEdge", "CheckHoverEdge", "IconBoxEdge", "StatTile",
        "StatIcon", "StatValue", "StatLabel", "StatPercent", "StatOf", "StatThumb", "StatChipThumb", "StatTrack", "StatFill", "StatChip",
        "NoticeBar", "NoticeDot", "NoticeIcon", "PrimaryGlowColor", "DangerGlowColor", "SecondaryGlowColor",
    };

    /// <summary>
    /// Runs every check (one <c>THEME-KEYS ok|BAD &lt;n&gt; keys</c> line, then one <c>EXTRA-TAB ok|BAD &lt;name&gt;</c>,
    /// <c>RAIL-CHECK ok|BAD &lt;name&gt;</c> or <c>SHELL-SETUP ok|BAD &lt;name&gt;</c> line each) and saves the four pictures; returns the
    /// number of BAD lines.
    /// </summary>
    public static int Run(string outDir, string localesFolder)
    {
        var bad = 0;
        var previousLocales = Art.LocalesFolder;
        try
        {
            Art.LocalesFolder = localesFolder;
            UiLanguage.Use(Locales.Turkish);
            bad += ThemeKeys();
            var extraChecks = new (string Name, Action Check)[]
            {
                ("hidden-by-default", HiddenByDefault),
                ("shown-after-set", ShownAfterSet),
                ("label-and-icon", LabelAndIcon),
                ("hidden-after-clear", HiddenAfterClear),
                ("clear-while-shown-goes-live", ClearWhileShownGoesLive),
                ("locked-disables-it", LockedDisablesIt),
                ("picked-tab-follows", PickedTabFollows),
                ("null-icon-shows-fallback", NullIconShowsFallback),
            };
            foreach (var (name, check) in extraChecks) bad += Report("EXTRA-TAB", name, check);
            foreach (var theme in new[] { AppTheme.Outlast, AppTheme.Modern })
            {
                var skin = "-" + theme.ToString().ToLowerInvariant();
                var railChecks = new List<(string Name, Action Check)>
                {
                    ("order", () => Order(theme)),
                    ("extra-after-notes", () => ExtraAfterNotes(theme)),
                };
                var named = NewShell(theme);
                LayOut(named);
                foreach (var language in Locales.All) railChecks.Add(("names-" + language, () => Names(named, language)));
                railChecks.Add(("hit-size", () => HitSize(theme)));
                railChecks.Add(("locked-disables", () => LockedDisables(theme)));
                railChecks.Add(("enter-and-space-open", () => EnterAndSpaceOpen(theme)));
                railChecks.Add(("live-leaves-enter-to-rail", () => LiveLeavesEnterToRail(theme)));
                railChecks.Add(("press-end-returns-keyboard", () => PressEndReturnsKeyboard(theme)));
                railChecks.Add(("live-open-returns-keyboard", () => LiveOpenReturnsKeyboard(theme)));
                railChecks.Add(("glyphs", () => Glyphs(theme)));
                foreach (var (name, check) in railChecks) bad += Report("RAIL-CHECK", name + skin, check);
            }
            var setupChecks = new (string Name, Action Check)[]
            {
                ("built-as-saved", BuiltAsSaved),
                ("shell-part-first", ShellPartFirst),
                ("null-clears-errors", NullClearsErrors),
            };
            foreach (var (name, check) in setupChecks) bad += Report("SHELL-SETUP", name, check);
            foreach (var language in new[] { Locales.Turkish, "ar-SA" })
            {
                UiLanguage.Use(language);
                var shell = NewShell();
                Show(shell);
                Save(outDir, "shell-extra-" + language + ".png", shell);
            }
            UiLanguage.Use(Locales.Turkish);
            foreach (var theme in new[] { AppTheme.Outlast, AppTheme.Modern })
            {
                var rail = NewShell(theme);
                rail.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, TrialState.Inactive));
                Save(outDir, "shell-rail-" + theme.ToString().ToLowerInvariant() + ".png", rail);
            }
        }
        finally
        {
            Art.LocalesFolder = previousLocales;
            UiLanguage.Use(Locales.Turkish);
        }
        return bad;
    }

    // Runs one check and prints its line; 1 for a BAD line.
    static int Report(string kind, string name, Action check)
    {
        string? problem = null;
        try { check(); }
        catch (Exception e) { problem = e is InvalidOperationException ? e.Message : e.GetType().Name + ": " + e.Message; }
        Console.WriteLine(kind + " " + (problem is null ? "ok " : "BAD ") + name + (problem is null ? "" : " " + problem));
        return problem is null ? 0 : 1;
    }

    static void Save(string outDir, string file, ShellView shell)
    {
        File.WriteAllBytes(Path.Combine(outDir, file), Png(shell));
        Console.WriteLine(file);
    }

    // --- THEME-KEYS ---

    // Both dictionaries hold the same keys (the redesign's shell keys among them), each the same type and a style for the same
    // target type; Install leaves exactly one theme dictionary in its target, the last one asked for, and keeps it when asked
    // for it again. One line; 1 for a BAD line.
    static int ThemeKeys()
    {
        var problems = new List<string>();
        var outlast = AppThemes.Load(AppTheme.Outlast);
        var modern = AppThemes.Load(AppTheme.Modern);
        var keys = outlast.Keys.Cast<object>().Select(k => k.ToString()!).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var modernKeys = modern.Keys.Cast<object>().Select(k => k.ToString()!).ToHashSet(StringComparer.Ordinal);
        var onlyOutlast = keys.Where(k => !modernKeys.Contains(k)).ToList();
        var onlyModern = modernKeys.Where(k => !keys.Contains(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        if (onlyOutlast.Count > 0) problems.Add("not in Modern: " + string.Join(", ", onlyOutlast));
        if (onlyModern.Count > 0) problems.Add("not in Outlast: " + string.Join(", ", onlyModern));
        var missing = ShellKeys.Where(k => !keys.Contains(k)).ToList();
        if (missing.Count > 0) problems.Add("no " + string.Join(", ", missing));
        foreach (var key in keys.Where(modernKeys.Contains))
        {
            var (a, b) = (outlast[key], modern[key]);
            if (a?.GetType() != b?.GetType()) problems.Add(key + " is " + a?.GetType().Name + " in Outlast, " + b?.GetType().Name + " in Modern");
            else if (a is Style sa && b is Style sb && sa.TargetType != sb.TargetType)
                problems.Add(key + " styles " + sa.TargetType?.Name + " in Outlast, " + sb.TargetType?.Name + " in Modern");
        }
        var target = new ResourceDictionary();
        AppThemes.Install(target, AppTheme.Modern);
        AppThemes.Install(target, AppTheme.Outlast);
        var installed = target.MergedDictionaries.SingleOrDefault();
        AppThemes.Install(target, AppTheme.Outlast);
        if (target.MergedDictionaries.Count != 1 || installed is null || !ReferenceEquals(target.MergedDictionaries[0], installed)
            || installed["Accent"] is not SolidColorBrush { Color: var accent } || accent != Color.FromRgb(0xEF, 0x44, 0x44))
            problems.Add("Install leaves " + target.MergedDictionaries.Count + " dictionaries, not the one Outlast dictionary kept");
        var line = keys.Count + " keys" + (problems.Count == 0 ? "" : ": " + string.Join("; ", problems));
        Console.WriteLine("THEME-KEYS " + (problems.Count == 0 ? "ok " : "BAD ") + line);
        return problems.Count == 0 ? 0 : 1;
    }

    // --- EXTRA-TAB ---

    static void HiddenByDefault()
    {
        var shell = NewShell();
        LayOut(shell);
        Need(Tab(shell).Visibility == Visibility.Collapsed, "the item shows before a label is set");
        Need(Host(shell).Visibility == Visibility.Collapsed && Host(shell).Content is null, "the page host is not empty and collapsed");
        shell.ShowTab(ShellTab.Extra);
        Need(Host(shell).Visibility == Visibility.Collapsed, "Extra without a page shows the host");
        Need(Radio(shell, "TabLive").IsChecked == true && Radio(shell, "TabExtra").IsChecked != true, "Extra without a page does not go to Live");
        Need(shell.Live.Visibility == Visibility.Visible, "Extra without a page leaves Canlı durum hidden");
    }

    static void ShownAfterSet()
    {
        var shell = NewShell();
        var page = Page();
        shell.SetExtraTab(SampleLabel, Art.Image(ArtNames.Group), page);
        LayOut(shell);
        Need(Tab(shell).Visibility == Visibility.Visible && Tab(shell).ActualWidth > 0, "the item is not shown after SetExtraTab");
        Need(ReferenceEquals(Host(shell).Content, page), "the host does not hold the page");
        Need(Host(shell).Visibility == Visibility.Collapsed, "the page shows before the item is picked");
        shell.ShowTab(ShellTab.Extra);
        Need(Host(shell).Visibility == Visibility.Visible && shell.Live.Visibility == Visibility.Collapsed, "ShowTab(Extra) does not show the page alone");
        Need(Tab(shell).IsChecked == true, "the item is not marked");
    }

    // The label is the item's tooltip and accessible name (no text on the item), the icon its Tag.
    static void LabelAndIcon()
    {
        var shell = NewShell();
        var icon = Art.Image(ArtNames.Group);
        shell.SetExtraTab(SampleLabel, icon, Page());
        LayOut(shell);
        var tab = Tab(shell);
        Need(Equals(tab.ToolTip, SampleLabel), "the tooltip is '" + tab.ToolTip + "'");
        Need(AutomationProperties.GetName(tab) == SampleLabel, "the accessible name is '" + AutomationProperties.GetName(tab) + "'");
        Need(tab.Content is null, "the item shows a text label '" + tab.Content + "'");
        Need(ReferenceEquals(tab.Tag, icon) && icon is not null, "the icon is not the one given");
        shell.SetExtraTab("Başka", null, Page());
        LayOut(shell);
        Need(Equals(tab.ToolTip, "Başka") && tab.Tag is null && AutomationProperties.GetName(tab) == "Başka", "a second call does not replace the label and icon");
    }

    static void HiddenAfterClear()
    {
        var shell = NewShell();
        shell.SetExtraTab(SampleLabel, Art.Image(ArtNames.Group), Page());
        shell.SetExtraTab(null, null, null);
        LayOut(shell);
        Need(Tab(shell).Visibility == Visibility.Collapsed, "the item shows after a null label");
        Need(Host(shell).Content is null, "the page stays after a null label");
        Need(Tab(shell).ToolTip is null && Tab(shell).Tag is null && AutomationProperties.GetName(Tab(shell)).Length == 0,
            "the label or icon stays after a null label");
        shell.SetExtraTab("  ", null, Page());
        Need(Tab(shell).Visibility == Visibility.Collapsed && Host(shell).Content is null, "a blank label shows the item");
    }

    static void ClearWhileShownGoesLive()
    {
        var shell = NewShell();
        shell.SetExtraTab(SampleLabel, null, Page());
        shell.ShowTab(ShellTab.Extra);
        shell.SetExtraTab(null, null, null);
        LayOut(shell);
        Need(shell.Live.Visibility == Visibility.Visible, "Canlı durum does not show after the shown item is cleared");
        Need(Host(shell).Visibility == Visibility.Collapsed, "the page stays after the shown item is cleared");
        Need(Radio(shell, "TabLive").IsChecked == true && Tab(shell).IsChecked != true, "the mark does not go to Canlı durum");
        // Not shown: clearing leaves the picked page alone.
        shell.SetExtraTab(SampleLabel, null, Page());
        shell.ShowTab(ShellTab.Stats);
        shell.SetExtraTab(null, null, null);
        Need(shell.Stats.Visibility == Visibility.Visible, "clearing a hidden-behind item moved the picked page");
    }

    static void LockedDisablesIt()
    {
        var shell = NewShell();
        shell.SetExtraTab(SampleLabel, null, Page());
        shell.ShowTab(ShellTab.Extra);
        shell.Lock(AccessState.Login);
        LayOut(shell);
        Need(!Tab(shell).IsEnabled, "the item works while the window is locked");
        Need(Host(shell).Visibility == Visibility.Collapsed, "the page shows while the window is locked");
        shell.SetExtraTab("Başka", null, Page());
        Need(!Tab(shell).IsEnabled, "a label set while locked enables the item");
        shell.SetExtraTab(null, null, null);
        Need(shell.IsLocked && Host(shell).Visibility == Visibility.Collapsed && shell.Live.Visibility == Visibility.Collapsed,
            "clearing the item while locked showed a page");
        shell.SetExtraTab(SampleLabel, null, Page());
        shell.Unlock();
        LayOut(shell);
        Need(Tab(shell).IsEnabled, "the item stays disabled after Unlock");
        Need(shell.Live.Visibility == Visibility.Visible && Host(shell).Visibility == Visibility.Collapsed, "Unlock does not open Canlı durum");
    }

    // The extra item is the one checked item while its page shows; every other pick leaves its own item the one checked.
    static void PickedTabFollows()
    {
        var shell = NewShell();
        shell.SetExtraTab(SampleLabel, Art.Image(ArtNames.Group), Page());
        LayOut(shell);
        foreach (var (name, tab) in new[] { ("TabStats", ShellTab.Stats), ("TabExtra", ShellTab.Extra), ("TabSettings", ShellTab.Settings), ("TabNotes", ShellTab.Notes),
                     ("TabExtra", ShellTab.Extra) })
        {
            shell.ShowTab(tab);
            LayOut(shell);
            var marked = ItemNames.Where(item => Radio(shell, item).IsChecked == true).ToArray();
            Need(marked.Length == 1 && marked[0] == name, "after " + tab + " the checked item(s): " + string.Join(", ", marked) + " (expected " + name + ")");
        }
    }

    // A null icon draws the extra item's fallback symbol (RailGlyphs.Extra) in place of the art; an icon draws the art alone.
    static void NullIconShowsFallback()
    {
        var shell = NewShell();
        shell.SetExtraTab(SampleLabel, null, Page());
        LayOut(shell);
        var tab = Tab(shell);
        Need(tab.Tag is null, "the item holds an icon");
        Need(ReferenceEquals(RailGlyphs.GetFigure(tab), RailGlyphs.Extra), "the item's symbol is not the extra fallback");
        var icon = (FrameworkElement)tab.Template.FindName("Icon", tab);
        var figure = (FrameworkElement)tab.Template.FindName("Figure", tab);
        var path = Descendants(figure).OfType<System.Windows.Shapes.Path>().Single();
        Need(icon.Visibility == Visibility.Collapsed && figure.Visibility == Visibility.Visible && figure.ActualWidth > 0 && ReferenceEquals(path.Data, RailGlyphs.Extra),
            "the fallback symbol is not drawn (icon " + icon.Visibility + ", symbol " + figure.Visibility + " " + figure.ActualWidth + ")");
        shell.SetExtraTab(SampleLabel, Art.Image(ArtNames.Group), Page());
        LayOut(shell);
        Need(tab.Tag is not null && icon.Visibility == Visibility.Visible && figure.Visibility == Visibility.Collapsed, "an icon given still draws the fallback");
    }

    // --- RAIL-CHECK ---

    // Top to bottom: the mark, Canlı durum, İstatistik, Notlar, the extra item when set, Ayarlar, each inside the rail;
    // Ayarlar's bottom 12 above the rail's bottom.
    static void Order(AppTheme theme)
    {
        foreach (var withExtra in new[] { false, true })
        {
            var shell = NewShell(theme);
            if (withExtra) shell.SetExtraTab(SampleLabel, Art.Image(ArtNames.Group), Page());
            LayOut(shell);
            var rail = Rail(shell);
            var parts = new List<(string Name, FrameworkElement Part)>
            {
                ("the mark", (FrameworkElement)shell.FindName("AppMark")),
                ("Canlı durum", Radio(shell, "TabLive")),
                ("İstatistik", Radio(shell, "TabStats")),
                ("Notlar", Radio(shell, "TabNotes")),
            };
            if (withExtra) parts.Add(("the extra item", Tab(shell)));
            else Need(Tab(shell).Visibility == Visibility.Collapsed, "the extra item shows without a label");
            parts.Add(("Ayarlar", Radio(shell, "TabSettings")));
            var setCase = withExtra ? " (extra item set)" : "";
            (string Name, Rect Box)? above = null;
            foreach (var (name, part) in parts)
            {
                Need(part.Visibility == Visibility.Visible && part.ActualWidth > 0 && part.ActualHeight > 0, name + " is not shown" + setCase);
                var box = BoxIn(part, rail);
                Need(box.Left >= -0.5 && box.Top >= -0.5 && box.Right <= rail.ActualWidth + 0.5 && box.Bottom <= rail.ActualHeight + 0.5,
                    name + " at " + box + " leaves the rail" + setCase);
                if (above is { } previous)
                    Need(box.Top >= previous.Box.Bottom - 0.5, name + " at " + box + " is not under " + previous.Name + " " + previous.Box + setCase);
                above = (name, box);
            }
            var settings = BoxIn(Radio(shell, "TabSettings"), rail);
            Need(Math.Abs(rail.ActualHeight - 12 - settings.Bottom) < 0.5,
                "Ayarlar ends at " + settings.Bottom + ", not 12 above the rail's bottom " + rail.ActualHeight + setCase);
        }
    }

    static void ExtraAfterNotes(AppTheme theme)
    {
        var shell = NewShell(theme);
        shell.SetExtraTab(SampleLabel, null, Page());
        LayOut(shell);
        var rail = Rail(shell);
        var notes = BoxIn(Radio(shell, "TabNotes"), rail);
        var extra = BoxIn(Tab(shell), rail);
        var settings = BoxIn(Radio(shell, "TabSettings"), rail);
        Need(Math.Abs(extra.Top - notes.Bottom) < 0.5, "the extra item at " + extra + " is not right after Notlar " + notes);
        Need(extra.Bottom <= settings.Top + 0.5, "the extra item at " + extra + " reaches Ayarlar " + settings);
    }

    // The shell switched to <language> as a pick in Genel does: each item's tooltip and accessible name are its WindowText label,
    // and no item shows text.
    static void Names(ShellView shell, string language)
    {
        UiLanguage.Use(language);
        try
        {
            shell.ApplyLanguage();
            NamesIn(shell);
        }
        finally { UiLanguage.Use(Locales.Turkish); }
    }

    static void NamesIn(ShellView shell)
    {
        foreach (var (name, label) in new[] { ("TabLive", WindowText.TabLive), ("TabStats", WindowText.TabStats), ("TabNotes", WindowText.TabNotes), ("TabSettings", WindowText.TabSettings) })
        {
            var item = Radio(shell, name);
            Need(!string.IsNullOrWhiteSpace(label), name + " has no label");
            Need(Equals(item.ToolTip, label), name + "'s tooltip is '" + item.ToolTip + "', not '" + label + "'");
            Need(AutomationProperties.GetName(item) == label, name + "'s accessible name is '" + AutomationProperties.GetName(item) + "', not '" + label + "'");
            Need(item.Content is null, name + " shows a text label '" + item.Content + "'");
        }
    }

    // Each item (the extra one set) at least 40 x 40, focusable, a tab stop and clickable in the window's caption area.
    static void HitSize(AppTheme theme)
    {
        var shell = NewShell(theme);
        shell.SetExtraTab(SampleLabel, null, Page());
        LayOut(shell);
        foreach (var name in ItemNames)
        {
            var item = Radio(shell, name);
            Need(item.ActualWidth >= 40 && item.ActualHeight >= 40, name + " is " + item.ActualWidth + " x " + item.ActualHeight);
            Need(item.Focusable && item.IsTabStop, name + " takes no keyboard focus (focusable " + item.Focusable + ", tab stop " + item.IsTabStop + ")");
            Need(WindowChrome.GetIsHitTestVisibleInChrome(item), name + " is not clickable in the caption area");
        }
    }

    // Locked: every item disabled and the access view over exactly the page area; Unlock enables them all again.
    static void LockedDisables(AppTheme theme)
    {
        var shell = NewShell(theme);
        shell.SetExtraTab(SampleLabel, null, Page());
        shell.Lock(AccessState.Login);
        LayOut(shell);
        foreach (var name in ItemNames) Need(!Radio(shell, name).IsEnabled, name + " works while the window is locked");
        var access = BoxIn(shell.Access, shell);
        var pageArea = new Rect(ShellFrame.RailWidth, ShellFrame.TitleHeight, ShellFrame.PageWidth, ShellFrame.PageHeight);
        Need(Math.Abs(access.Left - pageArea.Left) < 0.5 && Math.Abs(access.Top - pageArea.Top) < 0.5 && Math.Abs(access.Right - pageArea.Right) < 0.5
            && Math.Abs(access.Bottom - pageArea.Bottom) < 0.5, "the access view covers " + access + ", not the page area " + pageArea);
        shell.Unlock();
        LayOut(shell);
        foreach (var name in ItemNames) Need(Radio(shell, name).IsEnabled, name + " stays disabled after Unlock");
    }

    // Enter and Space on an item open its page; another key, a hidden item or a locked window change nothing.
    static void EnterAndSpaceOpen(AppTheme theme)
    {
        var shell = NewShell(theme);
        LayOut(shell);
        Need(shell.HandleRailKey(ShellTab.Stats, Key.Enter), "Enter on İstatistik gives false");
        Need(shell.Stats.Visibility == Visibility.Visible && Radio(shell, "TabStats").IsChecked == true && shell.Live.Visibility == Visibility.Collapsed,
            "Enter on İstatistik does not show it");
        Need(shell.HandleRailKey(ShellTab.Notes, Key.Space), "Space on Notlar gives false");
        Need(shell.Notes.Visibility == Visibility.Visible && Radio(shell, "TabNotes").IsChecked == true && shell.Stats.Visibility == Visibility.Collapsed,
            "Space on Notlar does not show it");
        Need(!shell.HandleRailKey(ShellTab.Live, Key.A), "A on Canlı durum gives true");
        Need(shell.Notes.Visibility == Visibility.Visible && shell.Live.Visibility == Visibility.Collapsed && Radio(shell, "TabNotes").IsChecked == true,
            "A on Canlı durum changed the page");
        Need(!shell.HandleRailKey(ShellTab.Extra, Key.Enter) && shell.Notes.Visibility == Visibility.Visible, "Enter on the hidden extra item did something");
        shell.Lock(AccessState.Login);
        Need(!shell.HandleRailKey(ShellTab.Stats, Key.Enter), "Enter on İstatistik gives true while locked");
        Need(shell.Stats.Visibility == Visibility.Collapsed && shell.Notes.Visibility == Visibility.Collapsed, "Enter while locked showed a page");
    }

    // A known murder code shown: the window's key path leaves Enter and Space to a focused rail item (outside the live view),
    // never to nothing focused, a button inside the live view or another key.
    static void LiveLeavesEnterToRail(AppTheme theme)
    {
        var shell = NewShell(theme);
        var state = PreviewData.Cycle(Clock.Started)[2];
        shell.Live.Bind(PreviewData.CreateStore());
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, Clock.Now);
        LayOut(shell);
        var stats = Radio(shell, "TabStats");
        var edit = shell.Live.Code.Parts.EditButton;
        Need(edit.Visibility == Visibility.Visible, "the known code shows no Düzelt (state " + state.TrialId + ")");
        Need(shell.Live.LeavesKey(Key.Enter, stats), "Enter with İstatistik focused goes to the code section");
        Need(shell.Live.LeavesKey(Key.Space, stats), "Space with İstatistik focused goes to the code section");
        Need(!shell.Live.LeavesKey(Key.Enter, null), "Enter with nothing focused is left to nothing");
        Need(!shell.Live.LeavesKey(Key.D1, stats), "a digit with İstatistik focused is left to the rail");
        Need(!shell.Live.LeavesKey(Key.Enter, edit), "Enter with Düzelt (inside the live view) focused is left to the button");
    }

    // The end of a mouse press on a focused button of the shell's chrome gives the keyboard back to the window: the rail's
    // items, the title bar's buttons, the update bar's İndir and the consent bar's two buttons, the only buttons that show
    // together with Canlı durum (İndir and the consent bar stay shown after a press, and Enter on them would press them again
    // in place of saving the typed code). A Space press keeps the focus. So does every button inside the pages (the page
    // area's host): Canlı durum's own (Düzelt), Düzen's blocks (dragged, then nudged with the arrows), Ayarlar's sub-tabs,
    // Veriler's and Genel's buttons, the extra page's and the access view's (Esc cancels there). Each page is shown once
    // first, as in the window: a page never shown has no button to press.
    static void PressEndReturnsKeyboard(AppTheme theme)
    {
        var shell = NewShell(theme);
        var state = PreviewData.Cycle(Clock.Started)[2];
        shell.Live.Bind(PreviewData.CreateStore());
        shell.Live.Render(LiveScreen.For(true, true, GameScene.Lobby, state), state, PreviewData.Network, Clock.Now);
        shell.Update.Show("1.4.0");
        LayOut(shell);
        var chrome = ItemNames.Select(name => (ButtonBase)Radio(shell, name))
            .Concat(new[] { "MinimizeButton", "MaximizeButton", "CloseButton" }.Select(name => (ButtonBase)shell.FindName(name)))
            .Append((ButtonBase)shell.Update.FindName("ActionButton"))
            .Concat(new[] { "AcceptButton", "LaterButton" }.Select(name => (ButtonBase)shell.Consent.FindName(name)));
        foreach (var button in chrome)
        {
            Need(shell.ReturnsKeyboardAfterPress(button, false), button.Name + " (chrome): the end of a mouse press keeps the keyboard");
            Need(!shell.ReturnsKeyboardAfterPress(button, true), button.Name + " (chrome): the end of a Space press gives the keyboard back");
        }
        var edit = shell.Live.Code.Parts.EditButton;
        Need(edit.Visibility == Visibility.Visible, "the known code shows no Düzelt (state " + state.TrialId + ")");
        var inPages = new List<(string What, ButtonBase Button)> { ("Canlı durum's Düzelt", edit) };
        shell.ShowTab(ShellTab.Settings);
        shell.Settings.ShowPage(SettingsPage.Layout);
        LayOut(shell);
        inPages.Add(("Düzen's island block", shell.Settings.Layout.IslandBlock));
        inPages.Add(("Düzen's panel block", shell.Settings.Layout.PanelBlock));
        inPages.Add(("Ayarlar's Veriler sub-tab", (ButtonBase)shell.Settings.FindName("SegData")));
        shell.Settings.ShowPage(SettingsPage.Data);
        LayOut(shell);
        var data = (FrameworkElement)shell.Settings.FindName("DataPageView");
        inPages.AddRange(new[] { "DeleteAllButton", "ContactButton" }.Select(name => ("Veriler's " + name, (ButtonBase)data.FindName(name))));
        shell.Settings.ShowPage(SettingsPage.General);
        LayOut(shell);
        inPages.Add(("Genel's SignOutButton", (ButtonBase)shell.Settings.General.FindName("SignOutButton")));
        var extra = new Button { Content = SampleLabel };
        shell.SetExtraTab(SampleLabel, null, extra);
        shell.ShowTab(ShellTab.Extra);
        LayOut(shell);
        inPages.Add(("the extra page's button", extra));
        shell.Lock(AccessState.Waiting);
        LayOut(shell);
        var access = (FrameworkElement)shell.FindName("AccessHost");
        inPages.AddRange(new[] { "CancelButton", "ConsentCheck" }.Select(name => ("the access view's " + name, (ButtonBase)access.FindName(name))));
        foreach (var (what, button) in inPages)
            Need(!shell.ReturnsKeyboardAfterPress(button, false), what + " (inside the pages) gives the keyboard back");
    }

    // Enter or Space on an item that opens Canlı durum gives the keyboard back to the window once the page shows (the next Enter
    // saves the typed code, not the item again); also the extra item that has no page and opens Canlı durum. The other pages
    // keep the keyboard on their item; a key that opens nothing, or a locked window, gives nothing back.
    static void LiveOpenReturnsKeyboard(AppTheme theme)
    {
        var shell = NewShell(theme);
        LayOut(shell);
        Need(shell.HandleRailKey(ShellTab.Stats, Key.Enter), "Enter on İstatistik gives false");
        var returns = shell.KeyboardReturns;
        Need(shell.HandleRailKey(ShellTab.Live, Key.Enter) && shell.Live.Visibility == Visibility.Visible, "Enter on Canlı durum does not show it");
        Need(shell.KeyboardReturns == ++returns, "Enter on Canlı durum keeps the keyboard on its item");
        Need(shell.HandleRailKey(ShellTab.Live, Key.Space) && shell.KeyboardReturns == ++returns, "Space on the shown Canlı durum keeps the keyboard on its item");
        foreach (var (tab, key) in new[] { (ShellTab.Stats, Key.Enter), (ShellTab.Notes, Key.Space), (ShellTab.Settings, Key.Enter) })
        {
            Need(shell.HandleRailKey(tab, key), key + " on " + tab + " gives false");
            Need(shell.KeyboardReturns == returns, key + " on " + tab + " gave the keyboard back");
        }
        shell.SetExtraTab(SampleLabel, null, null);
        Need(shell.HandleRailKey(ShellTab.Extra, Key.Enter) && shell.Live.Visibility == Visibility.Visible, "Enter on the extra item with no page does not show Canlı durum");
        Need(shell.KeyboardReturns == ++returns, "Enter on the extra item that opened Canlı durum keeps the keyboard on it");
        Need(!shell.HandleRailKey(ShellTab.Live, Key.A) && shell.KeyboardReturns == returns, "A on Canlı durum gave the keyboard back");
        shell.Lock(AccessState.Login);
        Need(!shell.HandleRailKey(ShellTab.Live, Key.Enter) && shell.KeyboardReturns == returns, "Enter on Canlı durum gave the keyboard back while locked");
    }

    // Every symbol parses, is frozen, is not empty and stays inside the 24 grid at the stroke the theme's rail item draws it
    // with (Outlast 2, Modern 2.27; round caps and joins).
    static void Glyphs(AppTheme theme)
    {
        var shell = NewShell(theme);
        LayOut(shell);
        var item = Radio(shell, "TabStats");
        var path = Descendants((FrameworkElement)item.Template.FindName("Figure", item)).OfType<System.Windows.Shapes.Path>().Single();
        var round = path.StrokeStartLineCap == PenLineCap.Round && path.StrokeEndLineCap == PenLineCap.Round && path.StrokeLineJoin == PenLineJoin.Round;
        Need(round && path.StrokeThickness == (theme == AppTheme.Modern ? 2.27 : 2), "the item draws its symbol at " + path.StrokeThickness + (round ? "" : ", not round"));
        var pen = new Pen(Brushes.Black, path.StrokeThickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        var expected = new[] { "Live", "Stats", "Notes", "Settings", "Extra", "Keyboard" };
        Need(expected.All(RailGlyphs.All.ContainsKey) && RailGlyphs.All.Count == expected.Length, "the symbols are " + string.Join(", ", RailGlyphs.All.Keys));
        foreach (var (name, geometry) in RailGlyphs.All)
        {
            Need(geometry.IsFrozen, name + " is not frozen");
            Need(!geometry.IsEmpty(), name + " is empty");
            if (geometry is GeometryGroup group)
                foreach (var figure in group.Children) Need(!figure.IsEmpty(), name + " has an empty figure");
            var bounds = geometry.GetRenderBounds(pen);
            Need(!bounds.IsEmpty && bounds.Width > 0 && bounds.Height > 0, name + " draws nothing");
            Need(bounds.Left >= -0.05 && bounds.Top >= -0.05 && bounds.Right <= 24.05 && bounds.Bottom <= 24.05, name + "'s stroked bounds " + bounds + " leave the 24 grid");
        }
    }

    // --- SHELL-SETUP ---

    // The build shows the settings it is given: their theme installed, the shell's fonts for their UI font, the live design and every
    // settings row on its saved value. The application's resources get the Outlast theme back afterwards.
    static void BuiltAsSaved()
    {
        var settings = new AppSettings(DesignId.Design6, Island: true, IslandDesign: IslandDesign.Strip, Panel: false, Theme: AppTheme.Modern,
            Scale: UiScale.Percent125, Font: FontChoice.CourierPrime, IslandSize: 75, PanelSize: 50, PanelPerRow: 6, PanelFlow: PanelFlow.Columns,
            Keys: new KeyBindings(new KeyChord(0x4B, KeyMods.Ctrl | KeyMods.Alt), new KeyChord(0x76, KeyMods.None), new KeyChord(0x77, KeyMods.None)),
            Background: true, StartWithWindows: true);
        try
        {
            var shell = ShellSetup.Build(settings, Locales.Turkish, Shells.NullPicks);
            LayOut(shell);
            var face = Art.ChoiceFont(FontChoice.CourierPrime);
            Need(AppThemes.Active == AppTheme.Modern, "the theme installed is " + AppThemes.Active);
            Need(ReferenceEquals(shell.Resources["UiFont"], face) && ReferenceEquals(shell.Resources["TitleFont"], face),
                "the shell's UI and title fonts are not Courier Prime (Modern draws titles in the UI font)");
            Need(shell.Live.Design == DesignId.Design6, "Canlı durum shows " + shell.Live.Design);
            Need(shell.Settings.Design.PickedIslandDesign == IslandDesign.Strip && LayoutPill(shell).Design == IslandDesign.Strip,
                "the island design is not Şerit on Tasarım and in Düzen's miniature");
            var general = shell.Settings.General;
            Need(general.PickedScale == UiScale.Percent125, "the size row picks " + general.PickedScale);
            Need(general.IslandSwitch.IsChecked == true, "the Yüzen ada switch is off");
            Need(general.BackgroundSwitch.IsChecked == true, "the background switch is off");
            Need(general.StartupSwitch.IsChecked == true, "the startup switch is off");
            Need(general.FontCardButtons.Count == FontChoices.All.Count, "the font row has " + general.FontCardButtons.Count + " cards");
            var layout = shell.Settings.Layout;
            Need(layout.PanelSwitch.IsChecked == false, "the panel switch is on");
            Need(layout.IslandSizeRow.Selected == 1 && layout.PanelSizeRow.Selected == 0 && layout.PerRowRow.Selected == 5 && layout.FlowRow.Selected == 1,
                $"the size rows pick {layout.IslandSizeRow.Selected}, {layout.PanelSizeRow.Selected}, {layout.PerRowRow.Selected}, {layout.FlowRow.Selected}, not 1, 0, 5, 1");
            Need(shell.Settings.Keys.Current == settings.BoundKeys, "Kısayollar shows " + shell.Settings.Keys.Current);
        }
        finally
        {
            Shells.Start();
        }
    }

    // By the time the app's pick runs, the shell's own part is done: a design shows in Canlı durum, an island design in Düzen's miniature,
    // a language is active and the rail is re-texted in it, a font is in the shell's resources, a theme card is picked. The other picks
    // reach the app with the value picked (the places as two values; Varsayılana dön also puts the island size back to 100 and the panel
    // in its default shape).
    static void ShellPartFirst()
    {
        ShellView? shell = null;
        var seen = new List<string>();
        string? Saw(string what, bool done)
        {
            seen.Add(what + (done ? "" : " (before the shell's part)"));
            return null;
        }
        var picks = Shells.NullPicks with
        {
            Design = d => Saw("design " + d, shell!.Live.Design == d),
            IslandDesign = d => Saw("island " + d, LayoutPill(shell!).Design == d),
            Language = id => Saw("language " + id, Strings.Current.Language == id && AutomationProperties.GetName(Radio(shell!, "TabLive")) == WindowText.TabLive),
            Cursor = c => Saw("cursor " + c, true),
            Scale = s => Saw("scale " + s, true),
            Font = f => Saw("font " + f, ReferenceEquals(shell!.Resources["UiFont"], Art.ChoiceFont(f))),
            Places = (island, panel) => Saw("places", island == HudPlace.IslandDefault && panel == HudPlace.PanelDefault),
            IslandSize = size => Saw("island size " + size, true),
            Island = on => Saw("island switch " + on, true),
            Panel = on => Saw("panel " + on, true),
            PanelShape = shape => Saw("panel shape " + shape.PerRow, true),
            Theme = t => Saw("theme " + t, shell!.Settings.Design.PickedTheme == t),
        };
        try
        {
            shell = ShellSetup.Build(new AppSettings(DesignId.Design5, Theme: AppTheme.Outlast), Locales.Turkish, picks);
            LayOut(shell);
            // Ayarlar opens on Tasarım: the design miniatures are built when it first shows.
            shell.ShowTab(ShellTab.Settings);
            var general = shell.Settings.General;
            var layout = shell.Settings.Layout;
            Click(shell.Settings.Design.DesignCardButtons[1]);
            Click(shell.Settings.Design.IslandCardButtons[2]);
            Click(general.ScaleCardButtons[1]);
            Click(general.FontCardButtons[FontChoices.All.ToList().IndexOf(FontChoice.SpecialElite)]);
            Click(ButtonNamed(general, WindowText.CursorSystem));
            general.IslandSwitch.IsChecked = true;
            Click((Button)layout.FindName("ResetButton"));
            layout.IslandSizeRow.HandleKey(Key.Right);
            layout.PerRowRow.HandleKey(Key.Right);
            layout.PanelSwitch.IsChecked = false;
            Click(ButtonNamed(shell.Settings.Design, WindowText.ThemeModern));
            Click(ButtonNamed(general, Locales.NativeName(Locales.English)));
            var expected = new[]
            {
                "design " + DesignId.Design6, "island " + IslandDesign.Dossier, "scale " + UiScale.Percent50, "font " + FontChoice.SpecialElite,
                "cursor " + CursorChoice.System, "island switch True", "places", "island size 100", "panel shape " + PanelShape.Default.PerRow,
                "island size 125", "panel shape " + (PanelShape.Default.PerRow + 1), "panel False", "theme " + AppTheme.Modern,
                "language " + Locales.English,
            };
            Need(seen.SequenceEqual(expected), "the app's picks saw: " + string.Join(", ", seen));
        }
        finally
        {
            UiLanguage.Use(Locales.Turkish);
        }
    }

    // An app pick's error shows on its own row and leaves the other rows' lines up (the theme's on the theme row); its null (a save that
    // worked) hides every save-error line, from a one-value pick (the font) and from Varsayılana dön alike (the places, the island size,
    // the panel shape and the rival panel's place and size: one disk, so the five fail or work together).
    static void NullClearsErrors()
    {
        const string Full = "disk dolu";
        string? placesAnswer = Full;
        var picks = Shells.NullPicks with
        {
            Design = _ => Full, Places = (_, _) => placesAnswer, IslandSize = _ => placesAnswer, PanelShape = _ => placesAnswer,
            RivalPlace = _ => placesAnswer, RivalSize = _ => placesAnswer, Scale = _ => Full, Theme = _ => Full,
        };
        var shell = ShellSetup.Build(new AppSettings(DesignId.Design5, Theme: AppTheme.Outlast), Locales.Turkish, picks);
        LayOut(shell);
        shell.ShowTab(ShellTab.Settings);
        var general = shell.Settings.General;
        var layout = shell.Settings.Layout;
        var reset = (Button)layout.FindName("ResetButton");
        var lines = new (string Row, TextBlock Line)[]
        {
            ("Tasarım", (TextBlock)shell.Settings.Design.FindName("DesignError")),
            ("Tema", (TextBlock)shell.Settings.Design.FindName("ThemeError")),
            ("Düzen", (TextBlock)layout.FindName("ErrorLine")),
            ("Arayüz boyutu", (TextBlock)general.FindName("ScaleError")),
        };
        bool Up(TextBlock line) => line.Visibility == Visibility.Visible && line.Text == WindowText.SaveFailed(Full);
        Click(shell.Settings.Design.DesignCardButtons[1]);
        Click(ButtonNamed(shell.Settings.Design, WindowText.ThemeModern));
        Click(reset);
        Click(general.ScaleCardButtons[1]);
        foreach (var (row, line) in lines) Need(Up(line), "the " + row + " error is not up after the four failed saves");
        Click(general.FontCardButtons[FontChoices.All.ToList().IndexOf(FontChoice.SpecialElite)]);
        foreach (var (row, line) in lines) Need(line.Visibility != Visibility.Visible, "the font's save left the " + row + " error up");
        Click(general.ScaleCardButtons[2]);
        Need(Up(lines[3].Line), "the size row's error is not up after its failed save");
        placesAnswer = null;
        Click(reset);
        foreach (var (row, line) in lines) Need(line.Visibility != Visibility.Visible, "the places' save left the " + row + " error up");
    }

    static IslandPill LayoutPill(ShellView shell) => (IslandPill)((Grid)shell.Settings.Layout.IslandBlock.Content).Children[0];

    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    // The button under <node> (its logical tree: a page need not be shown) whose accessible name is <name>.
    static Button ButtonNamed(DependencyObject node, string name) =>
        FindNamed(node, name) ?? throw new InvalidOperationException("no button named " + name);

    static Button? FindNamed(DependencyObject node, string name)
    {
        if (node is Button button && AutomationProperties.GetName(button) == name) return button;
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            if (FindNamed(child, name) is { } found) return found;
        return null;
    }

    // --- helpers ---

    static ShellView NewShell(AppTheme theme = AppTheme.Outlast) => Shells.New(theme);

    // The extra item shown and picked with a sample page, laid out (the pictures).
    static void Show(ShellView shell)
    {
        shell.SetExtraTab(SampleLabel, Art.Image(ArtNames.Group), Page());
        shell.ShowTab(ShellTab.Extra);
        LayOut(shell);
    }

    static UIElement Page() => new Border
    {
        Background = Brushes.Transparent,
        Child = new TextBlock { Text = SampleLabel, Foreground = Brushes.White, FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    };

    static RadioButton Tab(ShellView shell) => Radio(shell, "TabExtra");

    static RadioButton Radio(ShellView shell, string name) => (RadioButton)shell.FindName(name);

    static FrameworkElement Rail(ShellView shell) => (FrameworkElement)shell.FindName("Rail");

    static ContentControl Host(ShellView shell) => (ContentControl)shell.FindName("ExtraHost");

    // <part>'s bounds in <ancestor>'s coordinates.
    static Rect BoxIn(FrameworkElement part, Visual ancestor) =>
        part.TransformToAncestor(ancestor).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));

    static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            yield return child;
            foreach (var inner in Descendants(child)) yield return inner;
        }
    }

    static void LayOut(ShellView shell)
    {
        var size = new Size(double.IsNaN(shell.Width) ? ShellFrame.DesignWidth : shell.Width, double.IsNaN(shell.Height) ? ShellFrame.DesignHeight : shell.Height);
        shell.Measure(size);
        shell.Arrange(new Rect(size));
        shell.UpdateLayout();
        shell.Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
    }

    static byte[] Png(ShellView shell)
    {
        LayOut(shell);
        var size = new Size(double.IsNaN(shell.Width) ? ShellFrame.DesignWidth : shell.Width, double.IsNaN(shell.Height) ? ShellFrame.DesignHeight : shell.Height);
        var bmp = new RenderTargetBitmap((int)Math.Round(size.Width * 2), (int)Math.Round(size.Height * 2), 192, 192, PixelFormats.Pbgra32);
        bmp.Render(shell);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    static void Need(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
