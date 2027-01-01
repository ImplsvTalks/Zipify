using Zipify.Core.Models;

namespace Zipify.Core.Abstractions;

/// <summary>How a single file-exists conflict should be handled during extraction.</summary>
public enum ConflictResolution
{
    Overwrite,
    Skip,
    KeepBoth,
}

/// <summary>
/// Resolves per-file overwrite conflicts when <see cref="ExtractOptions.OverwritePolicy"/>
/// is <see cref="OverwritePolicy.Ask"/>. The App layer implements this (e.g. a dialog with
/// "apply to all"); Core and Recovery never prompt directly, keeping them UI-free.
/// </summary>
public interface IConflictResolver
{
    /// <summary>
    /// Called when an extracted entry would overwrite an existing file.
    /// </summary>
    /// <param name="entry">The archive entry being extracted.</param>
    /// <param name="existingFilePath">The on-disk file that already exists.</param>
    /// <param name="cancellationToken">Cancels the whole operation if the user aborts.</param>
    ValueTask<ConflictResolution> ResolveAsync(
        ArchiveEntry entry,
        string existingFilePath,
        CancellationToken cancellationToken);
}
