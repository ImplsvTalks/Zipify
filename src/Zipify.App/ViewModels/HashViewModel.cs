using Zipify.App.Services;
using Zipify.Core.Providers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Zipify.App.ViewModels;

/// <summary>Drives the Hash &amp; Verify tool: compute a file's digest and optionally check it
/// against an expected value (e.g. a published download checksum).</summary>
public sealed partial class HashViewModel : ObservableObject
{
    private readonly IFileDialogService _files;
    private CancellationTokenSource? _cts;

    public HashViewModel(IFileDialogService files)
    {
        _files = files;
    }

    public IReadOnlyList<HashAlgorithmKind> Algorithms { get; } = Enum.GetValues<HashAlgorithmKind>();

    [ObservableProperty][NotifyCanExecuteChangedFor(nameof(ComputeCommand))] private string? _filePath;
    [ObservableProperty] private HashAlgorithmKind _selectedAlgorithm = HashAlgorithmKind.Sha256;
    [ObservableProperty] private string _hashResult = "";
    [ObservableProperty] private string _expectedHash = "";
    [ObservableProperty] private string _verifyResult = "";
    [ObservableProperty] private double _progress;
    [ObservableProperty][NotifyCanExecuteChangedFor(nameof(ComputeCommand))] private bool _isBusy;

    partial void OnSelectedAlgorithmChanged(HashAlgorithmKind value) { HashResult = ""; VerifyResult = ""; }

    [RelayCommand]
    private void BrowseFile()
    {
        var path = _files.OpenFile("Select a file to hash", "All files|*.*");
        if (path is not null) { FilePath = path; HashResult = ""; VerifyResult = ""; }
    }

    private bool CanCompute => !IsBusy && !string.IsNullOrWhiteSpace(FilePath);

    [RelayCommand(CanExecute = nameof(CanCompute))]
    private async Task ComputeAsync()
    {
        if (FilePath is null) return;
        try
        {
            IsBusy = true;
            Progress = 0;
            VerifyResult = "";
            _cts = new CancellationTokenSource();
            var progress = new Progress<double>(v => Progress = v * 100);
            HashResult = await FileHasher.HashFileAsync(FilePath, SelectedAlgorithm, progress, _cts.Token);

            if (!string.IsNullOrWhiteSpace(ExpectedHash))
            {
                var ok = await FileHasher.VerifyFileAsync(FilePath, SelectedAlgorithm, ExpectedHash);
                VerifyResult = ok ? "✓ Match — the file matches the expected hash."
                                  : "✗ MISMATCH — the file does NOT match the expected hash.";
            }
        }
        catch (OperationCanceledException) { HashResult = "(cancelled)"; }
        catch (Exception ex) { HashResult = $"Error: {ex.Message}"; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private void Cancel() => _cts?.Cancel();
}
