namespace Zipify.Core.Models;

/// <summary>
/// One item inside an archive (a file or a directory), as reported by List.
/// Read-only metadata; it does not hold the entry's data.
/// </summary>
/// <param name="Path">Full path of the entry within the archive, using forward slashes.</param>
/// <param name="IsDirectory">True if this entry is a directory node.</param>
/// <param name="UncompressedSize">Size in bytes of the original data, or null if unknown.</param>
/// <param name="CompressedSize">Size in bytes as stored, or null if unknown.</param>
/// <param name="LastModified">Last-write time recorded in the archive, if present.</param>
/// <param name="IsEncrypted">True if this entry's data is encrypted.</param>
/// <param name="Crc32">Stored CRC-32 checksum, if the format records one.</param>
/// <param name="Attributes">Host attributes as stored (may be null / platform-specific).</param>
public sealed record ArchiveEntry(
    string Path,
    bool IsDirectory,
    long? UncompressedSize,
    long? CompressedSize,
    DateTimeOffset? LastModified,
    bool IsEncrypted,
    uint? Crc32,
    System.IO.FileAttributes? Attributes)
{
    /// <summary>The entry's file/folder name without its parent path.</summary>
    public string Name => System.IO.Path.GetFileName(Path.TrimEnd('/'));

    public double CompressionRatio =>
        UncompressedSize is > 0 && CompressedSize is not null
            ? (double)CompressedSize.Value / UncompressedSize.Value
            : 1.0;
}
