using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

// XP the log does not tell (a task's reward, event tokens spent): the plus on the level card opens a small field that adds it.
public sealed partial class CalculatorView
{
    const double AddWidth = 230;

    readonly Popup adder = new() { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom, VerticalOffset = 6 };
    readonly Button addButton = new();

    void OpenAdd()
    {
        if (adder.IsOpen || store is null) return;
        adder.Child = BuildAdd(out var box);
        adder.PlacementTarget = addButton;
        adder.PopupAnimation = Motion.Animates ? PopupAnimation.Fade : PopupAnimation.None;
        // The press that closes it lands on nothing, or it would open it again.
        addButton.IsHitTestVisible = false;
        adder.IsOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (adder.IsOpen) box.Focus();
        });
    }

    Border BuildAdd(out TextBox box)
    {
        var typedXp = box = NumberBox(18, 5);
        Caption(typedXp, WindowText.ProgressAddXp);
        var unit = ProgressParts.Text(WindowText.ProgressXp, 12, FontWeights.SemiBold, Faint);
        unit.Margin = new Thickness(0, 0, 11, 0);
        var add = new Button { Width = 42, Height = 42, MinHeight = 0, Padding = default, Margin = new Thickness(8, 0, 0, 0), Content = ProgressParts.Icon(PlusFigure, 18, Brushes.White, 2.4) };
        add.SetResourceReference(StyleProperty, "PrimaryButton");
        Caption(add, WindowText.ProgressAddXp);
        add.Click += (_, _) => AddTyped(typedXp);
        var row = Columns(Star, GridLength.Auto);
        Place(row, Field(typedXp, true, unit), 0);
        Place(row, add, 1);
        var rows = new StackPanel { Children = { row } };

        if (State.EventTokens >= XpRules.EventPack)
        {
            var give = ProgressParts.Text(Plain(XpRules.EventPack), 14, FontWeights.Bold, EventEdge);
            give.Margin = new Thickness(7, 0, 0, 0);
            var get = ProgressParts.Text($"→  +{ProgressParts.Number(XpRules.EventPackXp)} {WindowText.ProgressXp}", 14, FontWeights.Bold);
            get.FlowDirection = FlowDirection.LeftToRight;
            get.Margin = new Thickness(10, 0, 0, 0);
            var line = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TokenIcon(TokenKind.Event, 20), give, get } };
            var pack = new Button { Height = 38, MinHeight = 0, Padding = default, Margin = new Thickness(0, 8, 0, 0), Content = line };
            pack.SetResourceReference(StyleProperty, "SecondaryButton");
            AutomationProperties.SetName(pack, $"{WindowText.ProgressEventTokens}: {give.Text}, {WindowText.ProgressAddXp}: {ProgressParts.Number(XpRules.EventPackXp)}");
            pack.ToolTip = WindowText.ProgressEventTokens;
            // It stays open: packs are bought one after another.
            pack.Click += (_, _) =>
            {
                store?.Add(0, 1);
                Refresh(true);
                if (State.EventTokens < XpRules.EventPack || State.Level >= XpRules.MaxLevel) CloseAdd();
            };
            rows.Children.Add(pack);
        }

        var frame = new Border { Child = rows, Width = AddWidth, BorderThickness = new Thickness(1), Padding = new Thickness(10) };
        frame.SetResourceReference(Border.BackgroundProperty, "Panel");
        frame.SetResourceReference(Border.CornerRadiusProperty, "GlassRadius");
        frame.BorderBrush = ChipEdge;
        KeyboardNavigation.SetTabNavigation(frame, KeyboardNavigationMode.Cycle);
        frame.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) CloseAdd();
            else if (e.Key == Key.Enter && e.OriginalSource is TextBox)
            {
                if (!e.IsRepeat) AddTyped(typedXp);
            }
            else return;
            e.Handled = true;
        };
        return frame;
    }

    void AddTyped(TextBox box)
    {
        if (Typed(box) is not > 0)
        {
            box.Focus();
            return;
        }
        store?.Add(Typed(box)!.Value);
        CloseAdd();
        Refresh(true);
    }

    void OnAddClosed(object? sender, EventArgs e) => Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
    {
        if (adder.IsOpen) return;
        adder.Child = null;
        addButton.IsHitTestVisible = true;
    });

    void CloseAdd()
    {
        adder.IsOpen = false;
        (addButton.IsVisible ? addButton : editButton).Focus();
    }
}
