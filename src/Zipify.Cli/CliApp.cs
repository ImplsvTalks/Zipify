using Zipify.Core.Abstractions;
using Zipify.Core.Models;
using Zipify.Core.Providers;
using Zipify.Recovery.Gpu;

namespace Zipify.Cli;

/// <summary>
/// The Zipify command-line application. Parses a subcommand and runs it against the Core
/// archive services. Pure of Console use — it writes to the supplied writers and returns an
/// exit code — so it can be driven directly from unit tests.
/// </summary>
public sealed class CliApp(IArchiveServiceProvider provider, IProcessRunner processRunner, string exePath)
{
    private const int Ok = 0;
    private const int Usage = 2;
    private const int Failure = 1;

    public async Task<int> RunAsync(IReadOnlyList<string> args, TextWriter @out, TextWriter err, CancellationToken ct = default)
    {
        if (args.Count == 0 || IsHelp(args[0]))
        {
            PrintUsage(@out);
            return args.Count == 0 ? Usage : Ok;
        }

        var command = args[0].ToLowerInvariant();
        var rest = ParsedArgs.Parse(args.Skip(1).ToList());

        try
        {
            return command switch
            {
                "list" => await ListAsync(rest, @out, err, ct),
                "test" => await TestAsync(rest, @out, err, ct),
                "extract" => await ExtractAsync(rest, @out, err, ct),
                "create" or "add" => await CreateAsync(rest, @out, err, ct),
                "hash" => await HashAsync(rest, @out, err, ct),
                "schedule" => await ScheduleAsync(rest, @out, err, ct),
                "gpu" => await GpuAsync(rest, @out, err, ct),
                _ => Unknown(command, err),
            };
        }
        catch (OperationCanceledException)
        {
            err.WriteLine("Cancelled.");
            return Failure;
        }
        catch (Exception ex)
        {
            err.WriteLine($"Error: {ex.Message}");
            return Failure;
        }
    }

    // ---- commands ----

    private async Task<int> ListAsync(ParsedArgs a, TextWriter @out, TextWriter err, CancellationToken ct)
    {
        var archive = a.Positional(0);
        if (archive is null) { err.WriteLine("Usage: zipify list <archive> [--password P] [--keyfile F]"); return Usage; }

        var service = await provider.ResolveForFileAsync(archive, ct);
        if (service is null) { err.WriteLine("Not a recognized archive."); return Failure; }

        var password = Secret(a);
        var entries = await service.ListAsync(archive, password, ct);
        long total = 0;
        foreach (var e in entries)
        {
            if (!e.IsDirectory) total += e.UncompressedSize ?? 0;
            @out.WriteLine($"{(e.IsDirectory ? "<dir> " : "      ")}{e.UncompressedSize,12:N0}  {e.Path}");
        }
        @out.WriteLine($"{entries.Count} entries, {ByteSize(total)} uncompressed.");
        return Ok;
    }

    private async Task<int> TestAsync(ParsedArgs a, TextWriter @out, TextWriter err, CancellationToken ct)
    {
        var archive = a.Positional(0);
        if (archive is null) { err.WriteLine("Usage: zipify test <archive> [--password P] [--keyfile F]"); return Usage; }

        var service = await provider.ResolveForFileAsync(archive, ct);
        if (service is null) { err.WriteLine("Not a recognized archive."); return Failure; }

        var result = await service.TestAsync(archive, Secret(a), null, ct);
        @out.WriteLine(result.Message);
        return result.IsValid ? Ok : Failure;
    }

    private async Task<int> ExtractAsync(ParsedArgs a, TextWriter @out, TextWriter err, CancellationToken ct)
    {
        var archive = a.Positional(0);
        if (archive is null) { err.WriteLine("Usage: zipify extract <archive> [--out DIR] [--password P] [--keyfile F] [--overwrite|--skip|--keep-both] [--flatten]"); return Usage; }

        var service = await provider.ResolveForFileAsync(archive, ct);
        if (service is null) { err.WriteLine("Not a recognized archive."); return Failure; }

        var dest = a.Value("out") ?? Directory.GetCurrentDirectory();
        var policy = a.HasFlag("overwrite") ? OverwritePolicy.Overwrite
                   : a.HasFlag("keep-both") ? OverwritePolicy.KeepBoth
                   : OverwritePolicy.Skip; // non-destructive default
        var options = new ExtractOptions
        {
            DestinationDirectory = dest,
            Password = Secret(a),
            OverwritePolicy = policy,
            FlattenPaths = a.HasFlag("flatten"),
        };
        await service.ExtractAsync(archive, options, null, null, ct);
        @out.WriteLine($"Extracted to {dest}");
        return Ok;
    }

    private async Task<int> CreateAsync(ParsedArgs a, TextWriter @out, TextWriter err, CancellationToken ct)
    {
        var outPath = a.Positional(0);
        var sources = a.Positionals.Skip(1).ToList();
        if (outPath is null || sources.Count == 0)
        {
            err.WriteLine("Usage: zipify create <out.(zip|7z|tar|gz)> <src...> [--level normal|ultra|…] [--password P] [--keyfile F] [--encrypt-headers] [--solid] [--split MB]");
            return Usage;
        }

        var format = InferFormat(outPath);
        if (format == ArchiveFormat.Unknown) { err.WriteLine($"Cannot infer a creatable format from '{outPath}'. Use .zip, .7z, .tar or .gz."); return Usage; }

        var password = Secret(a);
        var options = new CreateOptions
        {
            Format = format,
            Level = ParseLevel(a.Value("level")),
            Password = password,
            Encryption = password is not null ? EncryptionMethod.Aes256 : EncryptionMethod.None,
            EncryptHeaders = a.HasFlag("encrypt-headers"),
            Solid = a.HasFlag("solid"),
            VolumeSizeBytes = a.Value("split") is { } mb && long.TryParse(mb, out var m) ? m * 1024 * 1024 : null,
        };

        var items = sources
            .Select(s => new SourceItem(s, EntryPath: Path.GetFileName(s.TrimEnd('/', '\\'))))
            .ToList();

        var service = provider.GetService(format);
        await service.CreateAsync(outPath, items, options, null, ct);
        @out.WriteLine($"Created {outPath} ({format}).");
        return Ok;
    }

    private async Task<int> HashAsync(ParsedArgs a, TextWriter @out, TextWriter err, CancellationToken ct)
    {
        var file = a.Positional(0);
        if (file is null) { err.WriteLine("Usage: zipify hash <file> [--algo sha256|sha1|md5|sha512] [--verify EXPECTED]"); return Usage; }
        if (!File.Exists(file)) { err.WriteLine($"File not found: {file}"); return Failure; }

        var algo = ParseAlgo(a.Value("algo"));
        var expected = a.Value("verify");
        if (expected is not null)
        {
            var ok = await FileHasher.VerifyFileAsync(file, algo, expected, null, ct);
            @out.WriteLine(ok ? "OK: hash matches." : "MISMATCH: hash does not match.");
            return ok ? Ok : Failure;
        }

        @out.WriteLine(await FileHasher.HashFileAsync(file, algo, null, ct));
        return Ok;
    }

    private async Task<int> ScheduleAsync(ParsedArgs a, TextWriter @out, TextWriter err, CancellationToken ct)
    {
        var sub = a.Positional(0)?.ToLowerInvariant();
        var scheduler = new BackupScheduler(processRunner, exePath);

        switch (sub)
        {
            case "add":
            {
                var name = a.Value("name"); var source = a.Value("source");
                var outFile = a.Value("out"); var time = a.Value("daily");
                if (name is null || source is null || outFile is null || time is null)
                {
                    err.WriteLine("Usage: zipify schedule add --name N --source DIR --out FILE --daily HH:mm [--level L] [--keyfile F]");
                    return Usage;
                }
                if (a.Value("password") is not null)
                    err.WriteLine("Note: --password is ignored for scheduled tasks (it would be stored in plain text). Use --keyfile for an encrypted scheduled backup.");

                var def = new BackupDefinition(name, source, outFile, time, a.Value("level"), a.Value("keyfile"));
                var r = await scheduler.AddAsync(def, ct);
                @out.Write(r.StdOut); if (r.StdErr.Length > 0) err.Write(r.StdErr);
                if (r.ExitCode == 0) @out.WriteLine($"Scheduled daily backup '{name}' at {time}.");
                return r.ExitCode == 0 ? Ok : Failure;
            }
            case "list":
            {
                var r = await scheduler.ListAsync(ct);
                @out.Write(r.StdOut); if (r.StdErr.Length > 0) err.Write(r.StdErr);
                return r.ExitCode == 0 ? Ok : Failure;
            }
            case "remove":
            {
                var name = a.Value("name");
                if (name is null) { err.WriteLine("Usage: zipify schedule remove --name N"); return Usage; }
                var r = await scheduler.RemoveAsync(name, ct);
                @out.Write(r.StdOut); if (r.StdErr.Length > 0) err.Write(r.StdErr);
                return r.ExitCode == 0 ? Ok : Failure;
            }
            default:
                err.WriteLine("Usage: zipify schedule <add|list|remove> …");
                return Usage;
        }
    }

    private async Task<int> GpuAsync(ParsedArgs a, TextWriter @out, TextWriter err, CancellationToken ct)
    {
        var archive = a.Positional(0);
        if (archive is null)
        {
            err.WriteLine("Usage: zipify gpu <archive> (--wordlist FILE | --mask PATTERN)");
            err.WriteLine("                   [--hashcat PATH] [--zip2john PATH] [--7z2john PATH]");
            return Usage;
        }
        if (!File.Exists(archive)) { err.WriteLine($"File not found: {archive}"); return Failure; }

        var wordlist = a.Value("wordlist");
        var mask = a.Value("mask");
        if ((wordlist is null) == (mask is null))
        {
            err.WriteLine("Provide exactly one of --wordlist FILE or --mask PATTERN.");
            return Usage;
        }

        var format = await Zipify.Core.Detection.ArchiveFormatDetector.DetectAsync(archive, ct);
        if (!HashcatSupport.IsSupported(format))
        {
            err.WriteLine($"GPU recovery supports ZIP and 7z only; '{archive}' is {format}.");
            return Failure;
        }

        var tools = new GpuToolPaths
        {
            Hashcat = a.Value("hashcat") ?? "hashcat",
            Zip2John = a.Value("zip2john") ?? "zip2john",
            SevenZip2John = a.Value("7z2john") ?? "7z2john",
        };
        HashcatAttack attack = wordlist is not null
            ? new HashcatAttack.Wordlist(wordlist)
            : new HashcatAttack.Mask(mask!);

        @out.WriteLine($"Extracting {HashcatSupport.HashMarker(format)} hash and running hashcat -m {HashcatSupport.ModeFor(format)} …");
        @out.WriteLine("(Zipify bundles none of these tools — hashcat, zip2john and 7z2john must be installed by you.)");

        var engine = new HashcatRecoveryEngine(processRunner);
        var result = await engine.RunAsync(format, archive, attack, tools, ct);

        if (result.Found)
        {
            @out.WriteLine($"RECOVERED: {result.Password}");
            return Ok;
        }
        @out.WriteLine("Not recovered. hashcat exhausted the given keyspace without a match.");
        if (result.Diagnostics.Length > 0) err.WriteLine(result.Diagnostics);
        return Failure;
    }

    // ---- helpers ----

    /// <summary>The effective secret from --password and/or --keyfile (keyfile-combined).</summary>
    private static string? Secret(ParsedArgs a)
    {
        var password = a.Value("password");
        var keyfile = a.Value("keyfile");
        var keyfiles = keyfile is not null ? new[] { keyfile } : null;
        return KeyfileDerivation.Derive(password, keyfiles);
    }

    private static ArchiveFormat InferFormat(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".zip" => ArchiveFormat.Zip,
            ".7z" => ArchiveFormat.SevenZip,
            ".tar" => ArchiveFormat.Tar,
            ".gz" or ".gzip" => ArchiveFormat.GZip,
            _ => ArchiveFormat.Unknown,
        };

    private static CompressionLevel ParseLevel(string? s) =>
        Enum.TryParse<CompressionLevel>(s, ignoreCase: true, out var level) ? level : CompressionLevel.Normal;

    private static HashAlgorithmKind ParseAlgo(string? s) => (s?.ToLowerInvariant()) switch
    {
        "md5" => HashAlgorithmKind.Md5,
        "sha1" => HashAlgorithmKind.Sha1,
        "sha512" => HashAlgorithmKind.Sha512,
        _ => HashAlgorithmKind.Sha256,
    };

    private static string ByteSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double size = bytes; var u = 0;
        while (size >= 1024 && u < units.Length - 1) { size /= 1024; u++; }
        return u == 0 ? $"{bytes} B" : $"{size:0.##} {units[u]}";
    }

    private static bool IsHelp(string s) => s is "-h" or "--help" or "help" or "/?";

    private static int Unknown(string command, TextWriter err)
    {
        err.WriteLine($"Unknown command '{command}'. Run 'zipify help' for usage.");
        return Usage;
    }

    private static void PrintUsage(TextWriter o)
    {
        o.WriteLine("""
            Zipify CLI — archive & verify from the command line.

            Usage:
              zipify list     <archive> [--password P] [--keyfile F]
              zipify test     <archive> [--password P] [--keyfile F]
              zipify extract  <archive> [--out DIR] [--password P] [--keyfile F]
                                [--overwrite | --skip | --keep-both] [--flatten]
              zipify create   <out.(zip|7z|tar|gz)> <src...>
                                [--level normal|ultra|…] [--password P] [--keyfile F]
                                [--encrypt-headers] [--solid] [--split MB]
              zipify hash     <file> [--algo sha256|sha1|md5|sha512] [--verify EXPECTED]
              zipify schedule add --name N --source DIR --out FILE --daily HH:mm [--level L] [--keyfile F]
              zipify schedule list
              zipify schedule remove --name N
              zipify gpu      <archive> (--wordlist FILE | --mask PATTERN)
                                [--hashcat PATH] [--zip2john PATH] [--7z2john PATH]

            Notes:
              * Only open formats are creatable: ZIP, 7z, TAR, GZip.
              * A keyfile makes the key unguessable; keep a backup of it.
              * Scheduled tasks never store a password (use --keyfile for encrypted backups).
              * 'gpu' recovers YOUR OWN ZIP/7z by guessing on the GPU. It bundles nothing:
                install hashcat + the John-the-Ripper zip2john/7z2john extractors yourself.
            """);
    }
}
