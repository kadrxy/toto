using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace TrialsOverlay.App;

/// <summary>A piece's look by its name, with a button for the one before and the one after it; the ends wrap.</summary>
public sealed class LookRow : Grid
{
    readonly TextBlock name = ProgressParts.Text("", 13, FontWeights.SemiBold);
    IReadOnlyList<string> names = [];
    int selected;

    public LookRow()
    {
        FlowDirection = FlowDirection.LeftToRight;
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        name.HorizontalAlignment = HorizontalAlignment.Center;
        name.Margin = new Thickness(6, 0, 6, 0);
        SetColumn(name, 1);
        SetColumn(After, 2);
        Children.Add(Before);
        Children.Add(name);
        Children.Add(After);
        // One look per press: a held button does not run through them.
        Before.Delay = After.Delay = int.MaxValue;
        Before.Click += (_, _) => Step(-1);
        After.Click += (_, _) => Step(1);
    }

    public StepButton Before { get; } = new(HudFigures.Before);
    public StepButton After { get; } = new(HudFigures.Next);

    /// <summary>The player asked for another look: its index.</summary>
    public event Action<int>? Picked;

    /// <summary>The looks' names and the one in use, without a pick. <paramref name="label"/> is what the buttons are called.</summary>
    public void Show(IReadOnlyList<string> names, int selected, string label)
    {
        (this.names, this.selected) = (names, selected);
        name.Text = names[selected];
        name.ToolTip = name.Text;
        AutomationProperties.SetName(Before, $"{label}, {names[Beside(-1)]}");
        AutomationProperties.SetName(After, $"{label}, {names[Beside(1)]}");
        Before.ToolTip = names[Beside(-1)];
        After.ToolTip = names[Beside(1)];
    }

    int Beside(int by) => (selected + by + names.Count) % names.Count;

    void Step(int by)
    {
        if (names.Count > 1) Picked?.Invoke(Beside(by));
    }
}
