using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The account is not in the app's Discord server and has some days left to join (spec 2026-12-31): the last day and the button. First in the
/// shell's bar slot, on every page, and not to be closed; only a trial on Canlı durum is left alone (<see cref="Hold"/>).
/// <see cref="OnlineAccess"/> says when (<see cref="Show"/>).
/// </summary>
public partial class JoinBar : UserControl
{
    DateTime? _by;
    bool _held;

    public event Action? JoinRequested;

    /// <summary>There is time to tell of now, or there no longer is: the other bars share the slot.</summary>
    public event Action? SlotChanged;

    public JoinBar()
    {
        InitializeComponent();
        NoticeMark.Source = RailGlyphs.Icon(PageGlyphs.Bundled("users-round"));
        ApplyLanguage();
    }

    /// <summary>True while the bar shows or waits for the trial to end.</summary>
    public bool IsDue => _by is not null;

    /// <summary><paramref name="by"/>: when the window locks (UTC); null: nothing to tell.</summary>
    public void Show(DateTime? by)
    {
        if (by == _by) return;
        var changed = (by is null) != (_by is null);
        _by = by;
        Place();
        if (changed) SlotChanged?.Invoke();
    }

    /// <summary>Gives <paramref name="other"/> what this one tells (a theme switch, <see cref="ShellSetup.Carry"/>).</summary>
    public void CopyTo(JoinBar other) => other.Show(_by);

    public void Hold(bool held)
    {
        _held = held;
        Place();
    }

    void Place()
    {
        var shown = IsDue && !_held;
        Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (shown) ApplyLanguage();
    }

    public void ApplyLanguage()
    {
        BarText.Text = _by is { } by ? TextFor(by) : "";
        JoinButton.Content = WindowText.AccessJoin;
        AutomationProperties.SetName(BarText, BarText.Text);
        AutomationProperties.SetName(JoinButton, WindowText.AccessJoin);
    }

    /// <summary>The bar's sentence with the last day.</summary>
    public static string TextFor(DateTime by) => WindowText.JoinBefore(Locales.ShortDate(DateOnly.FromDateTime(by.ToLocalTime()), Strings.Current.Culture));

    void OnJoin(object sender, RoutedEventArgs e) => JoinRequested?.Invoke();
}
