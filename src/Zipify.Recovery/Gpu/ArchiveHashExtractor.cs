using Zipify.Core.Models;
using Zipify.Core.Providers;

namespace Zipify.Recovery.Gpu;

/// <summary>
/// Delegates hash extraction to the canonical John-the-Ripper "jumbo" extractors
/// (zip2john / 7z2john), then isolates the single hash token from their output. Zipify
/// does not reimplement these parsers — correctness of the <c>$zip2$</c>/<c>$7z$</c> format
/// is deferred to the upstream tools the user supplies.
/// </summary>
public sealed class ArchiveHashExtractor(IProcessRunner runner)
{
    private readonly IProcessRunner _runner = runner;

    /// <summary>
    /// Runs the format's *2john extractor on <paramref name="archivePath"/> and returns the hash
    /// token (from the format marker to end of line). Throws if the tool produced no recognizable hash.
    /// </summary>
    public async Task<string> ExtractAsync(ArchiveFormat format, string johnToolPath, string archivePath, CancellationToken ct = default)
    {
        if (!HashcatSupport.IsSupported(format))
            throw new NotSupportedException($"GPU recovery supports ZIP and 7z only, not {format}.");

        var marker = HashcatSupport.HashMarker(format);
        var result = await _runner.RunAsync(johnToolPath, [archivePath], ct);

        var hash = FindHash(result.StdOut, marker) ?? FindHash(result.StdErr, marker);
        if (hash is null)
        {
            var toolName = Path.GetFileName(johnToolPath);
            var diag = Truncate((result.StdOut + "\n" + result.StdErr).Trim());
            throw new InvalidOperationException(
                $"{toolName} did not produce a {marker} hash (exit {result.ExitCode}). " +
                $"Make sure {toolName} is installed and on PATH. Output: {diag}");
        }
        return hash;
    }

    /// <summary>
    /// Extracts the hash token from a line like <c>name:$zip2$...$/zip2$</c>. The archive path on
    /// the left can itself contain ':' (e.g. a drive letter), so we locate the marker rather than
    /// splitting on the first colon.
    /// </summary>
    public static string? FindHash(string text, string marker)
    {
        if (string.IsNullOrEmpty(text)) return null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var i = line.IndexOf(marker, StringComparison.Ordinal);
            if (i >= 0)
            {
                var token = line[i..].Trim();
                if (token.Length > marker.Length) return token;
            }
        }
        return null;
    }

    private static string Truncate(string s, int max = 400) => s.Length <= max ? s : s[..max] + "…";
}
