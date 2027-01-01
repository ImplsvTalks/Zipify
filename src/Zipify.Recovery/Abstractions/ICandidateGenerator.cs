using Zipify.Recovery.Models;

namespace Zipify.Recovery.Abstractions;

/// <summary>
/// Produces the stream of candidate passwords for an attack. Implementations are pure and
/// side-effect free (no I/O beyond reading a wordlist), which makes them directly unit-testable
/// — the tests enumerate a generator and assert on the exact candidates and ordering it yields.
///
/// Generators are lazy: they yield candidates on demand so a multi-billion keyspace never
/// materializes in memory. The engine pulls from one generator and fans work out to its workers.
/// </summary>
public interface ICandidateGenerator
{
    /// <summary>
    /// Total number of candidates this generator will produce, if it can be computed cheaply
    /// (e.g. a mask keyspace). Null for open-ended generators. Used only for progress/ETA.
    /// </summary>
    long? EstimatedKeyspace { get; }

    /// <summary>
    /// Lazily yields candidates. Honors the cancellation token promptly.
    /// </summary>
    IEnumerable<string> Generate(CancellationToken cancellationToken = default);

    /// <summary>
    /// Yields candidates resuming after the given opaque token (as stored in a
    /// <see cref="RecoverySession"/>). A null token starts from the beginning.
    /// </summary>
    IEnumerable<string> GenerateFrom(string? resumeToken, CancellationToken cancellationToken = default);
}

/// <summary>Builds the appropriate <see cref="ICandidateGenerator"/> for an <see cref="AttackConfig"/>.</summary>
public interface ICandidateGeneratorFactory
{
    ICandidateGenerator Create(AttackConfig config);
}
