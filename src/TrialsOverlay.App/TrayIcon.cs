using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The notification-area icon with a Show/Hide and an Exit entry.</summary>
internal sealed class TrayIcon : IDisposable
{
    readonly System.Windows.Forms.NotifyIcon _icon;
    readonly System.Windows.Forms.ContextMenuStrip _menu;
    readonly System.Drawing.Icon _image;
    bool _disposed;

    public TrayIcon(bool hotkeyRegistered, Action onToggle, Action onExit)
    {
        string tooltip = TrayText.Tooltip(hotkeyRegistered);
        string firstLabel = TrayText.ToggleLabel(hotkeyRegistered);
        _image = AppLogo.TrayIcon();
        _menu = new System.Windows.Forms.ContextMenuStrip();
        _menu.Items.Add(firstLabel, null, (_, _) => onToggle());
        _menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        _menu.Items.Add(TrayText.Exit, null, (_, _) => onExit());

        _icon = new System.Windows.Forms.NotifyIcon
        {
            Text = tooltip,
            Icon = _image,
            ContextMenuStrip = _menu,
            Visible = true,
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _image.Dispose();
    }
}
