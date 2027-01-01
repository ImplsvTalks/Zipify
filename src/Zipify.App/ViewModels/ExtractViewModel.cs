using Zipify.App.Services;
using Zipify.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Zipify.App.ViewModels;

/// <summary>Collects extraction options (destination, overwrite rule, password).</summary>
public sealed partial class ExtractViewModel : ObservableObject
{
    private readonly IFileDialogService _files;

    public ExtractViewModel(string archivePath, bool archiveIsEncrypted, IFileDialogService files)
    {
        _files = files;
        ArchiveName = System.IO.Path.GetFileName(archivePath);
        IsEncrypted = archiveIsEncrypted;
        Destination = System.IO.Path.GetDirectoryName(archivePath) ?? "";
    }

    public string ArchiveName { get; }
    public bool IsEncrypted { get; }
    public IReadOnlyList<OverwritePolicy> Policies { get; } = Enum.GetValues<OverwritePolicy>();

    [ObservableProperty] private string _destination;
    [ObservableProperty] private OverwritePolicy _selectedPolicy = OverwritePolicy.Skip;
    [ObservableProperty] private bool _extractToSubfolder = true;
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _validationError = "";

    public ExtractOptions? Result { get; private set; }
    public event Action<bool>? CloseRequested;

    [RelayCommand]
    private void Browse()
    {
        var dir = _files.PickFolder("Choose destination folder");
        if (dir is not null) Destination = dir;
    }

    [RelayCommand]
    private void Extract()
    {
        ValidationError = "";
        if (string.IsNullOrWhiteSpace(Destination)) { ValidationError = "Choose a destination folder."; return; }

        Result = new ExtractOptions
        {
            DestinationDirectory = Destination,
            OverwritePolicy = SelectedPolicy == OverwritePolicy.Ask ? OverwritePolicy.Skip : SelectedPolicy,
            ExtractToArchiveNamedFolder = ExtractToSubfolder,
            Password = IsEncrypted && !string.IsNullOrEmpty(Password) ? Password : null,
        };
        CloseRequested?.Invoke(true);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);
}
