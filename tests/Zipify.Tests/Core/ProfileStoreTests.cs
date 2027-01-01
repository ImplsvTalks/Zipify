using Zipify.Core.Models;
using Zipify.Core.Providers;

namespace Zipify.Tests.Core;

public class ProfileStoreTests : IDisposable
{
    private readonly string _work = Directory.CreateTempSubdirectory("zipify_profiles_").FullName;

    private string PathFor(string name) => System.IO.Path.Combine(_work, name);

    [Fact]
    public async Task Missing_file_yields_the_defaults()
    {
        var store = new ProfileStore(PathFor("none.json"));
        var profiles = await store.LoadAsync();
        Assert.NotEmpty(profiles);
        Assert.Contains(profiles, p => p.Name == "Balanced 7z");
    }

    [Fact]
    public async Task Saved_profiles_round_trip()
    {
        var path = PathFor("p.json");
        var store = new ProfileStore(path);
        var original = new List<ArchiveProfile>
        {
            new() { Name = "My backup", Format = ArchiveFormat.SevenZip, Level = CompressionLevel.Ultra,
                    Encryption = EncryptionMethod.Aes256, EncryptHeaders = true, Solid = true,
                    VolumeSizeBytes = 2L * 1024 * 1024 * 1024 },
        };

        await store.SaveAsync(original);
        var loaded = await new ProfileStore(path).LoadAsync();

        var p = Assert.Single(loaded);
        Assert.Equal("My backup", p.Name);
        Assert.Equal(ArchiveFormat.SevenZip, p.Format);
        Assert.Equal(CompressionLevel.Ultra, p.Level);
        Assert.Equal(EncryptionMethod.Aes256, p.Encryption);
        Assert.True(p.EncryptHeaders);
        Assert.True(p.Solid);
        Assert.Equal(2L * 1024 * 1024 * 1024, p.VolumeSizeBytes);
    }

    [Fact]
    public async Task Corrupt_file_falls_back_to_defaults()
    {
        var path = PathFor("bad.json");
        await File.WriteAllTextAsync(path, "{ not valid json ]");
        var loaded = await new ProfileStore(path).LoadAsync();
        Assert.NotEmpty(loaded);
    }

    [Fact]
    public void Profile_builds_create_options_with_password_and_comment()
    {
        var profile = ProfileStore.Defaults.First(p => p.Encryption == EncryptionMethod.Aes256);
        var opts = profile.ToCreateOptions("secret", "my comment");
        Assert.Equal("secret", opts.Password);
        Assert.Equal("my comment", opts.Comment);
        Assert.Equal(EncryptionMethod.Aes256, opts.Encryption);
        Assert.True(opts.EncryptHeaders);
    }

    public void Dispose()
    {
        try { Directory.Delete(_work, recursive: true); } catch { /* best effort */ }
    }
}
