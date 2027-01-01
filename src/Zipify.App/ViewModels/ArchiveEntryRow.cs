using Zipify.App.Converters;
using Zipify.Core.Models;

namespace Zipify.App.ViewModels;

/// <summary>A row in the entry list, projecting an <see cref="ArchiveEntry"/> for display.</summary>
public sealed class ArchiveEntryRow(ArchiveEntry entry)
{
    public ArchiveEntry Entry { get; } = entry;
    public string Path => Entry.Path;
    public string Name => Entry.Name;
    public bool IsEncrypted => Entry.IsEncrypted;
    public string SizeText => Entry.UncompressedSize is { } s ? ByteSizeConverter.Format(s) : "";
    public string PackedText => Entry.CompressedSize is { } c ? ByteSizeConverter.Format(c) : "";
    public string ModifiedText => Entry.LastModified?.LocalDateTime.ToString("g") ?? "";
    public string Kind => Entry.IsDirectory ? "Folder" : System.IO.Path.GetExtension(Entry.Path).TrimStart('.').ToUpperInvariant();
}
