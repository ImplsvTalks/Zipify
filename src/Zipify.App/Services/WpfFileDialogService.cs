using Microsoft.Win32;

namespace Zipify.App.Services;

/// <summary>WPF implementation of <see cref="IFileDialogService"/> using the Win32 common dialogs.</summary>
public sealed class WpfFileDialogService : IFileDialogService
{
    public string? OpenFile(string title, string filter)
    {
        var dlg = new OpenFileDialog { Title = title, Filter = filter, Multiselect = false };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public IReadOnlyList<string> OpenFiles(string title, string filter)
    {
        var dlg = new OpenFileDialog { Title = title, Filter = filter, Multiselect = true };
        return dlg.ShowDialog() == true ? dlg.FileNames : [];
    }

    public string? SaveFile(string title, string filter, string? defaultFileName = null)
    {
        var dlg = new SaveFileDialog { Title = title, Filter = filter, FileName = defaultFileName ?? string.Empty };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? PickFolder(string title)
    {
        var dlg = new OpenFolderDialog { Title = title, Multiselect = false };
        return dlg.ShowDialog() == true ? dlg.FolderName : null;
    }
}
