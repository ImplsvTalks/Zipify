using System.Windows;
using System.Windows.Input;
using Zipify.App.ViewModels;

namespace Zipify.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private Point _dragStart;
    private bool _isDragging;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _vm = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _vm.RunStartupAsync();
    }

    // --- folder tree selection -> filter the file list ---
    private void OnTreeSelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        _vm.SelectedNode = e.NewValue as ArchiveTreeNode;

    // --- drag IN: drop files/folders onto the window to start a new archive ---
    private static bool HasFiles(IDataObject data) => data.GetDataPresent(DataFormats.FileDrop);

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = HasFiles(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnWindowDrop(object sender, DragEventArgs e)
    {
        if (!HasFiles(e.Data)) return;
        var paths = (string[])e.Data.GetData(DataFormats.FileDrop)!;
        await _vm.AddDroppedPathsAsync(paths);
    }

    // --- double-click a file -> preview ---
    private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (EntryList.SelectedItem is ArchiveEntryRow row)
            _vm.PreviewEntry(row);
    }

    // --- drag OUT: drag selected entries to Explorer, extracting them to a temp folder ---
    private void OnListPreviewMouseDown(object sender, MouseButtonEventArgs e) => _dragStart = e.GetPosition(null);

    private void OnListMouseMove(object sender, MouseEventArgs e)
    {
        if (_isDragging || e.LeftButton != MouseButtonState.Pressed) return;
        if (EntryList.SelectedItems.Count == 0) return;

        var pos = e.GetPosition(null);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var entryPaths = EntryList.SelectedItems.OfType<ArchiveEntryRow>().Select(r => r.Path).ToList();
        if (entryPaths.Count == 0) return;

        _isDragging = true;
        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            // Extraction must complete before the shell drop; block briefly (runs off-thread internally).
            var files = _vm.ExtractForDragAsync(entryPaths).GetAwaiter().GetResult();
            Mouse.OverrideCursor = null;

            if (files.Count > 0)
            {
                var data = new DataObject(DataFormats.FileDrop, files.ToArray());
                DragDrop.DoDragDrop(EntryList, data, DragDropEffects.Copy);
            }
        }
        finally
        {
            Mouse.OverrideCursor = null;
            _isDragging = false;
        }
    }
}
