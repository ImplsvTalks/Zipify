using Zipify.Core.Providers;

namespace Zipify.Tests.Core;

public class SecureDeleteTests : IDisposable
{
    private readonly string _work = Directory.CreateTempSubdirectory("zipify_shred_").FullName;

    [Fact]
    public async Task Shred_removes_the_file()
    {
        var path = Path.Combine(_work, "secret.txt");
        await File.WriteAllTextAsync(path, "top secret contents");

        await SecureDelete.ShredFileAsync(path, passes: 3);

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Shred_clears_a_readonly_attribute_and_still_deletes()
    {
        var path = Path.Combine(_work, "locked.txt");
        await File.WriteAllTextAsync(path, "data");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        await SecureDelete.ShredFileAsync(path, passes: 1);

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Shred_reports_progress_to_completion()
    {
        var path = Path.Combine(_work, "big.bin");
        await File.WriteAllBytesAsync(path, new byte[2_000_000]);
        var last = 0.0;
        await SecureDelete.ShredFileAsync(path, passes: 2, new Progress<double>(v => last = v));
        await Task.Delay(50);
        Assert.Equal(1.0, last, 3);
    }

    [Fact]
    public async Task Shred_throws_for_a_missing_file()
    {
        var path = Path.Combine(_work, "nope.txt");
        await Assert.ThrowsAsync<FileNotFoundException>(() => SecureDelete.ShredFileAsync(path));
    }

    public void Dispose()
    {
        try { Directory.Delete(_work, recursive: true); } catch { /* best effort */ }
    }
}
