using Zipify.Cli;
using Zipify.Core.Providers;

// Entry point: resolve the default archive services and run the requested subcommand.
var provider = ArchiveServiceProvider.CreateDefault();
var exePath = Environment.ProcessPath ?? "zipify";
var app = new CliApp(provider, new ProcessRunner(), exePath);

return await app.RunAsync(args, Console.Out, Console.Error);
