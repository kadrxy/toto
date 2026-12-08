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

    static Style? pickKey;

    /// <summary>A new button in the Theme's <c>PickKey</c> style (not focusable) with the live Motion feedback of the look.</summary>
    internal static Button NewKey(Feedback feedback)
    {
        pickKey ??= (Style)new ResourceDictionary { Source = new Uri("/TrialsOverlay;component/Theme.xaml", UriKind.Relative) }["PickKey"];
        var button = new Button { Style = pickKey, Focusable = false };
        Motion.SetFeedback(button, feedback);
        return button;
    }
}
