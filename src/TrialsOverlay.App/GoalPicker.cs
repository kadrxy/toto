using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The goal as it is set in Hesaplayıcı and in Ayarlar &gt; Tasarım: a small field that takes a typed level (Enter or leaving it sets it,
/// Escape takes it back, the arrow keys step it) and a button for one level less and one more. One goal, <see cref="ProgressStore.SetGoal"/>'s,
/// in both places; whoever holds the picker places its three parts and calls <see cref="Show"/> when the store changed.
/// </summary>
public sealed class GoalPicker
{
    static readonly Geometry MinusFigure = ProgressParts.Figure("M5,12 h14");
    static readonly Geometry PlusFigure = ProgressParts.Figure("M5,12 h14", "M12,5 v14");

    ProgressStore? store;
    // The field is being filled in from the store; the player typed in it since.
    bool filling, typed;

    public GoalPicker()
    {
        Box = CalculatorView.NumberBox(20, 2);
        Box.FontWeight = FontWeights.ExtraBold;
        Box.Padding = default;
        Box.HorizontalContentAlignment = HorizontalAlignment.Center;
        Field = new Border { Width = 50, Height = 32, Child = Box, VerticalAlignment = VerticalAlignment.Center };
        Field.SetResourceReference(FrameworkElement.StyleProperty, "FieldBox");
        Less.Margin = new Thickness(8, 0, 6, 0);

        Less.Click += (_, _) => Step(-1, !Less.IsPressed);
        More.Click += (_, _) => Step(1, !More.IsPressed);
        Less.Released += () => store?.Keep();
        More.Released += () => store?.Keep();
        Box.TextChanged += (_, _) => typed |= !filling;
        Box.LostKeyboardFocus += (_, _) => Commit();
        // The first click takes the whole number, so typing replaces it.
        Box.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (Box.IsKeyboardFocusWithin) return;
            e.Handled = true;
            Box.Focus();
        };
        Box.GotKeyboardFocus += (_, _) => Box.SelectAll();
        Box.PreviewKeyDown += OnKey;
    }

    public TextBox Box { get; }
    public Border Field { get; }
    public StepButton Less { get; } = new(MinusFigure);
    public StepButton More { get; } = new(PlusFigure);

    /// <summary>The three parts in a row.</summary>
    public StackPanel Row() => new()
    {
        Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center, Children = { Field, Less, More },
    };

    public void Bind(ProgressStore? next)
    {
        store = next;
        typed = false;
        Show();
    }

    /// <summary>The store's goal, in the active language; a number that is being typed stays.</summary>
    public void Show()
    {
        if (store?.State is not { } state) return;
        var goal = state.Goal.ToString(CultureInfo.InvariantCulture);
        if (!typed && Box.Text != goal)
        {
            filling = true;
            Box.Text = goal;
            filling = false;
            if (Box.IsKeyboardFocused) Box.SelectAll();
        }
        Less.AtEnd = state.Goal <= state.Level + 1;
        More.AtEnd = state.Goal >= XpRules.MaxLevel;
        Name(Box, WindowText.ProgressGoal, WindowText.ProgressGoal);
        Name(Less, $"{WindowText.ProgressGoal} {goal}, {WindowText.ProgressLess}", WindowText.ProgressLess);
        Name(More, $"{WindowText.ProgressGoal} {goal}, {WindowText.ProgressMore}", WindowText.ProgressMore);

        static void Name(FrameworkElement part, string name, string tip)
        {
            AutomationProperties.SetName(part, name);
            part.ToolTip = tip;
        }
    }

    /// <summary>Sets what is typed; an empty field and a level that is reached give way to the nearest goal there is.</summary>
    public void Commit()
    {
        if (!typed) return;
        typed = false;
        if (int.TryParse(Box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var goal)) store?.SetGoal(goal);
        Show();
    }

    void Step(int by, bool keep)
    {
        Commit();
        if (store is { } goals) goals.SetGoal(goals.State.Goal + by, keep);
        Show();
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                Commit();
                Box.SelectAll();
                break;
            case Key.Escape when typed:
                typed = false;
                Show();
                Box.SelectAll();
                break;
            case Key.Up or Key.Down:
                Step(e.Key == Key.Up ? 1 : -1, true);
                break;
            default: return;
        }
        e.Handled = true;
    }
}
