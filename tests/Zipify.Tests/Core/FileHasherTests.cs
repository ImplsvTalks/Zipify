using System.Text;
using Zipify.Core.Providers;

namespace Zipify.Tests.Core;

public class FileHasherTests : IDisposable
{
    private readonly string _work = Directory.CreateTempSubdirectory("zipify_hash_").FullName;

    private string WriteFile(string name, string content)
    {
        var path = Path.Combine(_work, name);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }

    [Theory]
    // Known digests of the ASCII string "abc".
    [InlineData(HashAlgorithmKind.Md5, "900150983cd24fb0d6963f7d28e17f72")]
    [InlineData(HashAlgorithmKind.Sha1, "a9993e364706816aba3e25717850c26c9cd0d89d")]
    [InlineData(HashAlgorithmKind.Sha256, "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
    public async Task Computes_known_digests(HashAlgorithmKind kind, string expected)
    {
        var path = WriteFile("abc.txt", "abc");
        var hash = await FileHasher.HashFileAsync(path, kind);
        Assert.Equal(expected, hash);
    }

    [Fact]
    public async Task Verify_accepts_matching_and_ignores_case_label_and_spaces()
    {
        var path = WriteFile("abc.txt", "abc");
        Assert.True(await FileHasher.VerifyFileAsync(path, HashAlgorithmKind.Sha256,
            "SHA256: BA7816BF 8F01CFEA 414140DE 5DAE2223 B00361A3 96177A9C B410FF61 F20015AD"));
    }

    [Fact]
    public async Task Verify_rejects_a_wrong_digest()
    {
        var path = WriteFile("abc.txt", "abc");
        Assert.False(await FileHasher.VerifyFileAsync(path, HashAlgorithmKind.Sha256, new string('0', 64)));
    }

    [Fact]
    public async Task Reports_progress_to_completion()
    {
        var path = WriteFile("data.bin", new string('x', 5_000_000));
        var last = 0.0;
        var progress = new Progress<double>(v => last = v);
        await FileHasher.HashFileAsync(path, HashAlgorithmKind.Sha256, progress);
        // Give the Progress callback (posted to the sync context) a moment on the CI thread pool.
        await Task.Delay(50);
        Assert.Equal(1.0, last, 3);
    }

    public void Dispose()
    {
        try { Directory.Delete(_work, recursive: true); } catch { /* best effort */ }
    }
}
