using Zipify.Recovery.Generators;

namespace Zipify.Tests.Recovery;

public class WordCatalogTests
{
    [Fact]
    public void Bundled_libraries_are_embedded_and_non_empty()
    {
        Assert.NotEmpty(WordCatalog.Names());
        Assert.NotEmpty(WordCatalog.Materials());
        Assert.NotEmpty(WordCatalog.ExtraWords());
    }

    [Fact]
    public void Names_include_common_first_and_last_names()
    {
        var names = WordCatalog.Names().ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("john", names);
        Assert.Contains("maria", names);
        Assert.Contains("smith", names);
    }

    [Fact]
    public void Materials_include_expected_substances()
    {
        var mats = WordCatalog.Materials().ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("steel", mats);
        Assert.Contains("gold", mats);
        Assert.Contains("diamond", mats);
    }

    [Fact]
    public void Dates_cover_years_and_birthday_forms()
    {
        // Enough to confirm shape without enumerating the whole (large) sequence.
        var sample = WordCatalog.Dates().Take(5000).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("2024", sample);  // recent 4-digit year (emitted early)
        Assert.Contains("1990", sample);  // older year
        Assert.Contains("00", sample);    // 2-digit year
    }

    [Fact]
    public void Combinations_mix_tokens_with_each_separator_and_both_orders()
    {
        var pool = new[] { "john", "1985" };
        var combos = WordCatalog.Combinations(pool).ToList();

        Assert.Contains("john1985", combos);   // no separator
        Assert.Contains("1985john", combos);    // reversed order
        Assert.Contains("john_1985", combos);   // underscore
        Assert.Contains("john-1985", combos);
        Assert.Contains("john.1985", combos);
        Assert.Contains("john!1985", combos);
        Assert.Contains("john@1985", combos);

        // Same token joined to itself with no separator is skipped (not "johnjohn").
        Assert.DoesNotContain("johnjohn", combos);
        // …but with a separator it is allowed (people do "john_john").
        Assert.Contains("john_john", combos);
    }

    [Fact]
    public void Combinable_pool_is_deduped_case_insensitively()
    {
        var pool = WordCatalog.CombinablePool();
        var distinct = pool.Distinct(StringComparer.OrdinalIgnoreCase).Count();
        Assert.Equal(distinct, pool.Count);
        Assert.NotEmpty(pool);
    }
}
