namespace Zipify.Recovery.Gpu;

/// <summary>
/// Builds the hashcat argument vector. Pure and deterministic so the exact command line is
/// unit-testable without hashcat installed.
/// </summary>
public static class HashcatCommandBuilder
{
    /// <summary>
    /// Builds argv for <c>hashcat</c>. The cracked plaintext is written to <paramref name="outFile"/>
    /// in <c>--outfile-format 2</c> (password only); the potfile is disabled so each run is independent.
    /// </summary>
    public static IReadOnlyList<string> Build(int mode, HashcatAttack attack, string hashFile, string outFile)
    {
        ArgumentNullException.ThrowIfNull(attack);
        return
        [
            "-m", mode.ToString(),
            "-a", attack.AttackModeNumber,
            "--quiet",
            "--potfile-disable",
            "--outfile", outFile,
            "--outfile-format", "2",
            hashFile,
            attack.AttackArgument,
        ];
    }
}
