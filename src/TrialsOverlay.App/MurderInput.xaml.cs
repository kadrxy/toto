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
    // A key is its hit area (the outer border) and its face, which draws the key in every look: as wide as the hit area in Dark and
    // Paper, 46 wide inside its 50 in Glass. The digit lies directly in the bordered element, as before: with the border one level
    // further out it moves a device pixel at 150 %.
    readonly List<(Border Key, Border Face, TextBlock Text)> padKeys = new();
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
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            var face = new Border { Child = text };
            var key = new Border { Width = 50, Height = 42, Margin = new Thickness(1, 0, 1, 0), Child = face };
            key.SetResourceReference(FrameworkElement.CursorProperty, "PointerCursor");
            System.Windows.Automation.AutomationProperties.SetName(key, text.Text);
            key.MouseLeftButtonDown += (_, _) => EnterDigit(value);
            padKeys.Add((key, face, text));
            PadPanel.Children.Add(key);
        }
        Refresh();
    }

    public event EventHandler? Changed;

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>
    /// <see cref="CodeLook.Dark"/> is the stage 1 drawing; <see cref="CodeLook.Paper"/> draws ink boxes on paper and
    /// boxed typewriter digits; <see cref="CodeLook.Glass"/> glass plates and narrower key faces. Hit areas are the same in
    /// all. The machines and keys draw nothing before the first call. Changing the look keeps the control's state.
    /// </summary>
    public void SetLook(CodeLook look)
    {
        Look = look;
        var glass = look == CodeLook.Glass;
        for (var i = 0; i < 3; i++)
        {
            machines[i].SetLook(look);
            if (i > 0) machines[i].Margin = new Thickness(LookTokens.Pick<double>(look, 24, 40, 24), 0, 0, 0);
        }
        // The tag art is Dark's alone, so it is not an argument of Pick (which would load it in every look).
        var background = look switch
        {
            CodeLook.Paper => Brushes.Transparent,
            CodeLook.Glass => GlassInk.KeyFace,
            _ => ArtBrush.Fill(ArtNames.TagBase),
        };
        var border = LookTokens.Pick<Brush?>(look, null, PaperInk.Ink, GlassInk.KeyBorder);
        var thickness = new Thickness(LookTokens.Pick<double>(look, 0, 2, 1));
        var radius = new CornerRadius(LookTokens.Pick<double>(look, 0, 3, GlassInk.KeyRadius));
        foreach (var (key, face, text) in padKeys)
        {
            // Glass: the hit area around the face is clear but still takes the click.
            key.Background = glass ? Brushes.Transparent : null;
            face.Background = background;
            face.BorderBrush = border;
            face.BorderThickness = thickness;
            face.CornerRadius = radius;
            face.Width = glass ? 46 : double.NaN;
            text.ClearValue(System.Windows.Documents.Typography.NumeralAlignmentProperty);
            if (glass) GlassInk.Digits(text);
            else text.SetResourceReference(TextBlock.FontFamilyProperty, look == CodeLook.Paper ? "TitleFont" : "MonoFont");
            text.Foreground = LookTokens.Pick<Brush>(look, DarkInk, PaperInk.Ink, GlassInk.Ink);
            text.FontWeight = LookTokens.Pick(look, FontWeights.Bold, FontWeights.Normal, FontWeights.SemiBold);
            text.FontSize = LookTokens.Pick<double>(look, 23, 25, 23);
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
