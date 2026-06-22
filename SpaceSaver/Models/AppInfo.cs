using SpaceSaver.Utilities;

namespace SpaceSaver.Models;

// An installed application discovered from the Windows uninstall registry.
// The macOS app reads .app bundles; on Windows the equivalent metadata lives
// under HKLM/HKCU ...\Uninstall keys.
public enum AppKind { Desktop, Store }

public sealed class AppInfo : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();
    public required string Name { get; init; }
    public string? Publisher { get; init; }
    public string? Version { get; init; }
    public string? InstallLocation { get; init; }    // folder, if known
    public string? UninstallCommand { get; init; }    // command to run (desktop apps)
    public string? RegistryKey { get; init; }          // source key path
    public long SizeInBytes { get; init; }
    public DateTime? InstallDate { get; init; }

    // Desktop (Win32) vs Microsoft Store / Xbox (Appx/MSIX) app.
    public AppKind Kind { get; init; } = AppKind.Desktop;

    // For Store/Xbox apps: the full package name used by Remove-AppxPackage.
    public string? PackageFullName { get; init; }

    public string KindLabel => Kind == AppKind.Store ? "Microsoft Store" : "Desktop app";
    public string Glyph => Kind == AppKind.Store ? "" : "";

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string FormattedSize => SizeInBytes > 0 ? FileSizeFormatter.String(SizeInBytes) : "—";
    public string FormattedInstallDate => InstallDate is { } d ? d.ToShortDateString() : "Unknown";
    public string DisplayPublisher => string.IsNullOrWhiteSpace(Publisher) ? "Unknown publisher" : Publisher!;
    public DateTime SortDate => InstallDate ?? DateTime.MinValue;
}
