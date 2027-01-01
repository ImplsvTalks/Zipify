using Zipify.Core.Models;
using Zipify.Core.Progress;

namespace Zipify.App.Services;

/// <summary>A create request gathered from the Create dialog.</summary>
public sealed record CreateRequest(string ArchivePath, IReadOnlyList<SourceItem> Items, CreateOptions Options);

/// <summary>Shows the app's dialogs and runs long operations behind a modal progress window.
/// Implemented in the App (view) layer; view models depend only on this interface.</summary>
public interface IDialogService
{
    /// <summary>Shows the Create Archive dialog, optionally pre-populated with source items
    /// (e.g. from a drag-and-drop). Returns null if cancelled.</summary>
    CreateRequest? ShowCreateArchive(IReadOnlyList<SourceItem>? seedItems = null);

    /// <summary>Shows the Extract dialog for an archive. Returns null if cancelled.</summary>
    ExtractOptions? ShowExtract(string archivePath, bool archiveIsEncrypted);

    /// <summary>Prompts for a password (e.g. when opening an encrypted archive). Null if cancelled.</summary>
    string? PromptPassword(string archivePath);

    /// <summary>Runs <paramref name="operation"/> behind a modal progress dialog with Cancel.
    /// Returns true on success, false if cancelled by the user.</summary>
    Task<bool> RunWithProgressAsync(string title, Func<IProgress<ArchiveProgress>, CancellationToken, Task> operation);

    /// <summary>Opens the Password Recovery tool window (non-modal).</summary>
    void ShowRecovery();

    /// <summary>Opens a non-modal preview window for a single archive entry.</summary>
    void ShowPreview(Zipify.Core.Abstractions.IArchiveService service, string archivePath, string entryPath, string? password);

    /// <summary>Opens the Hash &amp; Verify tool window (non-modal).</summary>
    void ShowHashTool();

    /// <summary>Shows a yes/no confirmation. Returns true only if the user chose Yes.</summary>
    bool Confirm(string title, string message);

    void ShowInfo(string title, string message);
    void ShowError(string title, string message);
}
