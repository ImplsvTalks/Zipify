using Zipify.Recovery.Abstractions;
using Zipify.Recovery.Analysis;

namespace Zipify.Tests.Recovery;

public class VerifyBenchmarkTests
{
    /// <summary>A verifier that always says "wrong" after a tiny fixed delay, to pace the loop.</summary>
    private sealed class SlowAlwaysWrongVerifier : IPasswordVerifier
    {
        public async Task<bool> TryPasswordAsync(string candidate, CancellationToken ct = default)
        {
            await Task.Delay(1, ct);
            return false;
        }
    }

    [Fact]
    public async Task Measures_a_positive_rate_and_attempt_count()
    {
        var result = await VerifyBenchmark.RunAsync(new SlowAlwaysWrongVerifier(), threads: 4, durationMs: 400);

        Assert.True(result.Attempts > 0, "expected at least some attempts");
        Assert.True(result.CandidatesPerSecond > 0, "expected a positive rate");
        Assert.Equal(4, result.Threads);
        Assert.True(result.Elapsed.TotalMilliseconds >= 300);
    }

    [Fact]
    public async Task Honours_cancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(100);
        var result = await VerifyBenchmark.RunAsync(new SlowAlwaysWrongVerifier(), threads: 2, durationMs: 5000, cts.Token);
        // Should return early (well under the 5s window) rather than throw.
        Assert.True(result.Elapsed.TotalSeconds < 3);
    }
}
