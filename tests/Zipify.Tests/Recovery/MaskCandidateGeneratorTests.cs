using Zipify.Recovery.Generators;
using Zipify.Recovery.Models;

namespace Zipify.Tests.Recovery;

public class MaskCandidateGeneratorTests
{
    private static MaskCandidateGenerator TwoLetterAb(int min, int max) =>
        new(new MaskAttackConfig(CharsetFlags.None, CustomExtraCharacters: "ab", MinLength: min, MaxLength: max));

    [Fact]
    public void Generates_in_odometer_order_first_char_slowest()
    {
        var gen = TwoLetterAb(1, 2);
        Assert.Equal(["a", "b", "aa", "ab", "ba", "bb"], gen.Generate().ToList());
    }

    [Fact]
    public void Keyspace_is_sum_of_powers()
    {
        // alphabet 2, lengths 1..3 => 2 + 4 + 8 = 14
        var gen = TwoLetterAb(1, 3);
        Assert.Equal(14, gen.EstimatedKeyspace);
    }

    [Fact]
    public void Resume_token_jumps_directly_to_position()
    {
        var gen = TwoLetterAb(1, 2);
        // Full order: [0]a [1]b [2]aa [3]ab [4]ba [5]bb. Resume at index 3.
        var resumed = gen.GenerateFrom(MaskCandidateGenerator.MakeResumeToken(3)).ToList();
        Assert.Equal(["ab", "ba", "bb"], resumed);
    }

    [Fact]
    public void Resume_at_zero_equals_full_enumeration()
    {
        var gen = TwoLetterAb(1, 2);
        Assert.Equal(gen.Generate().ToList(), gen.GenerateFrom(null).ToList());
    }

    [Fact]
    public void Charset_flags_build_expected_alphabet_in_order()
    {
        var gen = new MaskCandidateGenerator(
            new MaskAttackConfig(CharsetFlags.Lowercase | CharsetFlags.Digits, null, 1, 1));
        Assert.Equal(36, gen.Alphabet.Count);          // 26 + 10
        Assert.Equal('a', gen.Alphabet[0]);
        Assert.Equal('z', gen.Alphabet[25]);
        Assert.Equal('0', gen.Alphabet[26]);
    }

    [Fact]
    public void Duplicate_characters_are_removed_from_alphabet()
    {
        // digits enabled AND "012" supplied as custom -> no duplicate 0/1/2.
        var gen = new MaskCandidateGenerator(
            new MaskAttackConfig(CharsetFlags.Digits, CustomExtraCharacters: "012", MinLength: 1, MaxLength: 1));
        Assert.Equal(10, gen.Alphabet.Count);
    }

    [Fact]
    public void Huge_keyspace_reports_null_rather_than_overflowing()
    {
        // full printable-ish alphabet over long lengths overflows long -> null.
        var gen = new MaskCandidateGenerator(new MaskAttackConfig(
            CharsetFlags.Lowercase | CharsetFlags.Uppercase | CharsetFlags.Digits | CharsetFlags.Symbols,
            null, MinLength: 1, MaxLength: 20));
        Assert.Null(gen.EstimatedKeyspace);
    }

    [Fact]
    public void Empty_alphabet_throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new MaskCandidateGenerator(new MaskAttackConfig(CharsetFlags.None, null, 1, 2)));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(3, 2)]
    public void Invalid_length_range_throws(int min, int max)
    {
        Assert.Throws<ArgumentException>(() =>
            new MaskCandidateGenerator(new MaskAttackConfig(CharsetFlags.Lowercase, null, min, max)));
    }
}
