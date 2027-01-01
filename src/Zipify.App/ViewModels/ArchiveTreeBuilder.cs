using Zipify.Core.Models;

namespace Zipify.App.ViewModels;

/// <summary>
/// Builds the folder tree for the left pane from a flat list of archive entries. Only directory
/// levels become nodes; files are shown in the right-hand list. Pure and deterministic.
/// </summary>
public static class ArchiveTreeBuilder
{
    public static ArchiveTreeNode Build(IEnumerable<ArchiveEntry> entries, string rootName)
    {
        var root = new ArchiveTreeNode(rootName, string.Empty) { IsExpanded = true };
        var byPath = new Dictionary<string, ArchiveTreeNode>(StringComparer.OrdinalIgnoreCase)
        {
            [string.Empty] = root,
        };

        foreach (var entry in entries)
        {
            var path = entry.Path.Replace('\\', '/').Trim('/');
            if (path.Length == 0) continue;

            // Folder segments are every segment except the file name (unless the entry is itself a dir).
            var segments = path.Split('/');
            var folderDepth = entry.IsDirectory ? segments.Length : segments.Length - 1;

            var parent = root;
            var accumulated = string.Empty;
            for (var i = 0; i < folderDepth; i++)
            {
                accumulated = accumulated.Length == 0 ? segments[i] : $"{accumulated}/{segments[i]}";
                if (!byPath.TryGetValue(accumulated, out var node))
                {
                    node = new ArchiveTreeNode(segments[i], accumulated);
                    byPath[accumulated] = node;
                    parent.Children.Add(node);
                }
                parent = node;
            }
        }

        SortRecursive(root);
        return root;
    }

    private static void SortRecursive(ArchiveTreeNode node)
    {
        var ordered = node.Children.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
        node.Children.Clear();
        foreach (var c in ordered) { node.Children.Add(c); SortRecursive(c); }
    }
}
