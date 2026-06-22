namespace SpaceSaver.Utilities;

// Formats raw byte counts into human-friendly strings (e.g. "2.4 GB").
// Mirrors the macOS app's FileSizeFormatter, using decimal (1000-based) units
// to match how Windows reports drive capacity in File Explorer.
public static class FileSizeFormatter
{
    private static readonly string[] Units = { "bytes", "KB", "MB", "GB", "TB", "PB" };

    public static string String(long bytes)
    {
        if (bytes <= 0) return "0 bytes";

        double size = bytes;
        int unit = 0;
        while (size >= 1000 && unit < Units.Length - 1)
        {
            size /= 1000;
            unit++;
        }

        // No decimals for raw bytes; one decimal otherwise.
        return unit == 0
            ? $"{(long)size} {Units[unit]}"
            : $"{size:0.#} {Units[unit]}";
    }
}
