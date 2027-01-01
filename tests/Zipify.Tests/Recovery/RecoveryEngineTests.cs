using Zipify.Recovery.Abstractions;
using Zipify.Recovery.Engine;
using Zipify.Recovery.Generators;
using Zipify.Recovery.Models;

namespace Zipify.Tests.Recovery;

public class RecoveryEngineTests
{
    /// <summary>A verifier that "owns" a known password; optionally honors cancellation with a tiny delay.</summary>
    private sealed class FakeVerifier(string? target, bool slow = false) : IPasswordVerifier, IPasswordVerifierFactory
    {
        public int Attempts;
        public IPasswordVerifier Create(string archivePath) => this;

        public async Task<bool> TryPasswordAsync(string candidate, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Attempts);
            if (slow) await Task.Delay(2, cancellationToken);
            return candidate == target;
        }
    }

    private static readonly CandidateGeneratorFactory Generators = new();

    private static AttackConfig Dictionary(bool builtin = true, WordRules rules = WordRules.None, int dop = 4) =>
        new(AttackKind.Dictionary, new DictionaryAttackConfig(null, builtin, rules), null, dop);

    private static AttackConfig Mask(string chars, int min, int max, int dop = 4) =>
        new(AttackKind.Mask, null, new MaskAttackConfig(CharsetFlags.None, chars, min, max), dop);

    [Fact]
    public async Task Finds_a_password_present_in_the_dictionary()
    {
        var verifier = new FakeVerifier("letmein"); // "letmein" is in the bundled common list
        var engine = new RecoveryEngine(Generators, verifier);

        var result = await engine.RunAsync("dummy.zip", Dictionary());

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("letmein", result.Password);
    }

    [Fact]
    public async Task Finds_a_password_in_the_mask_space()
    {
        var verifier = new FakeVerifier("bb");
        var engine = new RecoveryEngine(Generators, verifier);

        var result = await engine.RunAsync("dummy.zip", Mask("ab", 1, 2, dop: 2));

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("bb", result.Password);
    }

    [Fact]
    public async Task Reports_exhausted_with_an_honest_message_when_not_found()
    {
        var verifier = new FakeVerifier("zzzz"); // not reachable within the "ab" space
        var engine = new RecoveryEngine(Generators, verifier);

        var result = await engine.RunAsync("dummy.zip", Mask("ab", 1, 2));

        Assert.Equal(RecoveryOutcome.Exhausted, result.Outcome);
        Assert.Null(result.Password);
        Assert.Contains("unrecoverable", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(6, result.Tried); // a,b,aa,ab,ba,bb
    }

    [Fact]
    public async Task Stop_via_cancellation_returns_Stopped()
    {
        var verifier = new FakeVerifier(target: null, slow: true); // never matches, honors cancellation
        var engine = new RecoveryEngine(Generators, verifier);
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(40);

        var result = await engine.RunAsync("dummy.zip", Mask("abcdef", 3, 6, dop: 4), cancellationToken: cts.Token);

        Assert.Equal(RecoveryOutcome.Stopped, result.Outcome);
        Assert.Null(result.Password);
    }

    [Fact]
    public async Task Progress_is_reported_and_snapshot_reflects_the_run()
    {
        var verifier = new FakeVerifier("bb");
        var engine = new RecoveryEngine(Generators, verifier);
        var reports = new List<RecoveryProgress>();
        var progress = new Progress<RecoveryProgress>(p => { lock (reports) reports.Add(p); });

        var result = await engine.RunAsync("dummy.zip", Mask("ab", 1, 2, dop: 1), progress);

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        var snap = engine.Snapshot();
        Assert.Equal("dummy.zip", snap.ArchivePath);
        Assert.True(snap.Tried > 0);
    }

    [Fact]
    public void Snapshot_before_run_throws()
    {
        var engine = new RecoveryEngine(Generators, new FakeVerifier("x"));
        Assert.Throws<InvalidOperationException>(() => engine.Snapshot());
    }
}
