using System.Numerics;
using Zipify.Recovery.Analysis;
using Zipify.Recovery.Models;

namespace Zipify.Tests.Recovery;

public class CrackTimeEstimatorTests
{
    [Fact]
    public void Mask_keyspace_sums_each_length_bucket()
    {
        // lowercase (26) length 1..2 -> 26 + 26^2 = 702.
        var cfg = new MaskAttackConfig(CharsetFlags.Lowercase, null, 1, 2);
        Assert.Equal(new BigInteger(702), CrackTimeEstimator.MaskKeyspace(cfg));
    }

    [Fact]
    public void Custom_characters_extend_the_alphabet()
    {
        // lowercase (26) + two custom chars = 28, length 1 -> 28.
        var cfg = new MaskAttackConfig(CharsetFlags.Lowercase, "€£", 1, 1);
        Assert.Equal(new BigInteger(28), CrackTimeEstimator.MaskKeyspace(cfg));
    }

    [Fact]
    public void A_short_lowercase_search_is_feasible()
    {
        var cfg = new MaskAttackConfig(CharsetFlags.Lowercase, null, 1, 4);
        var est = CrackTimeEstimator.ForMask(cfg, threads: 4);
        Assert.True(est.Feasibility <= CrackFeasibility.Hours);
        Assert.True(est.ExpectedSeconds < est.WorstCaseSeconds);
    }

    [Fact]
    public void A_long_full_charset_search_is_infeasible()
    {
        // All classes, length up to 11 — the "Tiklup123@" shape. Must read as infeasible.
        var cfg = new MaskAttackConfig(
            CharsetFlags.Lowercase | CharsetFlags.Uppercase | CharsetFlags.Digits | CharsetFlags.Symbols,
            null, 1, 11);
        var est = CrackTimeEstimator.ForMask(cfg, threads: 16);
        Assert.Equal(CrackFeasibility.Infeasible, est.Feasibility);
    }

    [Fact]
    public void Humanize_scales_from_seconds_to_cosmic()
    {
        Assert.Equal("under a second", CrackTimeEstimator.Humanize(0.5));
        Assert.Contains("minutes", CrackTimeEstimator.Humanize(120));
        Assert.Contains("hours", CrackTimeEstimator.Humanize(7200));
        Assert.Contains("age of the universe", CrackTimeEstimator.Humanize(1e30));
    }

    [Fact]
    public void Faster_rate_shortens_the_estimate()
    {
        var ks = new BigInteger(1_000_000_000);
        var slow = CrackTimeEstimator.ForKeyspace(ks, 1_000);
        var fast = CrackTimeEstimator.ForKeyspace(ks, 1_000_000);
        Assert.True(fast.ExpectedSeconds < slow.ExpectedSeconds);
    }
}
