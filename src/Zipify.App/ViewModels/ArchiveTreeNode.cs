using System.Collections.ObjectModel;

namespace Zipify.App.ViewModels;

/// <summary>
/// A folder node in the archive's tree pane. <see cref="Path"/> is the folder's full path inside
/// the archive (forward slashes, no trailing slash); the root uses an empty path.
/// </summary>
public sealed class ArchiveTreeNode(string name, string path)
{
    public string Name { get; } = name;
    public string Path { get; } = path;
    public bool IsRoot => Path.Length == 0;
    public ObservableCollection<ArchiveTreeNode> Children { get; } = [];
    public bool IsExpanded { get; set; }

    /// <summary>True if <paramref name="entryPath"/> lies within this folder (recursively).</summary>
    public bool Contains(string entryPath) =>
        IsRoot || entryPath.StartsWith(Path + "/", StringComparison.OrdinalIgnoreCase);
}
