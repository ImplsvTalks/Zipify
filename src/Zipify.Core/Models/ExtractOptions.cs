namespace Zipify.Core.Models;

/// <summary>
/// Options for extracting from an archive.
/// </summary>
public sealed record ExtractOptions
{
    /// <summary>Destination directory. Created if it does not exist.</summary>
    public required string DestinationDirectory { get; init; }

    /// <summary>Password for encrypted archives. Ignored if the archive is not encrypted.</summary>
    public string? Password { get; init; }

    public OverwritePolicy OverwritePolicy { get; init; } = OverwritePolicy.Ask;

    /// <summary>
    /// Extract into a subfolder named after the archive
    /// (e.g. "photos.zip" -> "&lt;dest&gt;/photos/..."). WinRAR's "extract to folder" behavior.
    /// </summary>
    public bool ExtractToArchiveNamedFolder { get; init; }

    /// <summary>Drop the directory structure and write every file directly into the destination.</summary>
    public bool FlattenPaths { get; init; }

    /// <summary>
    /// If non-null, extract only these entry paths (as reported by List). Null means extract everything.
    /// </summary>
    public IReadOnlyCollection<string>? EntryPaths { get; init; }

    /// <summary>Restore stored last-write timestamps onto extracted files.</summary>
    public bool RestoreTimestamps { get; init; } = true;
}
