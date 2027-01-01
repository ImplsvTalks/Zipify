using System.Windows;
using Zipify.App.Services;
using Zipify.App.Startup;
using Zipify.App.ViewModels;
using Zipify.Core.Abstractions;
using Zipify.Core.Providers;
using Zipify.Recovery.Abstractions;
using Zipify.Recovery.Generators;
using Zipify.Recovery.Persistence;
using Zipify.Recovery.Verification;
using Microsoft.Extensions.DependencyInjection;

namespace Zipify.App;

public partial class App : Application
{
    private IServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Keep unexpected UI-thread exceptions from killing the whole app:
        // surface them to the user and carry on.
        DispatcherUnhandledException += (_, ex) =>
        {
            MessageBox.Show(
                ex.Exception.Message,
                "Zipify — unexpected error",
                MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };

        var sc = new ServiceCollection();

        // Core archive engine (reads via SharpCompress; ZIP/7z create via native 7z.dll).
        sc.AddSingleton<IArchiveServiceProvider>(_ => ArchiveServiceProvider.CreateDefault());

        // Recovery engine building blocks.
        sc.AddSingleton<ICandidateGeneratorFactory, CandidateGeneratorFactory>();
        sc.AddSingleton<IPasswordVerifierFactory, ArchivePasswordVerifierFactory>();
        sc.AddSingleton<IRecoverySessionStore, JsonRecoverySessionStore>();

        // UI services.
        sc.AddSingleton<IFileDialogService, WpfFileDialogService>();
        sc.AddSingleton<IDialogService, DialogService>();

        // View models + main window (singleton so startup args reach the shown window).
        sc.AddSingleton<MainViewModel>();
        sc.AddTransient<MainWindow>();

        _services = sc.BuildServiceProvider();

        var vm = _services.GetRequiredService<MainViewModel>();
        vm.Startup = CliArguments.Parse(e.Args);

        // Apply the saved light/dark preference before any window is shown.
        Services.ThemeManager.LoadPreference();

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();

        // Check GitHub for a newer release in the background. No-op unless this is an
        // installed (Velopack) build; never throws into the UI.
        _ = CheckForUpdatesAsync(vm);
    }

    private static async System.Threading.Tasks.Task CheckForUpdatesAsync(MainViewModel vm)
    {
        var updater = new Services.UpdateService();
        await updater.CheckAndStageAsync(message =>
            Current.Dispatcher.Invoke(() => vm.StatusText = message));
    }
}
