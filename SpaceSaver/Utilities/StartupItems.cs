using System.IO;
using Microsoft.Win32;
using SpaceSaver.Models;

namespace SpaceSaver.Utilities;

// Reads and toggles programs that run at Windows startup. Sources:
//   - HKCU/HKLM ...\CurrentVersion\Run  (registry "Run" keys)
//   - the per-user and all-users Startup folders (shortcut files)
// This is the Windows equivalent of the macOS LaunchAgents/Login Items manager.
// Disabling a registry entry moves it to a parallel "...\Run-disabled" key so
// it can be restored; disabling a Startup shortcut appends ".disabled".
public static class StartupItems
{
    private const string RunPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string DisabledPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\SpaceSaver-Disabled";

    public static List<LoginItem> Load()
    {
        var items = new List<LoginItem>();
        LoadRegistry(items, RegistryHive.CurrentUser, StartupKind.CurrentUser, enabled: true);
        LoadRegistry(items, RegistryHive.LocalMachine, StartupKind.AllUsers, enabled: true);
        LoadDisabledRegistry(items, RegistryHive.CurrentUser, StartupKind.CurrentUser);
        LoadDisabledRegistry(items, RegistryHive.LocalMachine, StartupKind.AllUsers);
        LoadStartupFolder(items,
            Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartupKind.CurrentUser);
        LoadStartupFolder(items,
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), StartupKind.AllUsers);

        items.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return items;
    }

    private static void LoadRegistry(List<LoginItem> items, RegistryHive hive, StartupKind kind, bool enabled)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(RunPath);
            if (key is null) return;
            foreach (var name in key.GetValueNames())
            {
                items.Add(new LoginItem
                {
                    Name = name,
                    Command = key.GetValue(name) as string,
                    Kind = kind,
                    Source = StartupSource.RegistryRun,
                    RegistryKeyPath = RunPath,
                    ValueName = name,
                    IsEnabled = enabled,
                });
            }
        }
        catch { /* inaccessible */ }
    }

    private static void LoadDisabledRegistry(List<LoginItem> items, RegistryHive hive, StartupKind kind)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(DisabledPath);
            if (key is null) return;
            foreach (var name in key.GetValueNames())
            {
                items.Add(new LoginItem
                {
                    Name = name,
                    Command = key.GetValue(name) as string,
                    Kind = kind,
                    Source = StartupSource.RegistryRun,
                    RegistryKeyPath = RunPath,
                    ValueName = name,
                    IsEnabled = false,
                });
            }
        }
        catch { /* inaccessible */ }
    }

    private static void LoadStartupFolder(List<LoginItem> items, string folder, StartupKind kind)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
        IEnumerable<string> files;
        try { files = Directory.EnumerateFiles(folder); }
        catch { return; }

        foreach (var file in files)
        {
            bool disabled = file.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
            var ext = Path.GetExtension(disabled ? file[..^9] : file);
            if (ext is not (".lnk" or ".url" or ".bat" or ".cmd" or ".exe")) continue;

            items.Add(new LoginItem
            {
                Name = Path.GetFileNameWithoutExtension(disabled ? file[..^9] : file),
                Command = file,
                Kind = kind,
                Source = StartupSource.StartupFolder,
                FilePath = file,
                IsEnabled = !disabled,
            });
        }
    }

    /// Toggles an item on/off. Returns true on success, false if it failed
    /// (typically an all-users entry that needs administrator rights).
    public static bool Toggle(LoginItem item, bool enable)
    {
        try
        {
            return item.Source switch
            {
                StartupSource.RegistryRun => ToggleRegistry(item, enable),
                StartupSource.StartupFolder => ToggleFolder(item, enable),
                _ => false,
            };
        }
        catch { return false; }
    }

    private static bool ToggleRegistry(LoginItem item, bool enable)
    {
        var hive = item.Kind == StartupKind.AllUsers ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
        using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);

        string from = enable ? DisabledPath : RunPath;
        string to = enable ? RunPath : DisabledPath;

        using var fromKey = baseKey.OpenSubKey(from, writable: true);
        var value = fromKey?.GetValue(item.ValueName) ?? item.Command;
        if (value is null) return false;

        using var toKey = baseKey.CreateSubKey(to, writable: true);
        if (toKey is null) return false;
        toKey.SetValue(item.ValueName!, value);
        fromKey?.DeleteValue(item.ValueName!, throwOnMissingValue: false);
        return true;
    }

    private static bool ToggleFolder(LoginItem item, bool enable)
    {
        if (item.FilePath is null) return false;
        if (enable)
        {
            if (!item.FilePath.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)) return true;
            var target = item.FilePath[..^9];
            File.Move(item.FilePath, target, overwrite: false);
        }
        else
        {
            if (item.FilePath.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)) return true;
            File.Move(item.FilePath, item.FilePath + ".disabled", overwrite: false);
        }
        return true;
    }
}
