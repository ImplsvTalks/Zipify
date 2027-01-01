using System.Security.Cryptography;

namespace Zipify.Core.Providers;

/// <summary>Hash algorithms Zipify can compute and verify.</summary>
public enum HashAlgorithmKind
{
    Md5,
    Sha1,
    Sha256,
    Sha512,
}

/// <summary>
/// Streaming file/stream hashing and verification. Reads in bounded buffers so a multi-gigabyte
/// file never loads into memory, reports progress, and honours cancellation. Pure and offline.
/// </summary>
public static class FileHasher
{
    private const int BufferSize = 1 << 20; // 1 MiB

    private static HashAlgorithm Create(HashAlgorithmKind kind) => kind switch
    {
        HashAlgorithmKind.Md5 => MD5.Create(),
        HashAlgorithmKind.Sha1 => SHA1.Create(),
        HashAlgorithmKind.Sha256 => SHA256.Create(),
        HashAlgorithmKind.Sha512 => SHA512.Create(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown hash algorithm."),
    };

    /// <summary>Computes the hash of a file, returning a lowercase hex string.</summary>
    /// <param name="path">Path of the file to hash.</param>
    /// <param name="kind">Hash algorithm to use.</param>
    /// <param name="progress">Optional fraction-complete reporter (0.0–1.0).</param>
    /// <param name="ct">Cancellation token.</param>
    public static async Task<string> HashFileAsync(
        string path,
        HashAlgorithmKind kind,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read,
            BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);

        var total = stream.CanSeek ? stream.Length : 0L;
        return await HashStreamAsync(stream, kind, total, progress, ct);
    }

    /// <summary>Computes the hash of a stream, returning a lowercase hex string.</summary>
    /// <param name="stream">Source stream, read to its end from the current position.</param>
    /// <param name="kind">Hash algorithm to use.</param>
    /// <param name="totalLength">Total bytes if known (for progress), else 0.</param>
    /// <param name="progress">Optional fraction-complete reporter (0.0–1.0).</param>
    /// <param name="ct">Cancellation token.</param>
    public static async Task<string> HashStreamAsync(
        Stream stream,
        HashAlgorithmKind kind,
        long totalLength = 0,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        using var algo = Create(kind);
        var buffer = new byte[BufferSize];
        long read = 0;
        int n;
        while ((n = await stream.ReadAsync(buffer, ct)) > 0)
        {
            algo.TransformBlock(buffer, 0, n, null, 0);
            read += n;
            if (totalLength > 0)
                progress?.Report(Math.Min(1.0, (double)read / totalLength));
        }
        algo.TransformFinalBlock(buffer, 0, 0);
        progress?.Report(1.0);
        return Convert.ToHexStringLower(algo.Hash!);
    }

    /// <summary>
    /// Verifies a file against an expected hex digest. Whitespace and case are ignored, and a
    /// digest may carry a leading algorithm label (e.g. "sha256:ABC…"). Comparison is
    /// length-constant to avoid leaking timing, though that matters little for file hashes.
    /// </summary>
    public static async Task<bool> VerifyFileAsync(
        string path,
        HashAlgorithmKind kind,
        string expectedHex,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        var expected = Normalize(expectedHex);
        var actual = await HashFileAsync(path, kind, progress, ct);
        return FixedTimeEquals(expected, actual);
    }

    private static string Normalize(string digest)
    {
        var s = digest.Trim();
        var colon = s.IndexOf(':');
        if (colon >= 0) s = s[(colon + 1)..];
        return s.Replace(" ", "").Replace("\t", "").ToLowerInvariant();
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        var diff = 0;
        for (var i = 0; i < a.Length; i++)
            diff |= a[i] ^ b[i];
        return diff == 0;
    }
}
