namespace Zipify.Core.Models;

/// <summary>
/// Options for creating a new archive. Validated by the chosen provider against its
/// <see cref="FormatCapabilities"/> (e.g. requesting split volumes for a format that
/// does not support them is rejected up front rather than failing mid-write).
/// </summary>
public sealed record CreateOptions
{
    /// <summary>Output container format. Only open formats are creatable (ZIP, 7z, TAR, GZip).</summary>
    public required ArchiveFormat Format { get; init; }

    public CompressionLevel Level { get; init; } = CompressionLevel.Normal;

    /// <summary>
    /// Password for encryption. When set, <see cref="Encryption"/> must not be
    /// <see cref="EncryptionMethod.None"/>. Held as a plain string only for the life
    /// of the operation; never logged or persisted.
    /// </summary>
    public string? Password { get; init; }

    public EncryptionMethod Encryption { get; init; } = EncryptionMethod.None;

    /// <summary>Encrypt the entry list too, where the format allows it (e.g. 7z header encryption).</summary>
    public bool EncryptHeaders { get; init; }

    /// <summary>
    /// If set, split output into volumes of this many bytes each (e.g. 100 MB).
    /// Only honored when the format supports it.
    /// </summary>
    public long? VolumeSizeBytes { get; init; }

    /// <summary>Produce a solid archive where the format supports it (better ratio, slower random access).</summary>
    public bool Solid { get; init; }

    /// <summary>Optional archive-level comment.</summary>
    public string? Comment { get; init; }
}
