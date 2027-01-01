namespace Zipify.Core.Models;

/// <summary>
/// Summary metadata about an archive as a whole, returned by GetInfo.
/// </summary>
/// <param name="Path">Path to the archive file on disk (first volume if multi-volume).</param>
/// <param name="Format">Detected container format.</param>
/// <param name="EntryCount">Number of entries, or null if the header must be decrypted first.</param>
/// <param name="TotalUncompressedSize">Sum of uncompressed entry sizes, if known.</param>
/// <param name="TotalCompressedSize">On-disk archive size in bytes.</param>
/// <param name="IsEncrypted">True if any entry (or the header) is encrypted.</param>
/// <param name="HasEncryptedHeader">True if the entry list itself is encrypted (names need the password).</param>
/// <param name="IsSolid">True if the archive is solid (entries share a compression stream).</param>
/// <param name="IsMultiVolume">True if the archive spans multiple volume files.</param>
/// <param name="VolumeCount">Number of volumes, if known.</param>
/// <param name="Comment">Archive-level comment, if any.</param>
public sealed record ArchiveInfo(
    string Path,
    ArchiveFormat Format,
    int? EntryCount,
    long? TotalUncompressedSize,
    long? TotalCompressedSize,
    bool IsEncrypted,
    bool HasEncryptedHeader,
    bool IsSolid,
    bool IsMultiVolume,
    int? VolumeCount,
    string? Comment)
{
    public double OverallRatio =>
        TotalUncompressedSize is > 0 && TotalCompressedSize is not null
            ? (double)TotalCompressedSize.Value / TotalUncompressedSize.Value
            : 1.0;
}
