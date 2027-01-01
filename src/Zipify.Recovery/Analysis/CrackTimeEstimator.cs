using System.Numerics;
using Zipify.Recovery.Generators;
using Zipify.Recovery.Models;

namespace Zipify.Recovery.Analysis;

/// <summary>How hard a brute-force search is, bucketed for an at-a-glance verdict.</summary>
public enum CrackFeasibility
{
    Instant,
    Seconds,
    Minutes,
    Hours,
    Days,
    Years,
    Infeasible,
}

/// <summary>
/// A crack-time estimate for a brute-force (mask) search: the exact keyspace, the assumed
/// verification rate, and expected (average) vs worst-case durations.
/// </summary>
/// <param name="Keyspace">Total candidates the mask would try.</param>
/// <param name="CandidatesPerSecond">Assumed verification throughput.</param>
/// <param name="ExpectedSeconds">Average time to find it (keyspace / 2 / rate).</param>
/// <param name="WorstCaseSeconds">Time to exhaust the whole keyspace.</param>
/// <param name="Feasibility">Bucketed verdict based on the expected time.</param>
/// <param name="Summary">Human-readable one-liner.</param>
public sealed record CrackTimeEstimate(
    BigInteger Keyspace,
    double CandidatesPerSecond,
    double ExpectedSeconds,
    double WorstCaseSeconds,
    CrackFeasibility Feasibility,
    string Summary);

/// <summary>
/// Estimates how long a brute-force recovery would take BEFORE it is started, so the user does
/// not wait days on a search that cannot finish. Honest by construction: it reports the real
/// keyspace and a conservative verification rate, and is blunt when a search is infeasible.
///
/// <para>Encrypted-archive password verification is slow (each guess runs a KDF + cipher), so the
/// default rate is modest. Real throughput is measured live once a run starts; pass that in for a
/// sharper estimate.</para>
/// </summary>
public static class CrackTimeEstimator
{
    /// <summary>
    /// Conservative per-thread AES/ZIP verification rate (candidates/second). Encrypted-archive
    /// checking is deliberately slow; a few thousand/sec per core is realistic, not millions.
    /// </summary>
    public const double DefaultVerifyRatePerThread = 2_000;

    private const double SecondsPerYear = 365.0 * 24 * 3600;
    private const double AgeOfUniverseYears = 13.8e9;

    /// <summary>Estimate for a mask attack, assuming <paramref name="threads"/> workers.</summary>
    public static CrackTimeEstimate ForMask(MaskAttackConfig config, int threads = 1, double? ratePerThread = null)
    {
        var rate = (ratePerThread ?? DefaultVerifyRatePerThread) * Math.Max(1, threads);
        var keyspace = MaskKeyspace(config);
        return ForKeyspace(keyspace, rate);
    }

    /// <summary>Exact mask keyspace as a <see cref="BigInteger"/> (no overflow, unlike the long path).</summary>
    public static BigInteger MaskKeyspace(MaskAttackConfig config)
    {
        var alphabet = MaskCandidateGenerator.BuildAlphabet(config).Length;
        if (alphabet == 0 || config.MinLength < 1 || config.MaxLength < config.MinLength)
            return BigInteger.Zero;

        BigInteger total = 0;
        for (var len = config.MinLength; len <= config.MaxLength; len++)
            total += BigInteger.Pow(alphabet, len);
        return total;
    }

    /// <summary>Estimate for an arbitrary keyspace and an absolute rate (candidates/second).</summary>
    public static CrackTimeEstimate ForKeyspace(BigInteger keyspace, double ratePerSecond)
    {
        if (ratePerSecond <= 0) ratePerSecond = 1;

        // double can hold the magnitude (even if rounded) well enough for a time estimate.
        var ks = (double)keyspace;
        var worst = ks / ratePerSecond;
        var expected = worst / 2.0;

        var feasibility = Classify(expected);
        var summary = $"{keyspace:N0} candidates · ~{Humanize(expected)} on average " +
                      $"(worst case ~{Humanize(worst)}) at {ratePerSecond:N0}/s";
        return new CrackTimeEstimate(keyspace, ratePerSecond, expected, worst, feasibility, summary);
    }

    private static CrackFeasibility Classify(double seconds) => seconds switch
    {
        < 1 => CrackFeasibility.Instant,
        < 60 => CrackFeasibility.Seconds,
        < 3600 => CrackFeasibility.Minutes,
        < 86_400 => CrackFeasibility.Hours,
        < 30 * 86_400 => CrackFeasibility.Days,
        < 100 * SecondsPerYear => CrackFeasibility.Years,
        _ => CrackFeasibility.Infeasible,
    };

    /// <summary>Formats a duration in seconds as a friendly string, with sane units up to cosmic.</summary>
    public static string Humanize(double seconds)
    {
        if (double.IsInfinity(seconds) || double.IsNaN(seconds)) return "effectively forever";
        if (seconds < 1) return "under a second";
        if (seconds < 60) return $"{seconds:N0} seconds";
        if (seconds < 3600) return $"{seconds / 60:N0} minutes";
        if (seconds < 86_400) return $"{seconds / 3600:N1} hours";
        if (seconds < 30 * 86_400) return $"{seconds / 86_400:N1} days";
        if (seconds < SecondsPerYear) return $"{seconds / (30 * 86_400):N1} months";

        var years = seconds / SecondsPerYear;
        if (years > AgeOfUniverseYears)
            return $"{years / AgeOfUniverseYears:N0}× the age of the universe";
        if (years >= 1e9) return $"{years / 1e9:N1} billion years";
        if (years >= 1e6) return $"{years / 1e6:N1} million years";
        if (years >= 1e3) return $"{years / 1e3:N1} thousand years";
        return $"{years:N1} years";
    }
}
