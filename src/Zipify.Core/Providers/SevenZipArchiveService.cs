using Zipify.Core.Abstractions;
using Zipify.Core.Detection;
using Zipify.Core.Models;
using Zipify.Core.Progress;
using SharpSevenZip;

namespace Zipify.Core.Providers;

/// <summary>
/// Create-capable service backed by the native 7-Zip library (7z.dll via SharpSevenZip). It
/// provides the operations SharpCompress cannot: 7z creation (AES-256, optional header
/// encryption), AES ZIP creation, and split volumes.
///
/// All READ operations (list/info/test/extract/open) are delegated to a SharpCompress-backed
/// reader, so this type only owns creation. For plain (unencrypted, single-volume) output it can
/// optionally delegate to a pure-managed creator to avoid touching native code on the common path.
/// </summary>
public sealed class SevenZipArchiveService : IArchiveService
{
    private readonly IArchiveService _reader;
    private readonly IArchiveService? _plainCreateDelegate;

    public SevenZipArchiveService(ArchiveFormat format, IArchiveService reader, IArchiveService? plainCreateDelegate = null)
    {
        Format = format;
        Capabilities = FormatCapabilityTable.For(format);
        _reader = reader;
        _plainCreateDelegate = plainCreateDelegate;
    }

    public ArchiveFormat Format { get; }
    public FormatCapabilities Capabilities { get; }

    // ---- reads: delegate to the SharpCompress reader ------------------------
    public Task<bool> CanOpenAsync(string p, CancellationToken ct = default) => _reader.CanOpenAsync(p, ct);
    public Task<ArchiveInfo> GetInfoAsync(string p, string? pw = null, CancellationToken ct = default) => _reader.GetInfoAsync(p, pw, ct);
    public Task<IReadOnlyList<ArchiveEntry>> ListAsync(string p, string? pw = null, CancellationToken ct = default) => _reader.ListAsync(p, pw, ct);
    public Task<Stream> OpenEntryAsync(string p, string e, string? pw = null, CancellationToken ct = default) => _reader.OpenEntryAsync(p, e, pw, ct);
    public Task ExtractAsync(string p, ExtractOptions o, IConflictResolver? r = null, IProgress<ArchiveProgress>? pr = null, CancellationToken ct = default) => _reader.ExtractAsync(p, o, r, pr, ct);
    public Task<TestResult> TestAsync(string p, string? pw = null, IProgress<ArchiveProgress>? pr = null, CancellationToken ct = default) => _reader.TestAsync(p, pw, pr, ct);

    // ---- create: native 7z.dll ---------------------------------------------
    public Task CreateAsync(
        string archivePath,
        IReadOnlyCollection<SourceItem> items,
        CreateOptions options,
        IProgress<ArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!Capabilities.CanCreate)
            throw new NotSupportedByFormatException(Format, "creating archives");
        if (options.Format != Format)
            throw new ArchiveException($"This service creates {Format}, but options requested {options.Format}.");
        if (options.Encryption != EncryptionMethod.None && !Capabilities.SupportedEncryption.Contains(options.Encryption))
            throw new NotSupportedByFormatException(Format, $"encryption method {options.Encryption}");
        if ((options.Password is null) != (options.Encryption == EncryptionMethod.None))
            throw new ArchiveException("Password and encryption method must be set together (or both left unset).");

        var plain = options.Encryption == EncryptionMethod.None && options.VolumeSizeBytes is null;
        if (plain && _plainCreateDelegate is not null)
            return _plainCreateDelegate.CreateAsync(archivePath, items, options, progress, cancellationToken);

        return Task.Run(() => CreateNative(archivePath, items, options, progress, cancellationToken), cancellationToken);
    }

    private void CreateNative(
        string archivePath,
        IReadOnlyCollection<SourceItem> items,
        CreateOptions options,
        IProgress<ArchiveProgress>? progress,
        CancellationToken cancellationToken)
    {
        SevenZipNativeLibrary.EnsureLoaded();
        cancellationToken.ThrowIfCancellationRequested();

        var planned = SourceFileEnumerator.Enumerate(items).ToList();
        if (planned.Count == 0)
            throw new ArchiveException("No files to add to the archive.");

        var dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var f in planned)
            dictionary[f.EntryKey] = f.FullPath;

        long totalBytes = planned.Sum(f => f.Size);
        var meter = new ThroughputMeter();
        var currentFile = planned[0].EntryKey;

        var compressor = new SharpSevenZipCompressor
        {
            ArchiveFormat = MapOutFormat(Format),
            CompressionLevel = MapLevel(options.Level),
            CompressionMode = CompressionMode.Create,
            DirectoryStructure = true,
            IncludeEmptyDirectories = true,
            EncryptHeaders = Format == ArchiveFormat.SevenZip && options.EncryptHeaders,
        };

        if (Format == ArchiveFormat.Zip && options.Encryption != EncryptionMethod.None)
            compressor.ZipEncryptionMethod = MapZipEncryption(options.Encryption);

        if (options.VolumeSizeBytes is { } vol && vol > 0)
            compressor.VolumeSize = vol;

        compressor.FileCompressionStarted += (_, e) =>
        {
            currentFile = e.FileName;
            if (cancellationToken.IsCancellationRequested) e.Cancel = true;
        };
        compressor.Compressing += (_, e) =>
        {
            var processed = (long)(e.PercentDone / 100.0 * totalBytes);
            var speed = meter.Update(processed);
            progress?.Report(new ArchiveProgress(
                ArchiveOperation.Create, currentFile, 0, planned.Count,
                processed, totalBytes, speed, meter.Elapsed,
                meter.EstimateRemaining(totalBytes - processed)));
        };

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(archivePath))!);

        try
        {
            compressor.CompressFileDictionary(dictionary, archivePath, options.Password ?? string.Empty);
        }
        catch (Exception ex) when (ex is not OperationCanceledException && ex is not ArchiveException)
        {
            throw new ArchiveException($"Native 7-Zip creation failed: {ex.Message}", ex);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private static OutArchiveFormat MapOutFormat(ArchiveFormat format) => format switch
    {
        ArchiveFormat.SevenZip => OutArchiveFormat.SevenZip,
        ArchiveFormat.Zip => OutArchiveFormat.Zip,
        _ => throw new NotSupportedByFormatException(format, "native creation"),
    };

    private static SharpSevenZip.CompressionLevel MapLevel(Models.CompressionLevel level) => level switch
    {
        Models.CompressionLevel.Store => SharpSevenZip.CompressionLevel.None,
        Models.CompressionLevel.Fastest => SharpSevenZip.CompressionLevel.Fast,
        Models.CompressionLevel.Fast => SharpSevenZip.CompressionLevel.Low,
        Models.CompressionLevel.Normal => SharpSevenZip.CompressionLevel.Normal,
        Models.CompressionLevel.Maximum => SharpSevenZip.CompressionLevel.High,
        Models.CompressionLevel.Ultra => SharpSevenZip.CompressionLevel.Ultra,
        _ => SharpSevenZip.CompressionLevel.Normal,
    };

    private static ZipEncryptionMethod MapZipEncryption(EncryptionMethod method) => method switch
    {
        EncryptionMethod.Aes256 => ZipEncryptionMethod.Aes256,
        EncryptionMethod.ZipCrypto => ZipEncryptionMethod.ZipCrypto,
        _ => ZipEncryptionMethod.Aes256,
    };
}
