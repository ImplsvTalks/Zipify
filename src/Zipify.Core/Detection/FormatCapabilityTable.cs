using Zipify.Core.Models;

namespace Zipify.Core.Detection;

/// <summary>
/// The authoritative capability map for every <see cref="ArchiveFormat"/>. The UI and the
/// provider read from here, so a constraint such as "RAR can be read but never created" is
/// expressed exactly once, as data.
/// </summary>
public static class FormatCapabilityTable
{
    private static readonly EncryptionMethod[] None = [];
    private static readonly EncryptionMethod[] ZipEncryption = [EncryptionMethod.Aes256, EncryptionMethod.ZipCrypto];
    private static readonly EncryptionMethod[] SevenZipEncryption = [EncryptionMethod.Aes256];

    private static readonly IReadOnlyDictionary<ArchiveFormat, FormatCapabilities> Map =
        new Dictionary<ArchiveFormat, FormatCapabilities>
        {
            [ArchiveFormat.Zip] = new(
                ArchiveFormat.Zip, CanRead: true, CanCreate: true, CanUpdate: true,
                SupportedEncryption: ZipEncryption, SupportsSplitVolumes: true,
                SupportsPerEntryEncryption: true, SupportsEncryptedHeaders: false,
                IsSingleFileStream: false, CommonExtensions: [".zip"]),

            [ArchiveFormat.SevenZip] = new(
                ArchiveFormat.SevenZip, CanRead: true, CanCreate: true, CanUpdate: true,
                SupportedEncryption: SevenZipEncryption, SupportsSplitVolumes: true,
                SupportsPerEntryEncryption: true, SupportsEncryptedHeaders: true,
                IsSingleFileStream: false, CommonExtensions: [".7z"]),

            // RAR: EXTRACT ONLY. CanCreate is false by license — enforced here, not in callers.
            [ArchiveFormat.Rar] = new(
                ArchiveFormat.Rar, CanRead: true, CanCreate: false, CanUpdate: false,
                SupportedEncryption: None, SupportsSplitVolumes: false,
                SupportsPerEntryEncryption: false, SupportsEncryptedHeaders: false,
                IsSingleFileStream: false, CommonExtensions: [".rar"]),

            [ArchiveFormat.Tar] = new(
                ArchiveFormat.Tar, CanRead: true, CanCreate: true, CanUpdate: false,
                SupportedEncryption: None, SupportsSplitVolumes: false,
                SupportsPerEntryEncryption: false, SupportsEncryptedHeaders: false,
                IsSingleFileStream: false, CommonExtensions: [".tar"]),

            [ArchiveFormat.GZip] = new(
                ArchiveFormat.GZip, CanRead: true, CanCreate: true, CanUpdate: false,
                SupportedEncryption: None, SupportsSplitVolumes: false,
                SupportsPerEntryEncryption: false, SupportsEncryptedHeaders: false,
                IsSingleFileStream: true, CommonExtensions: [".gz", ".tgz"]),

            [ArchiveFormat.BZip2] = new(
                ArchiveFormat.BZip2, CanRead: true, CanCreate: false, CanUpdate: false,
                SupportedEncryption: None, SupportsSplitVolumes: false,
                SupportsPerEntryEncryption: false, SupportsEncryptedHeaders: false,
                IsSingleFileStream: true, CommonExtensions: [".bz2", ".tbz2"]),

            [ArchiveFormat.Xz] = new(
                ArchiveFormat.Xz, CanRead: true, CanCreate: false, CanUpdate: false,
                SupportedEncryption: None, SupportsSplitVolumes: false,
                SupportsPerEntryEncryption: false, SupportsEncryptedHeaders: false,
                IsSingleFileStream: true, CommonExtensions: [".xz", ".txz"]),

            [ArchiveFormat.Iso] = new(
                ArchiveFormat.Iso, CanRead: true, CanCreate: false, CanUpdate: false,
                SupportedEncryption: None, SupportsSplitVolumes: false,
                SupportsPerEntryEncryption: false, SupportsEncryptedHeaders: false,
                IsSingleFileStream: false, CommonExtensions: [".iso"]),
        };

    /// <summary>All known capability records.</summary>
    public static IReadOnlyList<FormatCapabilities> All { get; } = Map.Values.ToArray();

    /// <summary>Formats that can be created (used to build the "New archive" picker).</summary>
    public static IReadOnlyList<ArchiveFormat> CreatableFormats { get; } =
        Map.Values.Where(c => c.CanCreate).Select(c => c.Format).ToArray();

    /// <summary>Gets the capabilities for a format, or throws if the format is unknown.</summary>
    public static FormatCapabilities For(ArchiveFormat format) =>
        Map.TryGetValue(format, out var caps)
            ? caps
            : throw new ArgumentOutOfRangeException(nameof(format), format, "No capability record for this format.");

    public static bool TryGet(ArchiveFormat format, out FormatCapabilities capabilities) =>
        Map.TryGetValue(format, out capabilities!);
}
