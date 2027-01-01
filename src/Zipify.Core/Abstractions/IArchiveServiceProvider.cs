using Zipify.Core.Models;

namespace Zipify.Core.Abstractions;

/// <summary>
/// Resolves the correct <see cref="IArchiveService"/> for a format or a file on disk.
/// This is the single entry point the App/DI layer talks to; registering a new format
/// means registering a new <see cref="IArchiveService"/> with the provider — no caller changes.
/// </summary>
public interface IArchiveServiceProvider
{
    /// <summary>Capabilities of every registered format, for building the UI (format pickers, etc.).</summary>
    IReadOnlyList<FormatCapabilities> SupportedFormats { get; }

    /// <summary>Gets the service for an explicit format, or throws if none is registered.</summary>
    IArchiveService GetService(ArchiveFormat format);

    /// <summary>
    /// Detects the format of an existing file (by signature) and returns a service that can read it.
    /// Returns null if no registered service recognizes the file.
    /// </summary>
    Task<IArchiveService?> ResolveForFileAsync(string archivePath, CancellationToken cancellationToken = default);

    /// <summary>Formats that can be created, for populating the "New archive" format dropdown.</summary>
    IReadOnlyList<ArchiveFormat> CreatableFormats { get; }
}
