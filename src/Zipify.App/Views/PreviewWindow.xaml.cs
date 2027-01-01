using System.Windows;
using Zipify.App.ViewModels;

namespace Zipify.App.Views;

public partial class PreviewWindow : Window
{
    private readonly PreviewViewModel _vm;

    public PreviewWindow(PreviewViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await _vm.LoadAsync();
    }
}
