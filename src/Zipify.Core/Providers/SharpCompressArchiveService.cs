using Zipify.Core.Abstractions;
using Zipify.Core.Detection;
using Zipify.Core.Models;
using Zipify.Core.Progress;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Readers;
using SharpCompress.Writers;

namespace Zipify.Core.Providers;

/// <summary>
/// An <see cref="IArchiveService"/> backed by SharpCompress. One instance is bound to a single
/// <see cref="ArchiveFormat"/> (so <see cref="Capabilities"/> is specific), but reading works for
/// any SharpCompress-supported container.
///
/// Scope of this implementation:
///  * READ (list/info/test/extract/open) for ZIP, 7z, RAR, TAR, GZip, BZip2, Xz — including
///    encrypted archives, via a supplied password.
///  * CREATE for ZIP, TAR, GZip WITHOUT encryption.
///
/// SharpCompress cannot WRITE encrypted archives, and cannot write 7z at all. Encrypted
/// creation and 7z creation are handled by the native 7z.dll-backed service instead; this
/// service refuses those requests with <see cref="NotSupportedByFormatException"/> so the
/// provider can route them correctly.
/// </summary>
public sealed class SharpCompressArchiveService : IArchiveService
{
    public SharpCompressArchiveService(ArchiveFormat format)
    {
        Capabilities = FormatCapabilityTable.For(format);
        Format = format;
    }

    public ArchiveFormat Format { get; }
    public FormatCapabilities Capabilities { get; }

    public async Task<bool> CanOpenAsync(string archivePath, CancellationToken cancellationToken = default)
    {
        var detected = await ArchiveFormatDetector.DetectAsync(archivePath, cancellationToken).ConfigureAwait(false);
        return detected == Format;
    }

    public Task<ArchiveInfo> GetInfoAsync(string archivePath, string? password = null, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            using var archive = OpenRead(archivePath, password);
            var entries = SafeEntries(archive, password, out var encrypted);

            return new ArchiveInfo(
                Path: archivePath,
                Format: Format,
                EntryCount: entries?.Count,
                TotalUncompressedSize: archive.TotalUncompressSize,
                TotalCompressedSize: archive.TotalSize,
                IsEncrypted: encrypted,
                HasEncryptedHeader: entries is null, // names unreadable without a password
                IsSolid: archive.IsSolid,
                IsMultiVolume: archive.Type == ArchiveType.Rar && CountVolumes(archive) > 1,
                VolumeCount: CountVolumes(archive),
                Comment: null);
        }, cancellationToken);

    public Task<IReadOnlyList<ArchiveEntry>> ListAsync(string archivePath, string? password = null, CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<ArchiveEntry>>(() =>
        {
            using var archive = OpenRead(archivePath, password);
            try
            {
                return archive.Entries.Select(Map).ToList();
            }
            catch (Exception ex) when (IsCryptoFailure(ex))
            {
                throw new InvalidPasswordException(password is not null);
            }
        }, cancellationToken);

    public Task<Stream> OpenEntryAsync(string archivePath, string entryPath, string? password = null, CancellationToken cancellationToken = default) =>
        Task.Run<Stream>(() =>
        {
            // The archive must outlive the returned stream, so hand ownership to the caller.
            var archive = OpenRead(archivePath, password);
            try
            {
                var entry = archive.Entries.FirstOrDefault(e => NormalizeKey(e.Key) == NormalizeKey(entryPath) && !e.IsDirectory)
                    ?? throw new ArchiveException($"Entry not found in archive: {entryPath}");
                Stream inner;
                try
                {
                    // For AES ZIP the password verifier is checked here, so a wrong password
                    // surfaces as InvalidPasswordException rather than a raw crypto exception.
                    inner = entry.OpenEntryStream();
                }
                catch (Exception ex) when (IsCryptoFailure(ex))
                {
                    throw new InvalidPasswordException(password is not null);
                }
                return new OwningStream(inner, archive);
            }
            catch
            {
                archive.Dispose();
                throw;
            }
        }, cancellationToken);

    public Task ExtractAsync(
        string archivePath,
        ExtractOptions options,
        IConflictResolver? conflictResolver = null,
        IProgress<ArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        Task.Run(async () =>
        {
            using var archive = OpenRead(archivePath, options.Password);

            var baseDir = options.ExtractToArchiveNamedFolder
                ? Path.Combine(options.DestinationDirectory, Path.GetFileNameWithoutExtension(archivePath))
                : options.DestinationDirectory;
            var baseFull = Path.GetFullPath(baseDir);

            var selected = options.EntryPaths is null
                ? null
                : new HashSet<string>(options.EntryPaths.Select(NormalizeKey), StringComparer.OrdinalIgnoreCase);

            var files = archive.Entries
                .Where(e => !e.IsDirectory && (selected is null || selected.Contains(NormalizeKey(e.Key))))
                .ToList();

            long totalBytes = files.Sum(e => Math.Max(0, e.Size));
            long doneBytes = 0;
            var meter = new ThroughputMeter();
            var index = 0;

            foreach (var entry in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                index++;

                var relative = options.FlattenPaths ? Path.GetFileName(NormalizeKey(entry.Key)) : NormalizeKey(entry.Key);
                var targetPath = Path.GetFullPath(Path.Combine(baseFull, relative));

                // Zip-slip guard: never let an entry escape the destination directory.
                if (!targetPath.StartsWith(baseFull, StringComparison.OrdinalIgnoreCase))
                    throw new ArchiveException($"Entry '{entry.Key}' resolves outside the destination directory and was blocked.");

                if (File.Exists(targetPath))
                {
                    var decision = await ResolveConflictAsync(entry, targetPath, options.OverwritePolicy, conflictResolver, cancellationToken).ConfigureAwait(false);
                    if (decision == ConflictResolution.Skip)
                    {
                        doneBytes += Math.Max(0, entry.Size);
                        continue;
                    }
                    if (decision == ConflictResolution.KeepBoth)
                        targetPath = MakeUniquePath(targetPath);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);

                var entryStart = doneBytes;
                try
                {
                    await using var output = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None);
                    using var entryStream = entry.OpenEntryStream();
                    await using var counting = new CountingStream(output, written =>
                    {
                        var cumulative = entryStart + written;
                        var speed = meter.Update(cumulative);
                        progress?.Report(new ArchiveProgress(
                            ArchiveOperation.Extract, entry.Key, index, files.Count,
                            cumulative, totalBytes, speed, meter.Elapsed,
                            meter.EstimateRemaining(totalBytes - cumulative)));
                    }, leaveOpen: true);
                    await entryStream.CopyToAsync(counting, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (IsCryptoFailure(ex))
                {
                    throw new InvalidPasswordException(options.Password is not null);
                }

                doneBytes = entryStart + Math.Max(0, entry.Size);

                if (options.RestoreTimestamps && entry.LastModifiedTime is { } mod)
                    try { File.SetLastWriteTime(targetPath, mod); } catch (IOException) { /* best effort */ }
            }
        }, cancellationToken);

    public Task<TestResult> TestAsync(
        string archivePath,
        string? password = null,
        IProgress<ArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        Task.Run<TestResult>(() =>
        {
            using var archive = OpenRead(archivePath, password);
            var files = archive.Entries.Where(e => !e.IsDirectory).ToList();
            var failed = new List<string>();
            long totalBytes = files.Sum(e => Math.Max(0, e.Size));
            long doneBytes = 0;
            var meter = new ThroughputMeter();
            var index = 0;

            foreach (var entry in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                index++;
                var entryStart = doneBytes;
                try
                {
                    using var entryStream = entry.OpenEntryStream();
                    using var sink = new CountingStream(Stream.Null, written =>
                    {
                        var cumulative = entryStart + written;
                        var speed = meter.Update(cumulative);
                        progress?.Report(new ArchiveProgress(
                            ArchiveOperation.Test, entry.Key, index, files.Count,
                            cumulative, totalBytes, speed, meter.Elapsed,
                            meter.EstimateRemaining(totalBytes - cumulative)));
                    }, leaveOpen: true);
                    entryStream.CopyTo(sink);
                }
                catch (Exception ex) when (IsCryptoFailure(ex))
                {
                    throw new InvalidPasswordException(password is not null);
                }
                catch
                {
                    failed.Add(NormalizeKey(entry.Key));
                }
                doneBytes = entryStart + Math.Max(0, entry.Size);
            }

            var ok = failed.Count == 0;
            return new TestResult(ok, files.Count, failed,
                ok ? $"OK — {files.Count} entr{(files.Count == 1 ? "y" : "ies")} verified."
                   : $"FAILED — {failed.Count} of {files.Count} entries did not verify.");
        }, cancellationToken);

    public Task CreateAsync(
        string archivePath,
        IReadOnlyCollection<SourceItem> items,
        CreateOptions options,
        IProgress<ArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            if (!Capabilities.CanCreate)
                throw new NotSupportedByFormatException(Format, "creating archives");
            if (options.Format != Format)
                throw new ArchiveException($"This service creates {Format}, but options requested {options.Format}.");
            if (options.Encryption != EncryptionMethod.None || options.Password is not null)
                throw new NotSupportedByFormatException(Format, "encrypted creation (handled by the 7z engine)");
            if (options.VolumeSizeBytes is not null)
                throw new NotSupportedByFormatException(Format, "split volumes (handled by the 7z engine)");

            var plannedFiles = SourceFileEnumerator.Enumerate(items).ToList();
            if (Format == ArchiveFormat.GZip && plannedFiles.Count != 1)
                throw new NotSupportedByFormatException(Format, "multiple entries (GZip wraps exactly one file; use .tar.gz for many)");

            long totalBytes = plannedFiles.Sum(f => f.Size);
            long doneBytes = 0;
            var meter = new ThroughputMeter();
            var index = 0;

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(archivePath))!);

            using var output = new FileStream(archivePath, FileMode.Create, FileAccess.Write, FileShare.None);
            using var writer = WriterFactory.Open(output, MapArchiveType(Format), MakeWriterOptions(options));

            foreach (var file in plannedFiles)
            {
                cancellationToken.ThrowIfCancellationRequested();
                index++;
                var entryStart = doneBytes;

                using var source = new FileStream(file.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var counting = new CountingStream(source, read =>
                {
                    var cumulative = entryStart + read;
                    var speed = meter.Update(cumulative);
                    progress?.Report(new ArchiveProgress(
                        ArchiveOperation.Create, file.EntryKey, index, plannedFiles.Count,
                        cumulative, totalBytes, speed, meter.Elapsed,
                        meter.EstimateRemaining(totalBytes - cumulative)));
                }, leaveOpen: true);

                writer.Write(file.EntryKey, counting, File.GetLastWriteTime(file.FullPath));
                doneBytes = entryStart + file.Size;
            }
        }, cancellationToken);

    // ---- helpers ------------------------------------------------------------

    private IArchive OpenRead(string path, string? password)
    {
        var options = new ReaderOptions { Password = password, LeaveStreamOpen = false };
        try
        {
            return ArchiveFactory.Open(path, options);
        }
        catch (Exception ex) when (IsCryptoFailure(ex))
        {
            throw new InvalidPasswordException(password is not null);
        }
    }

    private static IReadOnlyList<ArchiveEntry>? SafeEntries(IArchive archive, string? password, out bool encrypted)
    {
        encrypted = false;
        try
        {
            var list = archive.Entries.Select(Map).ToList();
            encrypted = list.Any(e => e.IsEncrypted);
            return list;
        }
        catch (Exception ex) when (IsCryptoFailure(ex))
        {
            encrypted = true;
            return null; // header encrypted; names need a password
        }
    }

    private static int CountVolumes(IArchive archive)
    {
        try { return Math.Max(1, archive.Volumes.Count()); }
        catch { return 1; }
    }

    private static ArchiveEntry Map(IArchiveEntry e) => new(
        Path: NormalizeKey(e.Key),
        IsDirectory: e.IsDirectory,
        UncompressedSize: e.Size,
        CompressedSize: e.CompressedSize,
        LastModified: e.LastModifiedTime is { } t ? new DateTimeOffset(t) : null,
        IsEncrypted: e.IsEncrypted,
        Crc32: TryGet(() => unchecked((uint?)e.Crc)),
        // Some formats (e.g. TAR) do not implement Attrib and throw when it is read.
        Attributes: TryGet(() => e.Attrib is { } a ? (FileAttributes?)a : null));

    private static T? TryGet<T>(Func<T?> get)
    {
        try { return get(); }
        catch (NotImplementedException) { return default; }
    }

    private static string NormalizeKey(string? key) =>
        (key ?? string.Empty).Replace('\\', '/').TrimStart('/');

    private static async ValueTask<ConflictResolution> ResolveConflictAsync(
        IArchiveEntry entry, string existingPath, OverwritePolicy policy,
        IConflictResolver? resolver, CancellationToken ct) => policy switch
    {
        OverwritePolicy.Overwrite => ConflictResolution.Overwrite,
        OverwritePolicy.Skip => ConflictResolution.Skip,
        OverwritePolicy.KeepBoth => ConflictResolution.KeepBoth,
        OverwritePolicy.OverwriteIfNewer =>
            entry.LastModifiedTime is { } m && m > File.GetLastWriteTime(existingPath)
                ? ConflictResolution.Overwrite : ConflictResolution.Skip,
        _ => resolver is not null
            ? await resolver.ResolveAsync(Map(entry), existingPath, ct).ConfigureAwait(false)
            : throw new ArchiveException("A file already exists and OverwritePolicy is Ask, but no conflict resolver was provided."),
    };

    private static string MakeUniquePath(string path)
    {
        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (var i = 1; ; i++)
        {
            var candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate)) return candidate;
        }
    }

    private static ArchiveType MapArchiveType(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Zip => ArchiveType.Zip,
        ArchiveFormat.Tar => ArchiveType.Tar,
        ArchiveFormat.GZip => ArchiveType.GZip,
        _ => throw new NotSupportedByFormatException(format, "creating archives with the SharpCompress engine"),
    };

    private WriterOptions MakeWriterOptions(CreateOptions options)
    {
        var (type, level) = Format switch
        {
            ArchiveFormat.Zip => (options.Level == CompressionLevel.Store ? CompressionType.None : CompressionType.Deflate, MapDeflateLevel(options.Level)),
            ArchiveFormat.Tar => (CompressionType.None, 0),
            ArchiveFormat.GZip => (CompressionType.GZip, MapDeflateLevel(options.Level)),
            _ => throw new NotSupportedByFormatException(Format, "creating archives"),
        };
        return new WriterOptions(type, level) { LeaveStreamOpen = true };
    }

    // Map our abstract level onto a Deflate level (0..9).
    private static int MapDeflateLevel(CompressionLevel level) => level switch
    {
        CompressionLevel.Store => 0,
        CompressionLevel.Fastest => 1,
        CompressionLevel.Fast => 3,
        CompressionLevel.Normal => 6,
        CompressionLevel.Maximum => 8,
        CompressionLevel.Ultra => 9,
        _ => 6,
    };

    private static bool IsCryptoFailure(Exception ex) =>
        ex is System.Security.Cryptography.CryptographicException
        || ex is SharpCompress.Common.CryptographicException
        || (ex is InvalidFormatException && ex.Message.Contains("password", StringComparison.OrdinalIgnoreCase))
        || ex.GetType().Name.Contains("Crypto", StringComparison.OrdinalIgnoreCase);
}
