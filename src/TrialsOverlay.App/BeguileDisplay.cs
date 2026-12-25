using System.Windows;
using System.Windows.Controls;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>The four numbered Beguile monitors showing a stored code, each lit with its symbol.</summary>
public sealed class BeguileDisplay : UserControl, ILookable, ILanguageAware
{
    readonly BeguileMonitor[] monitors = new BeguileMonitor[4];

    public BeguileDisplay()
    {
        SnapsToDevicePixels = true;
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        for (var i = 0; i < 4; i++)
        {
            monitors[i] = new BeguileMonitor(i + 1, compact: false);
            monitors[i].SetState(null, false, false);
            row.Children.Add(monitors[i]);
        }
        Content = row;
    }

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// <see cref="CodeLook.Dark"/>: the murder machine's plates, 24 px apart; <see cref="CodeLook.Paper"/>: ink boxes in
    /// 128 px columns, 32 px apart; <see cref="CodeLook.Glass"/>: glass plates, 24 px apart. The monitors draw nothing before
    /// the first call. Changing the look keeps the shown code.
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        for (var i = 0; i < 4; i++)
        {
            monitors[i].SetLook(look);
            monitors[i].Margin = new Thickness(i == 0 ? 0 : BeguileMonitor.Gap(look), 0, 0, 0);
        }
    }

    /// <summary>Re-texts the monitors' accessible names and tooltips; the shown code stays.</summary>
    public void ApplyLanguage()
    {
        foreach (var monitor in monitors) monitor.ApplyLanguage();
    }

    /// <summary>Shows a stored code such as "moon spades heart moon". A code that does not parse shows empty screens.</summary>
    public void Show(string code)
    {
        var ok = BeguileCode.TryParse(code, out var symbols);
        for (var i = 0; i < 4; i++) monitors[i].SetState(ok ? symbols[i] : null, false, false);
    }
}
