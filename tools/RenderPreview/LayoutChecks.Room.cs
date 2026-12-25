using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TrialsOverlay.App;
using TrialsOverlay.Core;

// LAYOUT-CHECK room-*: Düzen's screen in the page area it has (the live feedback of 2026-12-24, ruling L18: "bu kısım ufak duruyor"). The
// screen is the game area's aspect fitted into MiniatureFit's box for the page area: 620 x 428 in the normal window, grown by what a larger
// page area has beyond 1120 x 684. Every reading is in the settings view's own design px (the shell laid out at its design size, as the
// window's Viewbox lays it out before scaling it), on the owner's work area of 1706.67 x 912 DIP (2560 x 1440 at 150 %, a 16:9 game area).
//   room-75-<tr|ar>-<modern|outlast>: maximized at 75 % (a page area of about 2212 x 1180): the arrangement below, the screen well above 620.
//   room-normal-16x9: the normal window: the page area is 1120 x 684 and the screen 620 wide, as before; the arrangement below.
//   room-share-75: the blocks keep their share of the screen (their size and place over the screen's are the normal window's), and one drag
//   and one arrow press give the same saved place in the normal window and maximized at 75 %.
//   room-auto-maximized: maximized at Otomatik (a page area of about 1283 x 684): the screen grows to the box that room gives.
//   room-tabs-<normal|75>: Genel, then Düzen, then Genel again: the title, the tab strip (and the fill under the picked tab) and Genel's
//   1000 px column stay where they were, centred in the page area.
// The arrangement: the screen at MiniatureFit's scale for the settings view's size, the screen, the 24 px gap and the 356 px controls
// column (the controls first in Arabic) centred as a pair in the page area and top-aligned 8 px under the tab strip, nothing overlapping,
// every part inside the page area above the settings view's bottom margin, the page neither scrolled nor clipped, both blocks at their places.
// Part of LayoutChecks (the check list and the shared helpers are in LayoutChecks.cs).

static partial class LayoutChecks
{
    const double Gap = 24, ControlsWidth = 356;

    // Düzen's scene (or <build>) in the shell maximized on the owner's work area at <choice>, laid out at the shell's design size.
    static (ShellView Shell, MaximizedFrame Frame) RoomMaximized(AppTheme theme, UiScale choice, Action<ShellView>? build = null)
    {
        var shell = Shells.New(theme);
        (build ?? (s => Scene(s)))(shell);
        var frame = ShellFrame.Maximized(new Edges(0, 0, 0, 0), MaximizedWidth, MaximizedHeight, choice);
        ShellFit.Maximize(shell, frame);
        LayOut(shell);
        Need(Near(shell.Settings.ActualWidth, frame.PageAreaWidth, 0.5) && Near(shell.Settings.ActualHeight, frame.PageAreaHeight, 0.5),
            "the settings view is " + shell.Settings.ActualWidth + " x " + shell.Settings.ActualHeight + ", the page area " + frame.PageAreaWidth + " x " + frame.PageAreaHeight);
        return (shell, frame);
    }

    // The same in the normal window (1184 x 720).
    static ShellView RoomNormal(AppTheme theme, Action<ShellView>? build = null)
    {
        var shell = Shells.New(theme);
        ShellFit.Restore(shell);
        (build ?? (s => Scene(s)))(shell);
        LayOut(shell);
        return shell;
    }

    // The arrangement (see the header) on Düzen as laid out; returns the numbers for the report line.
    static string Arrangement(ShellView s, string what)
    {
        var settings = s.Settings;
        var page = settings.Layout;
        var (pageWidth, pageHeight) = (settings.ActualWidth, settings.ActualHeight);
        var scale = MiniatureFit.Scale(pageWidth, pageHeight, Area.Width, Area.Height);
        Need(Near(page.FrameScale, scale, 1e-12), what + ": the screen's scale is " + page.FrameScale + ", MiniatureFit gives " + scale + " for the page area " + pageWidth + " x " + pageHeight);
        var (fw, fh) = FrameSize(page);
        var screen = (FrameworkElement)page.FindName("Screen");
        var controls = (FrameworkElement)page.FindName("Controls");
        var strip = (FrameworkElement)settings.FindName("TabStrip");
        var screenBox = Box(screen, settings);
        var controlsBox = Box(controls, settings);
        Need(Near(screenBox.Width, fw, 0.5) && Near(screenBox.Height, fh, 0.5), what + ": the screen is laid out " + screenBox.Size + ", its scale gives " + fw + " x " + fh);
        Need(Near(controlsBox.Width, ControlsWidth, 0.5), what + ": the controls are " + controlsBox.Width + " wide");
        // The pair centred in the page area, the screen first in the page's flow.
        var left = (pageWidth - (fw + Gap + ControlsWidth)) / 2;
        var (screenLeft, controlsLeft) = Strings.Current.RightToLeft ? (left + ControlsWidth + Gap, left) : (left, left + fw + Gap);
        Need(Near(screenBox.Left, screenLeft, 0.5) && Near(controlsBox.Left, controlsLeft, 0.5),
            what + ": the screen starts at " + screenBox.Left + " and the controls at " + controlsBox.Left + ", the arrangement says " + screenLeft + " and " + controlsLeft);
        var top = Box(strip, settings).Bottom + 8;
        Need(Near(screenBox.Top, top, 0.5) && Near(controlsBox.Top, top, 0.5),
            what + ": the screen's top is " + screenBox.Top + " and the controls' " + controlsBox.Top + ", 8 under the tab strip is " + top);
        Need(screenBox.Right <= controlsBox.Left + 0.5 || controlsBox.Right <= screenBox.Left + 0.5, what + ": the controls " + controlsBox + " overlap the screen " + screenBox);
        // Inside the page area, above the settings view's own bottom margin.
        var bottom = pageHeight - ((FrameworkElement)settings.Content).Margin.Bottom;
        foreach (var part in new[] { screen, controls, (FrameworkElement)page.FindName("Row"), ResetButton(page) })
        {
            var box = Box(part, settings);
            Need(box.Left >= -0.5 && box.Top >= -0.5 && box.Right <= pageWidth + 0.5 && box.Bottom <= bottom + 0.5,
                what + ": " + part.Name + " at " + box + " leaves the page area (" + pageWidth + " x " + bottom + ")");
        }
        // Neither scrolled nor clipped: the page and the column want no more than they have, and no shown scroller can scroll.
        var column = (FrameworkElement)settings.Content;
        Need(page.DesiredSize.Width <= page.ActualWidth + 0.5 && page.DesiredSize.Height <= page.ActualHeight + 0.5,
            what + ": Düzen wants " + page.DesiredSize + " in " + page.ActualWidth + " x " + page.ActualHeight);
        Need(column.DesiredSize.Width <= pageWidth + 0.5 && column.DesiredSize.Height <= pageHeight + 0.5,
            what + ": the settings column wants " + column.DesiredSize + " in " + pageWidth + " x " + pageHeight);
        var scrolling = Descendants(settings).OfType<ScrollViewer>()
            .Where(v => VisualReading.Shown(v, settings) && (v.ScrollableHeight > 0 || v.ScrollableWidth > 0)).ToList();
        Need(scrolling.Count == 0, what + ": " + scrolling.Count + " shown scroller(s) can scroll");
        foreach (var block in Blocks(page)) AtItsPlace(page, block);
        return $"page area {pageWidth:0.#} x {pageHeight:0.#}, screen {fw:0.#} x {fh:0.#} at {screenBox.Left:0.#},{screenBox.Top:0.#}, controls at {controlsBox.Left:0.#}";
    }

    static void RoomLine(string name, string detail) => Console.WriteLine("LAYOUT-ROOM " + name + " " + detail);

    // Maximized at 75 % in the active language and <theme>: the arrangement, the screen well above today's 620.
    static void Room75(AppTheme theme)
    {
        var (shell, _) = RoomMaximized(theme, UiScale.Percent75);
        var what = Strings.Current.Language[..2] + " " + theme;
        var detail = Arrangement(shell, what);
        var (fw, _) = FrameSize(shell.Settings.Layout);
        Need(fw > 2 * MiniatureFit.BoxWidth, what + ": the screen is only " + fw + " wide");
        RoomLine("room-75-" + what, detail);
    }

    // The normal window: the page area is the design size, the screen 620 wide for the 16:9 area (today's rule exactly), the arrangement.
    static void RoomNormal16x9(ShellView unused)
    {
        var shell = RoomNormal(AppTheme.Modern);
        var settings = shell.Settings;
        Need(Near(settings.ActualWidth, ShellFrame.PageWidth, 1e-6) && Near(settings.ActualHeight, ShellFrame.PageHeight, 1e-6),
            "the normal window's page area is " + settings.ActualWidth + " x " + settings.ActualHeight);
        var page = settings.Layout;
        // Bit for bit today's rule.
        Need(page.FrameScale == Math.Min(620 / Area.Width, 428 / Area.Height), "the screen's scale is " + page.FrameScale + ", today's rule gives " + 620 / Area.Width);
        Need(Near(FrameSize(page).Width, 620, 1e-9), "the screen is " + FrameSize(page).Width + " wide");
        RoomLine("room-normal-16x9", Arrangement(shell, "normal"));
    }

    // The blocks' share of the screen and one drag and one arrow press, in the normal window and maximized at 75 %.
    static void RoomShare(ShellView unused)
    {
        var normal = RoomNormal(AppTheme.Modern);
        var (large, _) = RoomMaximized(AppTheme.Modern, UiScale.Percent75);
        var small = normal.Settings.Layout;
        var big = large.Settings.Layout;
        Need(FrameSize(big).Width > 2 * FrameSize(small).Width, "the maximized screen is " + FrameSize(big).Width + " wide, the normal one " + FrameSize(small).Width);
        foreach (var (a, b) in new[] { (small.IslandBlock, big.IslandBlock), (small.PanelBlock, big.PanelBlock) })
        {
            var (shareA, shareB) = (Share(small, a), Share(big, b));
            Need(Near(shareA.X, shareB.X, 1e-9) && Near(shareA.Y, shareB.Y, 1e-9) && Near(shareA.Width, shareB.Width, 1e-9) && Near(shareA.Height, shareB.Height, 1e-9),
                NameOf(a) + " takes " + shareA + " of the normal screen and " + shareB + " of the maximized one");
        }
        // The island's centre dropped at the same point of each screen, clear of the guides and the inset (no snap in either).
        foreach (var page in new[] { small, big })
        {
            var (fw, fh) = FrameSize(page);
            Drag(page.IslandBlock, new Point(0.3 * fw, 0.62 * fh));
            Need(Press(page.PanelBlock, Key.Right), "the panel did not take Right");
        }
        Need(Near(small.IslandBlock.Place.X, big.IslandBlock.Place.X, 1e-9) && Near(small.IslandBlock.Place.Y, big.IslandBlock.Place.Y, 1e-9),
            "the same drop saves " + small.IslandBlock.Place + " in the normal window and " + big.IslandBlock.Place + " maximized");
        Need(Near(small.PanelBlock.Place.X, big.PanelBlock.Place.X, 1e-9) && Near(small.PanelBlock.Place.Y, big.PanelBlock.Place.Y, 1e-9),
            "the same arrow press saves " + small.PanelBlock.Place + " in the normal window and " + big.PanelBlock.Place + " maximized");
        Need(small.IslandBlock.Place != HudPlace.IslandDefault && small.PanelBlock.Place != HudPlace.PanelDefault, "the drop or the press moved nothing");
        RoomLine("room-share-75", "island " + big.IslandBlock.Place + ", panel " + big.PanelBlock.Place);
    }

    // A block's rectangle over the screen's size.
    static Rect Share(LayoutPage page, HudBlock block)
    {
        var (fw, fh) = FrameSize(page);
        var b = block.Bounds;
        return new Rect(b.Left / fw, b.Top / fh, b.Width / fw, b.Height / fh);
    }

    // Maximized at Otomatik: the page area is wider than 1120 (about 1283 x 684), and the screen grows to the box it gives.
    static void RoomAuto(ShellView unused)
    {
        var (shell, frame) = RoomMaximized(AppTheme.Modern, UiScale.Auto);
        Need(frame.PageAreaWidth > ShellFrame.PageWidth + 100, "the Otomatik page area is only " + frame.PageAreaWidth + " wide");
        var detail = Arrangement(shell, "Otomatik");
        var (fw, _) = FrameSize(shell.Settings.Layout);
        Need(fw > MiniatureFit.BoxWidth + 100, "the screen is only " + fw + " wide in a page area of " + frame.PageAreaWidth);
        RoomLine("room-auto-maximized", detail);
    }

    // Genel, Düzen, Genel: the title, the tab strip, the fill under the picked tab and Genel's column stay put, centred in the page area.
    static void RoomTabs(bool maximized)
    {
        void OnGeneral(ShellView s)
        {
            Scene(s);
            s.Settings.ShowPage(SettingsPage.General);
        }
        var shell = maximized ? RoomMaximized(AppTheme.Modern, UiScale.Percent75, OnGeneral).Shell : RoomNormal(AppTheme.Modern, OnGeneral);
        var settings = shell.Settings;
        var plate = (FrameworkElement)settings.FindName("Title");
        var strip = (FrameworkElement)settings.FindName("TabStrip");
        var host = (FrameworkElement)settings.FindName("SegHost");
        var indicator = (FrameworkElement)settings.FindName("SegIndicator");
        var centre = settings.ActualWidth / 2;
        Rect[] Frame() => new[] { Box(plate, settings), Box(strip, settings) };
        void Centred(Rect box, double width, string name) =>
            Need(Near(box.Width, width, 0.5) && Near((box.Left + box.Right) / 2, centre, 0.5), name + " is " + box + ", expected " + width + " wide centred at " + centre);
        void Same(Rect[] was, Rect[] now, string when)
        {
            for (var i = 0; i < was.Length; i++)
                Need(Near(was[i].Left, now[i].Left, 1e-6) && Near(was[i].Top, now[i].Top, 1e-6) && Near(was[i].Width, now[i].Width, 1e-6) && Near(was[i].Height, now[i].Height, 1e-6),
                    new[] { "the title", "the tab strip", "Genel's column" }[i] + " moved " + when + ": " + was[i] + " -> " + now[i]);
        }
        void FillUnder(string tabName)
        {
            var tab = Box((FrameworkElement)settings.FindName(tabName), host);
            var fill = Box(indicator, host);
            Need(Near(fill.Left, tab.Left, 0.5) && Near(fill.Width, tab.Width, 0.5), "the fill is at " + fill + ", " + tabName + " at " + tab);
        }
        var frame = Frame();
        var column = Box(settings.General, settings);
        Centred(frame[0], 1000, "the title");
        Centred(frame[1], 1000, "the tab strip");
        Centred(column, 1000, "Genel's column");
        FillUnder("SegGeneral");
        settings.ShowPage(SettingsPage.Layout);
        LayOut(shell);
        Same(frame, Frame(), "on Düzen");
        FillUnder("SegLayout");
        Arrangement(shell, maximized ? "75 %" : "normal");
        settings.ShowPage(SettingsPage.General);
        LayOut(shell);
        Same(frame.Append(column).ToArray(), Frame().Append(Box(settings.General, settings)).ToArray(), "back on Genel");
        FillUnder("SegGeneral");
        RoomLine("room-tabs-" + (maximized ? "75" : "normal"), "plate " + frame[0] + ", tab strip " + frame[1] + ", Genel " + column);
    }
}
