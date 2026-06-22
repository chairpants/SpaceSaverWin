using SpaceSaver.Utilities;

namespace SpaceSaver.Models;

// A category of cache/temporary files that can be cleaned. Each maps to one
// or more directories. Paths may contain environment variables such as
// %LOCALAPPDATA% — these are expanded by CacheLocator at scan time.
public sealed class CacheCategory : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();
    public required string Name { get; init; }
    public required string Glyph { get; init; }            // Segoe MDL2 glyph
    public required string Description { get; init; }
    public required string[] Paths { get; init; }
    public bool IsCautioned { get; init; }

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    private long _calculatedSize;
    public long CalculatedSize
    {
        get => _calculatedSize;
        set { if (SetProperty(ref _calculatedSize, value)) OnPropertyChanged(nameof(FormattedSize)); }
    }

    public string FormattedSize => FileSizeFormatter.String(CalculatedSize);

    // Built-in categories — the Windows analogues of the macOS app's
    // Xcode/browser/system cache list.
    public static IReadOnlyList<CacheCategory> BuiltIn() => new[]
    {
        new CacheCategory
        {
            Name = "Temporary Files",
            Glyph = "",
            Description = "Per-user and system temp files. Apps recreate these as needed.",
            Paths = new[] { "%TEMP%", "%WINDIR%\\Temp" },
            IsCautioned = false,
        },
        new CacheCategory
        {
            Name = "Windows Update Cache",
            Glyph = "",
            Description = "Downloaded update installers. Safe once updates are applied (needs admin).",
            Paths = new[] { "%WINDIR%\\SoftwareDistribution\\Download" },
            IsCautioned = true,
        },
        new CacheCategory
        {
            Name = "Thumbnail Cache",
            Glyph = "",
            Description = "Explorer thumbnail database. Windows rebuilds it automatically.",
            Paths = new[] { "%LOCALAPPDATA%\\Microsoft\\Windows\\Explorer" },
            IsCautioned = false,
        },
        new CacheCategory
        {
            Name = "Internet Cache",
            Glyph = "",
            Description = "Windows/IE WinINet cache used by many apps. Safe to clear.",
            Paths = new[] { "%LOCALAPPDATA%\\Microsoft\\Windows\\INetCache" },
            IsCautioned = true,
        },
        new CacheCategory
        {
            Name = "Microsoft Edge Cache",
            Glyph = "",
            Description = "Edge browser cache. Sites may load slightly slower after clearing.",
            Paths = new[]
            {
                "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\Default\\Cache",
                "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\Default\\Code Cache",
            },
            IsCautioned = true,
        },
        new CacheCategory
        {
            Name = "Google Chrome Cache",
            Glyph = "",
            Description = "Chrome browser cache and temporary files.",
            Paths = new[]
            {
                "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\Default\\Cache",
                "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\Default\\Code Cache",
            },
            IsCautioned = true,
        },
        new CacheCategory
        {
            Name = "Mozilla Firefox Cache",
            Glyph = "",
            Description = "Firefox browser cache across all profiles.",
            Paths = new[] { "%LOCALAPPDATA%\\Mozilla\\Firefox\\Profiles" },
            IsCautioned = true,
        },
        new CacheCategory
        {
            Name = "Crash Dumps & Error Reports",
            Glyph = "",
            Description = "Application crash dumps and Windows Error Reporting data.",
            Paths = new[]
            {
                "%LOCALAPPDATA%\\CrashDumps",
                "%LOCALAPPDATA%\\Microsoft\\Windows\\WER",
            },
            IsCautioned = false,
        },
        new CacheCategory
        {
            Name = "DirectX Shader Cache",
            Glyph = "",
            Description = "Compiled GPU shaders. Games and apps regenerate these on demand.",
            Paths = new[] { "%LOCALAPPDATA%\\D3DSCache" },
            IsCautioned = false,
        },
        new CacheCategory
        {
            Name = "Microsoft Store Cache",
            Glyph = "",
            Description = "Local cache for the Microsoft Store and Store apps.",
            Paths = new[]
            {
                "%LOCALAPPDATA%\\Packages\\Microsoft.WindowsStore_8wekyb3d8bbwe\\LocalCache",
                "%LOCALAPPDATA%\\Packages\\Microsoft.WindowsStore_8wekyb3d8bbwe\\TempState",
            },
            IsCautioned = false,
        },
        new CacheCategory
        {
            Name = "Xbox App Cache",
            Glyph = "",
            Description = "Cache for the Xbox app, Game Bar and Gaming Services.",
            Paths = new[]
            {
                "%LOCALAPPDATA%\\Packages\\Microsoft.GamingApp_8wekyb3d8bbwe\\LocalCache",
                "%LOCALAPPDATA%\\Packages\\Microsoft.GamingApp_8wekyb3d8bbwe\\TempState",
                "%LOCALAPPDATA%\\Packages\\Microsoft.XboxGamingOverlay_8wekyb3d8bbwe\\LocalCache",
                "%LOCALAPPDATA%\\Packages\\Microsoft.XboxApp_8wekyb3d8bbwe\\LocalCache",
            },
            IsCautioned = false,
        },
        new CacheCategory
        {
            Name = "Microsoft Teams Cache",
            Glyph = "",
            Description = "Cached data for Microsoft Teams (classic and new).",
            Paths = new[]
            {
                "%APPDATA%\\Microsoft\\Teams\\Cache",
                "%APPDATA%\\Microsoft\\Teams\\GPUCache",
                "%LOCALAPPDATA%\\Packages\\MSTeams_8wekyb3d8bbwe\\LocalCache",
            },
            IsCautioned = true,
        },
        new CacheCategory
        {
            Name = "Delivery Optimization Files",
            Glyph = "",
            Description = "Cached Windows Update delivery files shared on your network (needs admin).",
            Paths = new[] { "%WINDIR%\\SoftwareDistribution\\DeliveryOptimization" },
            IsCautioned = true,
        },
        new CacheCategory
        {
            Name = "Windows Prefetch",
            Glyph = "",
            Description = "App launch-time prefetch data. Windows rebuilds it (needs admin).",
            Paths = new[] { "%WINDIR%\\Prefetch" },
            IsCautioned = true,
        },
        new CacheCategory
        {
            Name = "Developer Caches",
            Glyph = "",
            Description = "NuGet/npm package caches. Restored automatically on next build.",
            Paths = new[]
            {
                "%USERPROFILE%\\.nuget\\packages",
                "%LOCALAPPDATA%\\NuGet\\v3-cache",
                "%APPDATA%\\npm-cache",
                "%LOCALAPPDATA%\\npm-cache",
            },
            IsCautioned = true,
        },
        new CacheCategory
        {
            Name = "Local App Data (All App Data)",
            Glyph = "",
            Description = "Active data for installed apps (NOT just leftovers). Often huge. Use More Info to see the breakdown before considering any deletion.",
            Paths = new[] { "%LOCALAPPDATA%" },
            IsCautioned = true,
        },
    };
}

// A top-level item inside a cache path, with its measured size. Shown in the
// "More Info" drill-down. Mirrors CacheBreakdownItem from the macOS app.
public sealed class CacheBreakdownItem
{
    public Guid Id { get; } = Guid.NewGuid();
    public required string Name { get; init; }
    public required string Path { get; init; }
    public long SizeInBytes { get; init; }
    public bool IsDirectory { get; init; }

    public string FormattedSize => FileSizeFormatter.String(SizeInBytes);
    public string Glyph => IsDirectory ? "" : "";
}
