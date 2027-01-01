using Zipify.Recovery.Generators;
using Zipify.Recovery.Models;

namespace Zipify.Tests.Recovery;

public class DictionaryCandidateGeneratorTests
{
    [Fact]
    public void Built_in_list_is_yielded_when_enabled()
    {
        var gen = new DictionaryCandidateGenerator(
            new DictionaryAttackConfig(WordlistPath: null, IncludeBuiltInCommonList: true, Rules: WordRules.None));

        var candidates = gen.Generate().ToList();
        Assert.Contains("password", candidates);
        Assert.Contains("123456", candidates);
    }

    [Fact]
    public void Wordlist_file_is_read_line_by_line_and_rules_applied()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(path, ["cat", "dog"]);
            var gen = new DictionaryCandidateGenerator(
                new DictionaryAttackConfig(path, IncludeBuiltInCommonList: false, Rules: WordRules.Capitalize));

            var candidates = gen.Generate().ToList();
            Assert.Equal(["cat", "Cat", "CAT", "dog", "Dog", "DOG"], candidates);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Built_in_list_precedes_wordlist_file()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(path, ["myword"]);
            var gen = new DictionaryCandidateGenerator(
                new DictionaryAttackConfig(path, IncludeBuiltInCommonList: true, Rules: WordRules.None));

            var candidates = gen.Generate().ToList();
            Assert.Equal("password", candidates[0]);        // built-in first
            Assert.Equal("myword", candidates[^1]);          // file last
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Blank_lines_in_wordlist_are_skipped()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(path, ["a", "", "b"]);
            var gen = new DictionaryCandidateGenerator(
                new DictionaryAttackConfig(path, IncludeBuiltInCommonList: false, Rules: WordRules.None));

            Assert.Equal(["a", "b"], gen.Generate().ToList());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Resume_skips_emitted_candidates_no_rules()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(path, ["one", "two", "three"]);
            var gen = new DictionaryCandidateGenerator(
                new DictionaryAttackConfig(path, IncludeBuiltInCommonList: false, Rules: WordRules.None));

            // With no rules each word is one candidate; skip the first 2 candidates.
            var resumed = gen.GenerateFrom(DictionaryCandidateGenerator.MakeResumeToken(2)).ToList();
            Assert.Equal(["three"], resumed);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Resume_counts_rule_variants_not_base_words()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(path, ["cat", "dog"]);
            var gen = new DictionaryCandidateGenerator(
                new DictionaryAttackConfig(path, IncludeBuiltInCommonList: false, Rules: WordRules.Capitalize));

            // Full stream: cat, Cat, CAT, dog, Dog, DOG. Resuming after 3 emitted candidates
            // (cat, Cat, CAT) continues mid-stream at the second base word.
            var resumed = gen.GenerateFrom(DictionaryCandidateGenerator.MakeResumeToken(3)).ToList();
            Assert.Equal(["dog", "Dog", "DOG"], resumed);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Config_with_no_source_throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new DictionaryCandidateGenerator(
                new DictionaryAttackConfig(WordlistPath: null, IncludeBuiltInCommonList: false, Rules: WordRules.None)));
    }
}
