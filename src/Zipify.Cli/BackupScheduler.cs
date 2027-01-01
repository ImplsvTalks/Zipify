using Zipify.Core.Providers;

namespace Zipify.Cli;

/// <summary>A scheduled backup: archive <see cref="Source"/> into <see cref="Out"/> every day at <see cref="Time"/>.</summary>
/// <param name="Name">Task name (shown under the Zipify folder in Task Scheduler).</param>
/// <param name="Source">Folder or file to archive.</param>
/// <param name="Out">Output archive path (format inferred from its extension).</param>
/// <param name="Time">Daily start time, "HH:mm" (24-hour).</param>
/// <param name="Level">Optional compression level name.</param>
/// <param name="Keyfile">Optional keyfile path (preferred over a password on a scheduled task).</param>
public sealed record BackupDefinition(
    string Name, string Source, string Out, string Time, string? Level = null, string? Keyfile = null);

/// <summary>
/// Registers, lists and removes scheduled backups via the Windows Task Scheduler (schtasks.exe).
/// Each task simply runs <c>zipify create …</c> on a daily timer.
///
/// <para>Tasks are created under a <c>\Zipify\</c> folder. The argument-building is pure and
/// unit-tested; actually talking to schtasks goes through an <see cref="IProcessRunner"/>.</para>
///
/// <para><b>Security:</b> a scheduled task stores its command line in plain text, so this never
/// puts a password on the command line — use a <c>--keyfile</c> for an encrypted scheduled backup
/// (the keyfile stays on disk, not in the task definition).</para>
/// </summary>
public sealed class BackupScheduler(IProcessRunner runner, string exePath)
{
    public const string FolderPrefix = @"Zipify\";

    /// <summary>The full schtasks task name for a backup.</summary>
    public static string TaskName(string name) => FolderPrefix + name;

    /// <summary>Builds the command line schtasks will run (the /TR value): <c>"zipify" create …</c>.</summary>
    public static string BuildRunCommand(string exePath, BackupDefinition def)
    {
        // Paths are always quoted (a scheduled task may run under a context where the working
        // directory or a path contains spaces); option values like the level are not.
        var parts = new List<string> { Quote(exePath), "create", Quote(def.Out), Quote(def.Source) };
        if (!string.IsNullOrWhiteSpace(def.Level)) { parts.Add("--level"); parts.Add(def.Level!); }
        if (!string.IsNullOrWhiteSpace(def.Keyfile)) { parts.Add("--keyfile"); parts.Add(Quote(def.Keyfile!)); }
        return string.Join(' ', parts);
    }

    /// <summary>Builds the schtasks.exe argument list to create the daily task.</summary>
    public static IReadOnlyList<string> BuildCreateArgs(string exePath, BackupDefinition def) =>
    [
        "/Create",
        "/SC", "DAILY",
        "/ST", def.Time,
        "/TN", TaskName(def.Name),
        "/TR", BuildRunCommand(exePath, def),
        "/F",
    ];

    private static string Quote(string s) => $"\"{s}\"";

    public Task<ProcessResult> AddAsync(BackupDefinition def, CancellationToken ct = default) =>
        runner.RunAsync("schtasks.exe", BuildCreateArgs(exePath, def), ct);

    public Task<ProcessResult> ListAsync(CancellationToken ct = default) =>
        runner.RunAsync("schtasks.exe", ["/Query", "/TN", FolderPrefix.TrimEnd('\\'), "/FO", "LIST"], ct);

    public Task<ProcessResult> RemoveAsync(string name, CancellationToken ct = default) =>
        runner.RunAsync("schtasks.exe", ["/Delete", "/TN", TaskName(name), "/F"], ct);
}
