using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Enter the broadcast code on the panel as a notepad: letters and numbers in any order as they are found, up to
/// three slots; a part joins the first slot it fits (see <see cref="BroadcastNotes"/>). The panel is the shared
/// <see cref="BroadcastPanel"/> drawing (the stored code's <see cref="BroadcastDisplay"/> uses it too).
/// </summary>
public partial class BroadcastInput : UserControl, ICodeInput, ILookable
{
    static readonly Brush Faint = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF));

    readonly BroadcastPanel panel;
    readonly BroadcastNotes notes = new();
    readonly Border[] slots = new Border[3];
    bool drawn; // false until the first SetLook: the slots' art is Dark's alone
    UIElement? belowSlots;
    BroadcastHints? hints;

    public BroadcastInput()
    {
        InitializeComponent();
        panel = new BroadcastPanel((isLetter, value) => Press(isLetter ? notes.PressLetter((char)value) : notes.PressNumber(value)));
        PanelHost.Child = panel;
        for (var i = 0; i < 3; i++)
        {
            slots[i] = new Border { Height = 38, Margin = new Thickness(0, i == 0 ? 0 : 7, 0, 0) };
            SlotsPanel.Children.Add(slots[i]);
        }
    }

    public event EventHandler? Changed;

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// <see cref="CodeLook.Dark"/> is the stage 1 drawing; <see cref="CodeLook.Paper"/> draws the panel keys as boxed
    /// typewriter letters and numbers and the slots as ruled boxes; <see cref="CodeLook.Glass"/> glass keys and inset slots.
    /// The keys, rows, sizes and hit areas are the same in all. The panel and the slots draw nothing before the first call.
    /// Changing the look keeps the control's state.
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        drawn = true;
        ApplyLook();
    }

    bool Paper => Look == CodeLook.Paper;

    bool Glass => Look == CodeLook.Glass;

    void ApplyLook()
    {
        panel.SetLook(Look);
        foreach (var slot in slots)
        {
            slot.Background = Look switch
            {
                CodeLook.Paper => Brushes.Transparent,
                CodeLook.Glass => GlassInk.Inset,
                _ => ArtBrush.Fill(ArtNames.StateDigitBase),
            };
            slot.BorderBrush = LookTokens.Pick<Brush?>(Look, null, PaperInk.Ink, GlassInk.ScreenEdge);
            slot.BorderThickness = new Thickness(LookTokens.Pick<double>(Look, 0, 2, 1));
            slot.CornerRadius = new CornerRadius(LookTokens.Pick<double>(Look, 0, 3, GlassInk.KeyRadius));
        }
        Refresh();
    }

    /// <summary>
    /// Puts <paramref name="element"/> under the three slots (design 5's buttons sit in the slot column as in the
    /// mockup), in place of any element put there before; null leaves the column with the slots only. The element
    /// must not have a parent.
    /// </summary>
    public void SetBelowSlots(UIElement? element)
    {
        if (belowSlots is not null) SlotsPanel.Children.Remove(belowSlots);
        belowSlots = element;
        if (element is not null) SlotsPanel.Children.Add(element);
        ShowSlots();
    }

    /// <summary>
    /// The piece candidates' key hints of a notepad (spec 2026-12-18-piece-candidates), or null. With hints the panel draws
    /// them (<see cref="BroadcastPanel.Mark"/>: amber rings, keys no candidate has dimmed but still pressable) and the three
    /// slots give way to the candidate card: they are hidden, and with nothing under them (<see cref="SetBelowSlots"/>) so is
    /// their column, so the panel stands alone. The panel and the column are top-aligned then: what the column holds (the
    /// card) changes height with the count, and the keys must not move under the pointer.
    /// </summary>
    public void SetHints(BroadcastHints? value)
    {
        hints = value;
        ShowSlots();
        Refresh();
    }

    void ShowSlots()
    {
        var hinted = hints is not null;
        foreach (var slot in slots) slot.Visibility = hinted ? Visibility.Collapsed : Visibility.Visible;
        SlotsPanel.Visibility = hinted && belowSlots is null ? Visibility.Collapsed : Visibility.Visible;
        SlotsPanel.VerticalAlignment = hinted ? VerticalAlignment.Top : VerticalAlignment.Center;
        if (hinted) PanelHost.VerticalAlignment = VerticalAlignment.Top;
        else PanelHost.ClearValue(VerticalAlignmentProperty);
    }

    public string? Code => notes.Code;

    public string? Draft => notes.Draft;

    public void Load(string? code) => AfterLoad(notes.Load(code));

    public void LoadDraft(string? draft) => AfterLoad(notes.LoadDraft(draft));

    void AfterLoad(bool changed)
    {
        Refresh();
        if (changed) Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear() => Load(null);

    /// <summary>A-O press that letter, 1-5 (also on the number pad) the column of the latest letter without a number, Back undoes the last part.</summary>
    public bool HandleKey(Key key)
    {
        if (key >= Key.A && key <= Key.O) { Press(notes.PressLetter((char)('A' + (key - Key.A)))); return true; }
        var column = key >= Key.D1 && key <= Key.D5 ? key - Key.D0
            : key >= Key.NumPad1 && key <= Key.NumPad5 ? key - Key.NumPad0
            : 0;
        if (column != 0) { Press(notes.PressColumn(column)); return true; }
        if (key == Key.Back) { Press(notes.Backspace()); return true; }
        return false;
    }

    void Press(bool changed)
    {
        if (!changed) return;
        Refresh();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    void Refresh()
    {
        if (!drawn) return;
        var shown = hints;
        panel.Mark(notes.IsUsed, (isLetter, value) => !notes.CanPress(isLetter, value) || shown?.Hint(isLetter, value) == KeyHint.Impossible,
            shown is null ? null : shown.Hint);
        for (var i = 0; i < 3; i++) slots[i].Child = BuildSlot(i);
    }

    UIElement BuildSlot(int index)
    {
        var chars = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var entry = index < notes.Entries.Count ? notes.Entries[index] : default;
        if (entry.Letter is { } letter) AddChar(chars, letter, Typed); else AddChar(chars, '_', Hollow);
        if (entry.Number is { } number)
        {
            foreach (var ch in number.ToString("00", System.Globalization.CultureInfo.InvariantCulture)) AddChar(chars, ch, Typed);
        }
        else
        {
            AddChar(chars, '_', Hollow);
            AddChar(chars, '_', Hollow);
        }
        var grid = new Grid();
        grid.Children.Add(chars);
        if (index == notes.CursorSlot)
        {
            grid.Children.Add(new Rectangle
            {
                Width = 4, RadiusX = 2, RadiusY = 2, Fill = LookTokens.Pick<Brush>(Look, BroadcastPanel.Red, PaperInk.Red, GlassInk.Accent),
                // Glass: 1 px less on each side, inside the slot's edge, so the 4 x 20 cursor stays 18 from the slot's left.
                Margin = Glass ? new Thickness(17, 8, 0, 8) : new Thickness(18, 9, 0, 9), HorizontalAlignment = HorizontalAlignment.Left,
                Effect = Look == CodeLook.Dark ? new DropShadowEffect { Color = Color.FromRgb(0xEF, 0x44, 0x44), Opacity = 0.65, BlurRadius = 8, ShadowDepth = 0 } : null,
            });
        }
        return grid;
    }

    Brush Typed => LookTokens.Pick<Brush>(Look, Brushes.White, PaperInk.Ink, GlassInk.Ink);

    Brush Hollow => LookTokens.Pick(Look, Faint, PaperInk.Faint, GlassInk.Faint);

    void AddChar(StackPanel parent, char ch, Brush brush)
    {
        var t = new TextBlock { Text = ch.ToString(), FontSize = Paper ? 24 : 21, FontWeight = Paper ? FontWeights.Normal : FontWeights.Bold, Foreground = brush, Margin = new Thickness(2, 0, 2, 0) };
        if (Glass) GlassInk.Digits(t);
        else t.SetResourceReference(TextBlock.FontFamilyProperty, Paper ? "TitleFont" : "MonoFont");
        parent.Children.Add(t);
    }
}
