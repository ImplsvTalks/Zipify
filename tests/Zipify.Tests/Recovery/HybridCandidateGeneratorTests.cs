using Zipify.Recovery.Generators;
using Zipify.Recovery.Models;

namespace Zipify.Tests.Recovery;

public class HybridCandidateGeneratorTests
{
    private static DictionaryAttackConfig OneWord(string word) =>
        new(WordlistPath: null, IncludeBuiltInCommonList: false, Rules: WordRules.None,
            UseExtendedCatalog: false, CombineTokens: false, PersonalWords: [word]);

    [Fact]
    public void Suffix_digits_zero_to_one_covers_word_and_word_plus_digit()
    {
        var cfg = new HybridAttackConfig(OneWord("cat"), CharsetFlags.Digits, null, 0, 1, AffixPosition.Suffix);
        var result = new HybridCandidateGenerator(cfg).Generate().ToList();

        Assert.Equal(
            ["cat", "cat0", "cat1", "cat2", "cat3", "cat4", "cat5", "cat6", "cat7", "cat8", "cat9"],
            result);
    }

    [Fact]
    public void Prefix_places_the_affix_before_the_word()
    {
        var cfg = new HybridAttackConfig(OneWord("cat"), CharsetFlags.Digits, null, 1, 1, AffixPosition.Prefix);
        var result = new HybridCandidateGenerator(cfg).Generate().ToList();

        Assert.Equal("0cat", result[0]);
        Assert.Contains("9cat", result);
        Assert.DoesNotContain("cat0", result);
    }

    [Fact]
    public void Affixes_run_shortest_first()
    {
        var cfg = new HybridAttackConfig(OneWord("x"), CharsetFlags.Digits, null, 0, 2, AffixPosition.Suffix);
        var result = new HybridCandidateGenerator(cfg).Generate().ToList();

        Assert.Equal("x", result[0]);          // length-0 affix first
        Assert.Equal("x0", result[1]);          // then length 1
        Assert.True(result.IndexOf("x9") < result.IndexOf("x00")); // all length-1 before length-2
    }

    [Fact]
    public void Extra_characters_join_the_affix_alphabet()
    {
        var cfg = new HybridAttackConfig(OneWord("a"), CharsetFlags.None, "!@", 1, 1, AffixPosition.Suffix);
        var result = new HybridCandidateGenerator(cfg).Generate().ToList();
        Assert.Equal(["a!", "a@"], result);
    }

    [Fact]
    public void Empty_affix_alphabet_with_nonzero_length_throws()
    {
        var cfg = new HybridAttackConfig(OneWord("a"), CharsetFlags.None, null, 1, 2, AffixPosition.Suffix);
        Assert.Throws<ArgumentException>(() => new HybridCandidateGenerator(cfg));
    }
}
