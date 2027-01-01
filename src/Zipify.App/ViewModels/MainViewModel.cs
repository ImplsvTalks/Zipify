using System.Collections.ObjectModel;
using Zipify.App.Services;
using Zipify.App.Startup;
using Zipify.Core;
using Zipify.Core.Abstractions;
using Zipify.Core.Models;
using Zipify.Core.Providers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Zipify.App.ViewModels;

/// <summary>Drives the main window: open/browse an archive, and launch create/extract/test/recovery.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private const string OpenFilter =
        "Archives|*.zip;*.7z;*.rar;*.tar;*.gz;*.tgz;*.bz2;*.xz;*.iso|All files|*.*";

    private readonly IArchiveServiceProvider _provider;
    private readonly IDialogService _dialogs;
    private readonly IFileDialogService _files;

    private string? _currentArchivePath;
    private string? _currentPassword;
    private IArchiveService? _currentService;

    public MainViewModel(IArchiveServiceProvider provider, IDialogService dialogs, IFileDialogService files)
    {
        _provider = provider;
        _dialogs = dialogs;
        _files = files;
    }

    private readonly List<ArchiveEntry> _allEntries = [];

    public ObservableCollection<ArchiveEntryRow> Entries { get; } = [];
    public ObservableCollection<ArchiveTreeNode> TreeRoots { get; } = [];

    [ObservableProperty] private ArchiveTreeNode? _selectedNode;
    partial void OnSelectedNodeChanged(ArchiveTreeNode? value) => ApplyFilter(value);

    private void ApplyFilter(ArchiveTreeNode? node)
    {
        Entries.Clear();
        IEnumerable<ArchiveEntry> files = _allEntries.Where(e => !e.IsDirectory);
        if (node is not null) files = files.Where(e => node.Contains(e.Path));
        foreach (var e in files.OrderBy(e => e.Path, StringComparer.OrdinalIgnoreCase))
            Entries.Add(new ArchiveEntryRow(e));
    }

    [ObservableProperty] private string _statusText = "Ready. Open an archive, or drop files here to make one.";
    [ObservableProperty] private string? _archiveTitle;
    [ObservableProperty][NotifyCanExecuteChangedFor(nameof(ExtractCommand))]
    [NotifyCanExecuteChangedFor(nameof(TestCommand))] private bool _hasArchive;

    [RelayCommand]
    private async Task OpenArchiveAsync()
    {
        var path = _files.OpenFile("Open archive", OpenFilter);
        if (path is null) return;
        await LoadArchiveAsync(path);
    }

    public async Task LoadArchiveAsync(string path)
    {
        try
        {
            var service = await _provider.ResolveForFileAsync(path);
            if (service is null) { _dialogs.ShowError("Open archive", "This file is not a recognized or supported archive."); return; }

            string? password = null;
            try
            {
                await PopulateAsync(service, path, password);
            }
            catch (InvalidPasswordException)
            {
                password = _dialogs.PromptPassword(path);
                if (password is null) { StatusText = "Open cancelled."; return; }
                await PopulateAsync(service, path, password);
            }

            _currentArchivePath = path;
            _currentPassword = password;
            _currentService = service;
            HasArchive = true;
            ArchiveTitle = System.IO.Path.GetFileName(path);
        }
        catch (InvalidPasswordException)
        {
            _dialogs.ShowError("Open archive", "The password was incorrect.");
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Open archive", ex.Message);
        }
    }

    private async Task PopulateAsync(IArchiveService service, string path, string? password)
    {
        var info = await service.GetInfoAsync(path, password);
        var entries = await service.ListAsync(path, password);

        _allEntries.Clear();
        _allEntries.AddRange(entries);

        var root = ArchiveTreeBuilder.Build(entries, System.IO.Path.GetFileName(path));
        TreeRoots.Clear();
        TreeRoots.Add(root);
        SelectedNode = root; // triggers ApplyFilter to populate the list

        StatusText = $"{info.Format} · {info.EntryCount?.ToString() ?? "?"} entries · " +
                     $"{Converters.ByteSizeConverter.Format(info.TotalUncompressedSize ?? 0)}" +
                     (info.IsEncrypted ? " · encrypted" : "");
    }

    [RelayCommand]
    private async Task NewArchiveAsync()
    {
        var request = _dialogs.ShowCreateArchive(seedItems: null);
        if (request is not null) await CreateAndLoadAsync(request);
    }

    /// <summary>Entry point for drag-and-drop: files/folders dropped onto the window start a new
    /// archive with those items pre-populated in the Create dialog.</summary>
    public async Task AddDroppedPathsAsync(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0) return;
        var items = paths
            .Select(p => new SourceItem(p, EntryPath: System.IO.Path.GetFileName(p.TrimEnd('/', '\\'))))
            .ToList();
        var request = _dialogs.ShowCreateArchive(items);
        if (request is not null) await CreateAndLoadAsync(request);
    }

    private async Task CreateAndLoadAsync(CreateRequest request)
    {
        var service = _provider.GetService(request.Options.Format);
        var ok = await _dialogs.RunWithProgressAsync("Creating archive…",
            (progress, ct) => service.CreateAsync(request.ArchivePath, request.Items, request.Options, progress, ct));
        if (ok)
        {
            StatusText = $"Created {System.IO.Path.GetFileName(request.ArchivePath)}.";
            await LoadArchiveAsync(request.ArchivePath);
        }
        else StatusText = "Create cancelled.";
    }

    /// <summary>Extracts the given entries to a temp folder for a drag-out operation, returning the
    /// on-disk paths to hand to the shell. Used by the list's drag-to-Explorer gesture.</summary>
    public async Task<IReadOnlyList<string>> ExtractForDragAsync(IReadOnlyList<string> entryPaths)
    {
        if (_currentService is null || _currentArchivePath is null || entryPaths.Count == 0) return [];

        var temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Zipify-drag", Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(temp);

        var options = new ExtractOptions
        {
            DestinationDirectory = temp,
            Password = _currentPassword,
            OverwritePolicy = OverwritePolicy.Overwrite,
            EntryPaths = entryPaths,
        };
        await _currentService.ExtractAsync(_currentArchivePath, options);

        return entryPaths
            .Select(p => System.IO.Path.Combine(temp, p.Replace('/', System.IO.Path.DirectorySeparatorChar)))
            .Where(System.IO.File.Exists)
            .ToList();
    }

    [RelayCommand(CanExecute = nameof(HasArchive))]
    private async Task ExtractAsync()
    {
        if (_currentArchivePath is null || _currentService is null) return;

        var isEncrypted = _currentPassword is not null || Entries.Any(e => e.IsEncrypted);
        var options = _dialogs.ShowExtract(_currentArchivePath, isEncrypted);
        if (options is null) return;

        // Carry the password we already validated when opening, unless the dialog supplied one.
        if (options.Password is null && _currentPassword is not null)
            options = options with { Password = _currentPassword };

        var service = _currentService;
        var path = _currentArchivePath;
        var ok = await _dialogs.RunWithProgressAsync("Extracting…",
            (progress, ct) => service.ExtractAsync(path, options, conflictResolver: null, progress, ct));
        StatusText = ok ? "Extraction complete." : "Extraction cancelled.";
    }

    [RelayCommand(CanExecute = nameof(HasArchive))]
    private async Task TestAsync()
    {
        if (_currentArchivePath is null || _currentService is null) return;
        var service = _currentService;
        var path = _currentArchivePath;
        var password = _currentPassword;

        TestResult? result = null;
        var ok = await _dialogs.RunWithProgressAsync("Testing integrity…",
            async (progress, ct) => { result = await service.TestAsync(path, password, progress, ct); });

        if (ok && result is not null)
        {
            StatusText = result.Message;
            if (result.IsValid) _dialogs.ShowInfo("Test archive", result.Message);
            else _dialogs.ShowError("Test archive", result.Message);
        }
    }

    [RelayCommand]
    private void OpenRecovery() => _dialogs.ShowRecovery();

    [RelayCommand]
    private void OpenHashTool() => _dialogs.ShowHashTool();

    [RelayCommand]
    private void ToggleTheme() => ThemeManager.Toggle();

    [RelayCommand]
    private async Task ShredFilesAsync()
    {
        var paths = _files.OpenFiles("Select file(s) to securely delete", "All files|*.*");
        if (paths.Count == 0) return;

        if (!_dialogs.Confirm("Secure delete",
                $"Permanently shred {paths.Count} file(s)?\n\nEach file is overwritten and then deleted — this cannot be undone. " +
                "Note: on SSDs this defeats ordinary recovery but cannot guarantee erasure."))
            return;

        var done = 0;
        string? error = null;
        await Task.Run(async () =>
        {
            foreach (var p in paths)
            {
                try { await SecureDelete.ShredFileAsync(p, passes: 3); done++; }
                catch (Exception ex) { error = ex.Message; }
            }
        });

        StatusText = error is null
            ? $"Securely deleted {done} file(s)."
            : $"Shredded {done} of {paths.Count}; last error: {error}";
    }

    /// <summary>The action requested on launch (from the command line / shell context menu).</summary>
    public StartupRequest? Startup { get; set; }

    /// <summary>Runs the launch action once the window is shown.</summary>
    public async Task RunStartupAsync()
    {
        var req = Startup;
        if (req is null) return;
        switch (req.Mode)
        {
            case StartupMode.Open when req.Paths.Count > 0:
                await LoadArchiveAsync(req.Paths[0]);
                break;
            case StartupMode.Add:
                await AddDroppedPathsAsync(req.Paths);
                break;
            case StartupMode.ExtractHere when req.Paths.Count > 0:
                await ExtractToAsync(req.Paths[0], toSubfolder: false);
                break;
            case StartupMode.ExtractToFolder when req.Paths.Count > 0:
                await ExtractToAsync(req.Paths[0], toSubfolder: true);
                break;
        }
    }

    private async Task ExtractToAsync(string archivePath, bool toSubfolder)
    {
        try
        {
            var service = await _provider.ResolveForFileAsync(archivePath);
            if (service is null) { _dialogs.ShowError("Extract", "This file is not a recognized or supported archive."); return; }

            string? password = null;
            try
            {
                var entries = await service.ListAsync(archivePath, null);
                if (entries.Any(e => e.IsEncrypted))
                {
                    password = _dialogs.PromptPassword(archivePath);
                    if (password is null) return;
                }
            }
            catch (InvalidPasswordException)
            {
                password = _dialogs.PromptPassword(archivePath);
                if (password is null) return;
            }

            var options = new ExtractOptions
            {
                DestinationDirectory = System.IO.Path.GetDirectoryName(archivePath) ?? ".",
                ExtractToArchiveNamedFolder = toSubfolder,
                OverwritePolicy = OverwritePolicy.KeepBoth,
                Password = password,
            };

            var ok = await _dialogs.RunWithProgressAsync("Extracting…",
                (progress, ct) => service.ExtractAsync(archivePath, options, conflictResolver: null, progress, ct));
            StatusText = ok ? "Extraction complete." : "Extraction cancelled.";
            await LoadArchiveAsync(archivePath);
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Extract", ex.Message);
        }
    }

    /// <summary>Opens a preview window for a file entry (invoked on double-click).</summary>
    public void PreviewEntry(ArchiveEntryRow row)
    {
        if (_currentService is null || _currentArchivePath is null || row.Entry.IsDirectory) return;
        _dialogs.ShowPreview(_currentService, _currentArchivePath, row.Path, _currentPassword);
    }
}
