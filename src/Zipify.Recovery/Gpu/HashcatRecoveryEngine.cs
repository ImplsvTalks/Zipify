using Zipify.Core.Detection;
using Zipify.Core.Models;
using Zipify.Core.Providers;

namespace Zipify.Recovery.Gpu;

/// <summary>Outcome of a GPU recovery run.</summary>
/// <param name="Found">True if hashcat recovered the password.</param>
/// <param name="Password">The recovered password, or null if not found.</param>
/// <param name="Mode">The hashcat mode that was used.</param>
/// <param name="Diagnostics">Combined hashcat stdout/stderr, for display on failure.</param>
public sealed record GpuRecoveryResult(bool Found, string? Password, int Mode, string Diagnostics);

/// <summary>
/// Orchestrates offline GPU-accelerated recovery of the user's OWN archive by delegating to
/// user-supplied external tools: a John "*2john" extractor pulls the hash out of the archive,
/// then hashcat runs the attack on it. This performs NO decryption and NO network calls — it
/// only guesses, exactly like Zipify's built-in CPU engine, but hands the guessing to the GPU.
///
/// None of hashcat/zip2john/7z2john is bundled; the user must install them. A real GPU crack
/// cannot be verified on a machine without a discrete GPU and these tools present.
/// </summary>
public sealed class HashcatRecoveryEngine(IProcessRunner runner)
{
    private readonly IProcessRunner _runner = runner;

    /// <summary>Detects the archive format from its signature, then runs <see cref="RunAsync"/>.</summary>
    public async Task<GpuRecoveryResult> RunForFileAsync(string archivePath, HashcatAttack attack, GpuToolPaths tools, CancellationToken ct = default)
    {
        var format = await ArchiveFormatDetector.DetectAsync(archivePath, ct);
        return await RunAsync(format, archivePath, attack, tools, ct);
    }

    /// <summary>
    /// Extracts the hash, runs hashcat against it, and returns the recovered password if any.
    /// </summary>
    public async Task<GpuRecoveryResult> RunAsync(ArchiveFormat format, string archivePath, HashcatAttack attack, GpuToolPaths tools, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(attack);
        ArgumentNullException.ThrowIfNull(tools);
        if (!HashcatSupport.IsSupported(format))
            throw new NotSupportedException($"GPU recovery supports ZIP and 7z only, not {format}.");

        var mode = HashcatSupport.ModeFor(format);
        var extractor = new ArchiveHashExtractor(_runner);
        var hash = await extractor.ExtractAsync(format, tools.JohnToolFor(format), archivePath, ct);

        var work = Directory.CreateTempSubdirectory("zipify_gpu_");
        try
        {
            var hashFile = Path.Combine(work.FullName, "hash.txt");
            var outFile = Path.Combine(work.FullName, "cracked.txt");
            await File.WriteAllTextAsync(hashFile, hash, ct);

            var args = HashcatCommandBuilder.Build(mode, attack, hashFile, outFile);
            var result = await _runner.RunAsync(tools.Hashcat, args, ct);

            var password = await ReadCrackedAsync(outFile, ct);
            var diagnostics = (result.StdOut + "\n" + result.StdErr).Trim();
            return new GpuRecoveryResult(password is not null, password, mode, diagnostics);
        }
        finally
        {
            try { work.Delete(recursive: true); } catch { /* best-effort cleanup */ }
        }
    }

    /// <summary>Reads the cracked password from hashcat's outfile (format 2 = plaintext only).</summary>
    private static async Task<string?> ReadCrackedAsync(string outFile, CancellationToken ct)
    {
        if (!File.Exists(outFile)) return null;
        var text = await File.ReadAllTextAsync(outFile, ct);
        // Only trailing line terminators are stripped; a password may legitimately contain spaces.
        var password = text.TrimEnd('\n', '\r');
        return password.Length == 0 ? null : password;
    }
}
