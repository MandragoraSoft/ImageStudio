using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ImageStudio.Views;

// Kafelki obrazów referencyjnych: miniatura, kolejność (←/→ i przeciąganie) i usuwanie. Wspólna dla Edycji i Wideo.
public partial class ReferenceList : UserControl
{
    public static readonly DependencyProperty ItemsSourceProperty =
        DependencyProperty.Register(nameof(ItemsSource), typeof(IEnumerable), typeof(ReferenceList));
    public static readonly DependencyProperty MoveCommandProperty =
        DependencyProperty.Register(nameof(MoveCommand), typeof(ICommand), typeof(ReferenceList));
    public static readonly DependencyProperty MoveLeftCommandProperty =
        DependencyProperty.Register(nameof(MoveLeftCommand), typeof(ICommand), typeof(ReferenceList));
    public static readonly DependencyProperty MoveRightCommandProperty =
        DependencyProperty.Register(nameof(MoveRightCommand), typeof(ICommand), typeof(ReferenceList));
    public static readonly DependencyProperty RemoveCommandProperty =
        DependencyProperty.Register(nameof(RemoveCommand), typeof(ICommand), typeof(ReferenceList));
    public static readonly DependencyProperty ShowPrimaryProperty =
        DependencyProperty.Register(nameof(ShowPrimary), typeof(bool), typeof(ReferenceList), new PropertyMetadata(false));
    public static readonly DependencyProperty AutomationNameProperty =
        DependencyProperty.Register(nameof(AutomationName), typeof(string), typeof(ReferenceList));

    private ListBoxItem? _dragItem;
    private Point _dragStart;

    public ReferenceList()
    {
        InitializeComponent();
    }

    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    // Przesunięcie: parametr to int[]{from,to}
    public ICommand? MoveCommand { get => (ICommand?)GetValue(MoveCommandProperty); set => SetValue(MoveCommandProperty, value); }
    public ICommand? MoveLeftCommand { get => (ICommand?)GetValue(MoveLeftCommandProperty); set => SetValue(MoveLeftCommandProperty, value); }
    public ICommand? MoveRightCommand { get => (ICommand?)GetValue(MoveRightCommandProperty); set => SetValue(MoveRightCommandProperty, value); }
    public ICommand? RemoveCommand { get => (ICommand?)GetValue(RemoveCommandProperty); set => SetValue(RemoveCommandProperty, value); }
    // Etykieta „podstawowy” przy pierwszym obrazie (w Edycji obraz źródłowy, w Wideo nie ma znaczenia)
    public bool ShowPrimary { get => (bool)GetValue(ShowPrimaryProperty); set => SetValue(ShowPrimaryProperty, value); }
    public string? AutomationName { get => (string?)GetValue(AutomationNameProperty); set => SetValue(AutomationNameProperty, value); }

    private static DependencyObject? GetParent(DependencyObject node) =>
        node is Visual or Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);

    private ListBoxItem? ItemAt(object source, bool rejectButtons = false)
    {
        var node = source as DependencyObject;
        while (node is not null && node != Tiles)
        {
            if (rejectButtons && node is ButtonBase) return null;
            if (node is ListBoxItem item)
                return Tiles.ItemContainerGenerator.IndexFromContainer(item) >= 0 ? item : null;
            node = GetParent(node);
        }
        return null;
    }

    private void ReferencesMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragItem = ItemAt(e.OriginalSource, rejectButtons: true);
        _dragStart = e.GetPosition(Tiles);
    }

    private void ReferencesMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragItem is null || e.LeftButton != MouseButtonState.Pressed) return;
        var position = e.GetPosition(Tiles);
        if (Math.Abs(position.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(position.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var item = _dragItem;
        _dragItem = null;
        DragDrop.DoDragDrop(item, new DataObject(typeof(ListBoxItem), item), DragDropEffects.Move);
    }

    private void ReferencesMouseUp(object sender, MouseButtonEventArgs e) => _dragItem = null;

    private void ReferencesDragOver(object sender, DragEventArgs e)
    {
        var dragged = e.Data.GetData(typeof(ListBoxItem)) as ListBoxItem;
        var target = ItemAt(e.OriginalSource);
        e.Effects = dragged is not null && target is not null &&
                    Tiles.ItemContainerGenerator.IndexFromContainer(dragged) >= 0
            ? DragDropEffects.Move : DragDropEffects.None;
        if (dragged is not null && Tiles.ItemContainerGenerator.IndexFromContainer(dragged) >= 0 &&
            FindScrollViewer(Tiles) is { } scroll)
        {
            var y = e.GetPosition(scroll).Y;
            if (y < 24) scroll.LineUp();
            else if (y > scroll.ActualHeight - 24) scroll.LineDown();
        }
        e.Handled = true;
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject node)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            if (child is ScrollViewer scroll) return scroll;
            if (FindScrollViewer(child) is { } nested) return nested;
        }
        return null;
    }

    private void ReferencesDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(ListBoxItem)) is ListBoxItem dragged && ItemAt(e.OriginalSource) is { } target)
        {
            var from = Tiles.ItemContainerGenerator.IndexFromContainer(dragged);
            var to = Tiles.ItemContainerGenerator.IndexFromContainer(target);
            if (MoveCommand is { } command && command.CanExecute(new[] { from, to }))
                command.Execute(new[] { from, to });
        }
        e.Handled = true;
    }
}
