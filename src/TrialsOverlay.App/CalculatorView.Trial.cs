using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

// The trial the calculator counts with: its field (the list is in CalculatorView.Picker.cs), the difficulty and the XP of one trial.
public sealed partial class CalculatorView
{
    static readonly string[] Difficulties = { "Easy", "Normal", "Hard", "Insane" };

    readonly Button trialButton = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    readonly Border trialField = new() { Height = 56 };
    readonly Border trialThumb = new() { Margin = new Thickness(7, 0, 11, 0) };
    readonly TextBlock trialName = ProgressParts.Text("", 14, FontWeights.SemiBold);
    readonly TextBlock trialLine = ProgressParts.Text("", 12, FontWeights.Normal, Soft);
    // The trial follows the game.
    readonly Border followMark = new() { Child = ProgressParts.Icon(BoltFigure, 14, ProgressParts.Good), Background = Brushes.Transparent, Padding = new Thickness(8, 4, 0, 4), VerticalAlignment = VerticalAlignment.Center };
    readonly SegmentRow difficultyRow = new(Difficulties.Length);
    readonly StackPanel perTrialLabel = LabelHost();
    readonly SegmentRow modeRow = new(2);
    readonly Border valueField = new() { Height = 42 };
    readonly TextBlock averageText = ProgressParts.Figures("", 20, FontWeights.Bold);
    readonly TextBox manualBox = NumberBox(20, 5);
    readonly TextBlock unitText = ProgressParts.Text("", 12, FontWeights.SemiBold, Faint);
    readonly StackPanel split = new() { VerticalAlignment = VerticalAlignment.Bottom };

    // The typed XP is saved half a second after the last key; the timer runs only until then.
    readonly DispatcherTimer manualTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    bool manualTyped;
    string? shownThumb;
    (FontFamily? Font, string Language) fitted;

    Grid BuildTrial()
    {
        trialButton.SetResourceReference(StyleProperty, "CardButton");
        trialButton.SetResourceReference(CursorProperty, "PointerCursor");
        trialButton.Click += (_, _) => OpenPicker();
        trialButton.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Down) return;
            e.Handled = true;
            OpenPicker();
        };
        var face = Columns(GridLength.Auto, Star, GridLength.Auto, GridLength.Auto);
        // A clear fill, so the whole field takes the mouse.
        face.Background = Brushes.Transparent;
        var chevron = ProgressParts.Icon(DownFigure, 17, Soft);
        chevron.Margin = new Thickness(8, 0, 11, 0);
        Place(face, trialThumb, 0);
        Place(face, Middle(trialName, trialLine), 1);
        Place(face, followMark, 2);
        Place(face, chevron, 3);
        trialButton.Content = face;
        trialField.SetResourceReference(StyleProperty, "FieldBox");
        trialField.Child = trialButton;

        difficultyRow.Picked += index =>
        {
            var picked = State.Picked;
            store?.Pick(picked.TrialId, Difficulties[index], picked.Escalation);
        };
        modeRow.Picked += index =>
        {
            store?.UseManual(index == 1);
            if (index == 1) Take(manualBox);
        };

        var mode = Columns(Star, GridLength.Auto);
        var label = Shrink(perTrialLabel);
        label.Margin = new Thickness(0, 0, 10, 0);
        Place(mode, label, 0);
        Place(mode, modeRow, 1);

        manualBox.TextChanged += (_, _) =>
        {
            if (filling) return;
            manualTyped = true;
            manualTimer.Stop();
            manualTimer.Start();
        };
        manualTimer.Tick += (_, _) => CommitManual();
        manualBox.LostKeyboardFocus += (_, _) =>
        {
            CommitManual();
            ShowValue(State);
        };
        manualBox.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            CommitManual();
        };
        averageText.Margin = new Thickness(12, 0, 0, 0);
        averageText.HorizontalAlignment = HorizontalAlignment.Left;
        unitText.Margin = new Thickness(0, 0, 13, 0);
        unitText.IsHitTestVisible = false;
        var value = Columns(Star, GridLength.Auto);
        Place(value, averageText, 0);
        Place(value, manualBox, 0);
        Place(value, unitText, 1);
        valueField.SetResourceReference(StyleProperty, "FieldBox");
        valueField.Child = value;

        var gap = new GridLength(14);
        var rows = Rows(new GridLength(56), gap, new GridLength(34), gap, new GridLength(34), gap, new GridLength(42), Star);
        Place(rows, trialField, 0, 0);
        Place(rows, difficultyRow, 0, 2);
        Place(rows, mode, 0, 4);
        Place(rows, valueField, 0, 6);
        Place(rows, split, 0, 7);
        // The whole card fades with the first form: its segments do not fade once more on their own.
        foreach (var option in difficultyRow.Options.Concat(modeRow.Options)) option.Opacity = 1;
        return ProgressParts.Card(rows, CardPadding);
    }

    void NameTrial()
    {
        difficultyRow.SetLabels(Difficulties.Select(id => DifficultyBadge.For(id)!.Title).ToArray());
        SettingsView.SetLabel(perTrialLabel, WindowText.ProgressPerTrial);
        modeRow.SetLabels(new[] { WindowText.ProgressAverage, WindowText.ProgressManual });
        unitText.Text = WindowText.ProgressXp;
        followMark.ToolTip = WindowText.ProgressAuto;
        AutomationProperties.SetName(manualBox, WindowText.ProgressPerTrial);
    }

    void ShowTrial(ProgressState state)
    {
        var (trial, difficulty, escalation) = state.Picked;
        var runs = state.PickedRuns;
        if (shownThumb != trial)
        {
            shownThumb = trial;
            trialThumb.Child = Thumb(trial, 62, 40, ArtWidths.ListPhoto);
        }
        var name = ProgressParts.Name(trial, escalation);
        trialName.Text = name;
        trialLine.Text = runs is null ? WindowText.ProgressNoRuns : WindowText.ProgressRuns(runs.Count);
        followMark.Visibility = state.Follow ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(trialButton, $"{name}, {trialLine.Text}" + (state.Follow ? ", " + WindowText.ProgressAuto : ""));
        trialButton.ToolTip = name;

        FitSegments();
        // Set only when it differs: a pick's fill is still on its way there.
        var index = Array.IndexOf(Difficulties, difficulty);
        if (index >= 0 && difficultyRow.Selected != index) difficultyRow.Selected = index;
        // Escalation chooses the difficulty itself, and its average is over all of them.
        difficultyRow.IsEnabled = !escalation;
        difficultyRow.Opacity = escalation ? 0.45 : 1;
        var mode = state.Manual ? 1 : 0;
        if (modeRow.Selected != mode) modeRow.Selected = mode;

        ShowValue(state);
        ShowSplit(state.Manual ? null : state.Basis);
    }

    void ShowValue(ProgressState state)
    {
        averageText.Visibility = state.Manual ? Visibility.Collapsed : Visibility.Visible;
        manualBox.Visibility = state.Manual ? Visibility.Visible : Visibility.Collapsed;
        averageText.Text = state.Basis is { } runs ? (state.Guessed ? "≈ " : "") + ProgressParts.Number(runs.Average) : "–";
        if (manualTyped || manualBox.IsKeyboardFocused) return;
        filling = true;
        manualBox.Text = state.ManualXp > 0 ? Plain(state.ManualXp) : "";
        filling = false;
    }

    // Saves the XP typed by hand, if there is something new.
    void CommitManual()
    {
        manualTimer.Stop();
        if (!manualTyped) return;
        manualTyped = false;
        store?.SetManualXp(Typed(manualBox) ?? 0);
    }

    // --- What the average is made of ---

    void ShowSplit(TrialRuns? runs)
    {
        split.Children.Clear();
        if (runs is null || runs.Average <= 0) return;
        int Each(long sum) => (int)Math.Round(sum / (double)runs.Count);
        var parts = new List<(string Name, int Xp, Brush Ink)>
        {
            (WindowText.XpCompletion, Each(runs.Completion), ProgressParts.Completion),
            (WindowText.XpGrade, Each(runs.Grade), ProgressParts.Grade),
            (WindowText.XpPerformance, Each(runs.Performance), ProgressParts.Performance),
        };
        if (Each(runs.Bonus) is > 0 and var bonus) parts.Add((WindowText.XpBonus, bonus, ProgressParts.Bonus));

        const double Gap = 2;
        double sum = Math.Max(1, parts.Sum(p => p.Xp)), room = Inner - Gap * (parts.Count(p => p.Xp > 0) - 1);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Height = 12 };
        foreach (var part in parts.Where(p => p.Xp > 0))
            bar.Children.Add(new Border
            {
                Width = room * part.Xp / sum, Background = part.Ink, CornerRadius = new CornerRadius(3),
                Margin = new Thickness(bar.Children.Count == 0 ? 0 : Gap, 0, 0, 0),
            });
        split.Children.Add(bar);

        // The names stand from edge to edge, in the size all of them fit.
        var size = Fit(parts.Select(p => p.Name).ToArray(), 12, 9, FontWeights.Normal, Inner - parts.Count * 14 - (parts.Count - 1) * 8);
        var legend = new Grid { Margin = new Thickness(0, 9, 0, 0) };
        for (var i = 0; i < parts.Count; i++)
        {
            if (i > 0) legend.ColumnDefinitions.Add(new ColumnDefinition { Width = Star });
            legend.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = ProgressParts.Text(parts[i].Name, size, FontWeights.Normal, Soft);
            name.Margin = new Thickness(6, 0, 0, 0);
            var dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(2), Background = parts[i].Ink, VerticalAlignment = VerticalAlignment.Center };
            var value = ProgressParts.Figures(ProgressParts.Number(parts[i].Xp), 15, FontWeights.Bold);
            value.HorizontalAlignment = HorizontalAlignment.Left;
            Place(legend, Middle(new StackPanel { Orientation = Orientation.Horizontal, Height = 17, Children = { dot, name } }, value), i * 2);
        }
        split.Children.Add(legend);
    }

    // --- Texts that must fit ---

    // The segments' texts in the size they fit in, each segment as wide as its text needs; again only for another font or language.
    void FitSegments()
    {
        var now = (TryFindResource("UiFont") as FontFamily, Strings.Current.Language);
        if (now == fitted) return;
        fitted = now;
        FitRow(difficultyRow, Inner - 8, 7, 13);
        var used = FitRow(modeRow, 186, 9, 13);
        modeRow.Width = used + 8;
    }

    double FitRow(SegmentRow row, double room, double pad, double size)
    {
        var texts = row.Options.Select(o => (string)o.Content).ToArray();
        size = Fit(texts, size, 9, FontWeights.SemiBold, room - 2 * pad * texts.Length);
        var columns = ((Grid)row.Options[0].Parent).ColumnDefinitions;
        var used = 0.0;
        for (var i = 0; i < texts.Length; i++)
        {
            row.Options[i].FontSize = size;
            var width = WidthOf(texts[i], size, FontWeights.SemiBold) + 2 * pad;
            columns[i].Width = new GridLength(width, GridUnitType.Star);
            used += width;
        }
        return used;
    }

    /// <summary>
    /// The largest size from <paramref name="size"/> down to <paramref name="least"/> in which the texts take no more than
    /// <paramref name="room"/> together.
    /// </summary>
    double Fit(IReadOnlyList<string> texts, double size, double least, FontWeight weight, double room)
    {
        while (size > least && texts.Sum(t => WidthOf(t, size, weight)) > room) size -= 0.5;
        return size;
    }

    double WidthOf(string text, double size, FontWeight weight)
    {
        var probe = new TextBlock { Text = text, FontSize = size, FontWeight = weight };
        if (TryFindResource("UiFont") is FontFamily font) probe.FontFamily = font;
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return probe.DesiredSize.Width;
    }
}
