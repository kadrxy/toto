using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A stored broadcast code on the entry's 30-button panel (spec A): the shared <see cref="BroadcastPanel"/> drawing,
/// read-only (no key takes a click, the mouse passes through, nothing takes focus), the code's six keys in the pressed
/// red (<see cref="BroadcastLights"/>) and the rest as the entry draws them. At its right, in the place of the entry's
/// slots and at the same size, is the side column the layout fills (<see cref="SetSide"/>), so the panel sits where the
/// entry's panel sits.
/// </summary>
public partial class BroadcastDisplay : UserControl, ILookable
{
    readonly BroadcastPanel panel = new(null);

    public BroadcastDisplay()
    {
        InitializeComponent();
        PanelHost.Child = panel;
    }

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look => panel.Look;

    /// <summary>
    /// <see cref="CodeLook.Dark"/> is the entry's dark panel (designs 5 and 6), <see cref="CodeLook.Paper"/> its paper panel
    /// (design 7), <see cref="CodeLook.Glass"/> its glass panel (Modern). The panel draws nothing before the first call.
    /// Changing the look keeps the code.
    /// </summary>
    public void SetLook(CodeLook look) => panel.SetLook(look);

    /// <summary>
    /// Shows a stored code such as "C01 I14 L25": its keys lit, none dimmed. A code that does not parse shows nothing
    /// (the panel is hidden; the side column stays).
    /// </summary>
    public void Show(string code)
    {
        var lights = BroadcastLights.Of(code);
        panel.Visibility = lights is null ? Visibility.Collapsed : Visibility.Visible;
        panel.Mark(lights is null ? (_, _) => false : lights.IsLit, (_, _) => false);
        // The panel is a picture of the code: a screen reader reads the code itself.
        AutomationProperties.SetName(panel, BroadcastCode.TryParse(code, out var pairs) ? BroadcastCode.Format(pairs) : "");
    }

    /// <summary>
    /// Puts <paramref name="element"/> in the side column (212 wide, centred on the panel's height), in place of any
    /// element put there before; null empties it. The element must not have a parent. The column takes clicks (Düzelt).
    /// </summary>
    public void SetSide(UIElement? element) => SideHost.Child = element;

    /// <summary>What the side column holds, as last given to <see cref="SetSide"/>.</summary>
    public UIElement? Side => SideHost.Child;
}
