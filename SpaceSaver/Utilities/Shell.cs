using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace SpaceSaver.Utilities;

// Windows shell interop. The macOS app uses FileManager.trashItem and the
// Finder; on Windows the equivalents are the Recycle Bin (SHFileOperation /
// SHQueryRecycleBin / SHEmptyRecycleBin) and File Explorer.
public static class Shell
{
    // ---- SHFileOperation: move a file/folder to the Recycle Bin ----

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        public int fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    private const uint FO_DELETE = 0x0003;
    private const ushort FOF_ALLOWUNDO = 0x0040;   // send to Recycle Bin
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_NOERRORUI = 0x0400;
    private const ushort FOF_SILENT = 0x0004;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

    /// Moves a single file or directory to the Recycle Bin.
    /// Returns true on success. Equivalent to FileManager.trashItem(at:).
    public static bool MoveToRecycleBin(string path)
    {
        if (string.IsNullOrEmpty(path) || (!File.Exists(path) && !Directory.Exists(path)))
            return false;

        var op = new SHFILEOPSTRUCT
        {
            wFunc = FO_DELETE,
            // pFrom must be double-null-terminated.
            pFrom = path + '\0' + '\0',
            fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT),
        };

        return SHFileOperation(ref op) == 0 && op.fAnyOperationsAborted == 0;
    }

    // ---- SHQueryRecycleBin: size & item count of the Recycle Bin ----

    [StructLayout(LayoutKind.Sequential, Pack = 0)]
    private struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    private const uint SHERB_NOCONFIRMATION = 0x01;
    private const uint SHERB_NOPROGRESSUI = 0x02;
    private const uint SHERB_NOSOUND = 0x04;

    /// Returns the total size (bytes) and item count across all drives' Recycle Bins.
    public static (long size, long count) QueryRecycleBin()
    {
        var info = new SHQUERYRBINFO();
        info.cbSize = Marshal.SizeOf(info);
        // null root => aggregate of all drives.
        int hr = SHQueryRecycleBin(null, ref info);
        return hr == 0 ? (info.i64Size, info.i64NumItems) : (0, 0);
    }

    /// Permanently empties the Recycle Bin (all drives), no prompts.
    public static void EmptyRecycleBin()
        => SHEmptyRecycleBin(IntPtr.Zero, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);

    // ---- Explorer helpers ----

    /// Opens File Explorer with the given file selected ("Reveal in Finder" equivalent).
    public static void RevealInExplorer(string path)
    {
        try
        {
            if (File.Exists(path))
                Process.Start("explorer.exe", $"/select,\"{path}\"");
            else if (Directory.Exists(path))
                Process.Start("explorer.exe", $"\"{path}\"");
        }
        catch { /* ignore — Explorer not available */ }
    }

    /// Opens a folder in File Explorer.
    public static void OpenFolder(string path)
    {
        try { if (Directory.Exists(path)) Process.Start("explorer.exe", $"\"{path}\""); }
        catch { /* ignore */ }
    }

    /// Opens the Recycle Bin in File Explorer via its shell folder.
    public static void OpenRecycleBin()
    {
        try { Process.Start("explorer.exe", "shell:RecycleBinFolder"); }
        catch { /* ignore */ }
    }
}
