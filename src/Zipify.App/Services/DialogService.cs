using System.Windows;
using Zipify.App.ViewModels;
using Zipify.App.Views;
using Zipify.Core.Models;
using Zipify.Core.Progress;
using Microsoft.Extensions.DependencyInjection;

namespace Zipify.App.Services;

/// <summary>WPF implementation of <see cref="IDialogService"/>. Owns dialog creation and the modal
/// progress loop so view models never touch WPF types.</summary>
public sealed class DialogService(IServiceProvider services) : IDialogService
{
    private Window? Owner => Application.Current.MainWindow;

    public CreateRequest? ShowCreateArchive(IReadOnlyList<SourceItem>? seedItems = null)
    {
        var vm = ActivatorUtilities.CreateInstance<CreateArchiveViewModel>(services);
        if (seedItems is not null)
            foreach (var item in seedItems) vm.AddSourceItem(item);
        var dlg = new CreateArchiveDialog(vm) { Owner = Owner };
        return dlg.ShowDialog() == true ? vm.Result : null;
    }

    public ExtractOptions? ShowExtract(string archivePath, bool archiveIsEncrypted)
    {
        var vm = ActivatorUtilities.CreateInstance<ExtractViewModel>(services, archivePath, archiveIsEncrypted);
        var dlg = new ExtractDialog(vm) { Owner = Owner };
        return dlg.ShowDialog() == true ? vm.Result : null;
    }

    public string? PromptPassword(string archivePath)
    {
        var dlg = new PasswordDialog(System.IO.Path.GetFileName(archivePath)) { Owner = Owner };
        return dlg.ShowDialog() == true ? dlg.Password : null;
    }

    public async Task<bool> RunWithProgressAsync(string title, Func<IProgress<ArchiveProgress>, CancellationToken, Task> operation)
    {
        var vm = new ProgressViewModel(title);
        var dlg = new ProgressDialog(vm) { Owner = Owner };
        var progress = new Progress<ArchiveProgress>(vm.Report);

        var cancelled = false;
        Exception? error = null;
        var work = Task.Run(async () =>
        {
            try { await operation(progress, vm.Token); }
            catch (OperationCanceledException) { cancelled = true; }
            catch (Exception ex) { error = ex; }
            finally { vm.SignalCompleted(); }
        });

        dlg.ShowDialog(); // blocks (modally) until the work signals completion and closes it
        await work;

        if (error is not null) { ShowError(title, error.Message); return false; }
        return !cancelled;
    }

    public void ShowRecovery()
    {
        var vm = ActivatorUtilities.CreateInstance<RecoveryViewModel>(services);
        var win = new RecoveryWindow(vm) { Owner = Owner };
        win.Show();
    }

    public void ShowPreview(Zipify.Core.Abstractions.IArchiveService service, string archivePath, string entryPath, string? password)
    {
        var vm = new PreviewViewModel(service, archivePath, entryPath, password);
        var win = new PreviewWindow(vm) { Owner = Owner };
        win.Show();
    }

    public void ShowHashTool()
    {
        var vm = ActivatorUtilities.CreateInstance<HashViewModel>(services);
        var win = new HashWindow(vm) { Owner = Owner };
        win.Show();
    }

    public bool Confirm(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;

    public void ShowInfo(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowError(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
}
