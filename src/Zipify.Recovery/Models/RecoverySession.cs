namespace Zipify.Recovery.Models;

/// <summary>
/// Serializable snapshot of a recovery run, so a long job can be saved and resumed later.
/// Stored locally only (see DESIGN_NOTES.md). Persisted via <c>IRecoverySessionStore</c>.
/// </summary>
/// <param name="SessionId">Stable id for this session.</param>
/// <param name="ArchivePath">Archive being worked on.</param>
/// <param name="Config">The attack configuration in effect.</param>
/// <param name="ResumeToken">
/// Opaque position marker the generator understands (e.g. mask index, or line offset into a
/// wordlist) so work resumes where it left off rather than restarting.
/// </param>
/// <param name="Tried">Candidates already tried before the snapshot.</param>
/// <param name="ElapsedTicks">Active elapsed time accumulated so far, in ticks.</param>
/// <param name="SavedAtUtc">When this snapshot was written.</param>
public sealed record RecoverySession(
    Guid SessionId,
    string ArchivePath,
    AttackConfig Config,
    string? ResumeToken,
    long Tried,
    long ElapsedTicks,
    DateTimeOffset SavedAtUtc);
