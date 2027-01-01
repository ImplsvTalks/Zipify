using Zipify.Recovery.Abstractions;

namespace Zipify.Recovery.Engine;

/// <summary>
/// Thread-safe pause/resume gate. Workers call <see cref="WaitIfPausedAsync"/> between
/// candidates; when paused they await a gate that is released on <see cref="Resume"/>.
/// </summary>
public sealed class PauseControl : IPauseControl
{
    private readonly Lock _gate = new();
    private volatile TaskCompletionSource _resumeSignal =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _paused;

    public PauseControl()
    {
        _resumeSignal.SetResult(); // start un-paused (gate open)
    }

    public bool IsPaused => _paused;

    public void Pause()
    {
        lock (_gate)
        {
            if (_paused) return;
            _paused = true;
            _resumeSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public void Resume()
    {
        lock (_gate)
        {
            if (!_paused) return;
            _paused = false;
            _resumeSignal.TrySetResult(); // open the gate
        }
    }

    public Task WaitIfPausedAsync(CancellationToken cancellationToken = default)
    {
        var signal = _resumeSignal;
        return signal.Task.IsCompleted
            ? Task.CompletedTask
            : signal.Task.WaitAsync(cancellationToken);
    }
}
