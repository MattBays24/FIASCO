namespace FIASCO.Core.Scanning;

/// <summary>
/// One file found by the walk. Every module receives the same entries,
/// so the drive is only listed once however many modules are enabled.
/// </summary>
public sealed record FileEntry(
    string FullPath,
    string Name,
    string Extension,
    long Length,
    DateTime CreationTimeUtc,
    DateTime LastWriteTimeUtc,
    FileAttributes Attributes)
{
    public static FileEntry FromFileInfo(FileInfo info) => new(
        info.FullName,
        info.Name,
        info.Extension,
        info.Length,
        info.CreationTimeUtc,
        info.LastWriteTimeUtc,
        info.Attributes);

    /// <summary>A folder found by the walk. Folders have no length of their own.</summary>
    public static FileEntry FromDirectoryInfo(DirectoryInfo info) => new(
        info.FullName,
        info.Name,
        "",
        0,
        info.CreationTimeUtc,
        info.LastWriteTimeUtc,
        info.Attributes);

    /// <summary>True for a folder (see <see cref="FromDirectoryInfo"/>), false for a file.</summary>
    public bool IsDirectory => (Attributes & FileAttributes.Directory) != 0;
}
