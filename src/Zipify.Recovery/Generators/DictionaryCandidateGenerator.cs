using Zipify.Recovery.Abstractions;
using Zipify.Recovery.Models;

namespace Zipify.Recovery.Generators;

/// <summary>
/// Yields candidates from a dictionary: the bundled common list (optional) followed by a
/// user wordlist (optional), with each base word expanded by <see cref="WordRuleEngine"/>.
///
/// Streaming and lazy — the wordlist is read line by line, so a multi-gigabyte list never
/// loads into memory. The resume token is the number of *emitted candidates* already produced
/// (the same contract the mask generator uses), so the engine resumes uniformly regardless of
/// strategy.
/// </summary>
public sealed class DictionaryCandidateGenerator : ICandidateGenerator
{
    private readonly DictionaryAttackConfig _config;

    public DictionaryCandidateGenerator(DictionaryAttackConfig config)
    {
        _config = config;
        if (config.WordlistPath is null && !config.IncludeBuiltInCommonList
            && !config.UseExtendedCatalog && !config.CombineTokens
            && (config.PersonalWords is null || config.PersonalWords.Count == 0))
            throw new ArgumentException(
                "A dictionary attack needs at least one source: a wordlist, the built-in list, the extended catalog, token combinations, or personal words.",
                nameof(config));
    }

    /// <summary>
    /// Unknown ahead of time whenever a wordlist file is used (we do not pre-scan it). When only
    /// the built-in list is used we could compute it, but variant counts vary per word, so we
    /// report null and let the engine show an indeterminate/"tried N" display.
    /// </summary>
    public long? EstimatedKeyspace => null;

    public IEnumerable<string> Generate(CancellationToken cancellationToken = default) =>
        GenerateFrom(resumeToken: null, cancellationToken);

    public IEnumerable<string> GenerateFrom(string? resumeToken, CancellationToken cancellationToken = default)
    {
        var skip = ParseResume(resumeToken);
        var emitted = 0L;

        foreach (var (tokens, rules) in Phases(cancellationToken))
        {
            foreach (var baseWord in tokens)
            {
                cancellationToken.ThrowIfCancellationRequested();

                foreach (var candidate in WordRuleEngine.Expand(baseWord, rules))
                {
                    if (emitted++ < skip)
                        continue;
                    yield return candidate;
                }
            }
        }
    }

    /// <summary>
    /// The ordered phases of the attack, each a token stream paired with the rules to expand it
    /// with. Order is deterministic (most-likely first) so the emitted-count resume token stays
    /// valid across runs. Numeric streams (dates) use <see cref="WordRules.None"/> — case/number
    /// mangling is meaningless on a pure number. Combinations use a reduced rule set (no number
    /// suffixes) because the mixed-in date tokens already supply the numbers.
    /// </summary>
    private IEnumerable<(IEnumerable<string> Tokens, WordRules Rules)> Phases(CancellationToken ct)
    {
        // Personal hints first — the owner's own words are the likeliest root of their password.
        if (_config.PersonalWords is { Count: > 0 } personal)
            yield return (personal, _config.Rules);

        if (_config.IncludeBuiltInCommonList)
            yield return (WordCatalog.CommonPasswordsAndWords(), _config.Rules);

        if (_config.UseExtendedCatalog)
        {
            yield return (WordCatalog.ExtraWords(), _config.Rules);
            yield return (WordCatalog.Names(), _config.Rules);
            yield return (WordCatalog.Materials(), _config.Rules);
            yield return (WordCatalog.Dates(), WordRules.None);
        }

        if (_config.WordlistPath is not null)
            yield return (StreamFile(_config.WordlistPath, ct), _config.Rules);

        if (_config.CombineTokens)
        {
            // Combos already mix tokens, so drop the number/symbol suffix tiers for them.
            var reduced = _config.Rules
                & ~(WordRules.AppendDigits | WordRules.AppendCommonNumbers | WordRules.AppendSymbols);
            var pool = WordCatalog.CombinablePool(_config.PersonalWords);
            yield return (WordCatalog.Combinations(pool), reduced);
        }
    }

    private static IEnumerable<string> StreamFile(string path, CancellationToken ct)
    {
        // ReadLines streams the file; it does not buffer the whole list.
        foreach (var line in File.ReadLines(path))
        {
            ct.ThrowIfCancellationRequested();
            if (!string.IsNullOrEmpty(line))
                yield return line;
        }
    }

    private static long ParseResume(string? token) =>
        long.TryParse(token, out var n) && n > 0 ? n : 0;

    /// <summary>Builds the resume token for a given number of emitted candidates already consumed.</summary>
    public static string MakeResumeToken(long candidatesConsumed) => candidatesConsumed.ToString();
}
