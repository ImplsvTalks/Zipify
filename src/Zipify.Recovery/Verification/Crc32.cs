namespace Zipify.Recovery.Verification;

/// <summary>
/// Minimal, dependency-free CRC-32 (IEEE 802.3, the variant ZIP stores). Used by the password
/// verifier to confirm that decrypted bytes actually match the entry's stored checksum, which
/// rejects false-positive passwords that only pass a format's cheap pre-check (e.g. the 2-byte
/// WinZip-AES password verification value).
/// </summary>
internal static class Crc32
{
    private static readonly uint[] Table = BuildTable();

    private static uint[] BuildTable()
    {
        const uint poly = 0xEDB88320u;
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? poly ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }

    /// <summary>Starts an incremental computation.</summary>
    public static uint Begin() => 0xFFFFFFFFu;

    /// <summary>Folds a span of bytes into a running CRC state.</summary>
    public static uint Update(uint state, ReadOnlySpan<byte> data)
    {
        foreach (var b in data)
            state = Table[(state ^ b) & 0xFF] ^ (state >> 8);
        return state;
    }

    /// <summary>Finalizes a running CRC state into the stored checksum value.</summary>
    public static uint Finish(uint state) => state ^ 0xFFFFFFFFu;
}
