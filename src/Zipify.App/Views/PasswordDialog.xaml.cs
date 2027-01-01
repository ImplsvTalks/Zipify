using System.Windows;
using Zipify.Core.Providers;
using Microsoft.Win32;

namespace Zipify.App.Views;

public partial class PasswordDialog : Window
{
    /// <summary>The effective password: the typed password combined with the keyfile, if any.</summary>
    public string? Password { get; private set; }

    public PasswordDialog(string archiveName)
    {
        InitializeComponent();
        PromptText.Text = $"“{archiveName}” is encrypted. Enter its password and/or keyfile:";
        Loaded += (_, _) => PasswordBox.Focus();
    }

    private void OnBrowseKeyfile(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "Select keyfile" };
        if (dlg.ShowDialog(this) == true) KeyfileBox.Text = dlg.FileName;
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        var typed = PasswordBox.Password;
        var keyfile = KeyfileBox.Text?.Trim();
        var keyfiles = !string.IsNullOrEmpty(keyfile) ? new[] { keyfile } : null;
        Password = KeyfileDerivation.Derive(typed, keyfiles);
        DialogResult = true;
    }
}
