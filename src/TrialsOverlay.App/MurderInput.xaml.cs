using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>Enter the murder code: three machines and a 0-9 pad.</summary>
public partial class MurderInput : UserControl, ICodeInput, ILookable
{
    static readonly double[] PaperTilt = { -0.8, 0.9, -0.4 };

    readonly MurderMachine[] machines = new MurderMachine[3];
    readonly List<(Border Key, TextBlock Text)> padKeys = new();
    readonly SlotCursor<int?> cursor = new(3);
    static readonly Brush DarkInk = SpacedText.Hex("#16171B");

    public MurderInput()
    {
        InitializeComponent();
        string[] signs = { WindowText.MurderKiller, WindowText.MurderWeapon, WindowText.MurderRoom };
        for (var i = 0; i < 3; i++)
        {
            var index = i;
            var machine = new MurderMachine(signs[i], PaperTilt[i]);
            machine.SetResourceReference(FrameworkElement.CursorProperty, "PointerCursor");
            if (i > 0) machine.Margin = new Thickness(24, 0, 0, 0);
            machine.MouseLeftButtonDown += (_, _) => { cursor.Select(index); Refresh(); };
            machines[i] = machine;
            MachinesPanel.Children.Add(machine);
        }
        for (var d = 0; d < 10; d++)
        {
            var value = d;
            var text = new TextBlock
            {
                Text = d.ToString(System.Globalization.CultureInfo.InvariantCulture),
                FontSize = 23, FontWeight = FontWeights.Bold,
                Foreground = DarkInk,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            text.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
            var key = new Border { Width = 50, Height = 42, Margin = new Thickness(1, 0, 1, 0), Background = ArtBrush.Fill(ArtNames.TagBase), Child = text };
            key.SetResourceReference(FrameworkElement.CursorProperty, "PointerCursor");
            System.Windows.Automation.AutomationProperties.SetName(key, text.Text);
            key.MouseLeftButtonDown += (_, _) => EnterDigit(value);
            padKeys.Add((key, text));
            PadPanel.Children.Add(key);
        }
        Refresh();
    }

    public event EventHandler? Changed;

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// <see cref="CodeLook.Dark"/> is the stage 1 drawing; <see cref="CodeLook.Paper"/> draws ink boxes on paper and
    /// boxed typewriter digits. Sizes and hit areas are the same in both. Changing the look keeps the control's state.
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        var paper = look == CodeLook.Paper;
        for (var i = 0; i < 3; i++)
        {
            machines[i].SetLook(look);
            if (i > 0) machines[i].Margin = new Thickness(paper ? 40 : 24, 0, 0, 0);
        }
        foreach (var (key, text) in padKeys)
        {
            key.Background = paper ? Brushes.Transparent : ArtBrush.Fill(ArtNames.TagBase);
            key.BorderBrush = paper ? PaperInk.Ink : null;
            key.BorderThickness = new Thickness(paper ? 2 : 0);
            key.CornerRadius = new CornerRadius(paper ? 3 : 0);
            text.Foreground = paper ? PaperInk.Ink : DarkInk;
            text.FontWeight = paper ? FontWeights.Normal : FontWeights.Bold;
            text.FontSize = paper ? 25 : 23;
            text.SetResourceReference(TextBlock.FontFamilyProperty, paper ? "TitleFont" : "MonoFont");
        }
    }

    public string? Code => cursor.IsComplete ? MurderCode.Format(cursor.Values.Select(d => d!.Value).ToArray()) : null;

    /// <summary>The machine the next digit goes to: 0 killer, 1 weapon, 2 room.</summary>
    public int Active => cursor.Active;

    public string? Draft => CodeDraft.FormatMurder(cursor.Values);

    public void Load(string? code) => Fill(MurderCode.TryParse(code, out var parsed) ? parsed.Select(d => (int?)d).ToArray() : null);

    public void LoadDraft(string? draft) => Fill(CodeDraft.TryParseMurder(draft, out var digits) ? digits : null);

    // The cursor goes to the first empty machine (SlotCursor.Load).
    void Fill(int?[]? digits)
    {
        var changed = cursor.Load(digits);
        Refresh();
        if (changed) Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear() => Load(null);

    /// <summary>D0-D9 and NumPad0-9 enter a digit, Back clears. Everything else is left alone.</summary>
    public bool HandleKey(Key key)
    {
        if (key >= Key.D0 && key <= Key.D9) { EnterDigit(key - Key.D0); return true; }
        if (key >= Key.NumPad0 && key <= Key.NumPad9) { EnterDigit(key - Key.NumPad0); return true; }
        if (key == Key.Back) { Backspace(); return true; }
        return false;
    }

    void EnterDigit(int value)
    {
        cursor.Put(value);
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
        var digits = cursor.Values;
        for (var i = 0; i < 3; i++) machines[i].SetState(digits[i], true, i == cursor.Active);
    }
}
