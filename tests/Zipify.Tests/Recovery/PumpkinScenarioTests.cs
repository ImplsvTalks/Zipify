using Zipify.Core.Models;
using Zipify.Core.Providers;
using Zipify.Recovery.Engine;
using Zipify.Recovery.Generators;
using Zipify.Recovery.Models;
using Zipify.Recovery.Verification;

namespace Zipify.Tests.Recovery;

/// <summary>
/// Reproduces the real-world report: password "pumpkin" (a 7-letter dictionary word).
/// Confirms the engine/verifier are correct — it is found the instant the word is in the
/// candidate stream (built-in list OR a supplied wordlist) — and documents why a pure
/// brute-force mask of a 7-char word is not a realistic path.
/// </summary>
[Collection("native-7z")]
public sealed class PumpkinScenarioTests : IDisposable
{
    private readonly string _work = Directory.CreateTempSubdirectory("zipify_pumpkin_").FullName;
    private readonly ArchiveServiceProvider _provider = ArchiveServiceProvider.CreateDefault();

    private async Task<string> MakeEncryptedZip(string password)
    {
        var file = System.IO.Path.Combine(_work, "note.txt");
        await File.WriteAllTextAsync(file, "jack-o-lantern");
        var archivePath = System.IO.Path.Combine(_work, "locked.zip");
        await _provider.GetService(ArchiveFormat.Zip).CreateAsync(
            archivePath, [new SourceItem(file, EntryPath: "note.txt")],
            new CreateOptions { Format = ArchiveFormat.Zip, Password = password, Encryption = EncryptionMethod.Aes256 });
        return archivePath;
    }

    [Fact]
    public async Task Pumpkin_is_recovered_from_a_supplied_wordlist()
    {
        var archivePath = await MakeEncryptedZip("pumpkin");

        // A tiny wordlist that happens to contain the password (as rockyou.txt etc. would).
        var wordlist = System.IO.Path.Combine(_work, "words.txt");
        await File.WriteAllLinesAsync(wordlist, ["autumn", "halloween", "pumpkin", "harvest", "october"]);

        var engine = new RecoveryEngine(new CandidateGeneratorFactory(), new ArchivePasswordVerifierFactory(_provider));
        var config = new AttackConfig(AttackKind.Dictionary,
            new DictionaryAttackConfig(wordlist, IncludeBuiltInCommonList: false, WordRules.None), null,
            DegreeOfParallelism: 4);

        var result = await engine.RunAsync(archivePath, config);

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("pumpkin", result.Password);
    }

    [Fact]
    public async Task Pumpkin_is_recovered_from_the_bundled_builtin_list()
    {
        var archivePath = await MakeEncryptedZip("pumpkin");

        // No user wordlist — only the bundled built-in list. After bundling the curated
        // wordlist, "pumpkin" (an everyday word) is now found out of the box.
        var engine = new RecoveryEngine(new CandidateGeneratorFactory(), new ArchivePasswordVerifierFactory(_provider));
        var config = new AttackConfig(AttackKind.Dictionary,
            new DictionaryAttackConfig(null, IncludeBuiltInCommonList: true, WordRules.None), null,
            DegreeOfParallelism: 4);

        var result = await engine.RunAsync(archivePath, config);

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("pumpkin", result.Password);
    }

    [Fact]
    public async Task Pump1234_is_recovered_with_the_append_numbers_rule()
    {
        var archivePath = await MakeEncryptedZip("pump1234");

        // "pump" is a bundled word; the AppendCommonNumbers rule produces pump+1234.
        var engine = new RecoveryEngine(new CandidateGeneratorFactory(), new ArchivePasswordVerifierFactory(_provider));
        var config = new AttackConfig(AttackKind.Dictionary,
            new DictionaryAttackConfig(null, IncludeBuiltInCommonList: true, WordRules.AppendCommonNumbers), null,
            DegreeOfParallelism: 4);

        var result = await engine.RunAsync(archivePath, config);

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("pump1234", result.Password);
    }

    [Fact]
    public async Task Taxinomy123_is_recovered_when_the_base_word_is_in_the_wordlist()
    {
        var archivePath = await MakeEncryptedZip("Taxinomy123");

        // The base word ("taxinomy", lowercase) is in the supplied list. With composed rules,
        // Capitalize + AppendCommonNumbers together must produce "Taxinomy123".
        var wordlist = System.IO.Path.Combine(_work, "words.txt");
        await File.WriteAllLinesAsync(wordlist, ["biology", "taxinomy", "chemistry"]);

        var engine = new RecoveryEngine(new CandidateGeneratorFactory(), new ArchivePasswordVerifierFactory(_provider));
        var config = new AttackConfig(AttackKind.Dictionary,
            new DictionaryAttackConfig(wordlist, IncludeBuiltInCommonList: false,
                WordRules.Capitalize | WordRules.AppendCommonNumbers), null,
            DegreeOfParallelism: 4);

        var result = await engine.RunAsync(archivePath, config);

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("Taxinomy123", result.Password);
    }

    [Fact]
    public async Task Name_mixed_with_a_date_is_recovered_from_the_combinator()
    {
        // "john" is a bundled name and "1985" a bundled year; the combinator mixes them.
        var archivePath = await MakeEncryptedZip("john1985");

        var engine = new RecoveryEngine(new CandidateGeneratorFactory(), new ArchivePasswordVerifierFactory(_provider));
        var config = new AttackConfig(AttackKind.Dictionary,
            new DictionaryAttackConfig(
                WordlistPath: null,
                IncludeBuiltInCommonList: false,
                Rules: WordRules.None,
                UseExtendedCatalog: false,
                CombineTokens: true),
            null, DegreeOfParallelism: 4);

        var result = await engine.RunAsync(archivePath, config);

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("john1985", result.Password);
    }

    [Fact]
    public async Task Reversed_name_with_number_and_symbol_is_recovered_from_a_personal_word()
    {
        // "Tiklup123@" = reverse("pulkit") -> "tiklup" -> "Tiklup" + "123" + "@".
        var archivePath = await MakeEncryptedZip("Tiklup123@");

        var rules = WordRules.ReverseWord | WordRules.Capitalize
                  | WordRules.AppendCommonNumbers | WordRules.AppendSymbols;

        var engine = new RecoveryEngine(new CandidateGeneratorFactory(), new ArchivePasswordVerifierFactory(_provider));
        var config = new AttackConfig(AttackKind.Dictionary,
            new DictionaryAttackConfig(
                WordlistPath: null,
                IncludeBuiltInCommonList: false,
                Rules: rules,
                UseExtendedCatalog: false,
                CombineTokens: false,
                PersonalWords: ["pulkit"]),
            null, DegreeOfParallelism: 4);

        var result = await engine.RunAsync(archivePath, config);

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("Tiklup123@", result.Password);
    }

    [Fact]
    public async Task Name_followed_by_a_year_is_recovered_by_a_hybrid_attack()
    {
        // "pulkit1990" = base word "pulkit" + a 4-digit suffix. The hybrid attack brute-forces
        // the digits onto the personal word — the "it started with my name" case.
        var archivePath = await MakeEncryptedZip("pulkit1990");

        var baseWords = new DictionaryAttackConfig(
            WordlistPath: null, IncludeBuiltInCommonList: false, Rules: WordRules.None,
            UseExtendedCatalog: false, CombineTokens: false, PersonalWords: ["pulkit"]);
        var hybrid = new HybridAttackConfig(baseWords, CharsetFlags.Digits, null, 0, 4, AffixPosition.Suffix);

        var engine = new RecoveryEngine(new CandidateGeneratorFactory(), new ArchivePasswordVerifierFactory(_provider));
        var config = new AttackConfig(AttackKind.Hybrid, null, null, DegreeOfParallelism: 4, Hybrid: hybrid);

        var result = await engine.RunAsync(archivePath, config);

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("pulkit1990", result.Password);
    }

    public void Dispose()
    {
        try { Directory.Delete(_work, recursive: true); } catch { /* best effort */ }
    }
}
