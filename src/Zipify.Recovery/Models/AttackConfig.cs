namespace Zipify.Recovery.Models;

/// <summary>Which candidate-generation strategy to run.</summary>
public enum AttackKind
{
    Dictionary,
    Mask,
    Hybrid,
}

/// <summary>Where the brute-forced affix is placed relative to the base word in a hybrid attack.</summary>
public enum AffixPosition
{
    Suffix, // word + pattern  (e.g. pulkit + 1990)
    Prefix, // pattern + word  (e.g. !! + pulkit)
}

/// <summary>Character classes that can be enabled for a mask/brute-force attack.</summary>
[Flags]
public enum CharsetFlags
{
    None = 0,
    Lowercase = 1 << 0,   // a-z
    Uppercase = 1 << 1,   // A-Z
    Digits = 1 << 2,      // 0-9
    Symbols = 1 << 3,     // common printable symbols
}

/// <summary>Optional transformations applied to each dictionary word to expand coverage.</summary>
[Flags]
public enum WordRules
{
    None = 0,
    AppendDigits = 1 << 0,        // word0..word9 (single trailing digit)
    Capitalize = 1 << 1,          // word -> Word
    Leetspeak = 1 << 2,           // a->4, e->3, o->0, i->1, s->5
    ReverseWord = 1 << 3,         // word -> drow
    AppendCommonNumbers = 1 << 4, // word + common numeric suffixes (00-99, 123, 1234, years, ...)
    AppendSymbols = 1 << 5,       // word + symbols and number/digit + symbol (!, @, 123!, 123@, ...)
}

/// <summary>Configuration for a dictionary attack.</summary>
/// <param name="WordlistPath">Path to a user-supplied wordlist (one candidate per line), or null.</param>
/// <param name="IncludeBuiltInCommonList">Also try the bundled common-passwords &amp; everyday-words list.</param>
/// <param name="Rules">Transformations to apply to each base word (composed).</param>
/// <param name="UseExtendedCatalog">
/// Also try the bundled extended libraries — first/last names, materials, and generated dates.
/// </param>
/// <param name="CombineTokens">
/// Also try combinations of the catalog tokens mixed together (name+date, material+word, …)
/// with common separators. Produces a very large keyspace; off by default.
/// </param>
/// <param name="PersonalWords">
/// User-supplied personal hints (own name, family, pets, places, significant words). Tried
/// FIRST, with the full rule set, and mixed into the combinator. This is how a real forgotten
/// password is usually recovered: targeting words the owner knows are relevant.
/// </param>
public sealed record DictionaryAttackConfig(
    string? WordlistPath,
    bool IncludeBuiltInCommonList,
    WordRules Rules,
    bool UseExtendedCatalog = false,
    bool CombineTokens = false,
    IReadOnlyList<string>? PersonalWords = null);

/// <summary>
/// Configuration for a mask / brute-force attack over a character set and length range.
/// </summary>
/// <param name="Charset">Enabled character classes.</param>
/// <param name="CustomExtraCharacters">Extra literal characters to include in the alphabet.</param>
/// <param name="MinLength">Minimum candidate length (inclusive).</param>
/// <param name="MaxLength">Maximum candidate length (inclusive).</param>
public sealed record MaskAttackConfig(
    CharsetFlags Charset,
    string? CustomExtraCharacters,
    int MinLength,
    int MaxLength);

/// <summary>
/// Configuration for a hybrid attack: each base word (from the dictionary sources) is combined
/// with a brute-forced affix over a character set and length range. This is the "I remember it
/// started/ended with my name" case — e.g. base word "pulkit" + a 0–4 digit suffix.
/// </summary>
/// <param name="BaseWords">Where the base words come from (personal words, built-in list, wordlist…).</param>
/// <param name="AffixCharset">Character classes the affix is built from.</param>
/// <param name="AffixExtraCharacters">Extra literal characters to include in the affix alphabet.</param>
/// <param name="AffixMinLength">Minimum affix length; 0 means "also try the base word alone".</param>
/// <param name="AffixMaxLength">Maximum affix length (inclusive).</param>
/// <param name="Position">Whether the affix is appended (suffix) or prepended (prefix).</param>
public sealed record HybridAttackConfig(
    DictionaryAttackConfig BaseWords,
    CharsetFlags AffixCharset,
    string? AffixExtraCharacters,
    int AffixMinLength,
    int AffixMaxLength,
    AffixPosition Position);

/// <summary>Top-level attack configuration handed to the engine.</summary>
/// <param name="Kind">Which strategy to run.</param>
/// <param name="Dictionary">Dictionary settings (used when <see cref="Kind"/> is Dictionary).</param>
/// <param name="Mask">Mask settings (used when <see cref="Kind"/> is Mask).</param>
/// <param name="Hybrid">Hybrid settings (used when <see cref="Kind"/> is Hybrid).</param>
/// <param name="DegreeOfParallelism">Worker threads to use; default is the processor count.</param>
public sealed record AttackConfig(
    AttackKind Kind,
    DictionaryAttackConfig? Dictionary,
    MaskAttackConfig? Mask,
    int DegreeOfParallelism,
    HybridAttackConfig? Hybrid = null)
{
    public static int DefaultParallelism => Environment.ProcessorCount;
}
