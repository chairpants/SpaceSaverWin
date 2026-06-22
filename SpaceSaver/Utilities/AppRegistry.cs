using System.IO;
using Microsoft.Win32;
using SpaceSaver.Models;

namespace SpaceSaver.Utilities;

// Enumerates installed programs from the Windows uninstall registry keys
// (HKLM 64/32-bit + HKCU). This is the Windows analogue of scanning
// /Applications for .app bundles.
public static class AppRegistry
{
    private static readonly (RegistryHive Hive, RegistryView View, string Path)[] UninstallRoots =
    {
        (RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        (RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        (RegistryHive.CurrentUser, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
    };

    public static Task<List<AppInfo>> ScanAsync() => Task.Run(() =>
    {
        var apps = new List<AppInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (hive, view, path) in UninstallRoots)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var root = baseKey.OpenSubKey(path);
                if (root is null) continue;

                foreach (var subName in root.GetSubKeyNames())
                {
                    using var sub = root.OpenSubKey(subName);
                    if (sub is null) continue;

                    var name = sub.GetValue("DisplayName") as string;
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    // Skip OS updates/patches and system components.
                    if ((sub.GetValue("SystemComponent") as int?) == 1) continue;
                    if (sub.GetValue("ParentKeyName") is string) continue;
                    if (name.StartsWith("KB", StringComparison.OrdinalIgnoreCase) &&
                        sub.GetValue("ReleaseType") is "Security Update" or "Update") continue;

                    var uninstall = sub.GetValue("UninstallString") as string
                                    ?? sub.GetValue("QuietUninstallString") as string;
                    if (string.IsNullOrWhiteSpace(uninstall)) continue;

                    // De-dupe across hives/views by display name + version.
                    var version = sub.GetValue("DisplayVersion") as string;
                    if (!seen.Add($"{name}{version}")) continue;

                    long size = 0;
                    if (sub.GetValue("EstimatedSize") is int kb) size = (long)kb * 1024;

                    apps.Add(new AppInfo
                    {
                        Name = name!,
                        Publisher = sub.GetValue("Publisher") as string,
                        Version = version,
                        InstallLocation = NormalizeDir(sub.GetValue("InstallLocation") as string),
                        UninstallCommand = uninstall,
                        RegistryKey = $"{hive}\\{path}\\{subName}",
                        SizeInBytes = size,
                        InstallDate = ParseInstallDate(sub.GetValue("InstallDate") as string),
                    });
                }
            }
            catch { /* skip inaccessible hive */ }
        }

        apps.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return apps;
    });

    private static string? NormalizeDir(string? dir)
        => string.IsNullOrWhiteSpace(dir) ? null : dir.Trim().Trim('"');

    private static DateTime? ParseInstallDate(string? raw)
    {
        // Registry InstallDate is usually "yyyyMMdd".
        if (!string.IsNullOrWhiteSpace(raw) && raw.Length == 8 &&
            DateTime.TryParseExact(raw, "yyyyMMdd", null,
                System.Globalization.DateTimeStyles.None, out var d))
            return d;
        return null;
    }

    /// Best-effort leftover files for an app: AppData folders whose name matches
    /// the app or publisher. Analogous to the macOS "related files" search.
    public static List<string> FindLeftovers(AppInfo app)
    {
        var found = new List<string>();
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),       // Roaming
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),  // Local
        };

        var needles = new List<string>();
        void AddNeedle(string? s)
        {
            if (!string.IsNullOrWhiteSpace(s) && s!.Length >= 3) needles.Add(s.Trim());
        }
        AddNeedle(app.Name);
        AddNeedle(app.Publisher);

        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            IEnumerable<string> dirs;
            try { dirs = Directory.EnumerateDirectories(root, "*", SafeIO.TopLevelOptions); }
            catch { continue; }

            foreach (var dir in dirs)
            {
                var leaf = Path.GetFileName(dir);
                if (needles.Any(n => leaf.Contains(n, StringComparison.OrdinalIgnoreCase)))
                {
                    // Also include the publisher\app nesting if present.
                    found.Add(dir);
                }
            }
        }

        return found.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
