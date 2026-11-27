using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FIASCO.Core.Hashing;

/// <summary>
/// Identifies the file on disk behind a path. Two hard links to the same file
/// share an identity, so they are not real duplicates: deleting one frees nothing.
/// </summary>
public static class FileIdentity
{
    /// <summary>
    /// Returns "volume:fileIndex" on Windows, or null when it can't be read
    /// (or on other platforms, where hard-link detection is skipped).
    /// </summary>
    public static string? TryGet(string path)
    {
        if (!OperatingSystem.IsWindows())
            return null;

        try
        {
            using SafeFileHandle handle = File.OpenHandle(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

            if (!GetFileInformationByHandle(handle, out var info))
                return null;

            ulong index = ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow;
            return $"{info.VolumeSerialNumber:X8}:{index:X16}";
        }
        catch (Exception ex) when (Scanning.FileScanner.IsAccessError(ex))
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(
        SafeFileHandle hFile,
        out ByHandleFileInformation lpFileInformation);
}
