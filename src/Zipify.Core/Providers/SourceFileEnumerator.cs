using Zipify.Core.Models;

namespace Zipify.Core.Providers;

/// <summary>
/// Expands a set of <see cref="SourceItem"/> (files and directories) into the concrete files to
/// archive, each paired with its destination path inside the archive. Shared by the SharpCompress
/// and native-7z create paths so entry layout is identical regardless of engine.
/// </summary>
public static class SourceFileEnumerator
{
    public readonly record struct PlannedFile(string FullPath, string EntryKey, long Size);

    public static IEnumerable<PlannedFile> Enumerate(IEnumerable<SourceItem> items)
    {
        foreach (var item in items)
            foreach (var file in EnumerateOne(item))
                yield return file;
    }

    private static IEnumerable<PlannedFile> EnumerateOne(SourceItem item)
    {
        if (File.Exists(item.SourcePath))
        {
            var key = Normalize(item.EntryPath ?? Path.GetFileName(item.SourcePath));
            yield return new PlannedFile(item.SourcePath, key, new FileInfo(item.SourcePath).Length);
            yield break;
        }

        if (Directory.Exists(item.SourcePath))
        {
            var rootName = Normalize(item.EntryPath ?? Path.GetFileName(item.SourcePath.TrimEnd('/', '\\')));
            var searchOption = item.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            foreach (var file in Directory.EnumerateFiles(item.SourcePath, "*", searchOption))
            {
                var rel = Path.GetRelativePath(item.SourcePath, file);
                var key = Normalize(rootName.Length > 0 ? $"{rootName}/{rel}" : rel);
                yield return new PlannedFile(file, key, new FileInfo(file).Length);
            }
            yield break;
        }

        throw new FileNotFoundException("Source item not found on disk.", item.SourcePath);
    }

    public static string Normalize(string? key) =>
        (key ?? string.Empty).Replace('\\', '/').TrimStart('/');
}
