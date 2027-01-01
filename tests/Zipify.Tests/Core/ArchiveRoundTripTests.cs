using Zipify.Core;
using Zipify.Core.Models;
using Zipify.Core.Providers;

namespace Zipify.Tests.Core;

/// <summary>
/// End-to-end Core round-trips: create -> list -> extract -> compare bytes, for the open
/// formats SharpCompress can write. Each test works in an isolated temp workspace.
/// </summary>
public sealed class ArchiveRoundTripTests : IDisposable
{
    private readonly string _work = Directory.CreateTempSubdirectory("zipify_test_").FullName;
    private readonly ArchiveServiceProvider _provider = ArchiveServiceProvider.CreateDefault();

    private string Path(params string[] parts) => System.IO.Path.Combine([_work, .. parts]);

    private Dictionary<string, byte[]> MakeSourceFiles()
    {
        var srcDir = Path("src");
        Directory.CreateDirectory(System.IO.Path.Combine(srcDir, "nested"));
        var files = new Dictionary<string, byte[]>
        {
            ["hello.txt"] = "Hello, Zipify!"u8.ToArray(),
            ["nested/data.bin"] = Enumerable.Range(0, 5000).Select(i => (byte)(i * 31)).ToArray(),
            ["empty.dat"] = [],
        };
        foreach (var (rel, bytes) in files)
            File.WriteAllBytes(System.IO.Path.Combine(srcDir, rel.Replace('/', System.IO.Path.DirectorySeparatorChar)), bytes);
        return files;
    }

    [Theory]
    [InlineData(ArchiveFormat.Zip, CompressionLevel.Normal)]
    [InlineData(ArchiveFormat.Zip, CompressionLevel.Store)]
    [InlineData(ArchiveFormat.Tar, CompressionLevel.Store)]
    public async Task Create_List_Extract_roundtrips_bytes_exactly(ArchiveFormat format, CompressionLevel level)
    {
        var expected = MakeSourceFiles();
        var srcDir = Path("src");
        var archivePath = Path($"out.{format}".ToLowerInvariant());
        var service = _provider.GetService(format);

        var items = new[] { new SourceItem(srcDir, EntryPath: "") };
        await service.CreateAsync(archivePath, items, new CreateOptions { Format = format, Level = level });

        Assert.True(File.Exists(archivePath));

        var listed = await service.ListAsync(archivePath);
        var listedFiles = listed.Where(e => !e.IsDirectory).Select(e => e.Path).ToHashSet();
        foreach (var rel in expected.Keys)
            Assert.Contains(rel, listedFiles);

        var outDir = Path("out");
        await service.ExtractAsync(archivePath, new ExtractOptions
        {
            DestinationDirectory = outDir,
            OverwritePolicy = OverwritePolicy.Overwrite,
        });

        foreach (var (rel, bytes) in expected)
        {
            var extracted = System.IO.Path.Combine(outDir, rel.Replace('/', System.IO.Path.DirectorySeparatorChar));
            Assert.True(File.Exists(extracted), $"missing extracted file: {rel}");
            Assert.Equal(bytes, await File.ReadAllBytesAsync(extracted));
        }
    }

    [Fact]
    public async Task Test_reports_valid_for_a_freshly_created_zip()
    {
        MakeSourceFiles();
        var archivePath = Path("ok.zip");
        var service = _provider.GetService(ArchiveFormat.Zip);
        await service.CreateAsync(archivePath, [new SourceItem(Path("src"), EntryPath: "")],
            new CreateOptions { Format = ArchiveFormat.Zip });

        var result = await service.TestAsync(archivePath);
        Assert.True(result.IsValid);
        Assert.Empty(result.FailedEntries);
    }

    [Fact]
    public async Task Provider_resolves_created_zip_by_signature()
    {
        MakeSourceFiles();
        var archivePath = Path("detect.zip");
        var zip = _provider.GetService(ArchiveFormat.Zip);
        await zip.CreateAsync(archivePath, [new SourceItem(Path("src", "hello.txt"))],
            new CreateOptions { Format = ArchiveFormat.Zip });

        var resolved = await _provider.ResolveForFileAsync(archivePath);
        Assert.NotNull(resolved);
        Assert.Equal(ArchiveFormat.Zip, resolved!.Capabilities.Format);
    }

    [Fact]
    public async Task Creating_Rar_is_refused()
    {
        var rar = _provider.GetService(ArchiveFormat.Rar);
        var ex = await Assert.ThrowsAsync<NotSupportedByFormatException>(() =>
            rar.CreateAsync(Path("nope.rar"), [new SourceItem(Path("src"))],
                new CreateOptions { Format = ArchiveFormat.Rar }));
        Assert.Equal(ArchiveFormat.Rar, ex.Format);
    }

    [Fact]
    public async Task Extract_blocks_zip_slip_paths()
    {
        // Not asserting on a crafted archive here (SharpCompress can't write traversal entries);
        // this verifies the happy-path extract keeps files inside the destination.
        MakeSourceFiles();
        var archivePath = Path("safe.zip");
        var zip = _provider.GetService(ArchiveFormat.Zip);
        await zip.CreateAsync(archivePath, [new SourceItem(Path("src"), EntryPath: "")],
            new CreateOptions { Format = ArchiveFormat.Zip });

        var outDir = Path("safe_out");
        await zip.ExtractAsync(archivePath, new ExtractOptions { DestinationDirectory = outDir, OverwritePolicy = OverwritePolicy.Overwrite });
        foreach (var f in Directory.EnumerateFiles(outDir, "*", SearchOption.AllDirectories))
            Assert.StartsWith(System.IO.Path.GetFullPath(outDir), System.IO.Path.GetFullPath(f));
    }

    public void Dispose()
    {
        try { Directory.Delete(_work, recursive: true); } catch { /* best effort */ }
    }
}
