using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Media.Imaging;
using Zipify.App.Converters;
using Zipify.Core.Abstractions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Zipify.App.ViewModels;

/// <summary>
/// Loads a single archive entry for preview via <see cref="IArchiveService.OpenEntryAsync"/>.
/// Text and images render inline; anything else can be opened with the OS default app
/// (extracted to a temp file first). Reads are capped so a huge entry cannot exhaust memory.
/// </summary>
public sealed partial class PreviewViewModel : ObservableObject
{
    private const long MaxInlineBytes = 32 * 1024 * 1024; // 32 MB ceiling for inline preview
    private const int MaxTextChars = 1 * 1024 * 1024;     // show at most ~1M chars of text

    private static readonly HashSet<string> ImageExt = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico", ".tiff", ".webp" };
    private static readonly HashSet<string> TextExt = new(StringComparer.OrdinalIgnoreCase)
        { ".txt", ".log", ".md", ".json", ".xml", ".csv", ".tsv", ".ini", ".cfg", ".yaml", ".yml",
          ".html", ".htm", ".css", ".js", ".ts", ".cs", ".java", ".py", ".c", ".cpp", ".h",
          ".sql", ".sh", ".ps1", ".bat", ".config" };

    private readonly IArchiveService _service;
    private readonly string _archivePath;
    private readonly string _entryPath;
    private readonly string? _password;

    public PreviewViewModel(IArchiveService service, string archivePath, string entryPath, string? password)
    {
        _service = service;
        _archivePath = archivePath;
        _entryPath = entryPath;
        _password = password;
        Title = entryPath;
    }

    [ObservableProperty] private string _title;
    [ObservableProperty] private bool _isText;
    [ObservableProperty] private bool _isImage;
    [ObservableProperty] private bool _isUnsupported;
    [ObservableProperty] private string _textContent = "";
    [ObservableProperty] private BitmapImage? _imageSource;
    [ObservableProperty] private string _info = "Loading…";

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            byte[] data;
            bool truncated;
            await using (var stream = await _service.OpenEntryAsync(_archivePath, _entryPath, _password, cancellationToken))
            {
                (data, truncated) = await ReadCappedAsync(stream, MaxInlineBytes, cancellationToken);
            }

            var ext = Path.GetExtension(_entryPath);
            if (ImageExt.Contains(ext) && !truncated && TryLoadImage(data))
            {
                IsImage = true;
                Info = $"Image · {ByteSizeConverter.Format(data.Length)}";
            }
            else if (TextExt.Contains(ext) || LooksLikeText(data))
            {
                IsText = true;
                TextContent = DecodeText(data, out var shown);
                Info = $"Text · showing {ByteSizeConverter.Format(shown)}" + (truncated ? " (truncated)" : "");
            }
            else
            {
                IsUnsupported = true;
                Info = "No inline preview for this file type.";
            }
        }
        catch (Exception ex)
        {
            IsUnsupported = true;
            Info = $"Could not preview this entry: {ex.Message}";
        }
    }

    /// <summary>Extracts the full entry to a temp file and opens it with the OS default application.</summary>
    [RelayCommand]
    private async Task OpenExternallyAsync()
    {
        try
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "Zipify-preview", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            var target = Path.Combine(tempDir, Path.GetFileName(_entryPath.Replace('/', Path.DirectorySeparatorChar)));

            await using (var src = await _service.OpenEntryAsync(_archivePath, _entryPath, _password))
            await using (var dst = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
                await src.CopyToAsync(dst);

            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Info = $"Could not open externally: {ex.Message}";
        }
    }

    private static async Task<(byte[] Data, bool Truncated)> ReadCappedAsync(Stream stream, long cap, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            if (total + read > cap)
            {
                ms.Write(buffer, 0, (int)(cap - total));
                return (ms.ToArray(), true);
            }
            ms.Write(buffer, 0, read);
            total += read;
        }
        return (ms.ToArray(), false);
    }

    private static bool LooksLikeText(byte[] data)
    {
        // Heuristic: no NUL bytes in the first 8 KB implies text.
        var n = Math.Min(data.Length, 8192);
        for (var i = 0; i < n; i++)
            if (data[i] == 0) return false;
        return n > 0;
    }

    private static string DecodeText(byte[] data, out int bytesShown)
    {
        bytesShown = Math.Min(data.Length, MaxTextChars);
        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false)
            .GetString(data, 0, bytesShown);
    }

    private bool TryLoadImage(byte[] data)
    {
        try
        {
            using var ms = new MemoryStream(data);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            ImageSource = bmp;
            return true;
        }
        catch { return false; }
    }
}
