using System.Windows;
using Zipify.App.ViewModels;

namespace Zipify.App.Views;

public partial class RecoveryWindow : Window
{
    public RecoveryWindow(RecoveryViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
    }
}
