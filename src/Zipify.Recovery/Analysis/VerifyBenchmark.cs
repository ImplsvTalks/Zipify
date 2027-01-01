using System.Diagnostics;
using Zipify.Recovery.Abstractions;

namespace Zipify.Recovery.Analysis;

/// <summary>Result of a throughput benchmark: how many candidate passwords/second were verified.</summary>
/// <param name="CandidatesPerSecond">Measured throughput across all threads.</param>
/// <param name="Attempts">Total candidates tried during the measurement.</param>
/// <param name="Elapsed">Wall-clock time the measurement actually ran.</param>
/// <param name="Threads">Worker threads used.</param>
public sealed record BenchmarkResult(double CandidatesPerSecond, long Attempts, TimeSpan Elapsed, int Threads);

/// <summary>
/// Measures real password-verification throughput for a specific archive by hammering its
/// verifier with deliberately-wrong guesses for a short window. The number feeds the
/// <see cref="CrackTimeEstimator"/> so the pre-start estimate reflects the user's actual CPU and
/// the archive's actual KDF cost — far better than a hard-coded guess.
/// </summary>
public static class VerifyBenchmark
{
    /// <summary>
    /// Runs wrong guesses against <paramref name="verifier"/> on <paramref name="threads"/> workers
    /// for about <paramref name="durationMs"/> milliseconds and returns the measured rate.
    /// Guesses are random so none can accidentally be the real password.
    /// </summary>
    public static async Task<BenchmarkResult> RunAsync(
        IPasswordVerifier verifier,
        int threads,
        int durationMs = 2000,
        CancellationToken ct = default)
    {
        threads = Math.Max(1, threads);
        var deadline = Stopwatch.StartNew();
        var limit = TimeSpan.FromMilliseconds(Math.Max(200, durationMs));
        long attempts = 0;

        var workers = new Task[threads];
        for (var t = 0; t < threads; t++)
        {
            var seed = t;
            workers[t] = Task.Run(async () =>
            {
                var rng = new Random(unchecked(Environment.TickCount * 397 + seed));
                var buf = new char[18];
                while (deadline.Elapsed < limit && !ct.IsCancellationRequested)
                {
                    // A random 18-char guess — vanishingly unlikely to be correct, and it exercises
                    // the full KDF/verify path exactly as a real attack would.
                    for (var i = 0; i < buf.Length; i++)
                        buf[i] = (char)('!' + rng.Next(0, 90));
                    try { await verifier.TryPasswordAsync(new string(buf), ct); }
                    catch (OperationCanceledException) { break; }
                    Interlocked.Increment(ref attempts);
                }
            }, ct);
        }

        try { await Task.WhenAll(workers); }
        catch (OperationCanceledException) { /* return what we measured so far */ }

        deadline.Stop();
        var seconds = Math.Max(0.001, deadline.Elapsed.TotalSeconds);
        var rate = attempts / seconds;
        return new BenchmarkResult(rate, attempts, deadline.Elapsed, threads);
    }
}
