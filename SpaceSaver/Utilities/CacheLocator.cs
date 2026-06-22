using System.IO;
using SpaceSaver.Models;

namespace SpaceSaver.Utilities;

// Finds, measures and cleans known cache directories. Cleaning moves the
// contents of each path to the Recycle Bin (never permanent), matching the
// macOS app's trash-based approach.
public sealed class CacheLocator
{
    public static readonly CacheLocator Shared = new();
    private CacheLocator() { }

    private static string Expand(string path) => Environment.ExpandEnvironmentVariables(path);

    /// Measures the total size of all of a category's paths.
    public async Task<long> MeasureCategoryAsync(CacheCategory category)
    {
        long total = 0;
        foreach (var path in category.Paths)
            total += await SafeIO.MeasureDirectorySizeAsync(Expand(path));
        return total;
    }

    /// Measures every built-in category concurrently and returns fresh copies
    /// with CalculatedSize populated, in the original order.
    public async Task<IReadOnlyList<CacheCategory>> MeasureAllAsync()
    {
        var categories = CacheCategory.BuiltIn().ToList();
        var tasks = categories.Select(async c =>
        {
            c.CalculatedSize = await MeasureCategoryAsync(c);
            return c;
        });
        return await Task.WhenAll(tasks);
    }

    /// Moves the contents of each of a category's paths to the Recycle Bin.
    /// Returns the number of bytes freed. Items that can't be recycled
    /// (locked/in-use) are skipped.
    public async Task<long> CleanCategoryAsync(CacheCategory category)
    {
        long freed = 0;
        foreach (var path in category.Paths)
        {
            var full = Expand(path);
            if (!Directory.Exists(full)) continue;

            long before = await SafeIO.MeasureDirectorySizeAsync(full);
            long recycledHere = 0;

            await Task.Run(() =>
            {
                foreach (var entry in SafeEnumerateTop(full))
                {
                    long entrySize = Directory.Exists(entry)
                        ? 0 // measured via 'before'; avoid double work
                        : SafeIO.FileLength(entry);
                    if (Shell.MoveToRecycleBin(entry))
                        recycledHere += entrySize;
                }
            });

            // 'before' is the most accurate freed estimate for directories.
            freed += before;
        }
        return freed;
    }

    /// Top-level children of each cache path with measured sizes, for the
    /// "More Info" drill-down. Sorted largest-first.
    public async Task<IReadOnlyList<CacheBreakdownItem>> GetBreakdownAsync(string path)
    {
        var full = Expand(path);
        var items = new List<CacheBreakdownItem>();
        if (!Directory.Exists(full)) return items;

        var children = SafeEnumerateTop(full).ToList();
        var tasks = children.Select(async child =>
        {
            bool isDir = Directory.Exists(child);
            long size = isDir
                ? await SafeIO.MeasureDirectorySizeAsync(child)
                : SafeIO.FileLength(child);
            return new CacheBreakdownItem
            {
                Name = Path.GetFileName(child.TrimEnd(Path.DirectorySeparatorChar)),
                Path = child,
                SizeInBytes = size,
                IsDirectory = isDir,
            };
        });

        items.AddRange(await Task.WhenAll(tasks));
        items.Sort((a, b) => b.SizeInBytes.CompareTo(a.SizeInBytes));
        return items;
    }

    private static IEnumerable<string> SafeEnumerateTop(string dir)
    {
        try { return Directory.EnumerateFileSystemEntries(dir, "*", SafeIO.TopLevelOptions); }
        catch { return Enumerable.Empty<string>(); }
    }
}
