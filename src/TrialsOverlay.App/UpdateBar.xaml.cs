using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The slim update bar at the top of the shell page area; collapsed (no space) until shown. Three states: a newer release
/// to download in the browser (<see cref="Show"/>, İndir raises <see cref="DownloadRequested"/>; only when the app cannot
/// update itself), one downloading in the background (<see cref="ShowDownloading"/>, no button) and a downloaded one that
/// installs when the app closes (<see cref="ShowReady"/>, Şimdi yeniden başlat raises <see cref="RestartRequested"/>).
/// </summary>
public partial class UpdateBar : UserControl
{
    enum BarState { Download, Downloading, Ready }

    string? _version;
    BarState _state;

    public event Action? DownloadRequested;

    public event Action? RestartRequested;

    /// <summary>The bar was shown or hidden: the consent bar shares its slot and waits while it shows (one bar at a time).</summary>
    public event Action? SlotChanged;

    public UpdateBar()
    {
        InitializeComponent();
        NoticeMark.Source = RailGlyphs.Icon(PageGlyphs.Download);
    }

    /// <summary>A newer release to download in the browser.</summary>
    public void Show(string version) => Present(version, BarState.Download);

    /// <summary>A newer release the app is downloading itself: the text only, no button.</summary>
    public void ShowDownloading(string version) => Present(version, BarState.Downloading);

    /// <summary>A newer release downloaded and staged: it installs when the app closes, or now with a restart.</summary>
    public void ShowReady(string version) => Present(version, BarState.Ready);

    void Present(string version, BarState state)
    {
        _version = version;
        _state = state;
        Visibility = Visibility.Visible;
        ApplyLanguage();
        SlotChanged?.Invoke();
    }

    /// <summary>Gives <paramref name="other"/> this bar's state: the same release and step, or hidden (a theme switch, <see cref="ShellSetup.Carry"/>).</summary>
    public void CopyTo(UpdateBar other)
    {
        if (_version is { } version) other.Present(version, _state);
        else other.HideBar();
    }

    public void HideBar()
    {
        _version = null;
        _state = BarState.Download;
        Visibility = Visibility.Collapsed;
        SlotChanged?.Invoke();
    }

    public void ApplyLanguage()
    {
        if (_version is null) return;
        BarText.Text = _state switch
        {
            BarState.Ready => WindowText.UpdateReady(_version),
            BarState.Downloading => WindowText.UpdateDownloading(_version),
            _ => WindowText.UpdateAvailable(_version),
        };
        var action = _state == BarState.Ready ? WindowText.UpdateRestart : WindowText.UpdateDownload;
        ActionButton.Content = action;
        ActionButton.Visibility = _state == BarState.Downloading ? Visibility.Collapsed : Visibility.Visible;
        BarText.Margin = new Thickness(0, 0, _state == BarState.Downloading ? 0 : 16, 0);
        AutomationProperties.SetName(ActionButton, action);
        AutomationProperties.SetName(BarText, BarText.Text);
    }

    void OnAction(object sender, RoutedEventArgs e)
    {
        if (_state == BarState.Ready) RestartRequested?.Invoke();
        else if (_state == BarState.Download) DownloadRequested?.Invoke();
    }
}
