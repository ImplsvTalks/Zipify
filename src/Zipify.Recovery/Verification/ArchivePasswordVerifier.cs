using Zipify.Core;
using Zipify.Core.Abstractions;
using Zipify.Core.Detection;
using Zipify.Core.Providers;
using Zipify.Recovery.Abstractions;

namespace Zipify.Recovery.Verification;

/// <summary>
/// Verifies a candidate password by asking the normal <see cref="IArchiveService"/> to open the
/// archive with it — there is no privileged path into the ciphertext (see DESIGN_NOTES.md).
///
/// On first use it decides the cheapest reliable check:
///  * header-encrypted archives (entry list unreadable without the password): listing succeeds
///    only with the correct password.
///  * per-entry-encrypted archives: fully read the SMALLEST encrypted entry, which forces the
///    format's decryption + integrity check (e.g. the AES HMAC) and so cannot false-accept.
///
/// Thread-safe: each attempt opens its own archive handle, so many workers can verify at once.
/// </summary>
public sealed class ArchivePasswordVerifier : IPasswordVerifier
{
    private readonly IArchiveService _service;
    private readonly string _archivePath;
    private readonly Lock _initLock = new();
    private Task<Plan>? _plan;

    public ArchivePasswordVerifier(IArchiveService service, string archivePath)
    {
        _service = service;
        _archivePath = archivePath;
    }

    private sealed record Plan(bool HeaderEncrypted, string? SmallestEntryKey, uint? ExpectedCrc32, bool UseNative);

    public async Task<bool> TryPasswordAsync(string candidate, CancellationToken cancellationToken = default)
    {
        var plan = await EnsurePlanAsync(cancellationToken).ConfigureAwait(false);

        // Preferred path: the native 7-Zip engine validates CRC/HMAC and cannot false-accept a
        // password. (The managed reader can, via a format's 2-byte pre-check.)
        if (plan.UseNative)
        {
            return await Task.Run(
                () => SevenZipPasswordChecker.TryPassword(_archivePath, candidate, plan.SmallestEntryKey),
                cancellationToken).ConfigureAwait(false);
        }

        try
        {
            if (plan.HeaderEncrypted || plan.SmallestEntryKey is null)
            {
                // Listing names requires the password; success means the password is correct.
                await _service.ListAsync(_archivePath, candidate, cancellationToken).ConfigureAwait(false);
                return true;
            }

            await using var stream = await _service
                .OpenEntryAsync(_archivePath, plan.SmallestEntryKey, candidate, cancellationToken)
                .ConfigureAwait(false);

            // Read the whole (smallest) entry so the format validates decryption end-to-end, while
            // computing the CRC-32 ourselves. A password that only passes a format's cheap
            // pre-check (e.g. the 2-byte WinZip-AES verifier, ~1/65536 false-accept rate) decrypts
            // to garbage whose checksum will not match the entry's stored CRC — so we reject it.
            var crcState = Crc32.Begin();
            var buffer = new byte[64 * 1024];
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                crcState = Crc32.Update(crcState, buffer.AsSpan(0, read));
            var computed = Crc32.Finish(crcState);

            // When the format records a (non-zero) CRC, require an exact match. If no usable CRC
            // is stored (null or 0, e.g. WinZip AE-2), fall back to the end-to-end read succeeding.
            if (plan.ExpectedCrc32 is uint expected && expected != 0)
                return computed == expected;

            return true;
        }
        catch (InvalidPasswordException)
        {
            return false;
        }
        catch (Exception ex) when (IsWrongPassword(ex))
        {
            // Some formats only reject a wrong password while the data is being read.
            return false;
        }
    }

    // Treat decryption/integrity failures as "wrong password"; let anything else (e.g. missing
    // file) propagate so genuine problems are not silently swallowed as failed guesses.
    private static bool IsWrongPassword(Exception ex) =>
        ex is System.Security.Cryptography.CryptographicException
        || ex.GetType().Name.Contains("Crypto", StringComparison.OrdinalIgnoreCase);

    private Task<Plan> EnsurePlanAsync(CancellationToken cancellationToken)
    {
        lock (_initLock)
        {
            return _plan ??= BuildPlanAsync(cancellationToken);
        }
    }

    private async Task<Plan> BuildPlanAsync(CancellationToken cancellationToken)
    {
        // The native engine can read these formats and validates integrity on extraction.
        var format = await ArchiveFormatDetector.DetectAsync(_archivePath, cancellationToken).ConfigureAwait(false);
        var useNative = SevenZipPasswordChecker.IsNativeSupported(format);

        try
        {
            var entries = await _service.ListAsync(_archivePath, password: null, cancellationToken).ConfigureAwait(false);
            // Prefer an entry that records a usable CRC so verification cannot false-accept;
            // among those, pick the smallest. Fall back to the smallest encrypted entry overall.
            var encrypted = entries.Where(e => !e.IsDirectory && e.IsEncrypted).ToList();
            var smallestEncrypted =
                encrypted.Where(e => e.Crc32 is > 0).OrderBy(e => e.UncompressedSize ?? long.MaxValue).FirstOrDefault()
                ?? encrypted.OrderBy(e => e.UncompressedSize ?? long.MaxValue).FirstOrDefault();

            // If nothing is marked encrypted, fall back to listing-based verification.
            return new Plan(HeaderEncrypted: false, SmallestEntryKey: smallestEncrypted?.Path,
                ExpectedCrc32: smallestEncrypted?.Crc32, UseNative: useNative);
        }
        catch (InvalidPasswordException)
        {
            // The entry list itself is encrypted (e.g. 7z header encryption). Native Check() still
            // works here (it needs the password to open at all); the managed fallback uses listing.
            return new Plan(HeaderEncrypted: true, SmallestEntryKey: null, ExpectedCrc32: null, UseNative: useNative);
        }
    }
}
