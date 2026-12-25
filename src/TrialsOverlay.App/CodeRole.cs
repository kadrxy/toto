using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace TrialsOverlay.App;

/// <summary>
/// What a part of a code input or display is, written to its <c>AutomationId</c>: a key, a slot, a box or ink (the
/// drawn symbol, a digit, a sign). The render harness and the tests find parts by role instead of by position.
/// </summary>
public static class CodeRole
{
    public const string Key = "code-key", Slot = "code-slot", Box = "code-box", Ink = "code-ink";

    public static void Set(FrameworkElement element, string role) => AutomationProperties.SetAutomationId(element, role);

    /// <summary>The role of an element, or null when it has none.</summary>
    public static string? Of(DependencyObject element) =>
        AutomationProperties.GetAutomationId(element) is { Length: > 0 } role ? role : null;

    /// <summary>
    /// A new button in the active theme's <c>PickKey</c> style (a resource reference, found up the tree or in the
    /// application's resources) that is not focusable, with the live Motion feedback of the look.
    /// </summary>
    internal static Button NewKey(Feedback feedback)
    {
        var button = new Button { Focusable = false };
        button.SetResourceReference(FrameworkElement.StyleProperty, "PickKey");
        Motion.SetFeedback(button, feedback);
        return button;
    }
}
