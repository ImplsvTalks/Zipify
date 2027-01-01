namespace Zipify.Core.Models;

/// <summary>
/// A saved set of archive-creation settings (e.g. "Backup: 7z ultra + AES-256 + split 2 GB").
/// Does NOT store a password — only the recipe. Serialized as JSON by a profile store.
/// </summary>
public sealed record ArchiveProfile
{
    public required string Name { get; init; }
    public ArchiveFormat Format { get; init; } = ArchiveFormat.SevenZip;
    public CompressionLevel Level { get; init; } = CompressionLevel.Normal;
    public EncryptionMethod Encryption { get; init; } = EncryptionMethod.None;
    public bool EncryptHeaders { get; init; }
    public bool Solid { get; init; }
    public long? VolumeSizeBytes { get; init; }

    /// <summary>Builds <see cref="CreateOptions"/> from this profile, attaching a password/comment.</summary>
    public CreateOptions ToCreateOptions(string? password = null, string? comment = null) => new()
    {
        Format = Format,
        Level = Level,
        Encryption = Encryption,
        Password = password,
        EncryptHeaders = EncryptHeaders,
        Solid = Solid,
        VolumeSizeBytes = VolumeSizeBytes,
        Comment = comment,
    };
}
