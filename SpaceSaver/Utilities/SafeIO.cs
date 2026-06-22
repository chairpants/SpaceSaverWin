using System.IO;

namespace SpaceSaver.Utilities;

// Helpers for walking the filesystem without crashing on the access-denied,
// reparse-point and long-path errors that are common on Windows. The .NET
// EnumerationOptions with IgnoreInaccessible mirrors the macOS enumerator's
// resilience, but we still guard every call defensively.
public static class SafeIO
{
    public static readonly EnumerationOptions RecursiveOptions = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint, // don't follow junctions/symlinks
        ReturnSpecialDirectories = false,
    };

    public static readonly EnumerationOptions TopLevelOptions = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        ReturnSpecialDirectories = false,
    };

    /// Enumerates every file under <paramref name="root"/> recursively, skipping
    /// anything inaccessible. Returns an empty sequence if the root is missing.
    public static IEnumerable<string> EnumerateFiles(string root)
    {
        if (!Directory.Exists(root)) return Enumerable.Empty<string>();
        try { return Directory.EnumerateFiles(root, "*", RecursiveOptions); }
        catch { return Enumerable.Empty<string>(); }
    }

    /// Recursively sums the size of all files under a path (bytes). Runs on a
    /// background thread. Equivalent to DiskUsage.measureDirectorySize.
    public static Task<long> MeasureDirectorySizeAsync(string path)
        => Task.Run(() =>
        {
            long total = 0;
            foreach (var file in EnumerateFiles(path))
            {
                try { total += new FileInfo(file).Length; }
                catch { /* skip files we can't stat */ }
            }
            return total;
        });

    /// Best-effort length of a single file, 0 if unreadable.
    public static long FileLength(string path)
    {
        try { return new FileInfo(path).Length; }
        catch { return 0; }
    }
}
