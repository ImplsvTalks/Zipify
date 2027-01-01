using Zipify.Recovery.Generators;
using Zipify.Recovery.Models;

namespace Zipify.Tests.Recovery;

public class WordRuleEngineTests
{
    [Fact]
    public void No_rules_yields_only_the_base_word()
    {
        var result = WordRuleEngine.Expand("cat", WordRules.None).ToList();
        Assert.Equal(["cat"], result);
    }

    [Fact]
    public void Base_word_is_always_first()
    {
        var result = WordRuleEngine.Expand("cat", WordRules.Capitalize | WordRules.Leetspeak).ToList();
        Assert.Equal("cat", result[0]);
    }

    [Fact]
    public void Capitalize_yields_title_case_and_all_upper()
    {
        var result = WordRuleEngine.Expand("cat", WordRules.Capitalize).ToList();
        Assert.Equal(["cat", "Cat", "CAT"], result);
    }

    [Fact]
    public void Capitalize_and_append_numbers_compose_into_title_case_plus_number()
    {
        // The whole point of composition: Capitalize + AppendCommonNumbers must be able to
        // produce "Taxinomy123" (title case AND a number suffix together), not only
        // "Taxinomy" or "taxinomy123" separately.
        var result = WordRuleEngine
            .Expand("taxinomy", WordRules.Capitalize | WordRules.AppendCommonNumbers)
            .ToList();

        Assert.Equal("taxinomy", result[0]);          // plain word still first
        Assert.Contains("Taxinomy123", result);       // composed: title case + number
        Assert.Contains("TAXINOMY123", result);       // composed: all-upper + number
        Assert.Contains("taxinomy123", result);       // as-typed + number
        Assert.Contains("Taxinomy", result);          // title case alone
    }

    [Fact]
    public void Capitalize_and_append_digit_compose()
    {
        var result = WordRuleEngine
            .Expand("dragon", WordRules.Capitalize | WordRules.AppendDigits)
            .ToList();
        Assert.Contains("Dragon9", result);
    }

    [Fact]
    public void Leet_composes_onto_capitalized_stem()
    {
        var result = WordRuleEngine
            .Expand("taxinomy", WordRules.Capitalize | WordRules.Leetspeak)
            .ToList();
        Assert.Contains("T4x1n0my", result);           // title case + leet together
    }

    [Fact]
    public void Leetspeak_substitutes_known_letters()
    {
        var result = WordRuleEngine.Expand("password", WordRules.Leetspeak).ToList();
        Assert.Contains("p455w0rd", result);
    }

    [Fact]
    public void Reverse_reverses_the_word()
    {
        var result = WordRuleEngine.Expand("abc", WordRules.ReverseWord).ToList();
        Assert.Equal(["abc", "cba"], result);
    }

    [Fact]
    public void Reverse_then_capitalize_compose_into_title_case_of_the_reversed_word()
    {
        // "pulkit" reversed is "tiklup"; title-casing THAT gives "Tiklup". A case-then-reverse
        // order would never produce it, so this guards the composition order.
        var result = WordRuleEngine
            .Expand("pulkit", WordRules.ReverseWord | WordRules.Capitalize)
            .ToList();
        Assert.Contains("tiklup", result);
        Assert.Contains("Tiklup", result);
        Assert.Contains("TIKLUP", result);
    }

    [Fact]
    public void Reverse_capitalize_number_and_symbol_compose_into_the_full_pattern()
    {
        // The whole "Tiklup123@" shape: reverse + title-case + number + symbol, together.
        var rules = WordRules.ReverseWord | WordRules.Capitalize
                  | WordRules.AppendCommonNumbers | WordRules.AppendSymbols;
        var result = WordRuleEngine.Expand("pulkit", rules).ToList();
        Assert.Contains("Tiklup123@", result);
    }

    [Fact]
    public void AppendSymbols_covers_symbol_and_number_symbol_suffixes()
    {
        var result = WordRuleEngine
            .Expand("pump", WordRules.AppendSymbols | WordRules.AppendCommonNumbers)
            .ToList();
        Assert.Contains("pump!", result);
        Assert.Contains("pump@", result);
        Assert.Contains("pump123!", result);
        Assert.Contains("pump123@", result);
    }

    [Fact]
    public void AppendDigits_adds_single_digits_zero_through_nine()
    {
        var result = WordRuleEngine.Expand("cat", WordRules.AppendDigits).ToList();
        Assert.Equal(["cat", "cat0", "cat1", "cat2", "cat3", "cat4", "cat5", "cat6", "cat7", "cat8", "cat9"], result);
    }

    [Fact]
    public void AppendCommonNumbers_covers_the_word_plus_number_pattern()
    {
        var result = WordRuleEngine.Expand("pump", WordRules.AppendCommonNumbers).ToList();
        Assert.Equal("pump", result[0]);
        Assert.Contains("pump1234", result);   // the classic word+4-digit pattern
        Assert.Contains("pump123", result);
        Assert.Contains("pump2024", result);
        Assert.Contains("pump00", result);
    }

    [Fact]
    public void Duplicate_variants_are_removed_preserving_order()
    {
        // "aba" reversed is "aba" (a palindrome): the reverse must not be emitted twice.
        var result = WordRuleEngine.Expand("aba", WordRules.ReverseWord).ToList();
        Assert.Equal(["aba"], result);
    }
}
