using SpaceSaver.Utilities;

namespace SpaceSaver.Models;

// Overall usage statistics for a single drive/volume. Mirrors the macOS
// DiskInfo model; on Windows a "volume" is a drive letter such as C:\.
public sealed class DiskInfo
{
    public required string VolumePath { get; init; }   // e.g. "C:\"
    public required string VolumeName { get; init; }   // e.g. "Windows (C:)"
    public long TotalCapacity { get; init; }
    public long UsedSpace { get; init; }
    public long AvailableSpace { get; init; }

    public double UsedPercentage => TotalCapacity > 0 ? (double)UsedSpace / TotalCapacity : 0;

    public string FormattedTotal => FileSizeFormatter.String(TotalCapacity);
    public string FormattedAvailable => FileSizeFormatter.String(AvailableSpace);
    public string FormattedUsed => FileSizeFormatter.String(UsedSpace);
}

// A broad category of disk usage shown in the dashboard breakdown.
public sealed class DiskCategory
{
    public Guid Id { get; } = Guid.NewGuid();
    public required string Name { get; init; }
    public required string Glyph { get; init; }       // Segoe MDL2 Assets glyph
    public long SizeInBytes { get; init; }
    public required string Color { get; init; }        // hex color for the bar

    public string FormattedSize => FileSizeFormatter.String(SizeInBytes);
}
