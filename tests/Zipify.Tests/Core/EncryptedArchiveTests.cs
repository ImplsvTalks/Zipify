using Zipify.Core;
using Zipify.Core.Models;
using Zipify.Core.Providers;

namespace Zipify.Tests.Core;

/// <summary>
/// Exercises the native 7z.dll create path: AES-256 ZIP and 7z (incl. header encryption),
/// then reads them back through SharpCompress to prove the round-trip and the password behavior.
/// These tests require the native 7z.dll in the test output (7z.libs package).
/// </summary>
[Collection("native-7z")]
public sealed class EncryptedArchiveTests : IDisposable
{
    private readonly string _work = Directory.CreateTempSubdirectory("zipify_enc_").FullName;
    private readonly ArchiveServiceProvider _provider = ArchiveServiceProvider.CreateDefault();
    private const string Password = "Correct-Horse-Battery-Staple-9";

    private string Path(params string[] p) => System.IO.Path.Combine([_work, .. p]);

    private (string file, byte[] bytes) MakeSource()
    {
        var srcDir = Path("src");
        Directory.CreateDirectory(srcDir);
        var bytes = Enumerable.Range(0, 2048).Select(i => (byte)(i % 251)).ToArray();
        var file = System.IO.Path.Combine(srcDir, "secret.bin");
        File.WriteAllBytes(file, bytes);
        return (file, bytes);
    }

    [Theory]
    [InlineData(ArchiveFormat.Zip, false)]
    [InlineData(ArchiveFormat.SevenZip, false)]
    [InlineData(ArchiveFormat.SevenZip, true)] // encrypted headers
    public async Task Encrypted_create_then_read_roundtrips_with_password(ArchiveFormat format, bool encryptHeaders)
    {
        var (srcFile, bytes) = MakeSource();
        var archivePath = Path($"enc.{format}".ToLowerInvariant());
        var service = _provider.GetService(format);

        await service.CreateAsync(archivePath, [new SourceItem(srcFile, EntryPath: "secret.bin")],
            new CreateOptions
            {
                Format = format,
                Password = Password,
                Encryption = EncryptionMethod.Aes256,
                EncryptHeaders = encryptHeaders,
            });

        Assert.True(File.Exists(archivePath));

        // Correct password: list + extract + byte-compare.
        var entries = await service.ListAsync(archivePath, Password);
        Assert.Contains(entries, e => e.Path == "secret.bin");

        var outDir = Path("out");
        await service.ExtractAsync(archivePath, new ExtractOptions
        {
            DestinationDirectory = outDir,
            Password = Password,
            OverwritePolicy = OverwritePolicy.Overwrite,
        });
        Assert.Equal(bytes, await File.ReadAllBytesAsync(System.IO.Path.Combine(outDir, "secret.bin")));
    }

    [Fact]
    public async Task Wrong_password_is_rejected_on_extract()
    {
        var (srcFile, _) = MakeSource();
        var archivePath = Path("wrong.zip");
        var service = _provider.GetService(ArchiveFormat.Zip);
        await service.CreateAsync(archivePath, [new SourceItem(srcFile, EntryPath: "secret.bin")],
            new CreateOptions { Format = ArchiveFormat.Zip, Password = Password, Encryption = EncryptionMethod.Aes256 });

        await Assert.ThrowsAsync<InvalidPasswordException>(() =>
            service.ExtractAsync(archivePath, new ExtractOptions
            {
                DestinationDirectory = Path("out_wrong"),
                Password = "not-the-password",
                OverwritePolicy = OverwritePolicy.Overwrite,
            }));
    }

    [Fact]
    public async Task Split_volumes_produce_multiple_parts()
    {
        // A larger payload split into small volumes should yield .001/.002... parts.
        var srcDir = Path("bigsrc");
        Directory.CreateDirectory(srcDir);
        var big = System.IO.Path.Combine(srcDir, "big.bin");
        // Incompressible (random) data so the compressed size actually exceeds the volume size.
        var payload = new byte[300_000];
        System.Security.Cryptography.RandomNumberGenerator.Fill(payload);
        await File.WriteAllBytesAsync(big, payload);

        var archivePath = Path("split.7z");
        var service = _provider.GetService(ArchiveFormat.SevenZip);
        await service.CreateAsync(archivePath, [new SourceItem(big, EntryPath: "big.bin")],
            new CreateOptions { Format = ArchiveFormat.SevenZip, VolumeSizeBytes = 100_000 });

        var parts = Directory.GetFiles(_work, "split.7z.*");
        Assert.True(parts.Length >= 2, $"expected multiple volume parts, got {parts.Length}");
    }

    public void Dispose()
    {
        try { Directory.Delete(_work, recursive: true); } catch { /* best effort */ }
    }
}
