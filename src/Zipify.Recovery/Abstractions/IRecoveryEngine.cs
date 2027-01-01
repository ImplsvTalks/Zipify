using Zipify.Recovery.Models;

namespace Zipify.Recovery.Abstractions;

/// <summary>
/// Drives a password-recovery run: pulls candidates from a generator, fans them out across a
/// worker pool, verifies each via <see cref="IPasswordVerifier"/>, and reports live progress.
/// Supports pause / resume / stop and snapshotting to a <see cref="RecoverySession"/>.
///
/// The engine is UI-free and makes no network calls (see DESIGN_NOTES.md). It runs only after
/// the App layer has recorded the user's ownership/authorization acknowledgement.
/// </summary>
public interface IRecoveryEngine
{
    /// <summary>
    /// Runs recovery against <paramref name="archivePath"/> using <paramref name="config"/>.
    /// Completes when the password is found, the keyspace is exhausted, or the token is cancelled.
    /// </summary>
    /// <param name="archivePath">The encrypted archive the user owns/is authorized to open.</param>
    /// <param name="config">Attack configuration (dictionary or mask).</param>
    /// <param name="progress">Receives periodic <see cref="RecoveryProgress"/> updates.</param>
    /// <param name="control">Pause/resume handle; null means run without pausing.</param>
    /// <param name="resumeFrom">A previously saved session to continue, or null to start fresh.</param>
    /// <param name="cancellationToken">Stops the run (maps to <see cref="RecoveryOutcome.Stopped"/>).</param>
    Task<RecoveryResult> RunAsync(
        string archivePath,
        AttackConfig config,
        IProgress<RecoveryProgress>? progress = null,
        IPauseControl? control = null,
        RecoverySession? resumeFrom = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Captures the current run's state so it can be resumed later. Valid to call while paused.
    /// </summary>
    RecoverySession Snapshot();
}

/// <summary>A cooperative pause/resume handle the engine's workers observe between candidates.</summary>
public interface IPauseControl
{
    bool IsPaused { get; }
    void Pause();
    void Resume();

    /// <summary>Completes when the engine is allowed to proceed (i.e. not paused).</summary>
    Task WaitIfPausedAsync(CancellationToken cancellationToken = default);
}

/// <summary>Persists and reloads <see cref="RecoverySession"/> snapshots to local storage only.</summary>
public interface IRecoverySessionStore
{
    Task SaveAsync(RecoverySession session, string path, CancellationToken cancellationToken = default);
    Task<RecoverySession> LoadAsync(string path, CancellationToken cancellationToken = default);
}
