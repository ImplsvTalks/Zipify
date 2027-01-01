using System.Windows;
using Zipify.App.ViewModels;

namespace Zipify.App.Views;

public partial class ProgressDialog : Window
{
    private readonly ProgressViewModel _vm;

    public ProgressDialog(ProgressViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        _vm.Completed += (_, _) => Dispatcher.Invoke(Close);
    }
}
