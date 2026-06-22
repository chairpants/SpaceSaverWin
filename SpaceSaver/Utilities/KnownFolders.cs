using System.IO;
using System.Runtime.InteropServices;

namespace SpaceSaver.Utilities;

// Resolves Windows "known folders" that aren't exposed as Environment.SpecialFolder,
// most importantly the Downloads folder (which can be relocated by the user).
public static class KnownFolders
{
    private static readonly Guid DownloadsGuid = new("374DE290-123F-4565-9164-39C4925E467B");

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath(
        [MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);

    public static string Downloads
    {
        get
        {
            if (SHGetKnownFolderPath(DownloadsGuid, 0, IntPtr.Zero, out IntPtr p) == 0)
            {
                try { return Marshal.PtrToStringUni(p) ?? Fallback(); }
                finally { Marshal.FreeCoTaskMem(p); }
            }
            return Fallback();
        }
    }

    private static string Fallback()
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    public static string UserProfile => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
}
