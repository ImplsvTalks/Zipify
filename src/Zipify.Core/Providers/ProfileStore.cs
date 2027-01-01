using System.Text.Json;
using System.Text.Json.Serialization;
using Zipify.Core.Models;

namespace Zipify.Core.Providers;

/// <summary>
/// Loads and saves <see cref="ArchiveProfile"/> presets as a JSON list. Persists to a single
/// file (by default under the user's app-data) so presets survive restarts. Tolerant of a
/// missing/empty/corrupt file — it returns the built-in defaults rather than throwing.
/// </summary>
public sealed class ProfileStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public ProfileStore(string? path = null)
    {
        _path = path ?? DefaultPath;
    }

    /// <summary>%AppData%\Zipify\profiles.json (or the OS equivalent).</summary>
    public static string DefaultPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Zipify", "profiles.json");

    /// <summary>The presets every install ships with.</summary>
    public static IReadOnlyList<ArchiveProfile> Defaults { get; } =
    [
        new() { Name = "Fast ZIP", Format = ArchiveFormat.Zip, Level = CompressionLevel.Fast },
        new() { Name = "Balanced 7z", Format = ArchiveFormat.SevenZip, Level = CompressionLevel.Normal },
        new()
        {
            Name = "Secure backup (7z ultra + AES-256, headers hidden)",
            Format = ArchiveFormat.SevenZip, Level = CompressionLevel.Ultra,
            Encryption = EncryptionMethod.Aes256, EncryptHeaders = true, Solid = true,
        },
        new()
        {
            Name = "Split 2 GB (7z ultra)",
            Format = ArchiveFormat.SevenZip, Level = CompressionLevel.Ultra,
            VolumeSizeBytes = 2L * 1024 * 1024 * 1024,
        },
    ];

    /// <summary>Synchronous load (for UI dialogs). Falls back to defaults on any problem.</summary>
    public List<ArchiveProfile> Load()
    {
        try
        {
            if (!File.Exists(_path)) return [.. Defaults];
            var json = File.ReadAllText(_path);
            var list = JsonSerializer.Deserialize<List<ArchiveProfile>>(json, Json);
            return list is { Count: > 0 } ? list : [.. Defaults];
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return [.. Defaults];
        }
    }

    /// <summary>Synchronous save (for UI dialogs).</summary>
    public void Save(IReadOnlyList<ArchiveProfile> profiles)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(profiles, Json));
    }

    public async Task<List<ArchiveProfile>> LoadAsync(CancellationToken ct = default)
    {
        try
        {
            if (!File.Exists(_path)) return [.. Defaults];
            await using var stream = File.OpenRead(_path);
            var list = await JsonSerializer.DeserializeAsync<List<ArchiveProfile>>(stream, Json, ct);
            return list is { Count: > 0 } ? list : [.. Defaults];
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return [.. Defaults];
        }
    }

    public async Task SaveAsync(IReadOnlyList<ArchiveProfile> profiles, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        await using var stream = File.Create(_path);
        await JsonSerializer.SerializeAsync(stream, profiles, Json, ct);
    }
}
