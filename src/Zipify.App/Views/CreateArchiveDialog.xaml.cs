using System.Windows;
using Zipify.App.ViewModels;

namespace Zipify.App.Views;

public partial class CreateArchiveDialog : Window
{
    private readonly CreateArchiveViewModel _vm;

    public CreateArchiveDialog(CreateArchiveViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        // PasswordBox cannot bind; push its value into the VM as it changes.
        PasswordBox.PasswordChanged += (_, _) => _vm.Password = PasswordBox.Password;
        _vm.CloseRequested += ok => Dispatcher.Invoke(() => { DialogResult = ok; });
    }
}
