using Zipify.Core.Models;

namespace Zipify.Recovery.Gpu;

/// <summary>
/// Paths (or bare command names resolved on PATH) of the user-supplied external tools GPU
/// recovery shells out to. Zipify does NOT bundle any of these — the user must install
/// hashcat and the John-the-Ripper "jumbo" *2john extractors themselves.
/// </summary>
public sealed record GpuToolPaths
{
    /// <summary>hashcat executable. Default resolves <c>hashcat</c> on PATH.</summary>
    public string Hashcat { get; init; } = "hashcat";

    /// <summary>zip2john executable. Default resolves <c>zip2john</c> on PATH.</summary>
    public string Zip2John { get; init; } = "zip2john";

    /// <summary>7z2john executable/script. Default resolves <c>7z2john</c> on PATH.</summary>
    public string SevenZip2John { get; init; } = "7z2john";

    /// <summary>The configured John extractor for a given format.</summary>
    public string JohnToolFor(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Zip => Zip2John,
        ArchiveFormat.SevenZip => SevenZip2John,
        _ => throw new NotSupportedException($"GPU recovery supports ZIP and 7z only, not {format}."),
    };
}
