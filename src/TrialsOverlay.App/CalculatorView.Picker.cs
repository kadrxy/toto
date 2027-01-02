using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

// The list the trial's field opens: the one that follows the game, the kinds the player played, then every other trial.
public sealed partial class CalculatorView
{
    const double PickerHeight = 320;
    // A row's photo is small, and the list shows every trial's: far fewer pixels than the field's.
    const int RowPhoto = 80;

    static readonly Brush RowHover = SpacedText.Hex("#14FFFFFF");
    static readonly Brush RowCurrent = SpacedText.Hex("#29FFFFFF");

    readonly Popup picker = new() { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom, VerticalOffset = 6 };

    /// <summary>One row: a trial, with the player's own trials of that kind when there are some. Its text is what typing finds and what is read out.</summary>
    sealed record Choice(string TrialId, TrialRuns? Runs, bool Picked, bool Lined)
    {
        /// <summary>The trial the player enters, whichever it is.</summary>
        public bool Follows => TrialId.Length == 0;

        public string Title { get; } = TrialId.Length == 0 ? WindowText.ProgressAuto : ProgressParts.Name(TrialId, Runs is { Escalation: true });

        public override string ToString() => Runs is null ? Title
            : string.Join(", ", new[] { Title, ProgressParts.Kind(Runs), WindowText.ProgressRuns(Runs.Count) }.Where(t => t.Length > 0));
    }

    static List<Choice> Choices(ProgressState state)
    {
        var picked = state.Picked;
        var list = state.Kinds.OrderByDescending(r => r.Count)
            .Select(r => new Choice(r.TrialId, r, !state.Follow && (r.Escalation ? picked.Escalation : r.Is(picked.TrialId, picked.Difficulty, picked.Escalation)), false))
            .Prepend(new Choice("", null, state.Follow, false)).ToList();
        // A trial played in Escalation only is still to be had outside of it.
        var played = state.Runs.Where(r => !r.Escalation).Select(r => r.TrialId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var known = state.Follow || state.PickedRuns is not null;
        var others = TrialCatalog.Ids.Where(id => XpRules.IsMain(id) is not null && !played.Contains(id))
            .OrderBy(TrialCatalog.TrialName, StringComparer.Create(Strings.Current.Culture, true)).ToList();
        for (var i = 0; i < others.Count; i++)
            list.Add(new Choice(others[i], null, !known && string.Equals(others[i], picked.TrialId, StringComparison.OrdinalIgnoreCase), i == 0));
        return list;
    }

    void OpenPicker()
    {
        if (picker.IsOpen || store is null) return;
        picker.Child = BuildList(out var list);
        picker.PlacementTarget = trialField;
        picker.PopupAnimation = Motion.Animates ? PopupAnimation.Fade : PopupAnimation.None;
        // The press that closes the list lands on nothing, or it would open it again.
        trialButton.IsHitTestVisible = false;
        picker.IsOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (picker.IsOpen) list.Place(Math.Max(0, list.Items.Cast<Choice>().ToList().FindIndex(c => c.Picked)));
        });
    }

    Border BuildList(out RowList rows)
    {
        var list = rows = new RowList
        {
            Build = item => ChoiceRow((Choice)item), Focusable = false, Background = Brushes.Transparent, BorderThickness = default,
            Template = ListTemplate(), ItemContainerStyle = RowStyle(), MaxHeight = PickerHeight - 10, IsTextSearchEnabled = true,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        list.Resources[typeof(ScrollBar)] = new Style(typeof(ScrollBar), (Style)FindResource("PageScrollBar"));
        VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        foreach (var choice in Choices(State)) list.Items.Add(choice);
        list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (RowUnder(e.OriginalSource as DependencyObject) is not { } row || list.ItemContainerGenerator.ItemFromContainer(row) is not Choice choice) return;
            e.Handled = true;
            Pick(choice);
        };

        var frame = new Border { Child = list, Width = trialField.ActualWidth, BorderThickness = new Thickness(1), Padding = new Thickness(4) };
        frame.SetResourceReference(Border.BackgroundProperty, "Panel");
        frame.SetResourceReference(Border.CornerRadiusProperty, "GlassRadius");
        frame.BorderBrush = ChipEdge;
        frame.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is Key.Escape or Key.Tab) ClosePicker();
            else if (e.Key == Key.Enter && list.CurrentIndex is >= 0 and var at) Pick((Choice)list.Items[at]);
            else return;
            e.Handled = true;
        };
        return frame;
    }

    // The rows go with the list, after the press that closed it.
    void OnPickerClosed(object? sender, EventArgs e) => Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
    {
        if (picker.IsOpen) return;
        picker.Child = null;
        trialButton.IsHitTestVisible = true;
    });

    void ClosePicker()
    {
        picker.IsOpen = false;
        trialButton.Focus();
    }

    void Pick(Choice choice)
    {
        ClosePicker();
        if (choice.Follows) store?.Follow();
        else if (choice.Runs is { } runs) store?.Pick(runs.TrialId, runs.Difficulty, runs.Escalation);
        else store?.Pick(choice.TrialId, State.Picked.Difficulty, false);
    }

    static UIElement ChoiceRow(Choice choice)
    {
        var row = Columns(GridLength.Auto, Star);
        row.Height = 42;
        var thumb = choice.Follows ? new Border { Width = 48, Height = 30, Child = ProgressParts.Icon(BoltFigure, 18, ProgressParts.Good) } : Thumb(choice.TrialId, 48, 30, RowPhoto);
        thumb.Margin = new Thickness(6, 0, 10, 0);
        Place(row, thumb, 0);
        var first = Columns(Star, GridLength.Auto);
        Place(first, ProgressParts.Text(choice.Title, 13, FontWeights.SemiBold), 0);
        if (choice.Picked)
        {
            var check = ProgressParts.Icon(CheckFigure, 14, Strong);
            check.Margin = new Thickness(8, 0, 0, 0);
            Place(first, check, 1);
        }
        var texts = Middle(first);
        if (choice.Runs is { } runs)
        {
            // Escalation has no difficulty to stand beside: the count takes its place.
            var second = Columns(Star, GridLength.Auto);
            var parts = new[] { ProgressParts.Kind(runs), WindowText.TacticsTrials(runs.Count) }.Where(t => t.Length > 0).ToArray();
            for (var i = 0; i < parts.Length; i++)
            {
                var text = ProgressParts.Text(parts[i], 11.5, FontWeights.Normal, Soft);
                if (i > 0) text.Margin = new Thickness(8, 0, 0, 0);
                Place(second, text, i);
            }
            texts.Children.Add(second);
        }
        Place(row, texts, 1);
        // The first trial after the played ones stands under a line.
        var gap = new Thickness(0, 4, 0, 0);
        return choice.Lined
            ? new Border { BorderBrush = ProgressParts.Line, BorderThickness = new Thickness(0, 1, 0, 0), Margin = gap, Padding = gap, Child = row }
            : row;
    }

    static ListBoxItem? RowUnder(DependencyObject? part)
    {
        while (part is not null and not ListBoxItem)
            part = part is Visual ? VisualTreeHelper.GetParent(part) : LogicalTreeHelper.GetParent(part);
        return part as ListBoxItem;
    }

    // The list alone, with the page's scroll bar.
    static ControlTemplate ListTemplate()
    {
        var scroll = new FrameworkElementFactory(typeof(ScrollViewer));
        scroll.SetValue(FocusableProperty, false);
        scroll.SetValue(ScrollViewer.CanContentScrollProperty, true);
        scroll.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        scroll.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        scroll.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        return new ControlTemplate(typeof(RowList)) { VisualTree = scroll };
    }

    // A row: lighter under the mouse, lighter still with the keyboard.
    static Style RowStyle()
    {
        var back = new FrameworkElementFactory(typeof(Border), "Back");
        back.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        back.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        back.SetValue(Border.PaddingProperty, new Thickness(0, 0, 8, 0));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ContentControl.ContentProperty));
        back.AppendChild(content);
        var template = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = back };
        foreach (var (state, ink) in new[] { (IsMouseOverProperty, RowHover), (IsKeyboardFocusedProperty, RowCurrent) })
            template.Triggers.Add(new Trigger { Property = state, Value = true, Setters = { new Setter(Border.BackgroundProperty, ink, "Back") } });
        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(TemplateProperty, template));
        style.Setters.Add(new Setter(FocusVisualStyleProperty, null));
        style.Setters.Add(new Setter(CursorProperty, new DynamicResourceExtension("PointerCursor")));
        return style;
    }
}
