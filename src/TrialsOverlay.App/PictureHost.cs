using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;

namespace TrialsOverlay.App;

/// <summary>
/// Hosts a miniature: a picture only. Hidden from the accessibility tree (what stands beside it carries the name) and unreachable by any
/// keyboard navigation, so its inner buttons can never be invoked.
/// </summary>
internal sealed class PictureHost : Decorator
{
    public PictureHost()
    {
        Focusable = false;
        IsHitTestVisible = false;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.None);
        KeyboardNavigation.SetControlTabNavigation(this, KeyboardNavigationMode.None);
        KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.None);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new HiddenPeer(this);

    sealed class HiddenPeer : FrameworkElementAutomationPeer
    {
        public HiddenPeer(FrameworkElement owner) : base(owner) { }
        protected override List<AutomationPeer>? GetChildrenCore() => null;
        protected override bool IsControlElementCore() => false;
        protected override bool IsContentElementCore() => false;
    }
}
