namespace Zipify.Cli;

/// <summary>
/// A tiny, dependency-free argument model: the leading positional values, then <c>--key value</c>
/// options and <c>--flag</c> switches. Option lookups are case-insensitive. Deliberately simple —
/// just enough for Zipify's subcommands, and trivially unit-testable.
/// </summary>
public sealed class ParsedArgs
{
    private readonly List<string> _positionals = [];
    private readonly Dictionary<string, string?> _options = new(StringComparer.OrdinalIgnoreCase);

    public static ParsedArgs Parse(IReadOnlyList<string> args)
    {
        var p = new ParsedArgs();
        for (var i = 0; i < args.Count; i++)
        {
            var a = args[i];
            if (a.StartsWith("--", StringComparison.Ordinal))
            {
                var key = a[2..];
                // A value follows unless the next token is another option or there is none → flag.
                if (i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    p._options[key] = args[++i];
                }
                else
                {
                    p._options[key] = null; // bare flag
                }
            }
            else
            {
                p._positionals.Add(a);
            }
        }
        return p;
    }

    public IReadOnlyList<string> Positionals => _positionals;

    public string? Positional(int index) => index < _positionals.Count ? _positionals[index] : null;

    public bool HasFlag(string key) => _options.ContainsKey(key);

    public string? Value(string key, string? fallback = null) =>
        _options.TryGetValue(key, out var v) && v is not null ? v : fallback;

    public int IntValue(string key, int fallback) =>
        _options.TryGetValue(key, out var v) && int.TryParse(v, out var n) ? n : fallback;
}
