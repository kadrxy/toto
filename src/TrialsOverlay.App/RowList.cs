using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A list that builds a row only when the virtualizing panel realizes its container, so a list of thousands of
/// rows opens at once: only the rows in view exist. A recycled container gets the row of its new item.
/// The list is one Tab stop: tabbing in focuses the row focused last while it is still listed, else the first row. Up and
/// Down move one row, Page Up and Page Down one page, Home and End to the ends, across every row (the target scrolls into
/// view, then takes focus); Delete asks the owner to delete the focused row (<see cref="DeleteRequested"/>). Each row's
/// automation name is its item's text.
/// </summary>
public sealed class RowList : ListBox
{
    // The key of the row focused (or placed) last, and whether this list is moving the focus itself.
    object? _currentKey;
    bool _placing;

    public RowList()
    {
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Once);
        KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.Contained);
    }

    /// <summary>Builds the row of one item; set it before the items.</summary>
    public Func<object, UIElement>? Build { get; set; }

    /// <summary>What names a row across rebuilds (a rebuilt list has new items); the item itself when not set.</summary>
    public Func<object, object>? KeyOf { get; set; }

    /// <summary>Raised by the Delete key with the item of the focused row.</summary>
    public event Action<object>? DeleteRequested;

    /// <summary>The index of the row focused or placed last, -1 when it is no longer listed (or none was).</summary>
    public int CurrentIndex
    {
        get
        {
            if (_currentKey is null) return -1;
            for (var i = 0; i < Items.Count; i++)
                if (Equals(RowKey(Items[i]), _currentKey)) return i;
            return -1;
        }
    }

    object RowKey(object item) => KeyOf?.Invoke(item) ?? item;

    protected override bool IsItemItsOwnContainerOverride(object item) => false;

    protected override DependencyObject GetContainerForItemOverride()
    {
        var container = new ListBoxItem();
        // The app's keyboard focus frame (as on its buttons): only when the focus came from the keyboard.
        container.GotKeyboardFocus += (_, _) => ShowRing(container, InputManager.Current.MostRecentInputDevice is KeyboardDevice);
        container.LostKeyboardFocus += (_, _) => ShowRing(container, false);
        return container;
    }

    // The container template's "FocusRing" part (set by the list's ItemContainerStyle), shown or hidden.
    static void ShowRing(ListBoxItem container, bool on)
    {
        if (container.Template?.FindName("FocusRing", container) is UIElement ring)
            ring.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        if (element is not ListBoxItem container) return;
        container.Content = Build?.Invoke(item);
        AutomationProperties.SetName(container, item?.ToString() ?? "");
        ShowRing(container, container.IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice);
    }

    protected override void ClearContainerForItemOverride(DependencyObject element, object item)
    {
        base.ClearContainerForItemOverride(element, item);
        if (element is ListBoxItem container) container.Content = null;
    }

    // A row that takes focus becomes the current row.
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (ContainerOf(e.NewFocus as DependencyObject) is { } container
            && ItemContainerGenerator.ItemFromContainer(container) is { } item && item != DependencyProperty.UnsetValue)
            _currentKey = RowKey(item);
    }

    // Tabbing in (focus from outside the list, by the keyboard) lands on the current row, else the first: the container
    // keyboard navigation picked may be any realized one (a recycled container, a row above the view).
    protected override void OnPreviewGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnPreviewGotKeyboardFocus(e);
        if (_placing || e.Handled || InputManager.Current.MostRecentInputDevice is not KeyboardDevice) return;
        if (e.OldFocus is Visual old && IsAncestorOf(old)) return;
        if (ContainerOf(e.NewFocus as DependencyObject) is not { } container) return;
        if (ListFocus.Entry(CurrentIndex, Items.Count) is not int want) return;
        if (ItemContainerGenerator.IndexFromContainer(container) == want) return;
        e.Handled = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Place(want));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.None && HandleKey(e.Key))
        {
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    /// <summary>
    /// Does what a key does on the current row: a move key moves to its row (scrolled into view, focused), Delete raises
    /// <see cref="DeleteRequested"/>. False for any other key or an empty list. The render harness drives it directly.
    /// </summary>
    public bool HandleKey(Key key)
    {
        if (key == Key.Delete)
        {
            var index = CurrentIndex;
            if (index < 0 || DeleteRequested is null) return false;
            DeleteRequested(Items[index]);
            return true;
        }
        ListMove? move = key switch
        {
            Key.Up => ListMove.Up,
            Key.Down => ListMove.Down,
            Key.PageUp => ListMove.PageUp,
            Key.PageDown => ListMove.PageDown,
            Key.Home => ListMove.Home,
            Key.End => ListMove.End,
            _ => null,
        };
        if (move is null || ListFocus.Move(CurrentIndex, Items.Count, move.Value, PageRows()) is not int target) return false;
        Place(target);
        return true;
    }

    /// <summary>
    /// Makes the row at <paramref name="index"/> the current row: scrolls it into view (building it if it was not), then
    /// gives its container keyboard focus. Out of range does nothing.
    /// </summary>
    public void Place(int index)
    {
        if (index < 0 || index >= Items.Count) return;
        var item = Items[index];
        _currentKey = RowKey(item);
        UpdateLayout();
        ScrollIntoView(item);
        UpdateLayout();
        if (ContainerAt(index) is not { } container) return;
        _placing = true;
        try { container.Focus(); }
        finally { _placing = false; }
    }

    /// <summary>Makes the row at <paramref name="index"/> the current one, where Tab enters the list, without giving it the keyboard.</summary>
    public void Mark(int index) => _currentKey = index < 0 || index >= Items.Count ? null : RowKey(Items[index]);

    /// <summary>The container of the row at <paramref name="index"/> while it is built, else null.</summary>
    public ListBoxItem? ContainerAt(int index) =>
        index < 0 || index >= Items.Count ? null : ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;

    // How many whole rows the view (the template's root) shows, measured by a built row; at least one.
    int PageRows()
    {
        var view = VisualTreeHelper.GetChildrenCount(this) > 0 ? VisualTreeHelper.GetChild(this, 0) as FrameworkElement : null;
        var row = (ContainerAt(CurrentIndex) ?? FirstBuilt(this))?.ActualHeight ?? 0;
        if (view is null || row <= 0) return 1;
        return Math.Max(1, (int)Math.Floor(view.ActualHeight / row));
    }

    // The first row container found under <parent> (the panel holds only the built rows).
    static ListBoxItem? FirstBuilt(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ListBoxItem container) return container;
            if (FirstBuilt(child) is { } found) return found;
        }
        return null;
    }

    // The row container that holds <element> (or is it), when it belongs to this list.
    ListBoxItem? ContainerOf(DependencyObject? element)
    {
        while (element != null && element != this)
        {
            if (element is ListBoxItem container && ItemsControlFromItemContainer(container) == this) return container;
            element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }
        return null;
    }
}
