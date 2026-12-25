using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Enter the Beguile the Children code: four numbered monitors and the ten symbol keys (icons only; the name is the
/// accessible name and the tooltip). A key sets the active monitor and moves to the next empty one; a click on a
/// monitor makes it active. Saved complete only. A layout that gives the control more height than it needs moves the
/// keys down: the extra goes between the monitors and the keys.
/// </summary>
public partial class BeguileInput : UserControl, ICodeInput, ILookable, ILanguageAware
{
    static readonly Effect KeyShadow = MakeKeyShadow();

    // Each face is built when its look is first drawn: a hidden face would still hold its pictures.
    sealed class SymbolKey(string symbol, Button button)
    {
        public string Symbol { get; } = symbol;
        public Button Button { get; } = button;
        public Border? Dark { get; set; }
        public Border? Paper { get; set; }
        public Border? Glass { get; set; }
    }

    readonly BeguileMonitor[] monitors = new BeguileMonitor[4];
    readonly SlotCursor<string?> cursor = new(4);
    readonly List<SymbolKey> keys = new();

    public BeguileInput()
    {
        InitializeComponent();
        for (var i = 0; i < 4; i++)
        {
            var index = i;
            var monitor = new BeguileMonitor(i + 1, compact: true);
            monitor.SetResourceReference(FrameworkElement.CursorProperty, "PointerCursor");
            monitor.MouseLeftButtonDown += (_, _) => SelectMonitor(index);
            monitors[i] = monitor;
            MonitorsPanel.Children.Add(monitor);
        }
        foreach (var symbol in BeguileCode.Symbols) keys.Add(AddKey(symbol));
        ApplyLanguage();
        Refresh();
    }

    public event EventHandler? Changed;

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// <see cref="CodeLook.Dark"/>: the murder machine's plates and dark plate keys; <see cref="CodeLook.Paper"/>: ink
    /// boxes in 128 px columns and ink-outlined keys with the symbols in ink; <see cref="CodeLook.Glass"/>: glass plates and
    /// glass keys. Monitors and keys draw nothing before the first call. Changing the look keeps the control's state.
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        ApplyLook();
    }

    /// <summary>Re-texts the keys' and monitors' accessible names and tooltips; the entered symbols and the active monitor stay.</summary>
    public void ApplyLanguage()
    {
        foreach (var monitor in monitors) monitor.ApplyLanguage();
        foreach (var key in keys)
        {
            var name = WindowText.BeguileSymbol(key.Symbol);
            AutomationProperties.SetName(key.Button, name);
            key.Button.ToolTip = name;
        }
    }

    public string? Code => cursor.IsComplete ? BeguileCode.Format(cursor.Values.Select(s => s!).ToArray()) : null;

    public string? Draft => CodeDraft.FormatBeguile(cursor.Values);

    public void Load(string? code) => Fill(BeguileCode.TryParse(code, out var parsed) ? parsed : null);

    public void LoadDraft(string? draft) => Fill(CodeDraft.TryParseBeguile(draft, out var symbols) ? symbols : null);

    // The active monitor becomes the first empty one (SlotCursor.Load).
    void Fill(string?[]? symbols)
    {
        var changed = cursor.Load(symbols);
        Refresh();
        if (changed) Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear() => Load(null);

    /// <summary>Back clears (the active monitor when set, else the previous filled one). Every other key is left alone.</summary>
    public bool HandleKey(Key key)
    {
        if (key != Key.Back) return false;
        Backspace();
        return true;
    }

    /// <summary>Makes monitor <paramref name="index"/> (0-3) the active one, as a click on it does.</summary>
    public void SelectMonitor(int index)
    {
        cursor.Select(index);
        Refresh();
    }

    /// <summary>Sets the active monitor to <paramref name="key"/> (one of <see cref="BeguileCode.Symbols"/>) and moves to the next empty monitor, wrapping.</summary>
    public void PickSymbol(string key)
    {
        if (!BeguileCode.Symbols.Contains(key)) return;
        cursor.Put(key);
        Refresh();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    void Backspace()
    {
        if (!cursor.Backspace()) return;
        Refresh();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    void Refresh()
    {
        var symbols = cursor.Values;
        for (var i = 0; i < monitors.Length; i++) monitors[i].SetState(symbols[i], true, i == cursor.Active);
    }

    void ApplyLook()
    {
        var paper = Look == CodeLook.Paper;
        for (var i = 0; i < monitors.Length; i++)
        {
            monitors[i].SetLook(Look);
            monitors[i].Margin = new Thickness(i == 0 ? 0 : BeguileMonitor.Gap(Look), 0, 0, 0);
        }
        KeysPanel.Margin = new Thickness(0, paper ? 10 : 12, 0, 0);
        for (var i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            key.Button.Content = Look switch
            {
                CodeLook.Paper => key.Paper ??= PaperFace(key.Symbol),
                CodeLook.Glass => key.Glass ??= GlassFace(key.Symbol),
                _ => key.Dark ??= DarkFace(key.Symbol),
            };
            key.Button.Margin = new Thickness(i == 0 ? 0 : paper ? 5.3 : 6, 0, 0, 0);
            Motion.SetFeedback(key.Button, LookTokens.Feedback(Look));
        }
    }

    // The look swaps which face the key shows (same click target either way).
    SymbolKey AddKey(string symbol)
    {
        var button = new Button { Style = (Style)FindResource("PickKey") };
        button.Click += (_, _) => PickSymbol(symbol);
        KeysPanel.Children.Add(button);
        return new SymbolKey(symbol, button);
    }

    static Image Icon(string symbol)
    {
        var icon = new Image { Width = 38, Height = 38, Stretch = Stretch.Uniform, Source = Art.Image(ArtNames.BeguileSymbol(symbol)) };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        return icon;
    }

    static Border DarkFace(string symbol) => new()
    {
        Width = 61, Height = 54, Background = ArtBrush.Fill(ArtNames.ListBackgroundDouble, ArtWidths.Plate), Effect = KeyShadow, Child = Icon(symbol),
    };

    static Border GlassFace(string symbol) => new()
    {
        Width = 61, Height = 54, Background = GlassInk.KeyFace, BorderBrush = GlassInk.KeyBorder, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(GlassInk.KeyRadius), Child = Icon(symbol),
    };

    static Border PaperFace(string symbol)
    {
        var mask = SymbolInk.Mask(symbol);
        var ink = new Rectangle
        {
            Width = 30, Height = 30, Fill = PaperInk.Ink, Opacity = 0.94, OpacityMask = mask,
            Visibility = mask is null ? Visibility.Collapsed : Visibility.Visible,
        };
        return new Border
        {
            Width = 56, Height = 46, BorderThickness = new Thickness(2), BorderBrush = PaperInk.Ink,
            CornerRadius = new CornerRadius(3, 4, 3, 4), Background = Brushes.Transparent, Child = ink,
        };
    }

    static Effect MakeKeyShadow()
    {
        var shadow = new DropShadowEffect { Color = Colors.Black, Opacity = 0.65, BlurRadius = 8, ShadowDepth = 6, Direction = 270 };
        shadow.Freeze();
        return shadow;
    }
}
