using Zipify.Core.Models;

namespace Zipify.Core.Detection;

/// <summary>
/// Detects an archive's container format by inspecting its signature (magic bytes),
/// not its file extension — so a mis-named ".dat" that is really a ZIP is handled correctly.
/// Pure and deterministic, which makes it directly unit-testable from byte arrays.
/// </summary>
public static class ArchiveFormatDetector
{
    // Signatures checked at the start of the file.
    private static readonly (byte[] Magic, ArchiveFormat Format)[] LeadingSignatures =
    [
        ([0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C], ArchiveFormat.SevenZip),  // 7z
        ([0x52, 0x61, 0x72, 0x21, 0x1A, 0x07], ArchiveFormat.Rar),       // "Rar!" v4 and v5
        ([0xFD, 0x37, 0x7A, 0x58, 0x5A, 0x00], ArchiveFormat.Xz),        // XZ
        ([0x50, 0x4B, 0x03, 0x04], ArchiveFormat.Zip),                   // ZIP local file header
        ([0x50, 0x4B, 0x05, 0x06], ArchiveFormat.Zip),                   // ZIP empty archive
        ([0x50, 0x4B, 0x07, 0x08], ArchiveFormat.Zip),                   // ZIP spanned
        ([0x42, 0x5A, 0x68], ArchiveFormat.BZip2),                       // "BZh"
        ([0x1F, 0x8B], ArchiveFormat.GZip),                              // GZip
    ];

    private const int TarUstarOffset = 257;   // "ustar" magic in the first TAR header block
    private const int IsoMagicOffset = 0x8001; // "CD001" in the primary volume descriptor

    /// <summary>Minimum number of leading bytes that lets detection reach a confident answer.</summary>
    public const int RecommendedHeaderLength = IsoMagicOffset + 8;

    /// <summary>
    /// Detects the format from a buffer holding the start of the file. A short buffer is fine
    /// for the leading-signature formats; TAR and ISO need the buffer to extend to their offsets.
    /// Returns <see cref="ArchiveFormat.Unknown"/> if nothing matches.
    /// </summary>
    public static ArchiveFormat Detect(ReadOnlySpan<byte> header)
    {
        foreach (var (magic, format) in LeadingSignatures)
        {
            if (header.Length >= magic.Length && header[..magic.Length].SequenceEqual(magic))
                return format;
        }

        // TAR: "ustar" at offset 257 (POSIX; GNU tar writes "ustar  \0").
        if (header.Length >= TarUstarOffset + 5 &&
            header.Slice(TarUstarOffset, 5).SequenceEqual("ustar"u8))
            return ArchiveFormat.Tar;

        // ISO 9660: "CD001" at offset 0x8001.
        if (header.Length >= IsoMagicOffset + 5 &&
            header.Slice(IsoMagicOffset, 5).SequenceEqual("CD001"u8))
            return ArchiveFormat.Iso;

        return ArchiveFormat.Unknown;
    }

    /// <summary>
    /// Opens the file, reads just enough of its header, and detects the format.
    /// </summary>
    public static async Task<ArchiveFormat> DetectAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 1, useAsync: true);

        var length = (int)Math.Min(RecommendedHeaderLength, stream.Length);
        var buffer = new byte[length];
        var read = await stream.ReadAtLeastAsync(buffer, length, throwOnEndOfStream: false, cancellationToken)
            .ConfigureAwait(false);

        return Detect(buffer.AsSpan(0, read));
    }
}
