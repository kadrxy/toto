using System.IO;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Background mode's icon in the notification area: the app's logo with the window's title as its tooltip, and a menu of Aç, Şimdi
/// yeniden başlat (only while a staged update waits) and Çık. A left click or a double click opens the window. The icon and its menu are
/// built on the first <see cref="Show"/>; the menu's texts are set again on each right-button press and on a language pick
/// (<see cref="Refresh"/>), not on the menu's Opening event, whose arguments come from an assembly outside the guard's allowlist.
/// WinForms and System.Drawing types are fully qualified (the App csproj removes their usings).
/// </summary>
public sealed class TrayIcon : IDisposable
{
    // The balloon's time on screen (newer Windows versions use their own setting).
    const int BalloonMs = 5000;

    // The balloon after the first close to the background shows once per run, whatever icon the switch built.
    static bool noticeShown;

    readonly Action open, exit, restart;
    readonly Func<bool> restartReady;
    System.Windows.Forms.NotifyIcon? icon;
    System.Windows.Forms.ContextMenuStrip? menu;
    System.Windows.Forms.ToolStripMenuItem? openItem, restartItem, exitItem;
    System.Drawing.Icon? image;

    /// <param name="open">Aç, a left click and a double click: the window shows.</param>
    /// <param name="exit">Çık: the app ends.</param>
    /// <param name="restartReady">Whether a staged update waits: the restart item shows only then.</param>
    /// <param name="restart">Şimdi yeniden başlat: the staged update goes in place and the new version starts.</param>
    public TrayIcon(Action open, Action exit, Func<bool> restartReady, Action restart)
    {
        this.open = open;
        this.exit = exit;
        this.restartReady = restartReady;
        this.restart = restart;
    }

    /// <summary>Whether <see cref="Show"/> has built the icon and its menu.</summary>
    public bool Shown => icon is not null;

    /// <summary>
    /// Builds the icon (<see cref="AppLogo.Ico"/> at the system's small icon size, the window's title as its tooltip) and its menu on the
    /// first call, then puts it in the notification area (<paramref name="visible"/>) or keeps it out.
    /// </summary>
    public void Show(bool visible = true)
    {
        if (icon is null)
        {
            openItem = new System.Windows.Forms.ToolStripMenuItem();
            restartItem = new System.Windows.Forms.ToolStripMenuItem();
            exitItem = new System.Windows.Forms.ToolStripMenuItem();
            openItem.Click += (_, _) => open();
            // Şimdi yeniden başlat and Çık end the app, which disposes this menu: they run from the dispatcher once the menu's own
            // click code has returned (WinForms keeps running it after the handler).
            restartItem.Click += (_, _) => System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(restart);
            exitItem.Click += (_, _) => System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(exit);
            menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add(openItem);
            menu.Items.Add(restartItem);
            menu.Items.Add(exitItem);
            using (var stream = new MemoryStream(AppLogo.Ico()))
                image = new System.Drawing.Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize);
            icon = new System.Windows.Forms.NotifyIcon { Icon = image, Text = WindowText.WindowTitle, ContextMenuStrip = menu };
            icon.MouseClick += OnClick;
            icon.MouseDoubleClick += OnClick;
            icon.BalloonTipClicked += (_, _) => open();
            // The menu opens when the right button goes up: its texts and the restart item are set when it goes down.
            icon.MouseDown += (_, e) =>
            {
                if (e.Button == System.Windows.Forms.MouseButtons.Right) Refresh();
            };
            Refresh();
        }
        icon.Visible = visible;
    }

    void OnClick(object? sender, System.Windows.Forms.MouseEventArgs e)
    {
        if (e.Button == System.Windows.Forms.MouseButtons.Left) open();
    }

    /// <summary>
    /// The menu in the active language (Aç, Şimdi yeniden başlat, Çık), right to left in Arabic, with the restart item shown only while a
    /// staged update waits. Nothing before <see cref="Show"/>.
    /// </summary>
    public void Refresh()
    {
        if (menu is null || openItem is null || restartItem is null || exitItem is null) return;
        openItem.Text = WindowText.TrayOpen;
        restartItem.Text = WindowText.UpdateRestart;
        restartItem.Visible = restartReady();
        exitItem.Text = WindowText.TrayExit;
        menu.RightToLeft = Strings.Current.RightToLeft ? System.Windows.Forms.RightToLeft.Yes : System.Windows.Forms.RightToLeft.No;
    }

    /// <summary>The window closed to the background: the first time in a run a balloon says the app still runs (no icon of its own).</summary>
    public void NoteHidden()
    {
        if (noticeShown || icon is not { Visible: true }) return;
        noticeShown = true;
        icon.ShowBalloonTip(BalloonMs, WindowText.WindowTitle, WindowText.TrayNotice, System.Windows.Forms.ToolTipIcon.None);
    }

    /// <summary>Something the hidden window would show: a balloon, and a click on it opens the window.</summary>
    public void Tell(string text)
    {
        if (icon is { Visible: true }) icon.ShowBalloonTip(BalloonMs, WindowText.WindowTitle, text, System.Windows.Forms.ToolTipIcon.None);
    }

    /// <summary>Takes the icon out of the notification area, then disposes the image, the menu and the icon.</summary>
    public void Dispose()
    {
        if (icon is null) return;
        icon.Visible = false;
        image?.Dispose();
        menu?.Dispose();
        icon.Dispose();
        icon = null;
        menu = null;
        image = null;
        openItem = restartItem = exitItem = null;
    }
}
