using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The consent bar (review I1) in the update bar's look; collapsed (no space) until shown. A session signed in under the
/// 1.2.0 consent text sends no game profile id until its user accepts the new text here once: Kabul ediyorum raises
/// <see cref="AcceptRequested"/>, the drawn close glyph (accessible name Sonra) raises <see cref="LaterRequested"/>.
/// <see cref="OnlineAccess"/> decides when it is due (<see cref="ShowBar"/>, window mode only); it shares one slot with the
/// announcement and the update bar, which go first: while one of them shows, a due consent bar waits (<see cref="Hold"/>, wired by
/// <see cref="ShellView"/>) and shows when they are gone (review S2d-r2 I1).
/// </summary>
public partial class ConsentBar : UserControl
{
    bool _due, _held;

    public event Action? AcceptRequested;

    public event Action? LaterRequested;

    public ConsentBar()
    {
        InitializeComponent();
        NoticeMark.Source = RailGlyphs.Icon(PageGlyphs.Info);
        ApplyLanguage();
    }

    /// <summary>True while the consent is asked for, shown or waiting behind another bar.</summary>
    public bool IsDue => _due;

    /// <summary>The consent is due: the bar shows unless another one holds the slot.</summary>
    public void ShowBar()
    {
        _due = true;
        Place();
    }

    /// <summary>The consent is not due (accepted, Sonra, a locked gate, signed out).</summary>
    public void HideBar()
    {
        _due = false;
        Place();
    }

    /// <summary>
    /// Gives <paramref name="other"/> whether the consent is due (a theme switch, <see cref="ShellSetup.Carry"/>); whether it waits
    /// behind another bar stays the other shell's own.
    /// </summary>
    public void CopyTo(ConsentBar other)
    {
        if (_due) other.ShowBar();
        else other.HideBar();
    }

    /// <summary>Another bar has the slot (<paramref name="held"/>) or none does: one bar at a time, this one last.</summary>
    public void Hold(bool held)
    {
        _held = held;
        Place();
    }

    void Place()
    {
        var shown = _due && !_held;
        Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (shown) ApplyLanguage();
    }

    public void ApplyLanguage()
    {
        BarText.Text = WindowText.ConsentNew;
        AcceptButton.Content = WindowText.ConsentAccept;
        AutomationProperties.SetName(AcceptButton, WindowText.ConsentAccept);
        AutomationProperties.SetName(LaterButton, WindowText.ConsentLater);
        AutomationProperties.SetName(BarText, BarText.Text);
    }

    void OnAccept(object sender, RoutedEventArgs e) => AcceptRequested?.Invoke();

    void OnLater(object sender, RoutedEventArgs e) => LaterRequested?.Invoke();
}
