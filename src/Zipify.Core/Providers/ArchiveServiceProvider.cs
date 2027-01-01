using Zipify.Core.Abstractions;
using Zipify.Core.Detection;
using Zipify.Core.Models;

namespace Zipify.Core.Providers;

/// <summary>
/// Default <see cref="IArchiveServiceProvider"/>: keeps one <see cref="IArchiveService"/> per
/// format (keyed by its <c>Capabilities.Format</c>) and resolves the right one for a file by
/// signature detection. Registering a new format is a matter of adding a service here — callers
/// never change.
/// </summary>
public sealed class ArchiveServiceProvider : IArchiveServiceProvider
{
    private readonly IReadOnlyDictionary<ArchiveFormat, IArchiveService> _services;

    public ArchiveServiceProvider(IEnumerable<IArchiveService> services)
    {
        _services = services.ToDictionary(s => s.Capabilities.Format);
        SupportedFormats = _services.Values.Select(s => s.Capabilities).ToArray();
        CreatableFormats = _services.Values
            .Where(s => s.Capabilities.CanCreate)
            .Select(s => s.Capabilities.Format)
            .ToArray();
    }

    /// <summary>
    /// Builds the default provider. Reads go through SharpCompress for every format. ZIP and 7z
    /// creation go through the native 7z engine (for AES / header encryption / split volumes),
    /// except plain unencrypted single-volume ZIP, which stays on the pure-managed path.
    /// </summary>
    public static ArchiveServiceProvider CreateDefault()
    {
        var zipReader = new SharpCompressArchiveService(ArchiveFormat.Zip);
        var sevenZipReader = new SharpCompressArchiveService(ArchiveFormat.SevenZip);

        return new(new IArchiveService[]
        {
            new SevenZipArchiveService(ArchiveFormat.Zip, reader: zipReader, plainCreateDelegate: zipReader),
            new SevenZipArchiveService(ArchiveFormat.SevenZip, reader: sevenZipReader),
            new SharpCompressArchiveService(ArchiveFormat.Rar),
            new SharpCompressArchiveService(ArchiveFormat.Tar),
            new SharpCompressArchiveService(ArchiveFormat.GZip),
            new SharpCompressArchiveService(ArchiveFormat.BZip2),
            new SharpCompressArchiveService(ArchiveFormat.Xz),
        });
    }

    public IReadOnlyList<FormatCapabilities> SupportedFormats { get; }
    public IReadOnlyList<ArchiveFormat> CreatableFormats { get; }

    public IArchiveService GetService(ArchiveFormat format) =>
        _services.TryGetValue(format, out var service)
            ? service
            : throw new NotSupportedByFormatException(format, "no service is registered for this format");

    public async Task<IArchiveService?> ResolveForFileAsync(string archivePath, CancellationToken cancellationToken = default)
    {
        var format = await ArchiveFormatDetector.DetectAsync(archivePath, cancellationToken).ConfigureAwait(false);
        return format != ArchiveFormat.Unknown && _services.TryGetValue(format, out var service) ? service : null;
    }
}
