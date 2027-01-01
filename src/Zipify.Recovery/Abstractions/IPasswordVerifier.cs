namespace Zipify.Recovery.Abstractions;

/// <summary>
/// Tests whether a candidate password opens a specific archive. This is the ONLY way the
/// recovery engine touches encrypted data — there is no privileged path. Implemented in the
/// Core/App layer on top of the normal archive services (it attempts to read/verify the
/// archive header with the candidate), keeping Recovery free of format-specific code.
///
/// Implementations must be thread-safe: the engine calls <see cref="TryPasswordAsync"/>
/// concurrently from many worker threads.
/// </summary>
public interface IPasswordVerifier
{
    /// <summary>
    /// Returns true if <paramref name="candidate"/> is the archive's password. Should test
    /// against the archive header / a small entry so it is as fast as the format allows, and
    /// must not write to disk.
    /// </summary>
    Task<bool> TryPasswordAsync(string candidate, CancellationToken cancellationToken = default);
}

/// <summary>Creates an <see cref="IPasswordVerifier"/> bound to one archive file.</summary>
public interface IPasswordVerifierFactory
{
    /// <summary>
    /// Builds a verifier for the archive at <paramref name="archivePath"/>.
    /// Throws if the file is not a recognized, encrypted archive.
    /// </summary>
    IPasswordVerifier Create(string archivePath);
}
