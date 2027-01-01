namespace Zipify.Core.Models;

/// <summary>
/// Archive container formats Zipify understands.
/// Not every format supports every operation — see <see cref="FormatCapabilities"/>.
/// </summary>
public enum ArchiveFormat
{
    Unknown = 0,
    Zip,
    SevenZip,
    Rar,       // EXTRACT ONLY — RAR creation is proprietary (RARLAB). Never offered for Create.
    Tar,
    GZip,
    BZip2,
    Xz,
    Iso,       // EXTRACT ONLY
}

/// <summary>
/// Requested compression effort. Mapped per-format by each provider
/// (e.g. "Store" means no compression; "Ultra" is the slowest/strongest the format allows).
/// </summary>
public enum CompressionLevel
{
    Store = 0,
    Fastest,
    Fast,
    Normal,
    Maximum,
    Ultra,
}

/// <summary>
/// Encryption applied when creating an archive with a password.
/// </summary>
public enum EncryptionMethod
{
    None = 0,

    /// <summary>Legacy ZIP 2.0 (ZipCrypto). Weak — offered only for interop, never the default.</summary>
    ZipCrypto,

    /// <summary>AES-256. The default and recommended choice for ZIP and 7z.</summary>
    Aes256,
}

/// <summary>
/// What to do when an extracted file already exists at the destination.
/// </summary>
public enum OverwritePolicy
{
    /// <summary>Raise a conflict for the caller/UI to resolve.</summary>
    Ask = 0,
    Overwrite,
    Skip,
    /// <summary>Keep both: write the incoming file under a new, non-colliding name.</summary>
    KeepBoth,
    /// <summary>Overwrite only when the archived entry is newer than the file on disk.</summary>
    OverwriteIfNewer,
}
