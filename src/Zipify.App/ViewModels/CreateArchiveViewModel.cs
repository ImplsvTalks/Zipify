using System.Collections.ObjectModel;
using Zipify.App.Services;
using Zipify.Core.Abstractions;
using Zipify.Core.Detection;
using Zipify.Core.Models;
using Zipify.Core.Providers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Zipify.App.ViewModels;

/// <summary>Gathers everything needed to create an archive. Only open, creatable formats are offered.</summary>
public sealed partial class CreateArchiveViewModel : ObservableObject
{
    private readonly IFileDialogService _files;
    private readonly ProfileStore _profileStore = new();
    private readonly List<SourceItem> _items = [];

    public CreateArchiveViewModel(IArchiveServiceProvider provider, IFileDialogService files)
    {
        _files = files;
        Formats = new ObservableCollection<ArchiveFormat>(provider.CreatableFormats);
        SelectedFormat = Formats.Contains(ArchiveFormat.Zip) ? ArchiveFormat.Zip : Formats.FirstOrDefault();
        Profiles = new ObservableCollection<ArchiveProfile>(_profileStore.Load());
    }

    public ObservableCollection<string> SourceDisplay { get; } = [];
    public ObservableCollection<ArchiveFormat> Formats { get; }
    public IReadOnlyList<CompressionLevel> Levels { get; } = Enum.GetValues<CompressionLevel>();

    // --- presets ---
    public ObservableCollection<ArchiveProfile> Profiles { get; }
    [ObservableProperty] private ArchiveProfile? _selectedProfile;
    [ObservableProperty] private string _newProfileName = "";

    [ObservableProperty] private ArchiveFormat _selectedFormat;
    [ObservableProperty] private CompressionLevel _selectedLevel = CompressionLevel.Normal;
    [ObservableProperty] private bool _usePassword;
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private bool _encryptHeaders;
    [ObservableProperty] private bool _solid;
    [ObservableProperty] private bool _useSplit;
    [ObservableProperty] private int _splitMegabytes = 100;
    // --- keyfile ---
    [ObservableProperty] private bool _useKeyfile;
    [ObservableProperty] private string _keyfilePath = "";
    [ObservableProperty] private string _validationError = "";

    /// <summary>Applying a selected preset copies its settings into the form fields.</summary>
    partial void OnSelectedProfileChanged(ArchiveProfile? value)
    {
        if (value is null) return;
        if (Formats.Contains(value.Format)) SelectedFormat = value.Format;
        SelectedLevel = value.Level;
        UsePassword = value.Encryption != EncryptionMethod.None;
        EncryptHeaders = value.EncryptHeaders;
        Solid = value.Solid;
        UseSplit = value.VolumeSizeBytes is > 0;
        if (value.VolumeSizeBytes is > 0)
            SplitMegabytes = (int)Math.Max(1, value.VolumeSizeBytes.Value / (1024 * 1024));
    }

    [RelayCommand]
    private void SaveProfile()
    {
        var name = string.IsNullOrWhiteSpace(NewProfileName)
            ? $"{SelectedFormat} {SelectedLevel}" + (UsePassword ? " + AES" : "")
            : NewProfileName.Trim();

        var profile = new ArchiveProfile
        {
            Name = name,
            Format = SelectedFormat,
            Level = SelectedLevel,
            Encryption = UsePassword && EncryptionSupported ? EncryptionMethod.Aes256 : EncryptionMethod.None,
            EncryptHeaders = UsePassword && HeaderEncryptionSupported && EncryptHeaders,
            Solid = Solid,
            VolumeSizeBytes = UseSplit && SplitSupported ? (long)SplitMegabytes * 1024 * 1024 : null,
        };

        // Replace an existing preset with the same name, else append.
        var existing = Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) Profiles[Profiles.IndexOf(existing)] = profile;
        else Profiles.Add(profile);

        _profileStore.Save([.. Profiles]);
        NewProfileName = "";
        ValidationError = $"Saved preset \u201c{name}\u201d.";
    }

    [RelayCommand]
    private void BrowseKeyfile()
    {
        var path = _files.OpenFile("Select keyfile", "All files|*.*");
        if (path is not null) { KeyfilePath = path; UseKeyfile = true; }
    }

    /// <summary>Encryption and header-encryption apply only to formats that support them.</summary>
    public bool EncryptionSupported => Capabilities?.SupportsEncryption == true;
    public bool HeaderEncryptionSupported => Capabilities?.SupportsEncryptedHeaders == true;
    public bool SplitSupported => Capabilities?.SupportsSplitVolumes == true;
    private FormatCapabilities? Capabilities => SelectedFormat == ArchiveFormat.Unknown ? null : FormatCapabilityTable.For(SelectedFormat);

    partial void OnSelectedFormatChanged(ArchiveFormat value)
    {
        OnPropertyChanged(nameof(EncryptionSupported));
        OnPropertyChanged(nameof(HeaderEncryptionSupported));
        OnPropertyChanged(nameof(SplitSupported));
    }

    public CreateRequest? Result { get; private set; }
    public event Action<bool>? CloseRequested;

    [RelayCommand]
    private void AddFiles()
    {
        foreach (var f in _files.OpenFiles("Add files", "All files|*.*"))
            AddItem(new SourceItem(f, EntryPath: System.IO.Path.GetFileName(f)));
    }

    [RelayCommand]
    private void AddFolder()
    {
        var dir = _files.PickFolder("Add folder");
        if (dir is not null) AddItem(new SourceItem(dir, EntryPath: System.IO.Path.GetFileName(dir.TrimEnd('/', '\\'))));
    }

    /// <summary>Adds a pre-selected source item (used to seed the dialog from drag-and-drop).</summary>
    public void AddSourceItem(SourceItem item) => AddItem(item);

    private void AddItem(SourceItem item)
    {
        _items.Add(item);
        SourceDisplay.Add(item.SourcePath);
    }

    [RelayCommand]
    private void Create()
    {
        ValidationError = "";
        if (_items.Count == 0) { ValidationError = "Add at least one file or folder."; return; }

        var keyfiles = UseKeyfile && !string.IsNullOrWhiteSpace(KeyfilePath) ? new[] { KeyfilePath } : null;
        if (UseKeyfile && (keyfiles is null || !System.IO.File.Exists(KeyfilePath)))
        { ValidationError = "Select a keyfile, or turn off keyfile unlock."; return; }
        // Encryption needs *some* secret: a typed password, a keyfile, or both.
        if (UsePassword && string.IsNullOrEmpty(Password) && keyfiles is null)
        { ValidationError = "Enter a password, add a keyfile, or turn off encryption."; return; }

        // The effective password is the typed password combined with the keyfile (if any).
        var effectivePassword = KeyfileDerivation.Derive(UsePassword ? Password : null, keyfiles);
        var encrypting = effectivePassword is not null;

        var ext = DefaultExtension(SelectedFormat);
        var path = _files.SaveFile("Save archive as", $"{SelectedFormat} archive|*{ext}|All files|*.*", $"archive{ext}");
        if (path is null) return;

        var options = new CreateOptions
        {
            Format = SelectedFormat,
            Level = SelectedLevel,
            Password = encrypting ? effectivePassword : null,
            Encryption = encrypting && EncryptionSupported ? EncryptionMethod.Aes256 : EncryptionMethod.None,
            EncryptHeaders = encrypting && HeaderEncryptionSupported && EncryptHeaders,
            Solid = Solid,
            VolumeSizeBytes = UseSplit && SplitSupported ? (long)SplitMegabytes * 1024 * 1024 : null,
        };

        Result = new CreateRequest(path, _items.ToList(), options);
        CloseRequested?.Invoke(true);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);

    private static string DefaultExtension(ArchiveFormat f) => f switch
    {
        ArchiveFormat.Zip => ".zip",
        ArchiveFormat.SevenZip => ".7z",
        ArchiveFormat.Tar => ".tar",
        ArchiveFormat.GZip => ".gz",
        _ => ".zip",
    };
}
