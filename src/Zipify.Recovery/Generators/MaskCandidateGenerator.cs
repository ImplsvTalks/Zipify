using System.Text;
using Zipify.Recovery.Abstractions;
using Zipify.Recovery.Models;

namespace Zipify.Recovery.Generators;

/// <summary>
/// Brute-force generator over an alphabet (from <see cref="CharsetFlags"/> plus any custom
/// characters) and a length range. Candidates are produced in a stable order: all words of
/// the minimum length first, then the next length, and within a length like an odometer with
/// the first character varying slowest.
///
/// The ordering is defined by a global index, so the resume token is simply that index and
/// resuming jumps directly to the right candidate (no re-enumeration). The keyspace is computed
/// exactly, or reported as null if it overflows <see cref="long"/>.
/// </summary>
public sealed class MaskCandidateGenerator : ICandidateGenerator
{
    private readonly char[] _alphabet;
    private readonly int _minLength;
    private readonly int _maxLength;

    public MaskCandidateGenerator(MaskAttackConfig config)
    {
        if (config.MinLength < 1)
            throw new ArgumentException("MinLength must be at least 1.", nameof(config));
        if (config.MaxLength < config.MinLength)
            throw new ArgumentException("MaxLength must be >= MinLength.", nameof(config));

        _alphabet = BuildAlphabet(config);
        if (_alphabet.Length == 0)
            throw new ArgumentException("The mask alphabet is empty; enable at least one character class.", nameof(config));

        _minLength = config.MinLength;
        _maxLength = config.MaxLength;
        EstimatedKeyspace = ComputeKeyspace(_alphabet.Length, _minLength, _maxLength);
    }

    /// <summary>The resolved alphabet, in the order characters are tried. Exposed for tests.</summary>
    public IReadOnlyList<char> Alphabet => _alphabet;

    public long? EstimatedKeyspace { get; }

    public IEnumerable<string> Generate(CancellationToken cancellationToken = default) =>
        GenerateFrom(resumeToken: null, cancellationToken);

    public IEnumerable<string> GenerateFrom(string? resumeToken, CancellationToken cancellationToken = default)
    {
        var startIndex = ParseResume(resumeToken);

        // Walk the per-length buckets, skipping whole buckets that fall before startIndex.
        var consumed = 0L;
        for (var len = _minLength; len <= _maxLength; len++)
        {
            var bucket = Pow(_alphabet.Length, len); // candidates at this length (may be "overflowed")
            var bucketEnd = SafeAdd(consumed, bucket);

            if (startIndex >= bucketEnd && bucketEnd != long.MaxValue)
            {
                consumed = bucketEnd;
                continue; // entire length already covered
            }

            var localStart = startIndex > consumed ? startIndex - consumed : 0;
            foreach (var candidate in EnumerateLength(len, localStart, cancellationToken))
                yield return candidate;

            consumed = bucketEnd;
        }
    }

    private IEnumerable<string> EnumerateLength(int length, long localStart, CancellationToken cancellationToken)
    {
        var b = _alphabet.Length;
        var digits = new int[length];

        // Seed the odometer at localStart: digit[0] is most significant.
        var remaining = localStart;
        for (var pos = length - 1; pos >= 0; pos--)
        {
            digits[pos] = (int)(remaining % b);
            remaining /= b;
        }

        var buffer = new char[length];
        var done = false;
        while (!done)
        {
            cancellationToken.ThrowIfCancellationRequested();

            for (var i = 0; i < length; i++)
                buffer[i] = _alphabet[digits[i]];
            yield return new string(buffer);

            // Increment odometer: least significant position (last) first.
            var p = length - 1;
            while (true)
            {
                if (++digits[p] < b) break;
                digits[p] = 0;
                if (--p < 0) { done = true; break; }
            }
        }
    }

    internal static char[] BuildAlphabet(MaskAttackConfig config)
    {
        var chars = new List<char>();
        void AddRange(char from, char to) { for (var c = from; c <= to; c++) chars.Add(c); }

        if (config.Charset.HasFlag(CharsetFlags.Lowercase)) AddRange('a', 'z');
        if (config.Charset.HasFlag(CharsetFlags.Uppercase)) AddRange('A', 'Z');
        if (config.Charset.HasFlag(CharsetFlags.Digits)) AddRange('0', '9');
        if (config.Charset.HasFlag(CharsetFlags.Symbols))
            chars.AddRange("!@#$%^&*()-_=+[]{};:,.<>?/|~`'\"\\ ");

        if (!string.IsNullOrEmpty(config.CustomExtraCharacters))
            chars.AddRange(config.CustomExtraCharacters);

        // De-duplicate while keeping first-seen order.
        var seen = new HashSet<char>();
        return chars.Where(seen.Add).ToArray();
    }

    internal static long? ComputeKeyspace(int alphabetSize, int minLength, int maxLength)
    {
        long total = 0;
        for (var len = minLength; len <= maxLength; len++)
        {
            var bucket = Pow(alphabetSize, len);
            if (bucket == long.MaxValue) return null; // overflowed
            total = SafeAdd(total, bucket);
            if (total == long.MaxValue) return null;
        }
        return total;
    }

    /// <summary>b^exp, saturating to <see cref="long.MaxValue"/> on overflow (sentinel for "too big").</summary>
    private static long Pow(int b, int exp)
    {
        long result = 1;
        for (var i = 0; i < exp; i++)
        {
            try { result = checked(result * b); }
            catch (OverflowException) { return long.MaxValue; }
        }
        return result;
    }

    private static long SafeAdd(long a, long b)
    {
        try { return checked(a + b); }
        catch (OverflowException) { return long.MaxValue; }
    }

    private static long ParseResume(string? token) =>
        long.TryParse(token, out var n) && n > 0 ? n : 0;

    /// <summary>The resume token for a given number of candidates already tried.</summary>
    public static string MakeResumeToken(long candidatesConsumed) => candidatesConsumed.ToString();
}
