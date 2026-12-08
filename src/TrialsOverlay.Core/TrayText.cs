namespace TrialsOverlay.Core;

/// <summary>The tray icon's strings in the active language (<c>Tray.</c> keys).</summary>
public static class TrayText
{
    // The key combination is the same in every language.
    const string Hotkey = " (Ctrl+Shift+H)";

    public static string Exit => Strings.Current.Get("Tray.Exit");

    public static string ToggleLabel(bool hotkeyRegistered) =>
        Strings.Current.Get("Tray.ToggleLabel") + (hotkeyRegistered ? Hotkey : "");

    public static string Tooltip(bool hotkeyRegistered) =>
        hotkeyRegistered ? WindowText.WindowTitle : Strings.Current.Get("Tray.TooltipNoHotkey");
}
