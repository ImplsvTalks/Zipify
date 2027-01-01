using System.Runtime.InteropServices;
using SharpSevenZip;

namespace Zipify.Core.Providers;

/// <summary>
/// Locates the bundled native 7-Zip library (shipped by the 7z.libs package into
/// <c>&lt;output&gt;/x64/7z.dll</c> or <c>/x86/7z.dll</c>) and points SharpSevenZip at it, once per
/// process. Kept here so the only place that knows about the native asset is Core.
/// </summary>
public static class SevenZipNativeLibrary
{
    private static readonly Lock Gate = new();
    private static bool _loaded;

    /// <summary>
    /// Overrides automatic discovery with an explicit path to 7z.dll. Call before first use.
    /// </summary>
    public static string? OverridePath { get; set; }

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        lock (Gate)
        {
            if (_loaded) return;
            var path = OverridePath ?? Locate()
                ?? throw new DllNotFoundException(
                    "Could not find the native 7z.dll. Ensure the 7z.libs package is referenced so " +
                    "it is copied to the application's x64/ (or x86/) output folder, or set " +
                    $"{nameof(SevenZipNativeLibrary)}.{nameof(OverridePath)}.");

            SharpSevenZipBase.SetLibraryPath(path);
            _loaded = true;
        }
    }

    private static string? Locate()
    {
        var archDir = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X86 => "x86",
            _ => "x64",
        };

        var roots = new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
        foreach (var root in roots)
        {
            var candidate = Path.Combine(root, archDir, "7z.dll");
            if (File.Exists(candidate)) return candidate;

            var flat = Path.Combine(root, "7z.dll");
            if (File.Exists(flat)) return flat;
        }
        return null;
    }
}
