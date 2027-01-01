namespace Zipify.Core.Models;

/// <summary>Outcome of testing/verifying an archive's integrity.</summary>
/// <param name="IsValid">True if every tested entry passed its integrity check.</param>
/// <param name="EntriesTested">Count of entries checked.</param>
/// <param name="FailedEntries">Paths of entries that failed (bad CRC, truncated, undecryptable).</param>
/// <param name="Message">Human-readable summary, suitable for the UI.</param>
public sealed record TestResult(
    bool IsValid,
    int EntriesTested,
    IReadOnlyList<string> FailedEntries,
    string Message);
