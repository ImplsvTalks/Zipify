namespace Zipify.Core.Providers;

/// <summary>
/// Best-effort secure deletion: overwrites a file's bytes before unlinking it, so a casual
/// undelete tool cannot recover the contents.
///
/// <para><b>Honest limitation.</b> On modern storage this CANNOT guarantee the data is gone.
/// SSDs with wear-levelling, copy-on-write filesystems (ReFS, APFS, btrfs), journaling, shadow
/// copies, and RAID can all keep the original bytes in blocks this overwrite never touches. For
/// a hard guarantee on an SSD, use full-disk encryption from the start or the drive's secure-erase
/// command. Treat this as "defeats ordinary recovery", not "forensically unrecoverable".</para>
/// </summary>
public static class SecureDelete
{
    private const int BufferSize = 1 << 20; // 1 MiB

    /// <summary>
    /// Overwrites the file with <paramref name="passes"/> passes (random bytes, with the final
    /// pass zeros), flushes to disk, truncates, then deletes it. A read-only attribute is cleared
    /// first. Reports progress across all passes. Honours cancellation between buffers.
    /// </summary>
    public static async Task ShredFileAsync(
        string path,
        int passes = 3,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (passes < 1) passes = 1;

        var info = new FileInfo(path);
        if (!info.Exists) throw new FileNotFoundException("File to shred was not found.", path);

        if (info.Attributes.HasFlag(FileAttributes.ReadOnly))
            File.SetAttributes(path, info.Attributes & ~FileAttributes.ReadOnly);

        var length = info.Length;

        await using (var stream = new FileStream(
            path, FileMode.Open, FileAccess.Write, FileShare.None,
            BufferSize, FileOptions.WriteThrough))
        {
            var buffer = new byte[BufferSize];
            var totalWork = (double)Math.Max(1, length) * passes;
            double done = 0;

            for (var pass = 0; pass < passes; pass++)
            {
                var zeroPass = pass == passes - 1; // final pass zeros, so the file ends all-zero
                stream.Position = 0;
                var remaining = length;
                while (remaining > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    var chunk = (int)Math.Min(BufferSize, remaining);
                    if (zeroPass) Array.Clear(buffer, 0, chunk);
                    else Random.Shared.NextBytes(buffer.AsSpan(0, chunk));

                    await stream.WriteAsync(buffer.AsMemory(0, chunk), ct);
                    remaining -= chunk;
                    done += chunk;
                    progress?.Report(Math.Min(1.0, done / totalWork));
                }
                await stream.FlushAsync(ct);
            }

            // Truncate so the directory entry no longer advertises the original size.
            stream.SetLength(0);
            await stream.FlushAsync(ct);
        }

        File.Delete(path);
        progress?.Report(1.0);
    }
}
