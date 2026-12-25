using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The optional REF number of a seedless run (spec 2026-12-18-seedless-codes): the seed row's value as a button (the seed
/// text, <c>???</c> while none is known; its accessible name is <see cref="WindowText.RefPrompt"/>) that opens a small field for the
/// number on the trial's end screen. The field is a display fed by the window's keys, like the Murder keypad (R10): digits
/// without Shift (at most three), Backspace, Enter, Esc; it is no TextBox and takes no focus of its own: the window keeps it.
/// While it is open every key is taken. Enter with a number from 1 to 999 (<see cref="RefNumber.TryParse"/>) closes it and
/// calls <c>accepted</c>; any other text shows <see cref="WindowText.RefInvalid"/> in red and the field stays open.
/// Built in code like <see cref="LastTrialButtons"/>; the live view owns it and lends <see cref="View"/> to the layout.
/// </summary>
public sealed class RefEntry
{
    const int MaxDigits = 3;
    const double FieldHeight = 24;

    /// <summary>
    /// Set on <see cref="View"/>: true while the field is open. A layout reads it (<see cref="IsOpenOn"/>) to make room: the
    /// seed row's short label (the candidates' count) steps aside while the player types a number.
    /// </summary>
    public static readonly DependencyProperty OpenProperty = DependencyProperty.RegisterAttached(
        "Open", typeof(bool), typeof(RefEntry), new PropertyMetadata(false));

    /// <summary>True when <paramref name="view"/> is a <see cref="RefEntry"/>'s view and its field is open.</summary>
    public static bool IsOpenOn(FrameworkElement? view) => view is not null && (bool)view.GetValue(OpenProperty);

    readonly FrameworkElement resources;
    readonly Action<int> accepted;
    readonly StackPanel view = new() { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
    readonly Button prompt = new() { Focusable = false, HorizontalAlignment = HorizontalAlignment.Left };
    readonly TextBlock promptText = new() { VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
    readonly Border field = new() { Height = FieldHeight, MinWidth = 76, HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
    readonly TextBlock digits = new() { VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
    readonly TextBlock placeholder = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly Rectangle caret = new() { Width = 1.5, Height = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(1, 0, 0, 0) };
    readonly TextBlock line = new() { Visibility = Visibility.Collapsed };
    string text = "";
    bool open;
    bool invalid;
    CodeLook look = CodeLook.Dark;
    bool looked;   // SetLook ran once: a repeat with the same look has nothing to rebuild

    /// <param name="resources">Where the fonts and the red come from: the live view.</param>
    /// <param name="accepted">Gets the REF number (1 to 999) after Enter on a valid one; the field is closed by then.</param>
    public RefEntry(FrameworkElement resources, Action<int> accepted)
    {
        this.resources = resources;
        this.accepted = accepted;

        prompt.Template = PromptTemplate();
        prompt.Content = promptText;
        prompt.Click += (_, _) => Open(true);
        promptText.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
        promptText.FontWeight = FontWeights.Bold;

        digits.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
        digits.FontWeight = FontWeights.Bold;
        placeholder.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
        placeholder.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey); // language text
        var inner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        inner.Children.Add(digits);
        inner.Children.Add(caret);
        var content = new Grid { Margin = new Thickness(7, 0, 7, 0) };
        content.Children.Add(placeholder);
        content.Children.Add(inner);
        field.Child = content;
        AutomationProperties.SetLiveSetting(line, AutomationLiveSetting.Assertive);

        line.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        line.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
        line.HorizontalAlignment = HorizontalAlignment.Left;
        line.FontWeight = FontWeights.SemiBold;

        SetSeed("???");
        SetLook(CodeLook.Dark);
        ApplyLanguage();
    }

    /// <summary>Where <see cref="Open"/> puts the keyboard focus (the window). A seam: an offscreen harness holds no keyboard focus.</summary>
    public Action<IInputElement> FocusTo { get; set; } = element => Keyboard.Focus(element);

    /// <summary>Raised after every change of the field (opened, a digit, closed, the red line): a layout that reads
    /// <see cref="IsOpenOn"/> has to draw the card again.</summary>
    public event Action? Changed;

    /// <summary>The part the layout places in the seed row, in place of the seed text.</summary>
    public FrameworkElement View => view;

    /// <summary>Takes <see cref="View"/> out of its old parent and returns it, for a layout to place.</summary>
    public FrameworkElement Lend()
    {
        CodeParts.Detach(view);
        Lends++;
        return view;
    }

    /// <summary>True while <see cref="View"/> is the child of a host (a layout's REF slot): lending it again is then not needed.</summary>
    public bool IsHosted => view.Parent is Decorator host && ReferenceEquals(host.Child, view);

    /// <summary>How often <see cref="View"/> was detached for a layout and how often its look was rebuilt: a live card that only
    /// ticks (every second) must change neither (final review M1; the harness reads them).</summary>
    public int Lends { get; private set; }

    /// <summary>See <see cref="Lends"/>.</summary>
    public int LookBuilds { get; private set; }

    /// <summary>True while the field is open (it takes every window key).</summary>
    public bool IsOpen => open;

    /// <summary>The digits typed so far (empty while closed).</summary>
    public string Text => text;

    /// <summary>True while the red line shows (Enter with something that is not a REF number).</summary>
    public bool ShowsInvalid => open && invalid;

    /// <summary>The text of the button: the seed the card shows (<c>???</c> until a REF number gives one).</summary>
    public void SetSeed(string seedText) => promptText.Text = seedText;

    /// <summary>The ink of the field: light on the dark page, dark on design 7's paper, the Glass tokens under Modern. Keeps what is typed.</summary>
    public void SetLook(CodeLook next)
    {
        if (looked && look == next) return;
        looked = true;
        LookBuilds++;
        look = next;
        var paper = next == CodeLook.Paper;
        var size = paper ? 17.0 : 19.0;
        promptText.FontSize = size;
        digits.FontSize = size;
        placeholder.FontSize = paper ? 15 : 16;
        // Dark (designs 5 and 6) and Glass: the red line under the field, at most two lines in the seed column. Paper (design 7): one line
        // left of the field in the row's leader room (its row is a single line high).
        view.Orientation = paper ? Orientation.Horizontal : Orientation.Vertical;
        view.Children.Clear();
        if (paper) view.Children.Add(line);
        view.Children.Add(prompt);
        view.Children.Add(field);
        if (!paper) view.Children.Add(line);
        line.TextWrapping = paper ? TextWrapping.NoWrap : TextWrapping.Wrap;
        line.MaxWidth = paper ? 330 : 130;
        line.FontSize = paper ? 13 : 11;
        line.Margin = paper ? new Thickness(0, 0, 12, 0) : new Thickness(0, 3, 0, 0);
        line.VerticalAlignment = VerticalAlignment.Center;
        var ink = LookTokens.Pick(next, Brushes.White, PaperInk.Ink, GlassInk.Ink);
        promptText.Foreground = ink;
        digits.Foreground = ink;
        caret.Fill = ink;
        foreach (var number in new[] { promptText, digits })
        {
            if (next == CodeLook.Glass) GlassInk.Digits(number);
            else
            {
                number.FontWeight = FontWeights.Bold;
                number.ClearValue(Typography.NumeralAlignmentProperty);
            }
        }
        prompt.BorderBrush = LookTokens.Pick(next, SpacedText.Hex("#80FFFFFF"), PaperInk.Line, GlassInk.Lines);
        prompt.BorderThickness = new Thickness(0, 0, 0, next == CodeLook.Glass ? 1 : 2);
        placeholder.Foreground = LookTokens.Pick(next, SpacedText.Hex("#73FFFFFF"), PaperInk.Faint, GlassInk.Faint);
        line.Foreground = LookTokens.Pick(next, (Brush)resources.FindResource("Red"), PaperInk.Red, GlassInk.Red);
        field.CornerRadius = new CornerRadius(next == CodeLook.Glass ? GlassInk.KeyRadius : 3);
        field.BorderThickness = new Thickness(next == CodeLook.Glass ? 1 : 1.5);
        Refresh(false);
    }

    /// <summary>Re-texts the button's name, the placeholder and the red line in the active language. Keeps what is typed.</summary>
    public void ApplyLanguage()
    {
        AutomationProperties.SetName(prompt, WindowText.RefPrompt);
        prompt.ToolTip = WindowText.RefPrompt;
        AutomationProperties.SetName(field, WindowText.RefPrompt);
        placeholder.Text = WindowText.RefPlaceholder;
        line.Text = WindowText.RefInvalid;
    }

    /// <summary>
    /// Shows the empty field and moves the keyboard focus from any control to the window itself: the digits then go through the
    /// window's key path (<c>PreviewKeyDown</c>, R10), which stays alive. Clearing the focus instead would leave
    /// the window with no keyboard target and no key event at all (owner's live test, 2026-12-19).
    /// </summary>
    public void Open(bool focusWindow = true)
    {
        open = true;
        invalid = false;
        text = "";
        // Quick entry opens it from a hotkey while another app is in front: moving the focus then could activate this window.
        if (focusWindow && Window.GetWindow(view) is { } window) FocusTo(window);
        Refresh();
    }

    /// <summary>Closes the field and drops its digits. Nothing happens when it is already closed.</summary>
    public void Close()
    {
        if (!open) return;
        open = false;
        invalid = false;
        text = "";
        Refresh();
    }

    /// <summary>
    /// A key from the window. Closed: false. Open: taken (true), Alt combinations apart. Digits without Shift append up to three, Backspace
    /// removes one, Enter accepts a valid number or shows the red line, Esc closes; Alt combinations (Key.System) are not taken;
    /// every other key is ignored. The modifiers come from the caller: the window's path passes the keyboard's, quick entry's
    /// passes none (they are stale in a background window).
    /// </summary>
    public bool HandleKey(Key key, ModifierKeys modifiers)
    {
        if (!open) return false;
        // Alt combinations (Alt+F4 arrives as Key.System) are the system's: the field stays open and the key goes on to the
        // window. The code section still never sees a key while the field is open (LiveView.HandleKey returns at once).
        if (key == Key.System) return false;
        if (key == Key.Escape) { Close(); return true; }
        if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0) return true;
        if (key is Key.Enter or Key.Return)
        {
            if (RefNumber.TryParse(text, out var number))
            {
                Close();
                accepted(number);
            }
            else
            {
                invalid = true;
                Refresh();
            }
            return true;
        }
        if (key == Key.Back)
        {
            if (text.Length > 0) text = text[..^1];
            invalid = false;
            Refresh();
            return true;
        }
        var digit = key is >= Key.D0 and <= Key.D9 ? key - Key.D0 : key is >= Key.NumPad0 and <= Key.NumPad9 ? key - Key.NumPad0 : -1;
        if (digit >= 0 && (modifiers & ModifierKeys.Shift) == 0 && text.Length < MaxDigits)
        {
            text += (char)('0' + digit);
            invalid = false;
            Refresh();
        }
        return true;
    }

    void Refresh(bool notify = true)
    {
        prompt.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        field.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        digits.Text = text;
        placeholder.Visibility = text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        line.Visibility = open && invalid ? Visibility.Visible : Visibility.Collapsed;
        view.SetValue(OpenProperty, open);
        field.BorderBrush = open && invalid
            ? LookTokens.Pick(look, (Brush)resources.FindResource("Red"), PaperInk.Red, GlassInk.Red)
            : LookTokens.Pick(look, SpacedText.Hex("#B3FFFFFF"), PaperInk.Line, GlassInk.KeyBorder);
        field.Background = LookTokens.Pick(look, SpacedText.Hex("#4D000000"), SpacedText.Hex("#14000000"), GlassInk.KeyFace);
        if (notify) Changed?.Invoke();
    }

    // A flat button: the seed text with a rule under it (a quiet "this can be typed in"), fully inked under the mouse.
    static ControlTemplate PromptTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border), "Rule");
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.PaddingProperty, new Thickness(0, 0, 0, 1));
        border.SetValue(UIElement.OpacityProperty, 0.85);
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0, "Rule"));
        template.Triggers.Add(hover);
        return template;
    }
}
