using Zipify.Recovery.Models;

namespace Zipify.Recovery.Generators;

/// <summary>
/// Expands a single base word into candidate variants according to <see cref="WordRules"/>.
/// Pure and order-stable so it can be unit-tested exactly.
///
/// Rules <em>compose</em>: case, leet and reverse transforms build a set of "stems", and each
/// stem is then combined with every enabled suffix. So Capitalize + AppendCommonNumbers together
/// produce "Taxinomy123" (not just "Taxinomy" or "taxinomy123" separately). The plain base word
/// is always the very first candidate; duplicates are removed while preserving order.
/// </summary>
public static class WordRuleEngine
{
    // Bounded so "append digits" cannot explode the keyspace: single digits 0-9 only.
    private static readonly string[] SingleDigits =
        ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9"];

    // Common trailing symbols, most-likely-first. Used both on their own and crossed with a
    // number suffix to cover the very common "word + number + symbol" pattern (e.g. pump123!).
    private static readonly string[] SymbolSuffixes =
        ["!", "@", "#", "$", "%", ".", "_", "*", "&", "?", "-", "+", "=", "!!", "!@#", "@123", "123!"];

    // Symbols used for number×symbol and digit×symbol crosses (kept small to bound the product).
    private static readonly char[] EndSymbols =
        ['!', '@', '#', '$', '.', '_', '*', '%', '&'];

    // Curated common numeric suffixes for the hybrid "word + number" pattern (e.g. pump1234),
    // ordered most-likely-first. Covers sequences, repeats, popular numbers, 00-99, and recent
    // years. Deduped at use via the per-word HashSet.
    private static readonly string[] CommonNumberSuffixes = BuildCommonNumberSuffixes();

    private static string[] BuildCommonNumberSuffixes()
    {
        var list = new List<string>
        {
            "123", "1234", "12345", "123456", "1234567", "12345678",
            "321", "4321", "007", "69", "420", "666", "777", "911",
            "1", "12", "01", "11", "00", "99", "88", "22", "23", "13",
            "111", "000", "1111", "0000", "2222", "1212", "2121", "121", "101", "100",
        };

        // Recent years, newest first (people favour current-ish years).
        for (var y = 2025; y >= 1970; y--)
            list.Add(y.ToString());

        // Two-digit 00-99 (broad but bounded) — appended after the high-value ones above.
        for (var n = 0; n <= 99; n++)
            list.Add(n.ToString("D2"));

        return [.. list];
    }

    public static IEnumerable<string> Expand(string word, WordRules rules)
    {
        // Stems = all case/leet/reverse combinations of the base word (composed).
        var stems = BuildStems(word, rules);

        var seen = new HashSet<string>(StringComparer.Ordinal);

        // Suffix-major ordering: every stem with no suffix first (plain word is candidate #1),
        // then every stem + each suffix tier. This reaches "Title-case + number" combinations
        // (Taxinomy123, Summer2024) early while still covering the full product.
        foreach (var suffix in Suffixes(rules))
        {
            foreach (var stem in stems)
            {
                var candidate = suffix.Length == 0 ? stem : stem + suffix;
                if (seen.Add(candidate))
                    yield return candidate;
            }
        }
    }

    /// <summary>
    /// Builds the ordered, deduped set of stems for a word. Reverse and leet are applied first,
    /// then CASE is applied LAST to every resulting stem — so the Title-case of a reversed word
    /// ("pulkit" -> "tiklup" -> "Tiklup") is produced, which an earlier case-then-reverse order
    /// would miss. Later transforms compose onto the results of earlier ones.
    /// </summary>
    private static List<string> BuildStems(string word, WordRules rules)
    {
        var stems = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Add(string s)
        {
            if (seen.Add(s)) stems.Add(s);
        }

        // 1. The word itself.
        Add(word);

        // 2. Reverse, composed onto the base.
        if (rules.HasFlag(WordRules.ReverseWord))
            foreach (var s in stems.ToArray())
                Add(Reverse(s));

        // 3. Leet, composed onto base + reversed.
        if (rules.HasFlag(WordRules.Leetspeak))
            foreach (var s in stems.ToArray())
                Add(Leet(s));

        // 4. Case LAST: Title-case and ALL-UPPER of every stem so far (incl. reversed/leet).
        if (rules.HasFlag(WordRules.Capitalize))
            foreach (var s in stems.ToArray())
            {
                Add(Capitalize(s));
                Add(s.ToUpperInvariant());
            }

        return stems;
    }

    /// <summary>
    /// Ordered, deduped suffix tiers, most-likely-first: empty; single digits; curated common
    /// numbers; symbols; then number×symbol and digit×symbol crosses (covering "word+number+
    /// symbol" like pump123! or Tiklup123@). Each tier only appears when its rule is enabled.
    /// </summary>
    private static IEnumerable<string> Suffixes(WordRules rules)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { "" };
        yield return "";

        var digits = rules.HasFlag(WordRules.AppendDigits);
        var numbers = rules.HasFlag(WordRules.AppendCommonNumbers);
        var symbols = rules.HasFlag(WordRules.AppendSymbols);

        if (digits)
            foreach (var d in SingleDigits)
                if (seen.Add(d)) yield return d;

        if (numbers)
            foreach (var s in CommonNumberSuffixes)
                if (seen.Add(s)) yield return s;

        if (symbols)
            foreach (var s in SymbolSuffixes)
                if (seen.Add(s)) yield return s;

        // number + symbol (pump123!, Tiklup123@) — the dominant "strong-looking" human pattern.
        if (symbols && numbers)
            foreach (var n in CommonNumberSuffixes)
                foreach (var sym in EndSymbols)
                {
                    var c = n + sym;
                    if (seen.Add(c)) yield return c;
                }

        // single digit + symbol (pump1!, pump7#).
        if (symbols && digits)
            foreach (var d in SingleDigits)
                foreach (var sym in EndSymbols)
                {
                    var c = d + sym;
                    if (seen.Add(c)) yield return c;
                }
    }

    private static string Capitalize(string word) =>
        word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];

    private static string Reverse(string word)
    {
        var chars = word.ToCharArray();
        Array.Reverse(chars);
        return new string(chars);
    }

    private static string Leet(string word)
    {
        Span<char> buffer = word.Length <= 256 ? stackalloc char[word.Length] : new char[word.Length];
        for (var i = 0; i < word.Length; i++)
        {
            buffer[i] = char.ToLowerInvariant(word[i]) switch
            {
                'a' => '4',
                'e' => '3',
                'o' => '0',
                'i' => '1',
                's' => '5',
                _ => word[i],
            };
        }
        return new string(buffer);
    }
}
