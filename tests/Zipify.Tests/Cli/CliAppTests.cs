using Zipify.Cli;
using Zipify.Core.Providers;

namespace Zipify.Tests.Cli;

// CapturingRunner implements Zipify.Core.Providers.IProcessRunner.

[Collection("native-7z")]
public sealed class CliAppTests : IDisposable
{
    private readonly string _work = Directory.CreateTempSubdirectory("zipify_cli_").FullName;
    private readonly CapturingRunner _runner = new();
    private readonly CliApp _app;

    public CliAppTests()
    {
        _app = new CliApp(ArchiveServiceProvider.CreateDefault(), _runner, "zipify.exe");
    }

    private sealed class CapturingRunner : IProcessRunner
    {
        public string? FileName { get; private set; }
        public IReadOnlyList<string>? Args { get; private set; }
        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken ct = default)
        {
            FileName = fileName; Args = arguments;
            return Task.FromResult(new ProcessResult(0, "ok\n", ""));
        }
    }

    private async Task<(int code, string outText, string errText)> Run(params string[] args)
    {
        var o = new StringWriter(); var e = new StringWriter();
        var code = await _app.RunAsync(args, o, e);
        return (code, o.ToString(), e.ToString());
    }

    [Fact]
    public async Task No_args_prints_usage_and_returns_nonzero()
    {
        var (code, outText, _) = await Run();
        Assert.NotEqual(0, code);
        Assert.Contains("Zipify CLI", outText);
    }

    [Fact]
    public async Task Create_list_test_extract_round_trip()
    {
        var src = Path.Combine(_work, "hello.txt");
        await File.WriteAllTextAsync(src, "hello cli");
        var archive = Path.Combine(_work, "out.zip");

        var (createCode, createOut, _) = await Run("create", archive, src);
        Assert.Equal(0, createCode);
        Assert.True(File.Exists(archive));
        Assert.Contains("Created", createOut);

        var (listCode, listOut, _) = await Run("list", archive);
        Assert.Equal(0, listCode);
        Assert.Contains("hello.txt", listOut);

        var (testCode, testOut, _) = await Run("test", archive);
        Assert.Equal(0, testCode);
        Assert.False(string.IsNullOrWhiteSpace(testOut));

        var dest = Path.Combine(_work, "out");
        var (exCode, _, _) = await Run("extract", archive, "--out", dest, "--overwrite");
        Assert.Equal(0, exCode);
        Assert.True(File.Exists(Path.Combine(dest, "hello.txt")));
    }

    [Fact]
    public async Task Hash_computes_and_verifies()
    {
        var file = Path.Combine(_work, "abc.txt");
        await File.WriteAllTextAsync(file, "abc");

        var (code, outText, _) = await Run("hash", file, "--algo", "sha256");
        Assert.Equal(0, code);
        var digest = outText.Trim();
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", digest);

        var (okCode, okOut, _) = await Run("hash", file, "--verify", digest);
        Assert.Equal(0, okCode);
        Assert.Contains("OK", okOut);

        var (badCode, _, _) = await Run("hash", file, "--verify", new string('0', 64));
        Assert.NotEqual(0, badCode);
    }

    [Fact]
    public async Task Schedule_add_invokes_schtasks_with_expected_arguments()
    {
        var (code, _, _) = await Run("schedule", "add",
            "--name", "Nightly", "--source", _work, "--out", Path.Combine(_work, "bk.7z"), "--daily", "01:15");

        Assert.Equal(0, code);
        Assert.Equal("schtasks.exe", _runner.FileName);
        Assert.NotNull(_runner.Args);
        Assert.Contains("/Create", _runner.Args!);
        Assert.Contains(@"Zipify\Nightly", _runner.Args!);
        Assert.Contains("01:15", _runner.Args!);
    }

    [Fact]
    public async Task Schedule_add_warns_that_passwords_are_not_stored()
    {
        var (_, _, errText) = await Run("schedule", "add",
            "--name", "N", "--source", _work, "--out", Path.Combine(_work, "b.zip"),
            "--daily", "03:00", "--password", "secret");
        Assert.Contains("ignored for scheduled tasks", errText);
    }

    [Fact]
    public async Task Gpu_requires_exactly_one_of_wordlist_or_mask()
    {
        var archive = Path.Combine(_work, "g.zip");
        var src = Path.Combine(_work, "s.txt");
        await File.WriteAllTextAsync(src, "x");
        await Run("create", archive, src);

        // Neither wordlist nor mask → usage error.
        var (noneCode, _, noneErr) = await Run("gpu", archive);
        Assert.Equal(2, noneCode);
        Assert.Contains("exactly one", noneErr);

        // Both → usage error.
        var (bothCode, _, _) = await Run("gpu", archive, "--wordlist", "w.txt", "--mask", "?d?d");
        Assert.Equal(2, bothCode);
    }

    [Fact]
    public async Task Gpu_rejects_unsupported_format()
    {
        var tar = Path.Combine(_work, "a.tar");
        var src = Path.Combine(_work, "t.txt");
        await File.WriteAllTextAsync(src, "x");
        await Run("create", tar, src);

        var (code, _, errText) = await Run("gpu", tar, "--mask", "?d?d");
        Assert.NotEqual(0, code);
        Assert.Contains("ZIP and 7z", errText);
    }

    public void Dispose()
    {
        try { Directory.Delete(_work, recursive: true); } catch { /* best effort */ }
    }
}
