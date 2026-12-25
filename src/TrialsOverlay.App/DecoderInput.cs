using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Enter a Decoder code (spec 2026-12-08-trial-code-designs-design.md): one <see cref="DecoderStation"/> per box and a
/// digit pad (the vault's keypad beside the stations, or the one-row pad under them). A pick-in-row trial also has a row of
/// five symbol keys under the stations. The state is a <see cref="DecoderEntry"/>; this control only draws it and forwards
/// clicks, keys and pad presses. Saved complete only. Keys other than the digits and Back are never taken.
/// </summary>
public sealed class DecoderInput : UserControl, ICodeInput, ILookable, IShapeable, ILanguageAware
{
    static readonly Brush Underline = SpacedText.Hex("#EF4444");
    static readonly Brush BadgeFill = SpacedText.Hex("#B23A33");
    static readonly Brush BadgeText = SpacedText.Hex("#F4F4F2");
    static readonly Effect UnderlineGlow = new DropShadowEffect { Color = Color.FromRgb(0xEF, 0x44, 0x44), BlurRadius = 8, Opacity = 0.8, ShadowDepth = 0 }.Frozen();
    static readonly Effect KeyShadow = new DropShadowEffect { Color = Colors.Black, Opacity = 0.65, BlurRadius = 8, ShadowDepth = 6, Direction = 270 }.Frozen();

    sealed record SymbolKey(string Symbol, Button Button, Border Face, Grid Art, Border Badge, TextBlock BadgeNumber, Border Line);

    readonly DecoderEntry entry;
    readonly List<DecoderStation> stations = new();
    readonly StackPanel stationRow = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
    readonly StackPanel left = new();
    readonly StackPanel root = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
    readonly PuzzleKeypad pad;
    readonly List<SymbolKey> keys = new();
    readonly StackPanel? symbolRow;
    CodeLook? look; // null until the first SetLook: nothing is drawn before it

    public DecoderInput(DecoderTrial trial, int boxes)
    {
        entry = new DecoderEntry(trial, boxes);
        var vault = trial.Pad == DecoderPad.Vault;
        pad = new PuzzleKeypad(KeypadFace.AmberTag, vault ? KeypadLayout.Vault : KeypadLayout.Row);
        pad.DigitPressed += (_, digit) => Apply(entry.PutDigit(digit));
        pad.ErasePressed += (_, _) => Apply(entry.Backspace());
        if (trial.PicksInRow)
        {
            symbolRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var choices = trial.Stations.First(s => s.Symbol is null).Choices;
            foreach (var symbol in choices) keys.Add(AddKey(symbol));
        }
        Content = root;
        Arrange();
        BuildStations();
        ApplyLanguage();
        Refresh();
    }

    public event EventHandler? Changed;

    public DecoderTrial Trial => entry.Trial;

    public int Boxes => entry.Boxes;

    public int ActiveBox => entry.ActiveBox;

    public string? Code => entry.Code;

    public string? Draft => entry.Draft;

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look => look ?? CodeLook.Dark;

    /// <summary>Wide: the vault pad beside the stations. Narrow (design 6): the pads under the stations.</summary>
    public CodeShape Shape { get; private set; }

    public void SetShape(CodeShape shape)
    {
        if (Shape == shape) return;
        Shape = shape;
        Arrange();
    }

    // The stations row first, then the pads: beside it (Wide, vault) or under it (Narrow, and the row pad always).
    void Arrange()
    {
        var trial = entry.Trial;
        var vault = trial.Pad == DecoderPad.Vault;
        var narrow = Shape == CodeShape.Narrow;
        root.Children.Clear();
        left.Children.Clear();
        CodeParts.Detach(pad);
        if (symbolRow is not null) CodeParts.Detach(symbolRow);
        left.Children.Add(stationRow);
        root.Children.Add(left);
        if (vault && !narrow)
        {
            if (symbolRow is not null)
            {
                symbolRow.Margin = new Thickness(0, 14, 0, 0);
                left.Children.Add(symbolRow);
            }
            pad.HorizontalAlignment = HorizontalAlignment.Left;
            pad.VerticalAlignment = VerticalAlignment.Top;
            pad.Margin = new Thickness(24, trial.PicksInRow ? 6 : 14, 0, 0);
            root.Children.Add(pad);
        }
        else if (vault && symbolRow is not null)
        {
            var pair = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
            symbolRow.Margin = new Thickness(0);
            symbolRow.VerticalAlignment = VerticalAlignment.Center;
            pad.HorizontalAlignment = HorizontalAlignment.Left;
            pad.VerticalAlignment = VerticalAlignment.Center;
            pad.Margin = new Thickness(24, 0, 0, 0);
            pair.Children.Add(symbolRow);
            pair.Children.Add(pad);
            left.Children.Add(pair);
        }
        else
        {
            if (symbolRow is not null)
            {
                symbolRow.Margin = new Thickness(0, 14, 0, 0);
                left.Children.Add(symbolRow);
            }
            pad.HorizontalAlignment = HorizontalAlignment.Center;
            pad.VerticalAlignment = VerticalAlignment.Top;
            pad.Margin = new Thickness(0, vault ? 14 : 16, 0, 0);
            left.Children.Add(pad);
        }
    }

    public void SetLook(CodeLook newLook)
    {
        look = newLook;
        ApplyLook();
    }

    /// <summary>Re-texts the stations', the pad's and the symbol keys' accessible names; the entry stays.</summary>
    public void ApplyLanguage()
    {
        foreach (var station in stations) station.ApplyLanguage();
        pad.ApplyLanguage();
        foreach (var key in keys)
        {
            var name = WindowText.DecoderSymbol(key.Symbol);
            AutomationProperties.SetName(key.Button, name);
            key.Button.ToolTip = name;
        }
    }

    /// <summary>Grows the box count (never shrinks) with every digit, pick and the active slot kept. Raises no <see cref="Changed"/>.</summary>
    public void EnsureBoxes(int count)
    {
        if (!entry.EnsureBoxes(count)) return;
        BuildStations();
        Refresh();
    }

    /// <summary>Makes box <paramref name="box"/> the active one (its first empty slot), as a click on its station does.</summary>
    public void SelectBox(int box)
    {
        entry.SelectBox(box);
        Refresh();
    }

    /// <summary>Moves to the next box in box order, wrapping (quick entry's Tab). Draws the move; the digits and <see cref="Changed"/> stay as they are.</summary>
    public bool NextBox()
    {
        var moved = entry.NextBox();
        Refresh();
        return moved;
    }

    /// <summary>Picks <paramref name="symbol"/> for a station (a click on a choice or on a symbol key).</summary>
    public void PickSymbol(string symbol) => Apply(entry.PickSymbol(symbol));

    public void Load(string? code) => Restore(entry.Load(code));

    public void LoadDraft(string? draft) => Restore(entry.LoadDraft(draft));

    // A loaded code or draft may grow the entry's boxes: the drawn stations follow before the redraw.
    void Restore(bool changed)
    {
        if (stations.Count != entry.Boxes) BuildStations();
        Apply(changed);
    }

    public void Clear() => Apply(entry.Clear());

    /// <summary>The digit keys (top row and number pad) type a digit and Back erases; every other key is left alone.</summary>
    public bool HandleKey(Key key)
    {
        if (key is >= Key.D0 and <= Key.D9) Apply(entry.PutDigit(key - Key.D0));
        else if (key is >= Key.NumPad0 and <= Key.NumPad9) Apply(entry.PutDigit(key - Key.NumPad0));
        else if (key == Key.Back) Apply(entry.Backspace());
        else return false;
        return true;
    }

    // A mutator that changed something redraws and tells the host; one that changed nothing only redraws (the cursor may move).
    void Apply(bool changed)
    {
        Refresh();
        if (changed) Changed?.Invoke(this, EventArgs.Empty);
    }

    void BuildStations()
    {
        var trial = entry.Trial;
        var scale = trial.PicksInRow ? 0.76 : trial.Pad == DecoderPad.Row ? 0.8 : 1;
        var gap = trial.PicksInRow ? 14 : trial.Pad == DecoderPad.Row ? 12 : 20;
        stationRow.Children.Clear();
        stations.Clear();
        for (var i = 0; i < entry.Boxes; i++)
        {
            var box = i;
            var station = new DecoderStation(trial.Stations[i].Place, true) { Margin = new Thickness(i == 0 ? 0 : gap, 0, 0, 0) };
            if (scale != 1) station.LayoutTransform = new ScaleTransform(scale, scale);
            station.SlotClicked += (_, slot) => { entry.SelectSlot(box, slot); Refresh(); };
            station.StationClicked += (_, _) => SelectBox(box);
            station.ChoiceClicked += (_, symbol) => PickSymbol(symbol);
            if (look is { } shown) station.SetLook(shown);
            stations.Add(station);
            stationRow.Children.Add(station);
        }
    }

    void Refresh()
    {
        var trial = entry.Trial;
        for (var i = 0; i < stations.Count; i++)
        {
            var spec = trial.Stations[i];
            var digits = entry.DigitsOf(i);
            var active = i == entry.ActiveBox;
            var idle = spec.Symbol is not null && !active && digits.All(d => d is null);
            var choices = !trial.PicksInRow && spec.Choices.Count > 0 ? spec.Choices : null;
            stations[i].Show(entry.SymbolOf(i), digits, active, active ? entry.ActiveSlot : null, idle, choices);
        }
        RefreshKeys();
        pad.Dim(new HashSet<int>(entry.DimmedDigits));
    }

    void RefreshKeys()
    {
        var paper = look == CodeLook.Paper;
        var glass = look == CodeLook.Glass;
        var current = entry.SymbolOf(entry.ActiveBox);
        foreach (var key in keys)
        {
            var holder = entry.HolderOf(key.Symbol);
            var elsewhere = holder is { } h && h != entry.ActiveBox;
            // Glass dims the symbol itself, not its group (the Glass faces draw no group at an opacity below 1).
            var faint = elsewhere ? 0.3 : 1;
            key.Art.Opacity = glass ? 1 : faint;
            foreach (UIElement art in key.Art.Children) art.Opacity = glass ? faint : 1;
            key.Badge.Visibility = elsewhere ? Visibility.Visible : Visibility.Collapsed;
            if (holder is { } number) key.BadgeNumber.Text = (number + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            key.Line.Visibility = key.Symbol == current ? Visibility.Visible : Visibility.Collapsed;
            key.Line.Background = glass ? GlassInk.Red : paper ? PaperInk.Red : Underline;
            key.Line.Effect = paper || glass ? null : UnderlineGlow;
        }
    }

    // One key for every look: the look decides what its parts draw (ApplyLook), so switching leaves nothing behind.
    SymbolKey AddKey(string symbol)
    {
        var art = new Grid { Width = 30, Height = 30, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        var face = new Border { Width = 64, Height = 44, Child = art };
        var number = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = BadgeText };
        number.SetResourceReference(TextBlock.FontFamilyProperty, "SignFont");
        var badge = new Border
        {
            Width = 16, Height = 16, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 2, 0), Child = number, Visibility = Visibility.Collapsed, IsHitTestVisible = false,
        };
        var line = new Border { Height = 2, Margin = new Thickness(12, 0, 12, -8), VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        var cell = new Grid { Width = 64, Height = 44 };
        cell.Children.Add(face);
        cell.Children.Add(badge);
        cell.Children.Add(line);
        var button = CodeRole.NewKey(Feedback.LiveDark);
        CodeRole.Set(button, CodeRole.Key);
        button.Content = cell;
        button.Margin = new Thickness(keys.Count == 0 ? 0 : 10, 0, 0, 0);
        button.Click += (_, _) => PickSymbol(symbol);
        symbolRow!.Children.Add(button);
        return new SymbolKey(symbol, button, face, art, badge, number, line);
    }

    void ApplyLook()
    {
        if (look is not { } shown) return;
        var paper = shown == CodeLook.Paper;
        var glass = shown == CodeLook.Glass;
        foreach (var station in stations) station.SetLook(shown);
        pad.SetLook(shown);
        foreach (var key in keys)
        {
            Motion.SetFeedback(key.Button, LookTokens.Feedback(shown));
            key.Face.Background = glass ? GlassInk.KeyFace : paper ? Brushes.Transparent : ArtBrush.Fill(ArtNames.ListBackgroundDouble, ArtWidths.Plate);
            key.Face.BorderThickness = new Thickness(glass ? 1 : paper ? 2 : 0);
            key.Face.BorderBrush = glass ? GlassInk.KeyBorder : PaperInk.Ink;
            key.Face.CornerRadius = new CornerRadius(glass ? GlassInk.KeyRadius : paper ? 3 : 0);
            key.Face.Effect = paper || glass ? null : KeyShadow;
            key.Badge.Background = glass ? GlassInk.Red : paper ? Brushes.Transparent : BadgeFill;
            key.Badge.BorderThickness = new Thickness(paper ? 1.5 : 0);
            key.Badge.BorderBrush = PaperInk.Red;
            key.BadgeNumber.Foreground = glass ? GlassInk.OnAccent : paper ? PaperInk.Red : BadgeText;
            if (glass) GlassInk.Digits(key.BadgeNumber);
            else
            {
                key.BadgeNumber.SetResourceReference(TextBlock.FontFamilyProperty, "SignFont");
                key.BadgeNumber.ClearValue(Typography.NumeralAlignmentProperty);
            }
            key.Art.Children.Clear();
            var art = ArtNames.DecoderSymbol(key.Symbol);
            if (paper)
            {
                if (SymbolInk.MaskArt(art) is { } mask) key.Art.Children.Add(new Rectangle { Fill = PaperInk.Ink, OpacityMask = mask });
            }
            else if (Art.Image(art) is { } source)
            {
                var image = new Image { Source = source, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                key.Art.Children.Add(image);
            }
        }
        Refresh();
    }
}
