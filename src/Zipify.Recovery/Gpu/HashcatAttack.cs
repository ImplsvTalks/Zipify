namespace Zipify.Recovery.Gpu;

/// <summary>
/// A hashcat attack specification: either a straight wordlist (<c>-a 0</c>) or a
/// brute-force mask (<c>-a 3</c>). Pure data — turned into argv by <see cref="HashcatCommandBuilder"/>.
/// </summary>
public abstract record HashcatAttack
{
    private HashcatAttack() { }

    /// <summary>hashcat attack-mode number passed after <c>-a</c>.</summary>
    public abstract string AttackModeNumber { get; }

    /// <summary>The trailing positional argument (wordlist path or mask pattern).</summary>
    public abstract string AttackArgument { get; }

    /// <summary>Straight dictionary attack over a wordlist file (<c>-a 0</c>).</summary>
    public sealed record Wordlist(string Path) : HashcatAttack
    {
        public override string AttackModeNumber => "0";
        public override string AttackArgument => Path;
    }

    /// <summary>Brute-force mask attack, e.g. <c>?l?l?l?d?d</c> (<c>-a 3</c>).</summary>
    public sealed record Mask(string Pattern) : HashcatAttack
    {
        public override string AttackModeNumber => "3";
        public override string AttackArgument => Pattern;
    }
}
