using System.IO;
using SpaceSaver.Utilities;

namespace SpaceSaver.Models;

// A single file found during a scan. Used by Large Files, Duplicates,
// and Downloads. ObservableObject so the IsSelected checkbox updates live.
public sealed class ScanResult : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();
    public required string Path { get; init; }
    public long SizeInBytes { get; init; }
    public DateTime? LastAccessed { get; init; }
    public DateTime? LastModified { get; init; }

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string FileName => System.IO.Path.GetFileName(Path);
    public string DirectoryPath => System.IO.Path.GetDirectoryName(Path) ?? "";
    public string FormattedSize => FileSizeFormatter.String(SizeInBytes);

    public string FormattedLastAccessed => LastAccessed is { } d ? Relative.Describe(d) : "Unknown";

    public int? DaysSinceLastAccess =>
        LastAccessed is { } d ? (int)(DateTime.Now - d).TotalDays : null;

    // Non-null date for sortable columns (falls back like the macOS sortDate).
    public DateTime SortDate => LastAccessed ?? LastModified ?? DateTime.MinValue;
}

// A set of files with identical content (same size + SHA-256 hash).
public sealed class DuplicateGroup : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();
    public required string ContentHash { get; init; }
    public long FileSize { get; init; }
    public required List<ScanResult> Files { get; init; }

    // Keep one copy, the rest is reclaimable.
    public long WastedSpace => Files.Count > 1 ? FileSize * (Files.Count - 1) : 0;
    public string FormattedWastedSpace => FileSizeFormatter.String(WastedSpace);
    public string FormattedFileSize => FileSizeFormatter.String(FileSize);
}

// Humanized relative-date strings (e.g. "3 months ago"), matching the
// macOS .relative(presentation: .named) formatting closely enough.
public static class Relative
{
    public static string Describe(DateTime date)
    {
        var span = DateTime.Now - date;
        if (span.TotalSeconds < 0) return "in the future";
        if (span.TotalSeconds < 60) return "just now";
        if (span.TotalMinutes < 60) return Plural((int)span.TotalMinutes, "minute");
        if (span.TotalHours < 24) return Plural((int)span.TotalHours, "hour");
        if (span.TotalDays < 7) return Plural((int)span.TotalDays, "day");
        if (span.TotalDays < 30) return Plural((int)(span.TotalDays / 7), "week");
        if (span.TotalDays < 365) return Plural((int)(span.TotalDays / 30), "month");
        return Plural((int)(span.TotalDays / 365), "year");
    }

    private static string Plural(int n, string unit)
        => n <= 1 ? $"1 {unit} ago" : $"{n} {unit}s ago";
}
