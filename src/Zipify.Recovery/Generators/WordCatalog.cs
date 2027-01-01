using System.Reflection;

namespace Zipify.Recovery.Generators;

/// <summary>
/// The bundled candidate libraries: common passwords, everyday words, first/last names,
/// materials, and generated dates — plus a combinator that mixes tokens together
/// (name+date, material+word, word+word, …) exactly as people build real passwords.
///
/// Every list is embedded in the assembly and streamed lazily; nothing is downloaded and the
/// full keyspace never materializes in memory. This is a convenience corpus for recovering a
/// forgotten password on the user's OWN archive — for an exhaustive attack, also point it at a
/// full external wordlist (e.g. rockyou.txt) via the wordlist slot.
/// </summary>
public static class WordCatalog
{
    private static readonly char[] Separators = ['\0', '_', '-', '.', '!', '@']; // '\0' == no separator

    /// <summary>Streams an embedded resource whose name ends with <paramref name="suffix"/>, line by line.</summary>
    private static IEnumerable<string> StreamResource(string suffix)
    {
        var asm = typeof(WordCatalog).Assembly;
        var name = Array.Find(asm.GetManifestResourceNames(), n => n.EndsWith(suffix, StringComparison.Ordinal));
        if (name is null) yield break;

        using var stream = asm.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        string? line;
        while ((line = reader.ReadLine()) is not null)
            if (!string.IsNullOrWhiteSpace(line))
                yield return line.Trim();
    }

    public static IEnumerable<string> CommonPasswordsAndWords() => CommonPasswords.Bundled();
    public static IEnumerable<string> ExtraWords() => StreamResource("extra-words.txt");
    public static IEnumerable<string> Names() => StreamResource("names.txt");
    public static IEnumerable<string> Materials() => StreamResource("materials.txt");

    /// <summary>
    /// Generated date-like tokens, most-likely-first: recent 4-digit years, 2-digit years,
    /// DDMM / MMDD, and DDMMYYYY / YYYYMMDD birthday forms. Emitted raw (word rules do not apply
    /// to pure numbers — they are already "the number").
    /// </summary>
    public static IEnumerable<string> Dates()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        // 4-digit years, newest first (people favour recent and birth years).
        for (var y = 2035; y >= 1940; y--)
            if (seen.Add(y.ToString())) yield return y.ToString();

        // 2-digit years 00-99.
        for (var y = 0; y <= 99; y++)
        {
            var s = y.ToString("D2");
            if (seen.Add(s)) yield return s;
        }

        // DDMM and MMDD (4 digits).
        for (var m = 1; m <= 12; m++)
            for (var d = 1; d <= 31; d++)
            {
                var ddmm = $"{d:D2}{m:D2}";
                var mmdd = $"{m:D2}{d:D2}";
                if (seen.Add(ddmm)) yield return ddmm;
                if (seen.Add(mmdd)) yield return mmdd;
            }

        // Full birthdays DDMMYYYY and YYYYMMDD for a plausible birth-year range.
        for (var y = 2025; y >= 1940; y--)
            for (var m = 1; m <= 12; m++)
                for (var d = 1; d <= 31; d++)
                {
                    var ddmmyyyy = $"{d:D2}{m:D2}{y}";
                    var yyyymmdd = $"{y}{m:D2}{d:D2}";
                    if (seen.Add(ddmmyyyy)) yield return ddmmyyyy;
                    if (seen.Add(yyyymmdd)) yield return yyyymmdd;
                }
    }

    /// <summary>
    /// A bounded pool of word tokens used for combination ("mixing"): names, materials, everyday
    /// words, and short date forms (years + DDMM/MMDD). Materialized once because the combinator
    /// needs random-order reuse; kept to a few thousand so the pair keyspace stays enumerable.
    /// </summary>
    public static IReadOnlyList<string> CombinablePool(IEnumerable<string>? personalWords = null)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pool = new List<string>();
        void Add(IEnumerable<string> src)
        {
            foreach (var w in src)
                if (!string.IsNullOrWhiteSpace(w) && seen.Add(w.Trim())) pool.Add(w.Trim());
        }
        if (personalWords is not null) Add(personalWords); // owner's words first — highest value
        Add(Names());
        Add(Materials());
        Add(ExtraWords());
        Add(ShortDatesForMixing());
        return pool;
    }

    /// <summary>Short date forms worth mixing into combinations (years + DDMM/MMDD only).</summary>
    private static IEnumerable<string> ShortDatesForMixing()
    {
        for (var y = 2035; y >= 1950; y--) yield return y.ToString();
        for (var y = 0; y <= 99; y++) yield return y.ToString("D2");
        for (var m = 1; m <= 12; m++)
            for (var d = 1; d <= 31; d++)
                yield return $"{d:D2}{m:D2}";
    }

    /// <summary>
    /// Lazily yields two-token combinations from <paramref name="pool"/> with each separator:
    /// <c>left + sep + right</c>. This is the "mixed up with one another" corpus — millions of
    /// name+date / material+word / word+word forms. Enumerated on demand; nothing is buffered
    /// beyond the pool itself. Deterministic order so the resume token stays valid.
    /// </summary>
    public static IEnumerable<string> Combinations(IReadOnlyList<string> pool)
    {
        foreach (var sep in Separators)
        {
            var s = sep == '\0' ? string.Empty : sep.ToString();
            for (var i = 0; i < pool.Count; i++)
            {
                var left = pool[i];
                for (var j = 0; j < pool.Count; j++)
                {
                    if (i == j && s.Length == 0) continue; // skip "wordword" duplicate of itself-ish
                    yield return left + s + pool[j];
                }
            }
        }
    }
}
