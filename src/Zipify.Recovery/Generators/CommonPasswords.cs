using System.Reflection;

namespace Zipify.Recovery.Generators;

/// <summary>
/// The bundled dictionary tried first in a dictionary attack.
///
/// <para><see cref="List"/> is a tiny inline list of the classic top passwords. <see cref="Bundled"/>
/// streams a larger curated wordlist embedded in the assembly (common passwords plus everyday
/// English words — names, animals, foods, nature, etc.) so that single-word passwords like
/// "pumpkin" are found out of the box without the user supplying a wordlist.</para>
///
/// <para>This is a convenience for recovering weak passwords on the user's own archives, not a
/// serious cracking corpus — for that, point the attack at a full wordlist (e.g. rockyou.txt).
/// It is hand-curated and fully offline; nothing is downloaded.</para>
/// </summary>
public static class CommonPasswords
{
    /// <summary>The classic top passwords, as a small in-memory list.</summary>
    public static IReadOnlyList<string> List { get; } =
    [
        "password", "123456", "123456789", "12345678", "12345", "1234567",
        "qwerty", "abc123", "password1", "111111", "1234567890", "123123",
        "000000", "iloveyou", "1234", "admin", "letmein", "welcome",
        "monkey", "dragon", "football", "sunshine", "princess", "qwerty123",
        "passw0rd", "Password", "Password1", "P@ssw0rd", "login", "master",
        "hello", "whatever", "trustno1", "superman", "michael", "shadow",
        "root", "test", "guest", "changeme", "secret", "zaq12wsx",
    ];

    private const string ResourceSuffix = "bundled-wordlist.txt";

    /// <summary>
    /// Streams the embedded curated wordlist line by line (most-probable first). Falls back to
    /// <see cref="List"/> if the embedded resource is unavailable. Lazy — safe to enumerate
    /// without loading the whole list into memory.
    /// </summary>
    public static IEnumerable<string> Bundled()
    {
        var asm = typeof(CommonPasswords).Assembly;
        var name = Array.Find(asm.GetManifestResourceNames(), n => n.EndsWith(ResourceSuffix, StringComparison.Ordinal));

        if (name is null)
        {
            foreach (var word in List)
                yield return word;
            yield break;
        }

        using var stream = asm.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (!string.IsNullOrWhiteSpace(line))
                yield return line.Trim();
        }
    }
}
