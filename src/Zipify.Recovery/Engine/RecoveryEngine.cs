using System.Diagnostics;
using System.Threading.Channels;
using Zipify.Recovery.Abstractions;
using Zipify.Recovery.Models;

namespace Zipify.Recovery.Engine;

/// <summary>
/// Default <see cref="IRecoveryEngine"/>. A single producer pulls candidates from the generator
/// (in deterministic order) and feeds a bounded channel; a pool of workers verifies candidates
/// concurrently via <see cref="IPasswordVerifier"/>. The first worker to find the password wins
/// and cancels the rest.
///
/// Offline and UI-free (see DESIGN_NOTES.md). Honors pause/resume and stop (cancellation), and
/// exposes <see cref="Snapshot"/> so a long run can be saved and resumed.
/// </summary>
public sealed class RecoveryEngine : IRecoveryEngine
{
    private readonly ICandidateGeneratorFactory _generatorFactory;
    private readonly IPasswordVerifierFactory _verifierFactory;
    private volatile RunState? _state;

    public RecoveryEngine(ICandidateGeneratorFactory generatorFactory, IPasswordVerifierFactory verifierFactory)
    {
        _generatorFactory = generatorFactory;
        _verifierFactory = verifierFactory;
    }

    public async Task<RecoveryResult> RunAsync(
        string archivePath,
        AttackConfig config,
        IProgress<RecoveryProgress>? progress = null,
        IPauseControl? control = null,
        RecoverySession? resumeFrom = null,
        CancellationToken cancellationToken = default)
    {
        var generator = _generatorFactory.Create(config);
        var verifier = _verifierFactory.Create(archivePath);
        var keyspace = generator.EstimatedKeyspace;

        var dop = Math.Max(1, config.DegreeOfParallelism);
        var resumeElapsed = resumeFrom is not null ? TimeSpan.FromTicks(resumeFrom.ElapsedTicks) : TimeSpan.Zero;

        var state = new RunState(archivePath, config)
        {
            Dispatched = ParseToken(resumeFrom?.ResumeToken),
            Tried = resumeFrom?.Tried ?? 0,
            ResumeElapsed = resumeElapsed,
        };
        var initialTried = state.Tried;
        _state = state;

        using var foundCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        string? foundPassword = null;
        Exception? workerFault = null;

        var channel = Channel.CreateBounded<string>(new BoundedChannelOptions(dop * 4)
        {
            SingleWriter = true,
            SingleReader = false,
            FullMode = BoundedChannelFullMode.Wait,
        });

        var sw = Stopwatch.StartNew();

        // Producer: pull candidates in order and enqueue; stop early once found/cancelled.
        var producer = Task.Run(async () =>
        {
            try
            {
                foreach (var candidate in generator.GenerateFrom(resumeFrom?.ResumeToken, foundCts.Token))
                {
                    await channel.Writer.WriteAsync(candidate, foundCts.Token).ConfigureAwait(false);
                    Interlocked.Increment(ref state.Dispatched);
                }
            }
            catch (OperationCanceledException) { /* found or stopped */ }
            finally { channel.Writer.TryComplete(); }
        }, CancellationToken.None);

        // Workers: verify candidates concurrently.
        var workers = new Task[dop];
        for (var i = 0; i < dop; i++)
        {
            workers[i] = Task.Run(async () =>
            {
                try
                {
                    await foreach (var candidate in channel.Reader.ReadAllAsync(foundCts.Token).ConfigureAwait(false))
                    {
                        if (control is not null)
                            await control.WaitIfPausedAsync(foundCts.Token).ConfigureAwait(false);

                        var ok = await verifier.TryPasswordAsync(candidate, foundCts.Token).ConfigureAwait(false);
                        Interlocked.Increment(ref state.Tried);
                        state.LastCandidate = candidate;

                        if (ok)
                        {
                            Interlocked.CompareExchange(ref foundPassword, candidate, null);
                            await foundCts.CancelAsync().ConfigureAwait(false);
                            break;
                        }
                    }
                }
                catch (OperationCanceledException) { /* found or stopped */ }
                catch (Exception ex)
                {
                    // Record the first fault and cancel so the producer stops waiting on a full
                    // channel (otherwise it would block forever and the run would hang).
                    Interlocked.CompareExchange(ref workerFault, ex, null);
                    await foundCts.CancelAsync().ConfigureAwait(false);
                }
            }, CancellationToken.None);
        }

        // Progress reporter: periodic snapshots so the UI stays live without flooding.
        using var reporterCts = new CancellationTokenSource();
        var reporter = Task.Run(async () =>
        {
            while (!reporterCts.IsCancellationRequested)
            {
                Report(progress, state, keyspace, sw.Elapsed, initialTried);
                try { await Task.Delay(400, reporterCts.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }
        }, CancellationToken.None);

        await producer.ConfigureAwait(false);
        await Task.WhenAll(workers).ConfigureAwait(false);
        await reporterCts.CancelAsync().ConfigureAwait(false);
        await reporter.ConfigureAwait(false);

        sw.Stop();
        var totalElapsed = resumeElapsed + sw.Elapsed;
        state.ResumeElapsed = totalElapsed; // so a post-run Snapshot carries the full elapsed time
        Report(progress, state, keyspace, sw.Elapsed, initialTried); // final tick

        if (foundPassword is not null)
            return new RecoveryResult(RecoveryOutcome.Found, foundPassword, state.Tried, totalElapsed,
                $"Password found after {state.Tried:N0} attempts.");

        if (workerFault is not null && !cancellationToken.IsCancellationRequested)
            return new RecoveryResult(RecoveryOutcome.Error, null, state.Tried, totalElapsed,
                $"The recovery run failed: {workerFault.Message}");

        if (cancellationToken.IsCancellationRequested)
            return new RecoveryResult(RecoveryOutcome.Stopped, null, state.Tried, totalElapsed,
                $"Stopped after {state.Tried:N0} attempts. You can resume this session later.");

        return new RecoveryResult(RecoveryOutcome.Exhausted, null, state.Tried, totalElapsed,
            $"Not found after {state.Tried:N0} attempts. The whole search space was tried. " +
            "A strong password (long and random) is expected to be unrecoverable by guessing — " +
            "this is by design, not a failure of the tool.");
    }

    public RecoverySession Snapshot()
    {
        var s = _state ?? throw new InvalidOperationException("No recovery run has started.");
        return new RecoverySession(
            SessionId: s.SessionId,
            ArchivePath: s.ArchivePath,
            Config: s.Config,
            ResumeToken: s.Dispatched.ToString(),
            Tried: s.Tried,
            ElapsedTicks: s.ResumeElapsed.Ticks,
            SavedAtUtc: DateTimeOffset.UtcNow);
    }

    private static void Report(IProgress<RecoveryProgress>? progress, RunState state, long? keyspace,
        TimeSpan runElapsed, long initialTried)
    {
        if (progress is null) return;

        var sinceStart = state.Tried - initialTried;
        var cps = runElapsed.TotalSeconds > 0 ? sinceStart / runElapsed.TotalSeconds : 0;
        var totalElapsed = state.ResumeElapsed > runElapsed ? state.ResumeElapsed : state.ResumeElapsed + runElapsed;
        TimeSpan? remaining = keyspace is { } ks && cps > 0
            ? TimeSpan.FromSeconds(Math.Max(0, ks - state.Tried) / cps)
            : null;

        progress.Report(new RecoveryProgress(state.Tried, keyspace, cps, totalElapsed, remaining, state.LastCandidate));
    }

    private static long ParseToken(string? token) =>
        long.TryParse(token, out var n) && n > 0 ? n : 0;

    private sealed class RunState(string archivePath, AttackConfig config)
    {
        public readonly Guid SessionId = Guid.NewGuid();
        public readonly string ArchivePath = archivePath;
        public readonly AttackConfig Config = config;
        public long Dispatched;
        public long Tried;
        public volatile string? LastCandidate;
        public TimeSpan ResumeElapsed;
    }
}
