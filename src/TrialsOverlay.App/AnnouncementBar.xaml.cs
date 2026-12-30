using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The announcement the server sends with the session answer, a strip in the shell's bar slot; collapsed (no space) until there is one.
/// The shell keeps it to Canlı durum without a trial (<see cref="Hold"/>). The cross closes it for good: its id is kept in the settings
/// (<see cref="Closed"/>), and only one with another id shows again.
/// </summary>
public partial class AnnouncementBar : UserControl
{
    Announcement? _told;
    long _closedId;
    bool _held;

    /// <summary>Closed with the cross: the id to keep.</summary>
    public event Action<long>? Closed;

    /// <summary>There is one to show now, or there no longer is: the other bars share the slot.</summary>
    public event Action? SlotChanged;

    public AnnouncementBar()
    {
        InitializeComponent();
        NoticeMark.Source = RailGlyphs.Icon(PageGlyphs.Megaphone);
        ApplyLanguage();
    }

    /// <summary>The id of the last one closed on this computer.</summary>
    public long ClosedId
    {
        get => _closedId;
        set
        {
            _closedId = value;
            Place();
        }
    }

    /// <summary>True while one waits for its place or shows.</summary>
    public bool IsDue => _told is { } told && told.Id != _closedId;

    /// <summary>What the server tells now (null: nothing).</summary>
    public void Show(Announcement? told)
    {
        if (told == _told) return;
        _told = told;
        Place();
        SlotChanged?.Invoke();
    }

    /// <summary>Gives <paramref name="other"/> what this one tells (a theme switch, <see cref="ShellSetup.Carry"/>).</summary>
    public void CopyTo(AnnouncementBar other) => other.Show(_told);

    /// <summary>Not the place for it: another page than Canlı durum, or a trial.</summary>
    public void Hold(bool held)
    {
        _held = held;
        Place();
    }

    void Place()
    {
        var shown = IsDue && !_held;
        if (shown) ApplyLanguage();
        if (shown == (Visibility == Visibility.Visible)) return;
        Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        BeginAnimation(OpacityProperty, shown && Motion.Animates && Window.GetWindow(this) is { IsActive: true }
            ? new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(220))) { EasingFunction = Motion.OutCurve, FillBehavior = FillBehavior.Stop }
            : null);
    }

    public void ApplyLanguage()
    {
        BarText.Text = _told?.In(NotesView.ShowsTurkish) ?? "";
        AutomationProperties.SetName(BarText, BarText.Text);
        AutomationProperties.SetName(CloseButton, WindowText.AnnouncementClose);
    }

    void OnClose(object sender, RoutedEventArgs e)
    {
        if (_told is not { } told) return;
        ClosedId = told.Id;
        SlotChanged?.Invoke();
        Closed?.Invoke(told.Id);
    }
}
