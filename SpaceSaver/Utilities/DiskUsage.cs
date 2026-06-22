using System.IO;
using SpaceSaver.Models;

namespace SpaceSaver.Utilities;

// Reads drive capacity/usage and produces a rough category breakdown for the
// dashboard. Windows equivalent of the macOS DiskUsage utility.
public sealed class DiskUsage
{
    public static readonly DiskUsage Shared = new();
    private DiskUsage() { }

    /// DiskInfo for the system drive (where Windows is installed).
    public DiskInfo GetSystemDriveInfo()
    {
        var systemRoot = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "C:\\";
        return GetDriveInfo(systemRoot);
    }

    public DiskInfo GetDriveInfo(string root)
    {
        try
        {
            var drive = new DriveInfo(root);
            long total = drive.TotalSize;
            long free = drive.AvailableFreeSpace;
            string label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "Local Disk" : drive.VolumeLabel;
            return new DiskInfo
            {
                VolumePath = drive.RootDirectory.FullName,
                VolumeName = $"{label} ({drive.Name.TrimEnd('\\')})",
                TotalCapacity = total,
                AvailableSpace = free,
                UsedSpace = total - free,
            };
        }
        catch
        {
            return new DiskInfo
            {
                VolumePath = root, VolumeName = "Unknown",
                TotalCapacity = 0, UsedSpace = 0, AvailableSpace = 0,
            };
        }
    }

    /// All ready fixed/removable drives, for a multi-volume overview.
    public IReadOnlyList<DiskInfo> GetAllDrives()
    {
        var list = new List<DiskInfo>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady) continue;
                if (d.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
                list.Add(GetDriveInfo(d.RootDirectory.FullName));
            }
            catch { /* skip unreadable drive */ }
        }
        return list;
    }

    /// Approximate usage breakdown by category. Exact per-category sizes aren't
    /// available from the OS, so we measure what we can and bucket the rest as
    /// "Other". Mirrors DiskUsage.getCategoryBreakdown.
    public async Task<IReadOnlyList<DiskCategory>> GetCategoryBreakdownAsync()
    {
        string Local(string v) => Environment.ExpandEnvironmentVariables(v);

        var tempTask = SafeIO.MeasureDirectorySizeAsync(Local("%TEMP%"));
        var cacheTask = SafeIO.MeasureDirectorySizeAsync(Local("%LOCALAPPDATA%\\Microsoft\\Windows\\INetCache"));
        var downloadsTask = SafeIO.MeasureDirectorySizeAsync(KnownFolders.Downloads);
        var appDataTask = SafeIO.MeasureDirectorySizeAsync(Local("%LOCALAPPDATA%"));
        var programsTask = SafeIO.MeasureDirectorySizeAsync(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));

        await Task.WhenAll(tempTask, cacheTask, downloadsTask, appDataTask, programsTask);

        long temp = tempTask.Result, cache = cacheTask.Result, downloads = downloadsTask.Result;
        long appData = appDataTask.Result, programs = programsTask.Result;

        var disk = GetSystemDriveInfo();
        long known = temp + cache + downloads + appData + programs;
        long other = Math.Max(0, disk.UsedSpace - known);

        return new[]
        {
            new DiskCategory { Name = "Programs",      Glyph = "", SizeInBytes = programs,  Color = "#3B82F6" },
            new DiskCategory { Name = "App Data",      Glyph = "", SizeInBytes = appData,   Color = "#06B6D4" },
            new DiskCategory { Name = "Downloads",     Glyph = "", SizeInBytes = downloads, Color = "#8B5CF6" },
            new DiskCategory { Name = "Caches",        Glyph = "", SizeInBytes = cache,     Color = "#F97316" },
            new DiskCategory { Name = "Temp Files",    Glyph = "", SizeInBytes = temp,      Color = "#EAB308" },
            new DiskCategory { Name = "Other",         Glyph = "", SizeInBytes = other,     Color = "#9CA3AF" },
        };
    }
}
