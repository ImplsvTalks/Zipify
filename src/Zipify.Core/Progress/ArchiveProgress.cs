namespace Zipify.Core.Progress;

/// <summary>
/// The kind of long-running work a progress report belongs to.
/// </summary>
public enum ArchiveOperation
{
    Create,
    Extract,
    Test,
}

/// <summary>
/// A single progress snapshot, reported via <see cref="IProgress{T}"/> during long operations.
/// Speed and ETA are computed by the engine from elapsed time and bytes processed, so the
/// UI can simply bind to them. All byte counts are cumulative.
/// </summary>
/// <param name="Operation">Which operation this report describes.</param>
/// <param name="CurrentEntryPath">The entry currently being processed, if any.</param>
/// <param name="EntriesProcessed">Entries fully processed so far.</param>
/// <param name="TotalEntries">Total entries to process, or null if not yet known.</param>
/// <param name="BytesProcessed">Cumulative uncompressed bytes processed.</param>
/// <param name="TotalBytes">Total uncompressed bytes to process, or null if not yet known.</param>
/// <param name="BytesPerSecond">Current throughput estimate.</param>
/// <param name="Elapsed">Time elapsed since the operation began.</param>
/// <param name="EstimatedRemaining">Estimated time remaining, or null if not yet computable.</param>
public sealed record ArchiveProgress(
    ArchiveOperation Operation,
    string? CurrentEntryPath,
    long EntriesProcessed,
    long? TotalEntries,
    long BytesProcessed,
    long? TotalBytes,
    double BytesPerSecond,
    TimeSpan Elapsed,
    TimeSpan? EstimatedRemaining)
{
    /// <summary>Fraction complete in [0,1], or null when the total is not yet known (indeterminate).</summary>
    public double? Fraction =>
        TotalBytes is > 0 ? Math.Clamp((double)BytesProcessed / TotalBytes.Value, 0, 1) : null;
}
