using System.Security.Cryptography;
using System.Text;

namespace Zipify.Core.Providers;

/// <summary>
/// Derives the effective archive password from an optional typed password and one or more
/// keyfiles. A keyfile lets the user unlock an archive with a file they hold instead of (or in
/// addition to) something they remember.
///
/// <para>Derivation is deterministic so the same inputs always reproduce the same password:</para>
/// <list type="bullet">
///   <item>password only → the password unchanged;</item>
///   <item>keyfile(s) only → hex SHA-256 over the concatenated keyfile bytes;</item>
///   <item>both → hex SHA-256 over (UTF-8 password bytes ‖ each keyfile's bytes).</item>
/// </list>
///
/// <para><b>Security note.</b> Using a keyfile makes the effective password a full-entropy
/// 64-hex-character string, which is by design <i>not</i> recoverable by guessing — that is the
/// point of a keyfile. Keep the keyfile backed up: lose it and the archive is unopenable.</para>
/// </summary>
public static class KeyfileDerivation
{
    /// <summary>
    /// Returns the effective password for the given typed password (may be null/empty) and
    /// keyfile paths (may be empty). Returns <paramref name="typedPassword"/> unchanged when no
    /// keyfiles are supplied. Keyfiles are hashed in the order given, so order matters.
    /// </summary>
    public static string? Derive(string? typedPassword, IReadOnlyList<string>? keyfilePaths)
    {
        if (keyfilePaths is null || keyfilePaths.Count == 0)
            return typedPassword;

        using var sha = SHA256.Create();
        using var ms = new MemoryStream();

        if (!string.IsNullOrEmpty(typedPassword))
        {
            var pw = Encoding.UTF8.GetBytes(typedPassword);
            ms.Write(pw, 0, pw.Length);
        }

        foreach (var path in keyfilePaths)
        {
            var bytes = File.ReadAllBytes(path);
            ms.Write(bytes, 0, bytes.Length);
        }

        ms.Position = 0;
        return Convert.ToHexStringLower(sha.ComputeHash(ms));
    }
}
