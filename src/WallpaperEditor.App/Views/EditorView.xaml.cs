using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WallpaperEditor.App.ViewModels;

namespace WallpaperEditor.App.Views;

public partial class EditorView : UserControl
{
    public EditorView()
    {
        InitializeComponent();
        DataContextChanged += OnViewModelChanged;
    }

    private void OnViewModelChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is EditorViewModel old)
        {
            old.EntryFocusRequested -= OnEntryFocusRequested;
        }

        if (e.NewValue is EditorViewModel current)
        {
            current.EntryFocusRequested += OnEntryFocusRequested;
        }

        Surface.Attach(e.NewValue as EditorViewModel);
    }

    /// <summary>After layout, when the new row exists: its placeholder is selected, ready to be typed over.</summary>
    private void OnEntryFocusRequested(object? sender, EntryRow row) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (EntryList.ItemContainerGenerator.ContainerFromItem(row) is { } container && FindTextBox(container) is { } box)
            {
                box.Focus();
                box.SelectAll();
            }
        });

    /// <summary>
    /// Tab and Shift+Tab move a task in and out, as in an outline. Where the task cannot move that way, they keep
    /// their usual job of moving the focus, so the keyboard is never stuck in the list.
    /// </summary>
    private void OnEntryKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Tab || sender is not TextBox { DataContext: EntryRow row } box || DataContext is not EditorViewModel model)
        {
            return;
        }

        var back = Keyboard.Modifiers == ModifierKeys.Shift;
        if ((!back && Keyboard.Modifiers != ModifierKeys.None) || !(back ? row.CanOutdent : row.CanIndent))
        {
            return;
        }

        // What was typed is saved first: the box only commits by itself when it loses the focus.
        box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        (back ? model.OutdentEntryCommand : model.IndentEntryCommand).Execute(row);
        e.Handled = true;
    }

    private static TextBox? FindTextBox(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TextBox box)
            {
                return box;
            }

            if (FindTextBox(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }
}
