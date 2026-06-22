using System.Diagnostics;
using System.Text;
using SpaceSaver.Models;

namespace SpaceSaver.Utilities;

// Enumerates and removes Microsoft Store / Xbox (Appx/MSIX) apps. These don't
// appear in the uninstall registry, so we shell out to PowerShell's Appx
// cmdlets — the supported way to list (Get-AppxPackage) and remove
// (Remove-AppxPackage) packaged apps for the current user.
public static class AppxPackages
{
    // Lists removable, non-framework packages for the current user.
    private const string ListScript = @"
$ErrorActionPreference='SilentlyContinue'
Get-AppxPackage | Where-Object { -not $_.IsFramework -and $_.SignatureKind -ne 'System' } |
  ForEach-Object {
    ('{0}`t{1}`t{2}`t{3}`t{4}' -f $_.Name, $_.PackageFullName, $_.Publisher, $_.Version, $_.InstallLocation)
  }";

    public static Task<List<AppInfo>> ScanAsync() => Task.Run(() =>
    {
        var apps = new List<AppInfo>();
        var output = RunPowerShell(ListScript, timeoutMs: 60000);
        if (output is null) return apps;

        foreach (var line in output.Split('\n'))
        {
            var raw = line.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var parts = raw.Split('\t');
            if (parts.Length < 2) continue;

            string pkgName = parts[0];
            string fullName = parts[1];
            string? publisher = parts.Length > 2 ? Nullify(parts[2]) : null;
            string? version = parts.Length > 3 ? Nullify(parts[3]) : null;
            string? location = parts.Length > 4 ? Nullify(parts[4]) : null;

            long size = string.IsNullOrEmpty(location) ? 0 : MeasureSync(location);

            apps.Add(new AppInfo
            {
                Name = Prettify(pkgName),
                Publisher = publisher,
                Version = version,
                InstallLocation = location,
                PackageFullName = fullName,
                Kind = AppKind.Store,
                SizeInBytes = size,
            });
        }

        apps.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return apps;
    });

    /// Removes a Store/Xbox app for the current user. Returns (success, message).
    public static (bool ok, string? message) Uninstall(AppInfo app)
    {
        if (string.IsNullOrEmpty(app.PackageFullName))
            return (false, "Missing package identity.");

        var script = $"Remove-AppxPackage -Package '{app.PackageFullName.Replace("'", "''")}' -ErrorAction Stop";
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{script}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
            };
            using var p = Process.Start(psi)!;
            string err = p.StandardError.ReadToEnd();
            p.WaitForExit(120000);
            return p.ExitCode == 0 ? (true, null) : (false, string.IsNullOrWhiteSpace(err) ? "Uninstall failed." : err.Trim());
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static string? RunPowerShell(string script, int timeoutMs)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{script.Replace("\"", "\\\"")}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi)!;
            string outStr = p.StandardOutput.ReadToEnd();
            p.WaitForExit(timeoutMs);
            return outStr;
        }
        catch { return null; }
    }

    private static long MeasureSync(string path)
    {
        long total = 0;
        foreach (var file in SafeIO.EnumerateFiles(path))
            total += SafeIO.FileLength(file);
        return total;
    }

    private static string? Nullify(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // "Microsoft.XboxGamingOverlay" -> "Xbox Gaming Overlay"
    private static string Prettify(string packageName)
    {
        var leaf = packageName.Contains('.') ? packageName[(packageName.IndexOf('.') + 1)..] : packageName;
        var sb = new StringBuilder();
        for (int i = 0; i < leaf.Length; i++)
        {
            char c = leaf[i];
            if (i > 0 && char.IsUpper(c) && !char.IsUpper(leaf[i - 1])) sb.Append(' ');
            sb.Append(c);
        }
        return sb.ToString();
    }
}
