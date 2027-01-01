namespace Zipify.Core.Models;

/// <summary>
/// Describes what a given <see cref="ArchiveFormat"/> can and cannot do.
/// The UI uses this to enable/disable options (e.g. RAR creation is never offered,
/// splitting is only shown for formats that support volumes).
/// </summary>
/// <param name="Format">The format described.</param>
/// <param name="CanRead">Can list/extract/test this format.</param>
/// <param name="CanCreate">Can create new archives in this format. False for RAR and ISO.</param>
/// <param name="CanUpdate">Can add/remove entries in an existing archive without a full rewrite.</param>
/// <param name="SupportedEncryption">Encryption methods available when creating. Empty = none.</param>
/// <param name="SupportsSplitVolumes">Can split output into multi-volume parts.</param>
/// <param name="SupportsPerEntryEncryption">Encrypts entry data and (optionally) the file list.</param>
/// <param name="SupportsEncryptedHeaders">Can encrypt the entry list itself (names hidden until password given).</param>
/// <param name="IsSingleFileStream">A stream format that wraps exactly one payload (GZip/BZip2/Xz).</param>
/// <param name="CommonExtensions">File extensions typically used for this format, lowercase, with dot.</param>
public sealed record FormatCapabilities(
    ArchiveFormat Format,
    bool CanRead,
    bool CanCreate,
    bool CanUpdate,
    IReadOnlyList<EncryptionMethod> SupportedEncryption,
    bool SupportsSplitVolumes,
    bool SupportsPerEntryEncryption,
    bool SupportsEncryptedHeaders,
    bool IsSingleFileStream,
    IReadOnlyList<string> CommonExtensions)
{
    public bool SupportsEncryption => SupportedEncryption.Count > 0;
}
