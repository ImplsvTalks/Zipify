using Zipify.Core.Models;
using Zipify.Core.Progress;

namespace Zipify.Core.Abstractions;

/// <summary>
/// The common contract over every supported archive format. One implementation exists
/// per format family (e.g. Zip, SevenZip, Rar, Tar, stream formats); callers normally
/// obtain the right one from <see cref="IArchiveServiceProvider"/> rather than newing it up.
///
/// Design rules:
///  * Every long-running method is async, accepts a <see cref="CancellationToken"/>, and
///    reports via <see cref="IProgress{ArchiveProgress}"/> so the UI never blocks or freezes.
///  * Nothing here depends on WPF or any UI type.
///  * Methods that a format cannot perform (e.g. Create on RAR) throw
///    <see cref="NotSupportedByFormatException"/>; check <see cref="Capabilities"/> first.
///  * Passwords are passed per-call and never retained, logged, or sent anywhere.
/// </summary>
public interface IArchiveService
{
    /// <summary>What this implementation can do. Drives UI enablement and up-front validation.</summary>
    FormatCapabilities Capabilities { get; }

    /// <summary>
    /// Returns true if this service can read the file at <paramref name="archivePath"/>
    /// (by sniffing its signature, not merely its extension).
    /// </summary>
    Task<bool> CanOpenAsync(string archivePath, CancellationToken cancellationToken = default);

    /// <summary>Reads archive-level metadata without extracting anything.</summary>
    Task<ArchiveInfo> GetInfoAsync(
        string archivePath,
        string? password = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the entries in the archive. For header-encrypted archives a correct
    /// <paramref name="password"/> is required to read names.
    /// </summary>
    Task<IReadOnlyList<ArchiveEntry>> ListAsync(
        string archivePath,
        string? password = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new archive at <paramref name="archivePath"/> from the given source items.
    /// Throws <see cref="NotSupportedByFormatException"/> if the format is not creatable
    /// or the options exceed its capabilities.
    /// </summary>
    Task CreateAsync(
        string archivePath,
        IReadOnlyCollection<SourceItem> items,
        CreateOptions options,
        IProgress<ArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Extracts entries from the archive to <see cref="ExtractOptions.DestinationDirectory"/>.
    /// When the policy is <see cref="OverwritePolicy.Ask"/>, <paramref name="conflictResolver"/>
    /// must be supplied to resolve per-file collisions.
    /// </summary>
    Task ExtractAsync(
        string archivePath,
        ExtractOptions options,
        IConflictResolver? conflictResolver = null,
        IProgress<ArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens a single entry's data as a read-only stream (for preview or single-file extract).
    /// The caller disposes the returned stream.
    /// </summary>
    Task<Stream> OpenEntryAsync(
        string archivePath,
        string entryPath,
        string? password = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies integrity by reading and checking every (or the selected) entry.
    /// Does not write to disk.
    /// </summary>
    Task<TestResult> TestAsync(
        string archivePath,
        string? password = null,
        IProgress<ArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
