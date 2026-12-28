using System.Windows;
using System.Windows.Controls;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// İlerleme: the way to a level (<see cref="CalculatorView"/>, Hesaplayıcı) and what gives score and XP (<see cref="TacticsView"/>,
/// Taktikler), one at a time under the page's two tabs. The shown one follows the store while the page is shown; it is read again each
/// time it is opened.
/// </summary>
public partial class ProgressView : UserControl
{
    readonly SegmentRow tabs = new(2);
    ProgressStore? store;

    public ProgressView()
    {
        InitializeComponent();
        Tabs.Child = tabs;
        tabs.Picked += index => Show(index == 1, Motion.Animates);
        // The column keeps its place when the scroll bar shows (as İstatistik's).
        if (!PageGlyphs.DrawsArt)
        {
            Column.HorizontalAlignment = HorizontalAlignment.Left;
            Scroll.SizeChanged += (_, e) => Column.Margin = new Thickness(Math.Max(0, (e.NewSize.Width - Column.Width) / 2), 0, 0, 20);
        }
        else
        {
            // The plate is taller than the room above the page: its veil runs out under the two tabs' cards, so nothing scrolls.
            Head.Height = 64;
            Head.Margin = Body.Margin = default;
            Title.Margin = new Thickness(0, -16, 0, -16);
            Column.Margin = new Thickness(0, 0, 0, 14);
        }
        ApplyLanguage();
    }

    public CalculatorView Calculator => CalculatorHost;

    public TacticsView Tactics => TacticsHost;

    /// <summary>Taktikler is the tab shown.</summary>
    public bool ShowsTactics => TacticsHost.Visibility == Visibility.Visible;

    public void Bind(ProgressStore next)
    {
        Release();
        store = next;
        store.Changed += Follow;
        CalculatorHost.Bind(next);
        TacticsHost.Bind(next);
        Follow();
    }

    /// <summary>Stops following the store (the shell is being replaced, <see cref="ShellView.Release"/>).</summary>
    public void Release()
    {
        if (store is not null) store.Changed -= Follow;
    }

    /// <summary>The page is opened after another one: read again, at its top.</summary>
    public void Open(bool animate)
    {
        Refresh(animate);
        Scroll.ScrollToTop();
    }

    /// <summary>Another page is shown: Taktikler lets go of its drawings, which it makes anew whenever it is shown.</summary>
    public void Close() => TacticsHost.Clear();

    /// <summary>Gives <paramref name="other"/> the tab shown and the open form (a theme switch, <see cref="ShellSetup.Carry"/>).</summary>
    public void CopyTo(ProgressView other)
    {
        CalculatorHost.CopyTo(other.CalculatorHost);
        other.ShowTactics(ShowsTactics);
    }

    /// <summary>Shows Taktikler or Hesaplayıcı.</summary>
    public void ShowTactics(bool on)
    {
        tabs.Selected = on ? 1 : 0;
        Show(on, false);
    }

    public void ApplyLanguage()
    {
        Title.Text = WindowText.TabProgress;
        Tabs.HorizontalAlignment = Strings.Current.RightToLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        tabs.SetLabels(new[] { WindowText.ProgressCalculator, WindowText.ProgressTactics });
        CalculatorHost.ApplyLanguage();
        if (TacticsHost.Content is not null) TacticsHost.Refresh(false);
    }

    void Show(bool tactics, bool animate)
    {
        CalculatorHost.Visibility = tactics ? Visibility.Collapsed : Visibility.Visible;
        TacticsHost.Visibility = tactics ? Visibility.Visible : Visibility.Collapsed;
        if (!tactics) TacticsHost.Clear();
        if (Visibility == Visibility.Visible) Refresh(animate);
    }

    // The page is drawn while it is shown only; opening it draws it.
    void Follow()
    {
        if (Visibility == Visibility.Visible) Refresh(false);
    }

    void Refresh(bool animate)
    {
        if (ShowsTactics) TacticsHost.Refresh(animate);
        else CalculatorHost.Refresh(animate);
    }
}
