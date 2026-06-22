using System.IO;
using System.Security.Cryptography;
using SpaceSaver.Models;

namespace SpaceSaver.Utilities;

// Scans the filesystem for large files and duplicates. All work runs on
// background threads (Task.Run) to keep the UI responsive — the Windows
// equivalent of the macOS FileScanner's detached tasks.
public sealed class FileScanner
{
    /// Finds files at or above a size threshold under <paramref name="directory"/>.
    /// Returns results sorted largest-first.
    public Task<List<ScanResult>> ScanLargeFilesAsync(
        string directory, long minimumSize = 100_000_000, IProgress<double>? progress = null)
        => Task.Run(() =>
        {
            var results = new List<ScanResult>();
            int processed = 0;

            foreach (var path in SafeIO.EnumerateFiles(directory))
            {
                if (++processed % 200 == 0)
                    progress?.Report(Math.Min(0.9, processed / 50000.0));

                FileInfo info;
                try { info = new FileInfo(path); }
                catch { continue; }

                long size;
                try { size = info.Length; } catch { continue; }
                if (size < minimumSize) continue;

                results.Add(new ScanResult
                {
                    Path = path,
                    SizeInBytes = size,
                    LastAccessed = TryTime(() => info.LastAccessTime),
                    LastModified = TryTime(() => info.LastWriteTime),
                });
            }

            progress?.Report(1.0);
            results.Sort((a, b) => b.SizeInBytes.CompareTo(a.SizeInBytes));
            return results;
        });

    /// Scans the Downloads folder, returning every file (no size floor).
    public Task<List<ScanResult>> ScanDownloadsAsync(IProgress<double>? progress = null)
        => ScanLargeFilesAsync(KnownFolders.Downloads, minimumSize: 0, progress);

    /// Finds duplicate files: group by size, then confirm with a SHA-256 hash.
    /// Returns groups sorted by reclaimable (wasted) space, most first.
    public Task<List<DuplicateGroup>> ScanDuplicatesAsync(
        string directory, IProgress<double>? progress = null)
        => Task.Run(() =>
        {
            // Phase 1: bucket files by size (different sizes can't be duplicates).
            var sizeGroups = new Dictionary<long, List<string>>();
            int processed = 0;

            foreach (var path in SafeIO.EnumerateFiles(directory))
            {
                if (++processed % 200 == 0)
                    progress?.Report(Math.Min(0.4, processed / 100000.0));

                long size;
                try { size = new FileInfo(path).Length; } catch { continue; }
                if (size <= 1024) continue; // skip tiny files

                if (!sizeGroups.TryGetValue(size, out var list))
                    sizeGroups[size] = list = new List<string>();
                list.Add(path);
            }

            var candidates = sizeGroups.Where(kv => kv.Value.Count > 1).ToList();

            // Phase 2: hash same-size files to confirm identical content.
            var groups = new List<DuplicateGroup>();
            int done = 0;
            foreach (var (size, paths) in candidates)
            {
                if (++done % 10 == 0)
                    progress?.Report(Math.Min(1.0, 0.4 + 0.6 * done / Math.Max(1, candidates.Count)));

                var byHash = new Dictionary<string, List<string>>();
                foreach (var path in paths)
                {
                    var hash = HashFile(path);
                    if (hash is null) continue;
                    if (!byHash.TryGetValue(hash, out var l))
                        byHash[hash] = l = new List<string>();
                    l.Add(path);
                }

                foreach (var (hash, dupPaths) in byHash.Where(h => h.Value.Count > 1))
                {
                    groups.Add(new DuplicateGroup
                    {
                        ContentHash = hash,
                        FileSize = size,
                        Files = dupPaths.Select(p => new ScanResult { Path = p, SizeInBytes = size }).ToList(),
                    });
                }
            }

            progress?.Report(1.0);
            groups.Sort((a, b) => b.WastedSpace.CompareTo(a.WastedSpace));
            return groups;
        });

    /// SHA-256 of a file's contents, streamed in chunks. null if unreadable.
    private static string? HashFile(string path)
    {
        try
        {
            using var stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
                bufferSize: 1024 * 1024, useAsync: false);
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(stream);
            return Convert.ToHexStringLower(hash);
        }
        catch { return null; }
    }

    private static DateTime? TryTime(Func<DateTime> f)
    {
        try { var t = f(); return t == DateTime.MinValue ? null : t; }
        catch { return null; }
    }
}
