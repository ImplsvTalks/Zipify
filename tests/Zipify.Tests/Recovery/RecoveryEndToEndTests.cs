using Zipify.Core.Models;
using Zipify.Core.Providers;
using Zipify.Recovery.Engine;
using Zipify.Recovery.Generators;
using Zipify.Recovery.Models;
using Zipify.Recovery.Verification;

namespace Zipify.Tests.Recovery;

/// <summary>
/// Full pipeline: create a genuinely AES-encrypted archive with a weak password, then recover it
/// with the real engine + verifier (no fakes). Proves Core and Recovery work together end to end.
/// Requires the native 7z.dll (7z.libs) to create the encrypted archive.
/// </summary>
[Collection("native-7z")]
public sealed class RecoveryEndToEndTests : IDisposable
{
    private readonly string _work = Directory.CreateTempSubdirectory("zipify_e2e_").FullName;
    private readonly ArchiveServiceProvider _provider = ArchiveServiceProvider.CreateDefault();

    private string Path(params string[] p) => System.IO.Path.Combine([_work, .. p]);

    private async Task<string> MakeEncryptedZip(string password, ArchiveFormat format = ArchiveFormat.Zip)
    {
        var srcDir = Path("src");
        Directory.CreateDirectory(srcDir);
        var file = System.IO.Path.Combine(srcDir, "note.txt");
        await File.WriteAllTextAsync(file, "the secret is that there is no secret");

        var archivePath = Path($"locked.{format}".ToLowerInvariant());
        await _provider.GetService(format).CreateAsync(
            archivePath, [new SourceItem(file, EntryPath: "note.txt")],
            new CreateOptions { Format = format, Password = password, Encryption = EncryptionMethod.Aes256 });
        return archivePath;
    }

    [Fact]
    public async Task Dictionary_attack_recovers_a_weak_zip_password()
    {
        var archivePath = await MakeEncryptedZip("letmein"); // present in the bundled common list

        var engine = new RecoveryEngine(new CandidateGeneratorFactory(), new ArchivePasswordVerifierFactory(_provider));
        var config = new AttackConfig(AttackKind.Dictionary,
            new DictionaryAttackConfig(null, IncludeBuiltInCommonList: true, WordRules.None), null,
            DegreeOfParallelism: 4);

        var result = await engine.RunAsync(archivePath, config);

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("letmein", result.Password);
    }

    [Fact]
    public async Task Mask_attack_recovers_a_short_password()
    {
        var archivePath = await MakeEncryptedZip("cat"); // 3 lowercase letters

        var engine = new RecoveryEngine(new CandidateGeneratorFactory(), new ArchivePasswordVerifierFactory(_provider));
        var config = new AttackConfig(AttackKind.Mask, null,
            new MaskAttackConfig(CharsetFlags.Lowercase, null, MinLength: 1, MaxLength: 3),
            DegreeOfParallelism: Environment.ProcessorCount);

        var result = await engine.RunAsync(archivePath, config);

        Assert.Equal(RecoveryOutcome.Found, result.Outcome);
        Assert.Equal("cat", result.Password);
    }

    [Fact]
    public async Task Verifier_rejects_wrong_and_accepts_right_password()
    {
        var archivePath = await MakeEncryptedZip("hunter2");
        var verifier = new ArchivePasswordVerifierFactory(_provider).Create(archivePath);

        Assert.False(await verifier.TryPasswordAsync("wrongguess"));
        Assert.True(await verifier.TryPasswordAsync("hunter2"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_work, recursive: true); } catch { /* best effort */ }
    }
}
