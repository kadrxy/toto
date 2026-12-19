using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>Single-line code entry for trials without a special format. Typing is the TextBox's own.</summary>
public partial class FreeTextInput : UserControl, ICodeInput, ILookable, ILanguageAware
{
    public FreeTextInput()
    {
        InitializeComponent();
        Box.MaxLength = FreeTextCode.MaxLength;
        ApplyLanguage();
        ApplyLook();
    }

    /// <summary>Re-texts the hint and the box's accessible name in the active language; the typed text, caret and focus stay.</summary>
    public void ApplyLanguage()
    {
        Hint.Text = WindowText.FreeTextHint;
        System.Windows.Automation.AutomationProperties.SetName(Box, WindowText.FreeTextHint);
    }

    public event EventHandler? Changed;

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// <see cref="CodeLook.Dark"/> is the stage 1 drawing; <see cref="CodeLook.Paper"/> draws the text typed in ink on
    /// a ruled line. Changing the look keeps the control's state (text, caret, focus).
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        ApplyLook();
    }

    void ApplyLook()
    {
        var paper = Look == CodeLook.Paper;
        Frame.Width = paper ? 560 : 420;
        Frame.Height = paper ? 54 : 46;
        Frame.Background = paper ? Brushes.Transparent : ArtBrush.Fill(ArtNames.StateDigitBase);
        Rule.Visibility = paper ? Visibility.Visible : Visibility.Collapsed;
        Rule.Fill = PaperInk.Ink;
        Hint.Foreground = paper ? PaperInk.Faint : (Brush)FindResource("Dim");
        Hint.FontSize = paper ? 22 : 19;
        Hint.SetResourceReference(TextBlock.FontFamilyProperty, paper ? "TitleFont" : "MonoFont");
        Box.Foreground = paper ? PaperInk.Ink : (Brush)FindResource("Text");
        Box.CaretBrush = paper ? PaperInk.Ink : (Brush)FindResource("Text");
        Box.FontSize = paper ? 26 : 19;
        Box.FontWeight = paper ? FontWeights.Normal : FontWeights.Bold;
        Box.SetResourceReference(TextBox.FontFamilyProperty, paper ? "TitleFont" : "MonoFont");
    }

    /// <summary>True while the text box has keyboard focus.</summary>
    public bool HasFocus => Box.IsKeyboardFocusWithin;

    /// <summary>Moves keyboard focus into the box; only ever called in answer to the user's own input.</summary>
    public void FocusBox() => Box.Focus();

    public string? Code => FreeTextCode.Normalize(Box.Text);

    /// <summary>The box text as typed; null when it is empty or white space only.</summary>
    public string? Draft => CodeDraft.FormatFreeText(Box.Text);

    public void Load(string? code) => Box.Text = code ?? "";

    public void LoadDraft(string? draft) => Box.Text = CodeDraft.TryParseFreeText(draft, out var text) ? text : "";

    public void Clear() => Box.Text = "";

    /// <summary>
    /// Quick entry's typing, without focus: A-Z (upper case), digits and Space append, Back removes the last character; the caret
    /// goes to the end. The virtual keys carry no case or layout, so a code is typed upper case.
    /// </summary>
    public void TypeKey(System.Windows.Input.Key key)
    {
        var text = Box.Text;
        if (key == System.Windows.Input.Key.Back) text = text.Length > 0 ? text[..^1] : text;
        else if (text.Length < Box.MaxLength)
        {
            var c = key switch
            {
                >= System.Windows.Input.Key.A and <= System.Windows.Input.Key.Z => (char)('A' + (key - System.Windows.Input.Key.A)),
                >= System.Windows.Input.Key.D0 and <= System.Windows.Input.Key.D9 => (char)('0' + (key - System.Windows.Input.Key.D0)),
                >= System.Windows.Input.Key.NumPad0 and <= System.Windows.Input.Key.NumPad9 => (char)('0' + (key - System.Windows.Input.Key.NumPad0)),
                System.Windows.Input.Key.Space => ' ',
                _ => '\0',
            };
            if (c == '\0') return;
            text += c;
        }
        Box.Text = text;
        Box.CaretIndex = text.Length;
    }

    /// <summary>The TextBox types for itself; the host never feeds it keys.</summary>
    public bool HandleKey(System.Windows.Input.Key key) => false;

    void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
