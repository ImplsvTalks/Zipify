using System.Windows;
using Zipify.App.ViewModels;

namespace Zipify.App.Views;

public partial class HashWindow : Window
{
    private readonly HashViewModel _vm;

    public HashWindow(HashViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_vm.HashResult))
        {
            try { Clipboard.SetText(_vm.HashResult); } catch { /* clipboard can transiently fail */ }
        }
    }
}
