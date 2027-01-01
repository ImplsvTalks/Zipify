namespace Zipify.Core.Models;

/// <summary>
/// A file or folder on disk to be added to an archive, together with the path
/// it should occupy inside the archive. Letting the caller specify the archive
/// path decouples "what to add" from "how it is laid out" (so drag-and-drop,
/// context-menu and programmatic callers can all control nesting).
/// </summary>
/// <param name="SourcePath">Absolute path to the source file or directory on disk.</param>
/// <param name="EntryPath">
/// Destination path inside the archive (forward slashes). If null, the item is
/// added at the archive root under its own name.
/// </param>
/// <param name="Recursive">When <see cref="SourcePath"/> is a directory, include its contents recursively.</param>
public sealed record SourceItem(
    string SourcePath,
    string? EntryPath = null,
    bool Recursive = true);
