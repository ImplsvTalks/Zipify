namespace Zipify.Recovery.Models;

/// <summary>Live progress of a running recovery session, reported via IProgress.</summary>
/// <param name="Tried">Candidates tested so far.</param>
/// <param name="Keyspace">Total candidates to try, or null when unbounded/unknown (e.g. huge masks).</param>
/// <param name="CandidatesPerSecond">Current throughput.</param>
/// <param name="Elapsed">Time since the run started (excludes paused time).</param>
/// <param name="EstimatedRemaining">Estimated time to exhaust the keyspace, or null if unknown.</param>
/// <param name="LastCandidate">The most recent candidate tried (for a live "current guess" display).</param>
public sealed record RecoveryProgress(
    long Tried,
    long? Keyspace,
    double CandidatesPerSecond,
    TimeSpan Elapsed,
    TimeSpan? EstimatedRemaining,
    string? LastCandidate)
{
    public double? Fraction =>
        Keyspace is > 0 ? Math.Clamp((double)Tried / Keyspace.Value, 0, 1) : null;
}

/// <summary>Why a recovery run ended.</summary>
public enum RecoveryOutcome
{
    /// <summary>The password was found.</summary>
    Found,
    /// <summary>Every candidate was tried without success.</summary>
    Exhausted,
    /// <summary>The user stopped the run.</summary>
    Stopped,
    /// <summary>The run failed (e.g. unreadable archive).</summary>
    Error,
}

/// <summary>Final result of a recovery run.</summary>
/// <param name="Outcome">How the run ended.</param>
/// <param name="Password">The recovered password, if <see cref="Outcome"/> is Found; otherwise null.</param>
/// <param name="Tried">Total candidates tried.</param>
/// <param name="Elapsed">Total active run time.</param>
/// <param name="Message">
/// Human-readable summary. On <see cref="RecoveryOutcome.Exhausted"/> this explains that strong
/// passwords are expected to be unrecoverable — stated honestly, not as a failure of the tool.
/// </param>
public sealed record RecoveryResult(
    RecoveryOutcome Outcome,
    string? Password,
    long Tried,
    TimeSpan Elapsed,
    string Message);
