using Zipify.Recovery.Abstractions;
using Zipify.Recovery.Models;

namespace Zipify.Recovery.Generators;

/// <summary>
/// Hybrid (dictionary + mask) generator: for each base word, it tries every brute-forced affix
/// over the configured alphabet and length range, placed before or after the word. This is the
/// hashcat "combinator/hybrid" attack and the engine behind the "it started with my name"
/// templates — e.g. base word "pulkit" with a 0–4 digit suffix yields pulkit, pulkit0 … pulkit9999.
///
/// <para>Ordering is base-word-major (all affixes for word 1, then word 2, …) with affixes from
/// shortest to longest, so the most likely short combinations surface first. Lazy and resumable
/// by emitted-candidate count, like the other generators.</para>
/// </summary>
public sealed class HybridCandidateGenerator : ICandidateGenerator
{
    private readonly HybridAttackConfig _config;
    private readonly DictionaryCandidateGenerator _baseWords;
    private readonly char[] _alphabet;

    public HybridCandidateGenerator(HybridAttackConfig config)
    {
        if (config.AffixMinLength < 0)
            throw new ArgumentException("AffixMinLength cannot be negative.", nameof(config));
        if (config.AffixMaxLength < config.AffixMinLength)
            throw new ArgumentException("AffixMaxLength must be >= AffixMinLength.", nameof(config));

        _config = config;
        _baseWords = new DictionaryCandidateGenerator(config.BaseWords);

        // Reuse the mask alphabet builder (charset classes + extra chars, de-duplicated).
        _alphabet = MaskCandidateGenerator.BuildAlphabet(
            new MaskAttackConfig(config.AffixCharset, config.AffixExtraCharacters, 1, 1));

        if (config.AffixMaxLength > 0 && _alphabet.Length == 0)
            throw new ArgumentException("The affix alphabet is empty; enable at least one character class.", nameof(config));
    }

    /// <summary>Open-ended: the base-word count is not known ahead of time.</summary>
    public long? EstimatedKeyspace => null;

    public IEnumerable<string> Generate(CancellationToken cancellationToken = default) =>
        GenerateFrom(resumeToken: null, cancellationToken);

    public IEnumerable<string> GenerateFrom(string? resumeToken, CancellationToken cancellationToken = default)
    {
        var skip = ParseResume(resumeToken);
        var emitted = 0L;

        foreach (var word in _baseWords.Generate(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            foreach (var affix in Affixes(cancellationToken))
            {
                var candidate = _config.Position == AffixPosition.Suffix ? word + affix : affix + word;
                if (emitted++ < skip)
                    continue;
                yield return candidate;
            }
        }
    }

    /// <summary>Yields affixes from <c>AffixMinLength</c>..<c>AffixMaxLength</c>; length 0 is the empty affix.</summary>
    private IEnumerable<string> Affixes(CancellationToken ct)
    {
        for (var len = _config.AffixMinLength; len <= _config.AffixMaxLength; len++)
        {
            if (len == 0) { yield return string.Empty; continue; }

            var digits = new int[len];
            var buffer = new char[len];
            var done = false;
            while (!done)
            {
                ct.ThrowIfCancellationRequested();
                for (var i = 0; i < len; i++) buffer[i] = _alphabet[digits[i]];
                yield return new string(buffer);

                var p = len - 1;
                while (true)
                {
                    if (++digits[p] < _alphabet.Length) break;
                    digits[p] = 0;
                    if (--p < 0) { done = true; break; }
                }
            }
        }
    }

    private static long ParseResume(string? token) =>
        long.TryParse(token, out var n) && n > 0 ? n : 0;

    public static string MakeResumeToken(long candidatesConsumed) => candidatesConsumed.ToString();
}
