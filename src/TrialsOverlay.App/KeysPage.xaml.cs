using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The Kısayollar page: one row per system-wide shortcut (hide the island, its info row, quick entry), each a card with the action's name
/// and a keycap showing its chord, and the row's error line under it; then Varsayılana dön. A click (or Enter or Space) on a keycap
/// captures a new chord: the island's keys are paused (<c>pause(true)</c>), the keycap asks for a key and shows the modifiers held,
/// and the window hands every key down and up to <see cref="TakeKey"/> and <see cref="HeldChanged"/> until a key that is not a modifier
/// ends the capture. That chord is judged (<see cref="KeyBindings.Judge"/>, the probe asked whether another program holds it): a good
/// one is kept and handed to the pick (it saves; a save error shows on the row), a refused one leaves the chord and says why on the row.
/// Then the keys come back (<c>pause(false)</c>, after the pick, so the new chord is held at once). Esc, another page or tab, a mouse
/// press, the window losing focus or the shell being released cancel a capture; each is an explicit <see cref="Cancel"/> call (the
/// render harness has no window, so nothing here waits for window or visibility events). No caption text. Every keycap is as wide as
/// the widest text it can show in its font now (a chord a user can bind, the modifiers held, the request for a key), so neither a
/// capture nor a new chord moves a row.
/// </summary>
public partial class KeysPage : UserControl
{
    static readonly KeyAction[] Actions = { KeyAction.Hide, KeyAction.Info, KeyAction.Quick };

    // What a row's error line says (re-texted on a language change): a refusal of the last capture or a failed save's raw reason.
    enum Problem { None, SaveFailed, NeedsTwo, Reserved, InUse, Taken }

    readonly record struct RowError(Problem Kind, string? Reason = null, KeyAction Holder = KeyAction.Hide);

    readonly Dictionary<KeyAction, RowError> errors = new();
    Func<KeyBindings, string?> pick = _ => null;
    Func<IHotkeys>? probe;
    Action<bool> pause = _ => { };
    // The modifiers the capturing keycap shows held.
    KeyMods pending;
    // What the keycaps' width was measured for (their font and the request's text and direction): measured again only when that changed.
    (FontFamily Family, double Size, FontWeight Weight, FontStyle Style, FontStretch Stretch, string Press, FlowDirection Flow)? heldFor;

    public KeysPage()
    {
        InitializeComponent();
        foreach (var action in Actions)
        {
            errors[action] = default;
            ShowChord(action);
            KeyButton(action).Click += (_, _) => StartCapture(action);
        }
        ApplyLanguage();
    }

    /// <summary>The bound chords: <see cref="KeyBindings.Default"/> before <see cref="Bind"/>.</summary>
    public KeyBindings Current { get; private set; } = KeyBindings.Default;

    /// <summary>The action whose keycap captures a chord now; null when none does.</summary>
    public KeyAction? Capturing { get; private set; }

    /// <summary>Varsayılana dön.</summary>
    public Button ResetButton => Reset;

    /// <summary>
    /// Builds the page on <paramref name="current"/> (normalized: a chord that may not be bound, or two equal chords, give the defaults) with
    /// no error up. <paramref name="pick"/> keeps, applies and saves new bindings and returns a save error or null; <paramref name="probe"/>
    /// gives the hotkeys a chord is tried on (another program holding it refuses it); <paramref name="pause"/> pauses the island's keys
    /// (true) during a capture and brings them back (false). Binding calls none of them.
    /// </summary>
    public void Bind(KeyBindings current, Func<KeyBindings, string?> pick, Func<IHotkeys> probe, Action<bool> pause)
    {
        // A capture of an earlier binding ends through its own pause.
        Cancel();
        this.pick = pick;
        this.probe = probe;
        this.pause = pause;
        Current = current.Normalized();
        foreach (var action in Actions)
        {
            ShowChord(action);
            SetError(action, default);
        }
    }

    /// <summary>
    /// A click, Enter or Space on <paramref name="action"/>'s keycap: a capture of another row ends first (its keycap shows its chord again,
    /// the keys stay paused), the row's error line clears and the keycap asks for a key; the keys pause unless a capture was already running.
    /// Nothing before <see cref="Bind"/>.
    /// </summary>
    public void StartCapture(KeyAction action)
    {
        if (probe is null) return;
        var running = Capturing is not null;
        if (Capturing is { } other && other != action) ShowChord(other);
        SetError(action, default);
        Capturing = action;
        ShowPending(ModifierKeys.None);
        if (!running) pause(true);
    }

    /// <summary>
    /// The window's key down while capturing: true then (the window marks the key handled, whatever it is), false when idle. A repeat does
    /// nothing; Esc cancels; a modifier shows what is held; any other key ends the capture with the chord it makes (a Windows key held is
    /// reserved: Windows keeps its chords) and its verdict.
    /// </summary>
    public bool TakeKey(Key key, ModifierKeys held, bool repeat)
    {
        if (Capturing is not { } action) return false;
        if (repeat) return true;
        if (key == Key.Escape)
        {
            Cancel();
            return true;
        }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
        {
            ShowPending(held);
            return true;
        }
        var chord = new KeyChord((uint)KeyInterop.VirtualKeyFromKey(key), ModsOf(held));
        var (verdict, holder) = (held & ModifierKeys.Windows) != 0
            ? (KeyVerdict.Reserved, null)
            : KeyBindings.Judge(Current, action, chord, Free);
        if (verdict == KeyVerdict.Ok) Current = Current.With(action, chord);
        ShowChord(action);
        if (verdict == KeyVerdict.Ok)
        {
            var error = pick(Current);
            SetError(action, error is null ? default : new RowError(Problem.SaveFailed, error));
        }
        else if (verdict != KeyVerdict.Same)
        {
            SetError(action, verdict switch
            {
                KeyVerdict.NeedsTwo => new RowError(Problem.NeedsTwo),
                KeyVerdict.InUse => new RowError(Problem.InUse, Holder: holder ?? action),
                KeyVerdict.Taken => new RowError(Problem.Taken),
                _ => new RowError(Problem.Reserved),
            });
        }
        Capturing = null;
        pause(false);
        return true;
    }

    /// <summary>The window's key up while capturing: the keycap shows the modifiers still held.</summary>
    public void HeldChanged(ModifierKeys held)
    {
        if (Capturing is null) return;
        ShowPending(held);
    }

    /// <summary>Ends a capture with nothing kept: the keycap shows its chord, no error, the keys come back. Idle: nothing.</summary>
    public void Cancel()
    {
        if (Capturing is not { } action) return;
        ShowChord(action);
        SetError(action, default);
        Capturing = null;
        pause(false);
    }

    /// <summary>Hides the rows' save errors (a later save that worked saved the whole settings); a refusal stays.</summary>
    public void ClearSaveErrors()
    {
        foreach (var action in Actions)
            if (errors[action].Kind == Problem.SaveFailed) SetError(action, default);
    }

    /// <summary>Re-texts the rows, the keycaps (a capturing one asks again in the new language) and the error lines.</summary>
    public void ApplyLanguage()
    {
        foreach (var action in Actions)
        {
            NameBlock(action).Text = NameOf(action);
            AutomationProperties.SetName(KeyButton(action), NameOf(action));
            SetError(action, errors[action]);
        }
        Reset.Content = WindowText.LayoutReset;
        AutomationProperties.SetName(Reset, WindowText.LayoutReset);
        if (Capturing is { } capturing) ShowKeycap(capturing, pending);
        // The request's text, or the font (a font pick re-texts the shell), may have changed: the keycaps' width is checked on the next layout.
        InvalidateMeasure();
    }

    /// <summary>Holds every keycap at the widest text a keycap can show (measured for its font and the request's text), then lays the page out.</summary>
    protected override Size MeasureOverride(Size constraint)
    {
        var like = KeyText(KeyAction.Hide);
        var flow = Strings.Current.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var key = (like.FontFamily, like.FontSize, like.FontWeight, like.FontStyle, like.FontStretch, WindowText.KeyPress, flow);
        if (heldFor != key)
        {
            heldFor = key;
            var width = Measurer(like);
            var widest = width(WidestChord(like).Text, FlowDirection.LeftToRight);
            for (var held = KeyMods.Ctrl; held <= (KeyMods.Ctrl | KeyMods.Shift | KeyMods.Alt); held++)
                widest = Math.Max(widest, width(KeyChord.Pending(held), FlowDirection.LeftToRight));
            widest = Math.Max(widest, width(WindowText.KeyPress, flow));
            foreach (var action in Actions) KeyText(action).MinWidth = widest;
        }
        return base.MeasureOverride(constraint);
    }

    /// <summary>The keycap of <paramref name="action"/>'s row.</summary>
    public Button KeyButton(KeyAction action) => action switch
    {
        KeyAction.Hide => HideKeyButton,
        KeyAction.Info => InfoKeyButton,
        _ => QuickKeyButton,
    };

    /// <summary>The error line under <paramref name="action"/>'s row.</summary>
    public TextBlock ErrorLine(KeyAction action) => action switch
    {
        KeyAction.Hide => HideError,
        KeyAction.Info => InfoError,
        _ => QuickError,
    };

    /// <summary>The card of <paramref name="action"/>'s row.</summary>
    public Border RowCard(KeyAction action) => action switch
    {
        KeyAction.Hide => HideCard,
        KeyAction.Info => InfoCard,
        _ => QuickCard,
    };

    /// <summary>The chord a user can bind whose text this page's keycaps draw widest, in their font now (the first of the widest).</summary>
    public KeyChord WidestChord() => WidestChord(KeyText(KeyAction.Hide));

    /// <summary>
    /// The chord of <see cref="KeyChord.Bindable"/> whose text is widest when drawn as <paramref name="like"/> draws text (its family, style,
    /// weight, stretch, size and numerals), left to right; the first of the widest.
    /// </summary>
    public static KeyChord WidestChord(TextBlock like)
    {
        var width = Measurer(like);
        return KeyChord.Bindable.MaxBy(chord => width(chord.Text, FlowDirection.LeftToRight));
    }

    // Measures texts drawn as <like> draws them, on one detached text block (unrounded, so never narrower than the rounded keycap needs).
    static Func<string, FlowDirection, double> Measurer(TextBlock like)
    {
        var probe = new TextBlock
        {
            FontFamily = like.FontFamily, FontStyle = like.FontStyle, FontWeight = like.FontWeight, FontStretch = like.FontStretch,
            FontSize = like.FontSize, Language = like.Language,
        };
        Typography.SetNumeralAlignment(probe, Typography.GetNumeralAlignment(like));
        var infinite = new Size(double.PositiveInfinity, double.PositiveInfinity);
        return (text, flow) =>
        {
            probe.Text = text;
            probe.FlowDirection = flow;
            probe.Measure(infinite);
            return probe.DesiredSize.Width;
        };
    }

    /// <summary>The key a key event stands for: Alt's system key, the IME's or a dead key's processed key, else the key itself.</summary>
    public static Key RealKey(Key key, Key systemKey, Key imeProcessedKey, Key deadCharProcessedKey) => key switch
    {
        Key.System => systemKey,
        Key.ImeProcessed => imeProcessedKey,
        Key.DeadCharProcessed => deadCharProcessedKey,
        _ => key,
    };

    TextBlock NameBlock(KeyAction action) => action switch
    {
        KeyAction.Hide => HideName,
        KeyAction.Info => InfoName,
        _ => QuickName,
    };

    TextBlock KeyText(KeyAction action) => (TextBlock)KeyButton(action).Content;

    static string NameOf(KeyAction action) => action switch
    {
        KeyAction.Hide => WindowText.KeyHide,
        KeyAction.Info => WindowText.KeyInfo,
        _ => WindowText.KeyQuick,
    };

    // The modifiers held, flag by flag (KeyMods' values differ from ModifierKeys'; Windows has no flag).
    static KeyMods ModsOf(ModifierKeys held)
    {
        var mods = KeyMods.None;
        if ((held & ModifierKeys.Control) != 0) mods |= KeyMods.Ctrl;
        if ((held & ModifierKeys.Shift) != 0) mods |= KeyMods.Shift;
        if ((held & ModifierKeys.Alt) != 0) mods |= KeyMods.Alt;
        return mods;
    }

    // Whether no other program holds the chord: registered on the probe's id and let go at once.
    bool Free(KeyChord chord)
    {
        var p = probe?.Invoke();
        if (p is null || !p.Register(IslandKeys.ProbeId, chord.Modifiers, chord.Key)) return false;
        p.Unregister(IslandKeys.ProbeId);
        return true;
    }

    // The keycap shows the bound chord (data: left to right); it helps with that text.
    void ShowChord(KeyAction action)
    {
        var text = KeyText(action);
        text.Text = Current[action].Text;
        text.FlowDirection = FlowDirection.LeftToRight;
        AutomationProperties.SetHelpText(KeyButton(action), Current[action].Text);
    }

    // The capturing keycap: the modifiers held, or the request for a key while none is.
    void ShowPending(ModifierKeys held)
    {
        pending = ModsOf(held);
        if (Capturing is { } action) ShowKeycap(action, pending);
    }

    void ShowKeycap(KeyAction action, KeyMods held)
    {
        var text = KeyText(action);
        if (held == KeyMods.None)
        {
            text.Text = WindowText.KeyPress;
            text.SetResourceReference(FlowDirectionProperty, ShellView.TextFlowKey);
            return;
        }
        text.Text = KeyChord.Pending(held);
        text.FlowDirection = FlowDirection.LeftToRight;
    }

    // A row's error line: its text in the active language, collapsed when there is none.
    void SetError(KeyAction action, RowError error)
    {
        errors[action] = error;
        var line = ErrorLine(action);
        line.Text = error.Kind switch
        {
            Problem.SaveFailed => WindowText.SaveFailed(error.Reason ?? ""),
            Problem.NeedsTwo => WindowText.KeyNeedsTwo,
            Problem.Reserved => WindowText.KeyReserved,
            Problem.InUse => WindowText.KeyInUse(NameOf(error.Holder)),
            Problem.Taken => WindowText.KeyTaken,
            _ => "",
        };
        line.Visibility = error.Kind == Problem.None ? Visibility.Collapsed : Visibility.Visible;
    }

    // Varsayılana dön: a capture ends; at other bindings the defaults show on the three keycaps, every row's error clears and they go
    // through the pick once (its save error shows on the first row). At the defaults nothing is saved.
    void OnReset(object sender, RoutedEventArgs e)
    {
        Cancel();
        if (Current == KeyBindings.Default) return;
        Current = KeyBindings.Default;
        foreach (var action in Actions)
        {
            ShowChord(action);
            SetError(action, default);
        }
        var error = pick(Current);
        SetError(KeyAction.Hide, error is null ? default : new RowError(Problem.SaveFailed, error));
    }
}
