using System.Text.Json;
using Zipify.Recovery.Abstractions;
using Zipify.Recovery.Models;

namespace Zipify.Recovery.Persistence;

/// <summary>
/// Saves and reloads <see cref="RecoverySession"/> snapshots as JSON on the local disk only.
/// No candidate passwords or found passwords are ever written here — only the attack config and
/// the resume position — and nothing is sent anywhere (see DESIGN_NOTES.md).
/// </summary>
public sealed class JsonRecoverySessionStore : IRecoverySessionStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
    };

    public async Task SaveAsync(RecoverySession session, string path, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        await using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        await JsonSerializer.SerializeAsync(stream, session, Options, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RecoverySession> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return await JsonSerializer.DeserializeAsync<RecoverySession>(stream, Options, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException($"The session file could not be read: {path}");
    }
}
