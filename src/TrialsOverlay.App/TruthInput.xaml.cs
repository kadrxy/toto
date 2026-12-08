using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// Enter the Win the Truth code one round at a time: a <c>TUR 1 / TUR 2 / TUR 3</c> switcher with each round's progress
/// (and room at its right for the save and clear buttons, <see cref="SetBesideSwitcher"/>), the shown round's devices,
/// and under them the editor (<see cref="TruthEditor"/>): the room chips grouped by floor, the nine sign tiles and the
/// keypad 1-9. Picking a room, a sign or a digit sets that part of the active device; a complete device moves the cursor
/// to the round's next incomplete one. Saved partly: <see cref="Code"/> holds the complete entries only. Clear empties
/// the shown round only. Dark and wide (truth-entry), dark and narrow (truth-entry-d6: the 694 px page side, the signs
/// and the keys under the rooms) or ink on paper (truth-entry-d7: ink tabs, ink boxes, the editor across the paper).
/// </summary>
public partial class TruthInput : UserControl, ICodeInput, ILookable, IShapeable, ILanguageAware
{
    const double SegGap = 4;
    const double PaperTabGap = 8;

    static readonly Brush CountInk = SpacedText.Hex("#80FFFFFF");
    static readonly Brush CountInkOn = SpacedText.Hex("#D9FFFFFF");
    static readonly Brush PaperTabRim = SpacedText.Hex("#991B1B1B");
    static readonly Brush PaperTabWash = SpacedText.Hex("#14B3261E");

    sealed record RoundTab(Button Button, TextBlock Label, TextBlock Count);
    sealed record EntryCard(Button Button, TruthCard Card);

    readonly SlotCursor<TruthSlot?>[] rounds = new SlotCursor<TruthSlot?>[TruthCode.RoundCount];
    readonly RoundTab[] tabs = new RoundTab[TruthCode.RoundCount];
    readonly List<EntryCard> cards = new();
    readonly TruthEditor editor;
    int round;

    /// <param name="devices">The devices per round: 2, or 4 for anything above 2.</param>
    public TruthInput(int devices)
    {
        InitializeComponent();
        Devices = devices > 2 ? 4 : 2;
        for (var r = 0; r < rounds.Length; r++) rounds[r] = new SlotCursor<TruthSlot?>(Devices, TruthSlot.Complete);
        editor = new TruthEditor((Style)Resources["PickKey"], PickRoom, PickSign, PickDigit);
        EditorHost.Child = editor.Root;
        BuildSwitcher();
        Arrange();
        ApplyLanguage();
        Refresh(false);
    }

    public event EventHandler? Changed;

    /// <summary>The devices each round has (2 or 4); it only grows (<see cref="EnsureDevices"/>, <see cref="Load"/>).</summary>
    public int Devices { get; private set; }

    /// <summary>The shown round, 0-2.</summary>
    public int Round => round;

    /// <summary>The active device of the shown round.</summary>
    public int Slot => rounds[round].Active;

    /// <summary>The look the control is drawn in.</summary>
    public CodeLook Look { get; private set; }

    /// <summary>The arrangement: wide (design 5, design 7's paper) or narrow (design 6's page side).</summary>
    public CodeShape Shape { get; private set; }

    public void SetLook(CodeLook look)
    {
        if (look == Look) return;
        Look = look;
        Arrange();
        Refresh(false);
    }

    public void SetShape(CodeShape shape)
    {
        if (shape == Shape) return;
        Shape = shape;
        Arrange();
        Refresh(false);
    }

    /// <summary>
    /// Puts <paramref name="actions"/> at the right of the switcher's line (the dark looks' Kaydet and Temizle), in place
    /// of any element put there before; null leaves the line with the switcher only. The element must not have a parent.
    /// </summary>
    public void SetBesideSwitcher(UIElement? actions) => BesideHost.Child = actions;

    /// <summary>The complete entries as a stored code, or null while no entry is complete. An incomplete device is left out.</summary>
    public string? Code
    {
        get
        {
            var entries = rounds
                .Select(cursor => (IReadOnlyList<TruthEntry>)cursor.Values.Where(TruthSlot.Complete)
                    .Select(slot => new TruthEntry(slot!.Room!, slot.Sign!, slot.Digit!.Value)).ToList())
                .ToList();
            return entries.Any(entered => entered.Count > 0) ? TruthCode.Format(new TruthValue(Devices, entries)) : null;
        }
    }

    /// <summary>
    /// Raises the devices per round to 2 or 4 (above 2 gives 4); never lowers them and never drops an entry. The player
    /// count arrives a little after the entry opens. The typed entries are not a change of the input: no Changed.
    /// </summary>
    public void EnsureDevices(int devices)
    {
        var wanted = devices > 2 ? 4 : 2;
        if (wanted <= Devices) return;
        Devices = wanted;
        for (var r = 0; r < rounds.Length; r++) rounds[r] = Grow(rounds[r], wanted);
        BuildCards();
        Refresh(false);
    }

    /// <summary>
    /// Every device of every round by position, partial parts included (<see cref="CodeDraft.FormatTruth"/>), or null
    /// while no device has any part.
    /// </summary>
    public string? Draft => CodeDraft.FormatTruth(Devices, rounds.Select(cursor => cursor.Values).ToList());

    /// <summary>
    /// Fills all three rounds from a stored code (null or a code that does not parse empties them all) and raises the
    /// devices to the code's. Shows the first round with an incomplete device (else round 1), at its first incomplete
    /// device.
    /// </summary>
    public void Load(string? code)
    {
        if (TruthCode.TryParse(code, out var value))
            Fill(value.Devices, value.Rounds.Select(entries => (IReadOnlyList<TruthSlot?>)entries.Select(e => new TruthSlot(e.Room, e.Sign, e.Digit)).ToList()).ToList());
        else Fill(null, null);
    }

    /// <summary>Fills all three rounds from a draft text as <see cref="Load"/> does from a code (devices, round, device).</summary>
    public void LoadDraft(string? draft)
    {
        if (CodeDraft.TryParseTruth(draft, out var parsed)) Fill(parsed.Devices, parsed.Rounds);
        else Fill(null, null);
    }

    // Each round's devices by position (a round may list fewer than the devices; null empties every round).
    void Fill(int? devices, IReadOnlyList<IReadOnlyList<TruthSlot?>>? filled)
    {
        if (devices is { } wanted) EnsureDevices(wanted);
        var changed = false;
        for (var r = 0; r < rounds.Length; r++)
        {
            TruthSlot?[]? loaded = null;
            if (filled is not null)
            {
                loaded = new TruthSlot?[Devices];
                for (var i = 0; i < filled[r].Count; i++) loaded[i] = filled[r][i];
            }
            if (rounds[r].Load(loaded)) changed = true;
        }
        var open = Array.FindIndex(rounds, cursor => !cursor.IsComplete);
        round = open < 0 ? 0 : open;
        Refresh(false);
        if (changed) Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Empties the shown round only (a 12-entry code must not vanish on one key); its first device becomes active.</summary>
    public void Clear()
    {
        var changed = rounds[round].Load(null);
        Refresh(false);
        if (changed) Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// D1-D9 and NumPad1-9 set the active device's digit; Back clears the active device (or, when it is empty, the
    /// round's previous filled device, which becomes active). Every other key is left alone.
    /// </summary>
    public bool HandleKey(Key key)
    {
        if (key >= Key.D1 && key <= Key.D9) { PickDigit(key - Key.D0); return true; }
        if (key >= Key.NumPad1 && key <= Key.NumPad9) { PickDigit(key - Key.NumPad0); return true; }
        if (key != Key.Back) return false;
        if (rounds[round].Backspace())
        {
            Refresh(false);
            Changed?.Invoke(this, EventArgs.Empty);
        }
        return true;
    }

    /// <summary>Shows round <paramref name="index"/> (0-2) with its first incomplete device active, else its first; out of range is ignored.</summary>
    public void SelectRound(int index) => ShowRound(index, false);

    /// <summary>Makes device <paramref name="slot"/> of the shown round active, as a click on it does; out of range is ignored.</summary>
    public void SelectSlot(int slot)
    {
        rounds[round].Select(slot);
        Refresh(false);
    }

    /// <summary>Sets the active device's room (a room key, any case); an unknown key is ignored.</summary>
    public void PickRoom(string roomKey)
    {
        if (TruthCode.Room(roomKey) is { } room) Put(slot => slot with { Room = room.Key });
    }

    /// <summary>Sets the active device's sign (a sign key); an unknown key is ignored.</summary>
    public void PickSign(string signKey)
    {
        if (TruthCode.Signs.Contains(signKey)) Put(slot => slot with { Sign = signKey });
    }

    /// <summary>Sets the active device's digit, 1-9; anything else is ignored.</summary>
    public void PickDigit(int digit)
    {
        if (digit is >= 1 and <= 9) Put(slot => slot with { Digit = digit });
    }

    /// <summary>Re-texts the switcher, the floor labels, the sign tiles' and the devices' names; the entries, the round and the active device stay.</summary>
    public void ApplyLanguage()
    {
        var culture = Strings.Current.Culture;
        for (var r = 0; r < tabs.Length; r++) tabs[r].Label.Text = WindowText.TruthRound(r + 1).ToUpper(culture);
        editor.ApplyLanguage();
        foreach (var entry in cards) entry.Card.ApplyLanguage();
        Refresh(false);
    }

    void ShowRound(int index, bool slide)
    {
        if (index < 0 || index >= rounds.Length) return;
        round = index;
        rounds[round].SelectFirstIncomplete();
        Refresh(slide);
    }

    void Put(Func<TruthSlot, TruthSlot> change)
    {
        var cursor = rounds[round];
        cursor.Put(change(cursor.Values[cursor.Active] ?? TruthSlot.Empty));
        Refresh(false);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // More devices: the entries stay in their slots and the device the player had selected stays active.
    static SlotCursor<TruthSlot?> Grow(SlotCursor<TruthSlot?> old, int count)
    {
        var grown = new SlotCursor<TruthSlot?>(count, TruthSlot.Complete);
        grown.Load(old.Values.Concat(Enumerable.Repeat<TruthSlot?>(null, count - old.Count)).ToArray());
        grown.Select(old.Active);
        return grown;
    }

    // Everything the look and the shape decide: the switcher (dark segments or ink tabs), the line's width, the cards'
    // size and place, the editor.
    void Arrange()
    {
        var paper = Look == CodeLook.Paper;
        var size = TruthEntrySize.For(Look, Shape);
        Bar.Width = size.BarWidth;
        Switcher.Width = size.SwitcherWidth;
        Switcher.Visibility = paper ? Visibility.Collapsed : Visibility.Visible;
        PaperTabs.Visibility = paper ? Visibility.Visible : Visibility.Collapsed;
        for (var r = 0; r < tabs.Length; r++)
        {
            var tab = tabs[r];
            CodeParts.Detach(tab.Button);
            tab.Button.Style = (Style)Resources[paper ? "PaperTab" : "RoundTab"];
            if (paper)
            {
                tab.Button.Margin = new Thickness(r == 0 ? 0 : PaperTabGap, 0, 0, 0);
                tab.Button.SetResourceReference(FontFamilyProperty, "MonoFont");
                tab.Button.FontSize = 14;
                tab.Button.FontWeight = FontWeights.Bold;
                tab.Count.FontWeight = FontWeights.Normal;
                tab.Count.Margin = new Thickness(8, 0, 0, 0);
                Motion.SetFeedback(tab.Button, Feedback.LivePaper);
                PaperTabs.Children.Add(tab.Button);
            }
            else
            {
                foreach (var property in new[] { MarginProperty, FontFamilyProperty, FontSizeProperty, FontWeightProperty, BackgroundProperty, BorderBrushProperty })
                    tab.Button.ClearValue(property);
                tab.Count.FontWeight = FontWeights.Bold;
                tab.Count.Margin = new Thickness(9, 0, 0, 0);
                Motion.SetFeedback(tab.Button, Feedback.None);
                Grid.SetColumn(tab.Button, 2 * r);
                SegHost.Children.Add(tab.Button);
            }
        }
        CardsPanel.Margin = new Thickness(0, size.CardsTop, 0, 0);
        // Design 6 lines the cards up under the switcher (truth-entry-d6); the others centre them.
        CardsPanel.HorizontalAlignment = !paper && Shape == CodeShape.Narrow ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        editor.SetLook(Look, Shape);
        BuildCards();
    }

    void Refresh(bool slide)
    {
        var paper = Look == CodeLook.Paper;
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        for (var r = 0; r < tabs.Length; r++)
        {
            var done = rounds[r].Values.Count(TruthSlot.Complete);
            var tab = tabs[r];
            var on = r == round;
            tab.Count.Text = done.ToString(invariant) + "/" + Devices.ToString(invariant);
            AutomationProperties.SetName(tab.Button, tab.Label.Text + " " + tab.Count.Text);
            if (paper)
            {
                var ink = on ? PaperInk.Red : PaperInk.Soft;
                tab.Button.Foreground = ink;
                tab.Button.Background = on ? PaperTabWash : Brushes.Transparent;
                tab.Button.BorderBrush = on ? PaperInk.Red : PaperTabRim;
                tab.Count.Foreground = ink;
            }
            else
            {
                if (on) tab.Button.Foreground = Brushes.White;
                else tab.Button.ClearValue(ForegroundProperty);
                tab.Count.Foreground = on ? CountInkOn : CountInk;
            }
        }
        if (!paper) PlaceIndicator(slide);

        var cursor = rounds[round];
        var slots = cursor.Values;
        for (var i = 0; i < cards.Count; i++)
        {
            var slot = slots[i];
            var entry = cards[i];
            entry.Card.SetState(slot?.Room, slot?.Sign, slot?.Digit, i == cursor.Active);
            AutomationProperties.SetName(entry.Button, AutomationProperties.GetName(entry.Card));
        }

        // The picked chip, tile and key are the active device's parts.
        var active = slots[cursor.Active];
        editor.Mark(active?.Room, active?.Sign, active?.Digit);
    }

    // The red fill sits under the shown round. The three rounds are equal columns, so its place is known without layout.
    void PlaceIndicator(bool slide)
    {
        var width = (Switcher.Width - 2 - 8 - 2 * SegGap) / tabs.Length;
        var x = round * (width + SegGap);
        if (slide) Motion.SlideTo(SegIndicator, x, width);
        else Motion.Place(SegIndicator, x, width);
    }

    void BuildSwitcher()
    {
        for (var r = 0; r < tabs.Length; r++)
        {
            var index = r;
            var label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            label.SetResourceReference(FrameworkElement.FlowDirectionProperty, ShellView.TextFlowKey);
            var count = new TextBlock { FontSize = 13, FontWeight = FontWeights.Bold, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            count.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(label);
            content.Children.Add(count);
            var button = new Button { Style = (Style)Resources["RoundTab"], Content = content };
            Grid.SetColumn(button, 2 * r);
            button.Click += (_, _) => ShowRound(index, true);
            SegHost.Children.Add(button);
            tabs[r] = new RoundTab(button, label, count);
        }
    }

    // The shown round's device cards, one per device: buttons that are never focused; a click makes one active.
    void BuildCards()
    {
        CardsPanel.Children.Clear();
        cards.Clear();
        var size = TruthCardSize.For(Look, Shape, true, Devices);
        var style = (Style)Resources["PickKey"];
        for (var i = 0; i < Devices; i++)
        {
            var index = i;
            var card = new TruthCard(size, Look);
            var button = new Button { Style = style, Content = card, Margin = new Thickness(i == 0 ? 0 : size.Spacing, 0, 0, 0) };
            Motion.SetFeedback(button, Look == CodeLook.Paper ? Feedback.LivePaper : Feedback.LiveDark);
            button.Click += (_, _) => SelectSlot(index);
            cards.Add(new EntryCard(button, card));
            CardsPanel.Children.Add(button);
        }
    }
}
