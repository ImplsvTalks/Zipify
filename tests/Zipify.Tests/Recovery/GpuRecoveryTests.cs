using Zipify.Core.Models;
using Zipify.Core.Providers;
using Zipify.Recovery.Gpu;

namespace Zipify.Tests.Recovery;

public sealed class GpuRecoveryTests
{
    // ---- HashcatSupport mapping ----

    [Theory]
    [InlineData(ArchiveFormat.Zip, 13600, "$zip2$", "zip2john")]
    [InlineData(ArchiveFormat.SevenZip, 11600, "$7z$", "7z2john")]
    public void Support_maps_mode_marker_and_tool(ArchiveFormat fmt, int mode, string marker, string tool)
    {
        Assert.True(HashcatSupport.IsSupported(fmt));
        Assert.Equal(mode, HashcatSupport.ModeFor(fmt));
        Assert.Equal(marker, HashcatSupport.HashMarker(fmt));
        Assert.Equal(tool, HashcatSupport.DefaultJohnTool(fmt));
    }

    [Theory]
    [InlineData(ArchiveFormat.Rar)]
    [InlineData(ArchiveFormat.Tar)]
    [InlineData(ArchiveFormat.GZip)]
    public void Support_rejects_unsupported_formats(ArchiveFormat fmt)
    {
        Assert.False(HashcatSupport.IsSupported(fmt));
        Assert.Throws<NotSupportedException>(() => HashcatSupport.ModeFor(fmt));
    }

    // ---- HashcatCommandBuilder ----

    [Fact]
    public void CommandBuilder_wordlist_argv_is_exact()
    {
        var argv = HashcatCommandBuilder.Build(13600, new HashcatAttack.Wordlist("rockyou.txt"), "h.txt", "out.txt");
        Assert.Equal(
            new[] { "-m", "13600", "-a", "0", "--quiet", "--potfile-disable", "--outfile", "out.txt", "--outfile-format", "2", "h.txt", "rockyou.txt" },
            argv);
    }

    [Fact]
    public void CommandBuilder_mask_uses_attack_mode_3()
    {
        var argv = HashcatCommandBuilder.Build(11600, new HashcatAttack.Mask("?d?d?d?d"), "h.txt", "out.txt");
        Assert.Equal("-a", argv[2]);
        Assert.Equal("3", argv[3]);
        Assert.Equal("?d?d?d?d", argv[^1]);
        Assert.Equal("11600", argv[1]);
    }

    // ---- ArchiveHashExtractor.FindHash parsing ----

    [Fact]
    public void FindHash_strips_filename_prefix_even_with_drive_colon()
    {
        const string line = @"C:\Users\me\secret.zip:$zip2$*0*3*0*abc*def*$/zip2$";
        var hash = ArchiveHashExtractor.FindHash(line, "$zip2$");
        Assert.Equal("$zip2$*0*3*0*abc*def*$/zip2$", hash);
    }

    [Fact]
    public void FindHash_handles_7z_token_to_end_of_line()
    {
        const string text = "archive.7z:$7z$2$19$0$...$1234\nsome trailing log line";
        var hash = ArchiveHashExtractor.FindHash(text, "$7z$");
        Assert.Equal("$7z$2$19$0$...$1234", hash);
    }

    [Fact]
    public void FindHash_returns_null_when_no_marker()
    {
        Assert.Null(ArchiveHashExtractor.FindHash("no hash here\nstill nothing", "$zip2$"));
        Assert.Null(ArchiveHashExtractor.FindHash("", "$zip2$"));
    }

    // ---- End-to-end engine with a scripted fake runner ----

    /// <summary>
    /// Fake runner: when zip2john/7z2john is invoked it emits a hash line; when hashcat is
    /// invoked it writes <see cref="_crackedPassword"/> (if any) to the --outfile path.
    /// </summary>
    private sealed class ScriptedRunner(string johnOutput, string? crackedPassword) : IProcessRunner
    {
        public List<(string File, IReadOnlyList<string> Args)> Calls { get; } = [];

        public async Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken ct = default)
        {
            Calls.Add((fileName, arguments));
            var name = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
            if (name is "zip2john" or "7z2john")
                return new ProcessResult(0, johnOutput, "");

            // hashcat: honor --outfile by writing the cracked password there, if we have one.
            if (crackedPassword is not null)
            {
                var i = arguments.ToList().IndexOf("--outfile");
                if (i >= 0 && i + 1 < arguments.Count)
                    await File.WriteAllTextAsync(arguments[i + 1], crackedPassword + "\n", ct);
            }
            return new ProcessResult(crackedPassword is not null ? 0 : 1, "", "");
        }
    }

    [Fact]
    public async Task Engine_recovers_password_from_hashcat_outfile()
    {
        var archive = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".zip");
        await File.WriteAllTextAsync(archive, "placeholder");
        try
        {
            var runner = new ScriptedRunner($"{archive}:$zip2$*0*3*0*aa*bb*$/zip2$", "hunter2");
            var engine = new HashcatRecoveryEngine(runner);

            var result = await engine.RunAsync(ArchiveFormat.Zip, archive, new HashcatAttack.Wordlist("words.txt"), new GpuToolPaths());

            Assert.True(result.Found);
            Assert.Equal("hunter2", result.Password);
            Assert.Equal(13600, result.Mode);

            // zip2john was called on the archive; hashcat was called with the extracted hash file.
            Assert.Contains(runner.Calls, c => Path.GetFileNameWithoutExtension(c.File) == "zip2john" && c.Args[0] == archive);
            Assert.Contains(runner.Calls, c => Path.GetFileNameWithoutExtension(c.File) == "hashcat");
        }
        finally { File.Delete(archive); }
    }

    [Fact]
    public async Task Engine_reports_not_found_when_hashcat_writes_nothing()
    {
        var archive = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".7z");
        await File.WriteAllTextAsync(archive, "placeholder");
        try
        {
            var runner = new ScriptedRunner($"{archive}:$7z$2$19$0$x$y$z", crackedPassword: null);
            var engine = new HashcatRecoveryEngine(runner);

            var result = await engine.RunAsync(ArchiveFormat.SevenZip, archive, new HashcatAttack.Mask("?d?d?d?d"), new GpuToolPaths());

            Assert.False(result.Found);
            Assert.Null(result.Password);
            Assert.Equal(11600, result.Mode);
        }
        finally { File.Delete(archive); }
    }

    [Fact]
    public async Task Engine_throws_when_john_tool_emits_no_hash()
    {
        var archive = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".zip");
        await File.WriteAllTextAsync(archive, "placeholder");
        try
        {
            var runner = new ScriptedRunner("zip2john: command not understood", crackedPassword: "x");
            var engine = new HashcatRecoveryEngine(runner);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                engine.RunAsync(ArchiveFormat.Zip, archive, new HashcatAttack.Wordlist("w.txt"), new GpuToolPaths()));
        }
        finally { File.Delete(archive); }
    }

    [Fact]
    public async Task Engine_rejects_unsupported_format()
    {
        var engine = new HashcatRecoveryEngine(new ScriptedRunner("", null));
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            engine.RunAsync(ArchiveFormat.Rar, "x.rar", new HashcatAttack.Wordlist("w.txt"), new GpuToolPaths()));
    }
}
