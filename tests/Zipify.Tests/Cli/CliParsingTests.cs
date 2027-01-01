using Zipify.Cli;

namespace Zipify.Tests.Cli;

public class CliParsingTests
{
    [Fact]
    public void Parses_positionals_options_and_flags()
    {
        var a = ParsedArgs.Parse(["out.zip", "a.txt", "b.txt", "--level", "ultra", "--solid"]);

        Assert.Equal(["out.zip", "a.txt", "b.txt"], a.Positionals);
        Assert.Equal("out.zip", a.Positional(0));
        Assert.Equal("ultra", a.Value("level"));
        Assert.True(a.HasFlag("solid"));
        Assert.False(a.HasFlag("nope"));
    }

    [Fact]
    public void Option_lookup_is_case_insensitive_and_int_parses()
    {
        var a = ParsedArgs.Parse(["--Split", "100"]);
        Assert.Equal("100", a.Value("split"));
        Assert.Equal(100, a.IntValue("split", -1));
        Assert.Equal(7, a.IntValue("missing", 7));
    }

    [Fact]
    public void A_trailing_flag_is_not_swallowed_as_a_value()
    {
        var a = ParsedArgs.Parse(["--encrypt-headers", "--solid"]);
        Assert.True(a.HasFlag("encrypt-headers"));
        Assert.True(a.HasFlag("solid"));
    }

    [Fact]
    public void Scheduler_builds_the_run_command_with_quoted_paths()
    {
        var def = new BackupDefinition("Nightly", @"C:\My Docs", @"C:\Backups\docs.7z", "02:30", "ultra", @"C:\keys\k.bin");
        var run = BackupScheduler.BuildRunCommand(@"C:\Program Files\Zipify\zipify.exe", def);

        Assert.Contains("\"C:\\Program Files\\Zipify\\zipify.exe\"", run);
        Assert.Contains("create", run);
        Assert.Contains("\"C:\\Backups\\docs.7z\"", run);
        Assert.Contains("\"C:\\My Docs\"", run);
        Assert.Contains("--level ultra", run);
        Assert.Contains("--keyfile \"C:\\keys\\k.bin\"", run);
    }

    [Fact]
    public void Scheduler_builds_daily_schtasks_arguments()
    {
        var def = new BackupDefinition("Nightly", @"C:\src", @"C:\out.zip", "02:30");
        var args = BackupScheduler.BuildCreateArgs(@"C:\zipify.exe", def);

        Assert.Contains("/Create", args);
        Assert.Contains("DAILY", args);
        Assert.Contains("02:30", args);
        Assert.Contains(@"Zipify\Nightly", args);
        Assert.Contains("/F", args);
    }
}
