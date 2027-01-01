namespace Zipify.App.Services;

/// <summary>Thin abstraction over the Win32 file/folder pickers so view models stay testable.</summary>
public interface IFileDialogService
{
    /// <summary>Pick one existing file to open. Returns null if cancelled.</summary>
    string? OpenFile(string title, string filter);

    /// <summary>Pick multiple existing files. Empty if cancelled.</summary>
    IReadOnlyList<string> OpenFiles(string title, string filter);

    /// <summary>Pick a save location. Returns null if cancelled.</summary>
    string? SaveFile(string title, string filter, string? defaultFileName = null);

    /// <summary>Pick an existing folder. Returns null if cancelled.</summary>
    string? PickFolder(string title);
}
