using System.Security.Cryptography;
using Zipify.Core.Models;
using SharpSevenZip;
using SharpSevenZip.Exceptions;

namespace Zipify.Core.Providers;

/// <summary>
/// Reliable password check via the native 7-Zip engine. Unlike a managed reader that may only
/// consult a format's cheap pre-check (e.g. the 2-byte WinZip-AES password verification value,
/// which false-accepts ~1 in 65,536 wrong passwords), native extraction validates the CRC/HMAC of
/// the decrypted data and raises an error on any mismatch — so it does not false-accept.
///
/// Used by the recovery verifier for the formats the native engine reads (ZIP, 7z, RAR).
/// </summary>
public static class SevenZipPasswordChecker
{
    public static bool IsNativeSupported(ArchiveFormat format) =>
        format is ArchiveFormat.Zip or ArchiveFormat.SevenZip or ArchiveFormat.Rar;

    /// <summary>
    /// Returns true only if <paramref name="password"/> genuinely decrypts the archive. When an
    /// <paramref name="entryName"/> is given, only that (smallest) entry is extracted and its CRC
    /// validated; otherwise every entry is checked (also the right path for header-encrypted 7z).
    /// </summary>
    public static bool TryPassword(string archivePath, string password, string? entryName = null)
    {
        SevenZipNativeLibrary.EnsureLoaded();
        try
        {
            using var extractor = new SharpSevenZipExtractor(archivePath, password);

            if (entryName is not null)
            {
                try
                {
                    // Extracting the entry runs the CRC/HMAC check; a wrong password (or a 2-byte
                    // false positive) throws rather than silently yielding garbage.
                    extractor.ExtractFile(entryName, Stream.Null);
                    return true;
                }
                catch (ArgumentException)
                {
                    // The managed and native views named the entry differently; fall back to a
                    // full check rather than reporting a wrong answer.
                }
            }

            return extractor.Check();
        }
        catch (SharpSevenZipException)
        {
            return false;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
