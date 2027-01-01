using Zipify.Core.Models;

namespace Zipify.Recovery.Gpu;

/// <summary>
/// Maps archive formats to the hashcat hash-mode and the John-the-Ripper "*2john" extractor
/// used to pull a crackable hash out of the archive. Only the two formats that carry a
/// GPU-attackable AES key schedule are supported: WinZip-AES ZIP and 7-Zip.
/// </summary>
public static class HashcatSupport
{
    /// <summary>True if GPU recovery can target this format at all.</summary>
    public static bool IsSupported(ArchiveFormat format) => format is ArchiveFormat.Zip or ArchiveFormat.SevenZip;

    /// <summary>The hashcat <c>-m</c> mode: 13600 = WinZip-AES ZIP, 11600 = 7-Zip.</summary>
    public static int ModeFor(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Zip => 13600,
        ArchiveFormat.SevenZip => 11600,
        _ => throw new NotSupportedException($"GPU recovery supports ZIP and 7z only, not {format}."),
    };

    /// <summary>The default John extractor tool name for this format (resolved on PATH unless overridden).</summary>
    public static string DefaultJohnTool(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Zip => "zip2john",
        ArchiveFormat.SevenZip => "7z2john",
        _ => throw new NotSupportedException($"GPU recovery supports ZIP and 7z only, not {format}."),
    };

    /// <summary>The marker that begins the extracted hash token for this format.</summary>
    public static string HashMarker(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Zip => "$zip2$",
        ArchiveFormat.SevenZip => "$7z$",
        _ => throw new NotSupportedException($"GPU recovery supports ZIP and 7z only, not {format}."),
    };
}
