using Zipify.App.Converters;
using Zipify.Core.Progress;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Zipify.App.ViewModels;

/// <summary>Backs the modal progress dialog; receives <see cref="ArchiveProgress"/> and exposes Cancel.</summary>
public sealed partial class ProgressViewModel : ObservableObject
{
    private readonly CancellationTokenSource _cts = new();

    public ProgressViewModel(string title) => Title = title;

    public CancellationToken Token => _cts.Token;

    [ObservableProperty] private string _title;
    [ObservableProperty] private double _percent;
    [ObservableProperty] private bool _isIndeterminate = true;
    [ObservableProperty] private string _currentEntry = "";
    [ObservableProperty] private string _speedText = "";
    [ObservableProperty] private string _etaText = "";
    [ObservableProperty] private bool _isCancelling;

    /// <summary>Set by the host when the operation finishes, so the dialog can close itself.</summary>
    public event EventHandler? Completed;

    public void Report(ArchiveProgress p)
    {
        if (p.Fraction is { } f) { IsIndeterminate = false; Percent = f * 100.0; }
        else IsIndeterminate = true;

        CurrentEntry = p.CurrentEntryPath ?? "";
        SpeedText = $"{ByteSizeConverter.Format((long)p.BytesPerSecond)}/s";
        EtaText = p.EstimatedRemaining is { } eta ? $"ETA {eta:hh\\:mm\\:ss}" : "";
    }

    public void SignalCompleted() => Completed?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void Cancel()
    {
        IsCancelling = true;
        _cts.Cancel();
    }
}
