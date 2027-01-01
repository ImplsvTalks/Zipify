using System.Windows;
using Zipify.App.ViewModels;

namespace Zipify.App.Views;

public partial class ExtractDialog : Window
{
    private readonly ExtractViewModel _vm;

    public ExtractDialog(ExtractViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        PasswordBox.PasswordChanged += (_, _) => _vm.Password = PasswordBox.Password;
        _vm.CloseRequested += ok => Dispatcher.Invoke(() => { DialogResult = ok; });
    }
}
