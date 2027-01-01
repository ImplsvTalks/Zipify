using System.IO;

namespace Zipify.App.Startup;

public enum StartupMode
{
    None,
    Open,             // open an archive and browse it
    ExtractHere,      // extract into the archive's own directory
    ExtractToFolder,  // extract into <dir>/<archive name>/
    Add,              // create a new archive from the given files/folders
}

/// <summary>What the app should do on launch, derived from the command line (used by the
/// shell context-menu entries the installer registers).</summary>
public sealed record StartupRequest(StartupMode Mode, IReadOnlyList<string> Paths)
{
    public static readonly StartupRequest None = new(StartupMode.None, []);
}

/// <summary>
/// Parses command-line arguments:
///   zipify.exe "file.zip"                 -> open and browse
///   zipify.exe --extract-here "file.zip"  -> extract into the archive's folder
///   zipify.exe --extract-to "file.zip"    -> extract into a subfolder named after the archive
///   zipify.exe --add "a" "b" "c"          -> new archive from these files/folders
/// </summary>
public static class CliArguments
{
    public static StartupRequest Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0) return StartupRequest.None;

        switch (args[0])
        {
            case "--extract-here":
                return args.Count >= 2 ? new StartupRequest(StartupMode.ExtractHere, [args[1]]) : StartupRequest.None;
            case "--extract-to":
                return args.Count >= 2 ? new StartupRequest(StartupMode.ExtractToFolder, [args[1]]) : StartupRequest.None;
            case "--add":
                return args.Count >= 2 ? new StartupRequest(StartupMode.Add, args.Skip(1).ToList()) : StartupRequest.None;
            default:
                // A bare path argument: open it if it is an existing file.
                return File.Exists(args[0]) ? new StartupRequest(StartupMode.Open, [args[0]]) : StartupRequest.None;
        }
    }
}
