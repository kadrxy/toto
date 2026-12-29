using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

// The form that takes the level: the first one, and the one the pen opens.
public sealed partial class CalculatorView
{
    readonly TextBlock formTitle = ProgressParts.Text("", 17, FontWeights.Bold);
    readonly TextBox prestigeBox = NumberBox(21, 3);
    readonly TextBox levelBox = NumberBox(18, 2);
    readonly TextBox xpBox = NumberBox(18, 4);
    readonly TextBox tokensBox = NumberBox(18, 4);
    readonly TextBox eventBox = NumberBox(18, 4);
    readonly StackPanel levelLabel = LabelHost();
    readonly StackPanel xpLabel = LabelHost();
    readonly TextBlock needText = ProgressParts.Figures("", 12, FontWeights.SemiBold, Faint);
    readonly Border levelField, xpField, tokensField, eventField;
    readonly Button saveButton = new();
    readonly Button cancelButton = new();

    // The pen opened the form; the fields the player typed in; the fields are being filled in from the state.
    bool editing;
    readonly HashSet<TextBox> typed = [];
    bool filling;

    TextBox[] FormBoxes => [prestigeBox, levelBox, xpBox, tokensBox, eventBox];

    Grid BuildForm()
    {
        Oswald(prestigeBox);
        prestigeBox.Padding = default;
        prestigeBox.CaretBrush = ShieldInk;
        prestigeBox.HorizontalContentAlignment = HorizontalAlignment.Center;
        prestigeBox.Width = 38;
        prestigeBox.Height = 32;
        var zero = Oswald(new TextBlock { Text = "0", FontSize = 21, Opacity = 0.55, IsHitTestVisible = false });
        zero.HorizontalAlignment = HorizontalAlignment.Center;
        HideWhenTyped(zero, prestigeBox);
        var shield = Badge(new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { zero, prestigeBox } }, out Path edge);
        shield.Margin = new Thickness(0, 0, 12, 0);
        prestigeBox.GotKeyboardFocus += (_, _) => edge.Stroke = Brushes.White;
        prestigeBox.LostKeyboardFocus += (_, _) => edge.Stroke = ShieldEdge;

        var head = Columns(GridLength.Auto, Star);
        Place(head, shield, 0);
        Place(head, formTitle, 1);

        needText.Margin = new Thickness(0, 0, 9, 0);
        var fields = Columns(new GridLength(48), Star, new GridLength(117), Star, new GridLength(62), Star, new GridLength(65));
        Place(fields, Middle(LabelRow(levelLabel), levelField), 0);
        Place(fields, Middle(LabelRow(xpLabel), xpField), 2);
        Place(fields, Middle(TokenLabel(TokenKind.Rebirth), tokensField), 4);
        Place(fields, Middle(TokenLabel(TokenKind.Event), eventField), 6);
        // A label that had to shrink is lower than the others; the fields stand on one line all the same.
        foreach (FrameworkElement field in fields.Children) field.VerticalAlignment = VerticalAlignment.Bottom;

        saveButton.SetResourceReference(StyleProperty, "PrimaryButton");
        cancelButton.SetResourceReference(StyleProperty, "SecondaryButton");
        saveButton.Height = cancelButton.Height = 42;
        saveButton.FontSize = cancelButton.FontSize = 14;
        cancelButton.Margin = new Thickness(10, 0, 0, 0);
        saveButton.Click += (_, _) => Save();
        cancelButton.Click += (_, _) => EndEdit();
        var buttons = Columns(Star, GridLength.Auto);
        Place(buttons, saveButton, 0);
        Place(buttons, cancelButton, 1);

        prestigeBox.TextChanged += (_, _) => prestigeBox.FontSize = BadgeSize(prestigeBox.Text);
        levelBox.TextChanged += (_, _) => ShowNeed();
        foreach (var (box, field) in new[]
                 { (prestigeBox, null), (levelBox, levelField), (xpBox, xpField), (tokensBox, tokensField), (eventBox, (Border?)eventField) })
            box.TextChanged += (_, _) => OnTyped(box, field);

        var rows = Rows(GridLength.Auto, Star, GridLength.Auto, Star, GridLength.Auto);
        Place(rows, head, 0, 0);
        Place(rows, fields, 0, 2);
        Place(rows, buttons, 0, 4);
        rows.KeyDown += OnFormKey;
        return ProgressParts.Card(rows, CardPadding);
    }

    void NameForm()
    {
        formTitle.Text = WindowText.ProgressYourLevel;
        SettingsView.SetLabel(levelLabel, WindowText.ProgressLevel);
        SettingsView.SetLabel(xpLabel, WindowText.ProgressXp);
        Caption(prestigeBox, WindowText.ProgressPrestige);
        AutomationProperties.SetName(levelBox, WindowText.ProgressLevel);
        AutomationProperties.SetName(xpBox, WindowText.ProgressXp);
        Caption(tokensBox, WindowText.ProgressTokens);
        Caption(eventBox, WindowText.ProgressEventTokens);
        saveButton.Content = WindowText.Save;
        AutomationProperties.SetName(saveButton, WindowText.Save);
        cancelButton.Content = WindowText.AccessCancel;
        AutomationProperties.SetName(cancelButton, WindowText.AccessCancel);
        ShowNeed();
    }

    void ShowForm()
    {
        cancelButton.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        // A trial may end while the form is open: what is not typed follows the state.
        if (editing) FillState();
        // The first form takes the level of the stats page, whenever it comes, until the player typed something.
        if (editing || typed.Count > 0) return;
        var known = store?.Suggested;
        Fill(known is { Prestige: > 0 } p ? Plain(p.Prestige) : "", known is { } l ? Plain(l.Level) : "", "", "", "");
    }

    void Fill(string prestige, string level, string xp, string tokens, string events)
    {
        filling = true;
        foreach (var (box, field, text) in new[]
                 {
                     (prestigeBox, null, prestige), (levelBox, levelField, level), (xpBox, xpField, xp), (tokensBox, tokensField, tokens),
                     (eventBox, (Border?)eventField, events),
                 })
        {
            if (box.Text == text || typed.Contains(box)) continue;
            box.Text = text;
            if (field is not null) Mark(field, false);
        }
        filling = false;
    }

    void FillState()
    {
        var state = State;
        Fill(state.Prestige > 0 ? Plain(state.Prestige) : "", Plain(state.Level), Plain(state.Xp), Plain(state.Tokens),
            state.EventTokens > 0 ? Plain(state.EventTokens) : "");
    }

    /// <summary>Gives <paramref name="other"/> the open form and what is typed in it (a theme switch).</summary>
    internal void CopyTo(CalculatorView other)
    {
        if (!editing && typed.Count == 0) return;
        other.editing = editing;
        other.Fill(prestigeBox.Text, levelBox.Text, xpBox.Text, tokensBox.Text, eventBox.Text);
        foreach (var (mine, its) in FormBoxes.Zip(other.FormBoxes))
            if (typed.Contains(mine)) other.typed.Add(its);
    }

    void BeginEdit()
    {
        editing = true;
        typed.Clear();
        Refresh(false);
        Take(levelBox);
    }

    void EndEdit()
    {
        editing = false;
        typed.Clear();
        foreach (var field in new[] { levelField, xpField, tokensField, eventField }) Mark(field, false);
        Refresh(false);
        editButton.Focus();
    }

    // Saves what is typed; a field out of its bounds gets a red edge and the keyboard instead.
    void Save()
    {
        if (store is null) return;
        var level = Typed(levelBox);
        var levelFits = level is >= 1 and <= XpRules.MaxLevel;
        // The game shows no XP at the last level.
        var xpFits = !levelFits || level == XpRules.MaxLevel || (Typed(xpBox) ?? 0) < XpRules.Need(level!.Value);
        var tokensFit = (Typed(tokensBox) ?? 0) <= XpRules.MaxTokens;
        Mark(levelField, !levelFits);
        Mark(xpField, !xpFits);
        Mark(tokensField, !tokensFit);
        if (!levelFits || !xpFits || !tokensFit)
        {
            Take(!levelFits ? levelBox : !xpFits ? xpBox : tokensBox);
            return;
        }
        editing = false;
        typed.Clear();
        store.Enter(Typed(prestigeBox) ?? 0, level!.Value, Typed(xpBox) ?? 0, Typed(tokensBox) ?? 0, DateTime.Now, Typed(eventBox) ?? 0);
        Refresh(true);
        editButton.Focus();
    }

    void OnFormKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.OriginalSource is TextBox)
        {
            e.Handled = true;
            if (!e.IsRepeat) Save();
        }
        else if (e.Key == Key.Escape && editing)
        {
            e.Handled = true;
            EndEdit();
        }
    }

    void OnTyped(TextBox box, Border? field)
    {
        if (filling) return;
        typed.Add(box);
        if (field is not null) Mark(field, false);
        // The XP's bound comes from the level.
        if (field == levelField) Mark(xpField, false);
        if (!State.HasLevel) ShowWay(State);
    }

    void ShowNeed() =>
        needText.Text = Typed(levelBox) is >= 1 and < XpRules.MaxLevel and var level ? "/ " + ProgressParts.Number(XpRules.Need(level)) : "";

    static void Mark(Border field, bool wrong)
    {
        if (wrong) field.BorderBrush = InkScale.Active.Red();
        else field.ClearValue(Border.BorderBrushProperty);
    }

    static void Take(TextBox box)
    {
        box.Focus();
        box.SelectAll();
    }

    // --- Number fields ---

    /// <summary>The number in a field, null when it is empty.</summary>
    static int? Typed(TextBox box) =>
        int.TryParse(box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;

    /// <summary>A text box without a look of its own that takes digits only, however they come (keys, a paste, an input method).</summary>
    internal static TextBox NumberBox(double size, int length)
    {
        var box = new TextBox
        {
            FontSize = size, FontWeight = FontWeights.Bold, MaxLength = length, Background = Brushes.Transparent, BorderThickness = default,
            Foreground = Strong, CaretBrush = Strong, Padding = new Thickness(10, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight,
        };
        box.SetResourceReference(Control.FontFamilyProperty, "UiFont");
        box.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsDigit);
        box.TextChanged += (_, _) =>
        {
            if (box.Text.All(char.IsAsciiDigit)) return;
            var caret = box.CaretIndex;
            // Digits of other scripts count as the digits they are.
            box.Text = string.Concat(box.Text.Where(char.IsDigit).Select(c => (int)char.GetNumericValue(c)));
            box.CaretIndex = Math.Min(caret, box.Text.Length);
        };
        return box;
    }

    /// <summary>The theme's field around a number box, with a faint 0 while an empty box counts as 0 and <paramref name="end"/> at its end.</summary>
    static Border Field(TextBox box, bool zero, UIElement? end = null)
    {
        var row = Columns(Star, GridLength.Auto);
        if (zero)
        {
            var hint = ProgressParts.Figures("0", box.FontSize, FontWeights.Bold, Faint);
            hint.Margin = new Thickness(box.Padding.Left + 2, 0, 0, 0);
            hint.IsHitTestVisible = false;
            HideWhenTyped(hint, box);
            Place(row, hint, 0);
        }
        Place(row, box, 0);
        if (end is not null)
        {
            end.IsHitTestVisible = false;
            Place(row, end, 1);
        }
        var field = new Border { Height = 42, Child = row };
        field.SetResourceReference(StyleProperty, "FieldBox");
        return field;
    }

    static void HideWhenTyped(UIElement hint, TextBox box) =>
        box.TextChanged += (_, _) => hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;

    // The game's own token over its field; the field has the name.
    static TokenIcon TokenLabel(TokenKind kind) => new(kind, 20) { Margin = new Thickness(1, 0, 0, 4), HorizontalAlignment = HorizontalAlignment.Left };

    static Viewbox LabelRow(StackPanel label)
    {
        var row = Shrink(label);
        row.Margin = new Thickness(0, 0, 0, 7);
        return row;
    }
}
