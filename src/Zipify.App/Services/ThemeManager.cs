using System.IO;
using System.Windows;

namespace Zipify.App.Services;

/// <summary>
/// Switches the app between light and dark by merging/un-merging the dark palette override on
/// top of the base theme at runtime. Themeable brushes are referenced via DynamicResource, so the
/// swap repaints open windows live. The choice is persisted under the user's app-data.
/// </summary>
public static class ThemeManager
{
    private static readonly Uri DarkUri = new("pack://application:,,,/Themes/PaletteDark.xaml");
    private static ResourceDictionary? _darkDict;

    private static string PrefPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zipify", "theme.txt");

    public static bool IsDark { get; private set; }

    /// <summary>Applies light or dark immediately.</summary>
    public static void Apply(bool dark)
    {
        var dicts = Application.Current.Resources.MergedDictionaries;
        if (dark)
        {
            _darkDict ??= new ResourceDictionary { Source = DarkUri };
            if (!dicts.Contains(_darkDict)) dicts.Add(_darkDict);
        }
        else if (_darkDict is not null)
        {
            dicts.Remove(_darkDict);
        }
        IsDark = dark;
    }

    /// <summary>Flips the theme and remembers the choice.</summary>
    public static void Toggle()
    {
        Apply(!IsDark);
        Save();
    }

    /// <summary>Applies the persisted preference (call once at startup, before showing a window).</summary>
    public static void LoadPreference()
    {
        try
        {
            if (File.Exists(PrefPath) &&
                string.Equals(File.ReadAllText(PrefPath).Trim(), "dark", StringComparison.OrdinalIgnoreCase))
                Apply(true);
        }
        catch { /* preference is best-effort */ }
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PrefPath)!);
            File.WriteAllText(PrefPath, IsDark ? "dark" : "light");
        }
        catch { /* best effort */ }
    }
}
